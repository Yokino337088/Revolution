// 只替代 Unity 运行环境、网络对端与资源系统。签名、磁盘、VM、事务状态和 RevTask 使用框架生产实现。
// 这些离线回归不能证明 UnityWebRequest 平台行为、Unity JSON 序列化或真实 AB 挂载。
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace UnityEngine.Scripting
{
    /// <summary>.NET 离线构建无需 Unity 的代码裁剪元数据，保留同名特性以直接链接源码。</summary>
    internal sealed class PreserveAttribute : Attribute
    {
    }
}

namespace UnityEngine
{
    /// <summary>强制离线用例显式传入隔离目录，禁止写入真实玩家缓存。</summary>
    internal static class Application
    {
        /// <summary>缺少专用测试路径就立即退出。</summary>
        public static string persistentDataPath => throw new InvalidOperationException("缺少隔离目录");
    }

    /// <summary>只供重试退避与无进展计时使用的快速时钟，避免 CI 真实等待断网超时。</summary>
    internal static class Time
    {
        /// <summary>时间按每次查询前进一小步。</summary>
        private static int _tick;
        /// <summary>返回单调递增的秒数。</summary>
        public static double realtimeSinceStartupAsDouble => ++_tick * 0.25;
    }

    /// <summary>模拟 Unity 公共字段序列化规则，读写测试信封和真实事务指针。</summary>
    internal static class JsonUtility
    {
        /// <summary>测试协议使用同名 public 字段，忽略构建环境大小写差异会掩盖真实问题。</summary>
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };
        /// <summary>按严格字段名解析。</summary>
        internal static T FromJson<T>(string json)
        {
            return JsonSerializer.Deserialize<T>(json, Options);
        }

        /// <summary>生成临时测试数据，签名始终覆盖原始 UTF-8 字节。</summary>
        internal static string ToJson(object value)
        {
            return JsonSerializer.Serialize(value, Options);
        }
    }
}

namespace UnityEngine.Networking
{
    /// <summary>把固定字节响应送入正式的有界接收器。没有创建外部连接的实现。</summary>
    internal abstract class DownloadHandlerScript
    {
        /// <summary>保留正式构造函数参数，替身按一次分段投递整个缓冲。</summary>
        protected DownloadHandlerScript(byte[] receiveBuffer)
        {
        }

        /// <summary>接收器返回 false 时模拟 Unity 中止下载。</summary>
        protected abstract bool ReceiveData(byte[] buffer, int length);

        /// <summary>将一份分段的数据交给正式接收逻辑。</summary>
        internal bool Feed(byte[] bytes)
        {
            return ReceiveData(bytes, bytes.Length);
        }
    }

    /// <summary>按 URL 提供内存响应，支持模拟 200、206、404、断网和取消。</summary>
    internal sealed class UnityWebRequest : IDisposable
    {
        /// <summary>允许的请求类型只有 GET。</summary>
        public const string kHttpVerbGET = "GET";
        /// <summary>测试中显式登记的地址和原始字节。</summary>
        internal static readonly Dictionary<string, byte[]> Responses = new Dictionary<string, byte[]>();
        /// <summary>下一个补丁请求只接收一半后断开，随后自动恢复。</summary>
        internal static bool CutNext;
        /// <summary>已经切断过一次的信号，供取消令牌读取。</summary>
        internal static bool Interrupted;
        /// <summary>记录收到的非零 Range 请求次数。</summary>
        internal static int Resumed;
        /// <summary>请求总数，用于证明启动不联网、非法地址不会发送。</summary>
        internal static int Requests;
        /// <summary>仅统计代码对象请求，和版本清单下载分开。</summary>
        internal static int ObjectRequests;
        /// <summary>请求的确切地址。</summary>
        private readonly string _url;
        /// <summary>下次响应需要续传的首字节。</summary>
        private int _offset;
        /// <summary>返回给真实分段检查器的 Content-Range。</summary>
        private string _range;

        /// <summary>网络结果模型只保留本测试覆盖的两种状态。</summary>
        internal enum Result
        {
            /// <summary>完整返回。</summary>
            Success,
            /// <summary>响应中断或状态错误。</summary>
            ConnectionError
        }

        /// <summary>由生产代码创建的有限接收器。</summary>
        internal DownloadHandlerScript downloadHandler;
        /// <summary>请求默认允许重定向，生产代码必须显式禁止。</summary>
        internal int redirectLimit = 8;
        /// <summary>真实请求用无进展时钟代替总超时限制。</summary>
        internal int timeout;
        /// <summary>模拟 HTTP 状态码。</summary>
        internal long responseCode;
        /// <summary>已交付给接收器的字节数。</summary>
        internal ulong downloadedBytes;
        /// <summary>响应完成后的连接状态。</summary>
        internal Result result;
        /// <summary>固定响应在当前帧内完成。</summary>
        internal bool isDone => true;

        /// <summary>不支持写请求或隐式网络访问。</summary>
        internal UnityWebRequest(string url, string method)
        {
            if (method != kHttpVerbGET)
            {
                throw new InvalidOperationException("意外的非读取请求");
            }
            _url = url;
        }

        /// <summary>解析测试中的标准 Range 请求头，拒绝未知偏移格式。</summary>
        internal void SetRequestHeader(string name, string value)
        {
            if (name != "Range" || !value.StartsWith("bytes=") || !value.EndsWith("-"))
            {
                throw new InvalidDataException("续传请求头错误");
            }
            _offset = int.Parse(value[6..^1]);
        }

        /// <summary>仅暴露 206 校验所需的响应头。</summary>
        internal string GetResponseHeader(string name)
        {
            return name == "Content-Range" ? _range : null;
        }

        /// <summary>按原始长度生成完整或部分响应，故障注入只对下一份 .rvp 文件生效。</summary>
        internal UnityWebRequest SendWebRequest()
        {
            Requests++;
            if (redirectLimit != 0 || timeout != 0)
            {
                throw new InvalidOperationException("请求不能跟随重定向或强制限制总时长");
            }
            if (!Responses.TryGetValue(_url, out byte[] data))
            {
                responseCode = 404;
                result = Result.ConnectionError;
                return this;
            }
            bool patch = _url.EndsWith(".rvp");
            if (patch)
            {
                ObjectRequests++;
            }
            responseCode = _offset == 0 ? 200 : 206;
            if (_offset > 0)
            {
                Resumed++;
                _range = $"bytes {_offset}-{data.Length - 1}/{data.Length}";
            }
            bool cut = patch && CutNext;
            if (cut)
            {
                CutNext = false;
                Interrupted = true;
            }
            int end = cut ? data.Length / 2 : data.Length;
            byte[] body = data[_offset..end];
            downloadedBytes = (ulong)body.Length;
            result = downloadHandler.Feed(body) && !cut ? Result.Success : Result.ConnectionError;
            return this;
        }

        /// <summary>模拟外部终止。</summary>
        internal void Abort()
        {
            result = Result.ConnectionError;
        }

        /// <summary>没有真实网络和操作系统句柄需要销毁。</summary>
        public void Dispose()
        {
        }
    }
}

namespace Revolution
{
    /// <summary>非预期的异步回调错误应让 CI 失败。</summary>
    internal static class RevLog
    {
        /// <summary>保留回调来源，直接向命令行返回异常。</summary>
        internal static void Exception(Exception exception, string message, string tag)
        {
            throw new InvalidOperationException(tag + " " + message, exception);
        }
    }

    /// <summary>用单线程队列驱动实际 RevTask 续体，等待真实磁盘和验签后台操作完成。</summary>
    internal static class RevTaskScheduler
    {
        /// <summary>只有测试进程主循环消费此队列。</summary>
        private static readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();
        /// <summary>将下一帧的恢复动作排队，不在工作线程中触发 Unity 逻辑。</summary>
        internal static RevTask NextFrame()
        {
            var source = RevTask.CreateSource();
            Queue.Enqueue(source.SetResult);
            return source.Task;
        }

        /// <summary>每次只进入一个续体，保留真实后台任务的执行机会。</summary>
        internal static void Pump()
        {
            if (Queue.TryDequeue(out Action action))
            {
                action();
            }
            Thread.Sleep(1);
        }

        /// <summary>兼容 RevTask 的通用等待入口。</summary>
        internal static RevTask Yield()
        {
            return NextFrame();
        }

        /// <summary>未使用的延时能力不应被误解释为已覆盖。</summary>
        internal static RevTask Delay(int milliseconds)
        {
            throw new NotSupportedException();
        }

        /// <summary>未使用的并发能力不应被误解释为已覆盖。</summary>
        internal static RevTask WhenAll(RevTask[] tasks)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>展示明细不参与这个替身的文件写入。</summary>
    public sealed class RevBundleChange { }

    /// <summary>离线测试使用一份核心资源，保持总预算、分项与生产接口一致。</summary>
    public sealed class RevBundleUpdatePlan
    {
        public long Bytes;
        public long CoreBytes;
        public long InstalledBytes;
        public RevBundleChange[] Changes = Array.Empty<RevBundleChange>();
    }

    /// <summary>仅记录交付层传入的保护范围，不模拟真实磁盘占用。</summary>
    public sealed class RevBundleCacheStats
    {
        public long FreedBytes;
    }

    /// <summary>仅替代资源系统边界，独立记录已准备资源与已挂载资源，检查代码切换时机。</summary>
    internal static class RevBundleGroups
    {
        /// <summary>断言启动指针指向的目录都受保护。</summary>
        internal static string[] Protected;

        /// <summary>保存跨层交接的目录供测试读取。</summary>
        internal static RevTask<RevBundleCacheStats> GetCacheStatsAsync(string[] keep)
        {
            Protected = keep;
            return RevTask<RevBundleCacheStats>.FromResult(new RevBundleCacheStats());
        }

        /// <summary>代替历史目录回收，只记录传入的受保护目录。</summary>
        internal static RevTask<RevBundleCacheStats> ClearUnusedAsync(string[] keep, Func<bool> cancel)
        {
            return GetCacheStatsAsync(keep);
        }

        /// <summary>代替可选文件清理，不能触碰真实玩家缓存。</summary>
        internal static RevTask<long> ClearOptionalAsync(string[] keep, Func<bool> cancel)
        {
            Protected = keep;
            return RevTask<long>.FromResult(0L);
        }

        /// <summary>已下载的模拟资源版本，可跨启动复用。</summary>
        private static readonly HashSet<string> Staged = new HashSet<string>();
        /// <summary>是否有竞争中的分包任务。</summary>
        internal static bool Busy;
        /// <summary>云端回到内置内容时也模拟准备上一版已安装的可选组。</summary>
        internal static bool UsesCatalogV2;
        /// <summary>返回内置目录时记录有几次实际计划请求。</summary>
        internal static int BuiltinPlans;
        /// <summary>当前生效的资源，空表示使用内置版本。</summary>
        internal static string Mounted;
        /// <summary>模拟下载失败，确认不会提交半套更新。</summary>
        internal static bool RejectStage;
        /// <summary>模拟资源挂载失败，确认会恢复此前版本。</summary>
        internal static bool RejectMount;
        /// <summary>测试签名信封与资源版本绑定。真实 RSA 资源校验由 RevBundleGroups 自身负责。</summary>
        internal static RevTask<long> PlanUpdateAsync(string resources, string version, Func<bool> cancel)
        {
            if (UsesCatalogV2 && version == new string('a', 64))
            {
                BuiltinPlans++;
                return RevTask<long>.FromResult(0L);
            }
            if (resources != "asset-proof-" + version)
            {
                throw new InvalidDataException("测试资源版本不一致");
            }
            return RevTask<long>.FromResult(Staged.Contains(version) ? 0L : 73L);
        }

        /// <summary>保留两次检查同一资源时缺口归零的实际含义。</summary>
        internal static async RevTask<RevBundleUpdatePlan> PlanUpdateDetailsAsync(string resources, string version, Func<bool> cancel)
        {
            long size = await PlanUpdateAsync(resources, version, cancel);
            return new RevBundleUpdatePlan { Bytes = size, CoreBytes = size };
        }

        /// <summary>只把资源放入缓存，不能提前切换。</summary>
        internal static async RevTask StageUpdateAsync(string resources, string version, Action<long, long> progress, Func<bool> cancel, long approvedBytes)
        {
            long size = await PlanUpdateAsync(resources, version, cancel);
            if (RejectStage || size > approvedBytes)
            {
                throw new IOException("模拟资源准备失败");
            }
            Staged.Add(version);
            progress?.Invoke(size, size);
        }

        /// <summary>只挂载已下载的版本，模拟缺失、损坏或拒绝启用。</summary>
        internal static RevTask MountUpdateAsync(string resources, string version)
        {
            if (!Staged.Contains(version) || RejectMount)
            {
                RejectMount = false;
                throw new InvalidDataException("模拟资源挂载失败");
            }
            Mounted = version;
            return RevTask.Completed;
        }

        /// <summary>回到没有任何外部覆盖的状态。</summary>
        internal static void RestoreBuiltin()
        {
            Mounted = null;
        }
    }
}
