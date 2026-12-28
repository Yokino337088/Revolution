using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Revolution;
using UnityEngine;
using Web = UnityEngine.Networking.UnityWebRequest;

/// <summary>CI 离线回归。逐步模拟多次启动，检查磁盘版本与真实字节码返回值同步变化。</summary>
internal static class Program
{
    /// <summary>隔离在本次进程的临时目录，不与真实玩家缓存交叉。</summary>
    private static readonly string Cache = Path.Combine(Path.GetTempPath(), "RevPatch-" + Guid.NewGuid().ToString("N"));
    /// <summary>两把临时测试密钥只在内存中存在，绝不访问真实发布凭据。</summary>
    private static readonly RSA Cloud = RSA.Create(2048);
    /// <summary>局域网独立密钥，用于证明两个来源不能相互签发内容。</summary>
    private static readonly RSA Lan = RSA.Create(2048);
    /// <summary>云端索引使用不可解析的保留测试域，由内存响应表提供结果。</summary>
    private const string Latest = "https://releases.invalid/game-assets/PC/updates/preview/latest.json";
    /// <summary>局域网同样通过内存响应表提供，不会访问真实设备。</summary>
    private const string Local = "http://127.0.0.1:8999/PC/latest.json";
    /// <summary>用于核对云端签名中固定提交地址的目录模板。</summary>
    private const string Template = "https://releases.invalid/{commit}/PC/patches/";
    /// <summary>一个只返回整数的原生调用槽，本轮隔离进程内仅注册一次。</summary>
    private static readonly RevPatchSlot Slot = RevPatch.Register("Demo.Value", "int()");
    /// <summary>第一版为本机规则，返回 1。以后只有文件内容、批次和资源版本变化。</summary>
    private static readonly RevPatchRelease Basis = Make(1, 100, 'a');
    /// <summary>统计实际执行断言数，任何一个不满足即退出失败。</summary>
    private static int _count;

    /// <summary>用单线程循环泵送 RevTask，结束后回收本进程创建的专用临时目录和临时密钥。</summary>
    private static void Main()
    {
        Directory.CreateDirectory(Cache);
        try
        {
            var watch = Stopwatch.StartNew();
            Task run = Run();
            while (!run.IsCompleted && watch.Elapsed < TimeSpan.FromSeconds(45))
            {
                RevTaskScheduler.Pump();
            }
            if (!run.IsCompleted)
            {
                throw new TimeoutException("联合更新事务超时");
            }
            run.GetAwaiter().GetResult();
            Console.WriteLine("RevPatch delivery passed " + _count + " checks.");
        }
        finally
        {
            Cloud.Dispose();
            Lan.Dispose();
            Directory.Delete(Cache, true);
        }
    }

    /// <summary>用标准库独立计算摘要，以免生产侧编码错误在测试侧也被复制。</summary>
    private static string Hash(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    /// <summary>构造最小 RVP1 程序，将整数常量写入唯一寄存器并返回，实际解码与执行交给正式 VM。</summary>
    private static byte[] Code(int value)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write(Encoding.ASCII.GetBytes("RVP1"));
        writer.Write((byte)Slot.Id.Length);
        writer.Write((byte)Slot.Signature.Length);
        writer.Write((byte)1);
        writer.Write((byte)0);
        writer.Write((ushort)2);
        writer.Write(Encoding.ASCII.GetBytes(Slot.Id + Slot.Signature));
        writer.Write((byte)RevPatchType.Int);
        writer.Write((int)RevPatchOp.Literal);
        writer.Write(value);
        writer.Write((int)RevPatchOp.Return);
        writer.Write(0);
        return buffer.ToArray();
    }

    /// <summary>创建全量方法表和独立的资源版本标记，目录哈希必须包括末尾换行。</summary>
    private static RevPatchRelease Make(int value, long generation, char asset, bool local = false)
    {
        byte[] bytes = Code(value);
        string digest = Hash(bytes);
        var file = new RevPatchFile { id = Slot.Id, signature = Slot.Signature, size = bytes.Length, sha256 = digest };
        string version = new string(asset, 64);
        var release = new RevPatchRelease
        {
            schema = 1,
            platform = "PC",
            channel = "preview",
            host = new string('f', 64),
            contract = RevPatch.Contract,
            generation = generation,
            source = new string('b', 40),
            codeVersion = Hash(Encoding.ASCII.GetBytes(digest + "\n")),
            resourceVersion = version,
            resources = asset == 'a' ? string.Empty : "asset-proof-" + version,
            root = local ? "http://127.0.0.1:8999/PC/patches/" : Template.Replace("{commit}", new string('d', 40)),
            notes = "规则变更 " + value,
            files = new[] { file }
        };
        Web.Responses[release.root + file.sha256 + ".rvp"] = bytes;
        return release;
    }

    /// <summary>签名覆盖原始载荷，错误私钥也会生成结构完整的签名，用于验证验签路径。</summary>
    private static void Publish(RevPatchRelease release, RSA key = null, string url = Latest)
    {
        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(release));
        byte[] signed = (key ?? Cloud).SignData(body, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var envelope = new { payload = Convert.ToBase64String(body), signature = Convert.ToBase64String(signed) };
        Web.Responses[url] = Encoding.UTF8.GetBytes(JsonUtility.ToJson(envelope));
    }

    /// <summary>每次都重新构建会话，只保留磁盘，明确断言初始化没有发出任何网络请求。</summary>
    private static async Task<RevPatchDelivery> Boot(Func<bool> cancel = null, bool rescue = false, bool installedOnly = false)
    {
        RevPatch.Reset();
        RevBundleGroups.RestoreBuiltin();
        int before = Web.Requests;
        var config = new RevPatchDeliveryConfig
        {
            Builtin = Basis,
            PublicKey = Convert.ToBase64String(Cloud.ExportParameters(false).Modulus),
            PreviewKey = Convert.ToBase64String(Lan.ExportParameters(false).Modulus),
            Latest = Latest,
            RootTemplate = Template,
            CacheRoot = Cache
        };
        var session = new RevPatchDelivery(config);
        if (installedOnly)
        {
            session.AttachInstalled();
        }
        else
        {
            await session.InitializeLocalAsync(rescue, cancel);
        }
        Check(before == Web.Requests && !session.Busy, "启动进行了联网或没有完成");
        return session;
    }

    /// <summary>核对调用槽真实运行结果和模拟挂载的 AB 版本，避免只验证记录文本。</summary>
    private static void Active(int expected, char asset)
    {
        int actual = 1;
        var program = Slot.Active;
        if (program != null)
        {
            Check(program.TryExecute(out actual), "已发布的程序执行失败");
        }
        Check(actual == expected, "VM 返回与预期不符 " + actual + " / " + expected);
        Check(RevBundleGroups.Mounted == (asset == 'a' ? null : new string(asset, 64)), "代码与资源没有成对切换");
    }

    /// <summary>将异常和断言失败直接传播给进程。</summary>
    private static void Check(bool ok, string reason)
    {
        if (!ok)
        {
            throw new InvalidOperationException(reason);
        }
        _count++;
    }

    /// <summary>异常必须来自预期路径，未拒绝或错误类型不匹配均视为失败。</summary>
    private static async Task Reject<T>(Func<Task> action) where T : Exception
    {
        try
        {
            await action();
        }
        catch (T)
        {
            _count++;
            return;
        }
        throw new InvalidOperationException("应拒绝并报告 " + typeof(T).Name);
    }

    /// <summary>覆盖错误密钥、平台、宿主、对象根、摘要、嵌套资源签名和超限信封，不允许下载代码。</summary>
    private static async Task CheckTrust(RevPatchDelivery session)
    {
        Publish(Basis);
        var initial = await session.CheckAsync();
        Check(!initial.Available && initial.TotalBytes == 0, "同版不应提示更新");
        // 新版安装包来自文档提交，远端内容未变化。允许读这个说明，不接受同一旧批次上的不同逻辑。
        Publish(Make(1, 99, 'a'));
        var unchanged = await session.CheckAsync();
        Check(!unchanged.Available && !session.Pending, "同版旧说明不该误报降级");
        await Reject<InvalidOperationException>(async () => { await session.DownloadAsync(unchanged); });
        Publish(Make(3, 99, 'a'));
        await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });
        Publish(Make(2, 101, 'b'), Lan);
        await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });
        foreach (Action<RevPatchRelease> mutate in new Action<RevPatchRelease>[]
        {
            target => target.platform = "Android",
            target => target.channel = "release",
            target => target.host = new string('e', 64),
            target => target.root = "https://releases.invalid/main/PC/patches/",
            target => target.root = "https://different.invalid/" + new string('c', 40) + "/PC/patches/",
            target => target.codeVersion = new string('e', 64),
            target => target.files[0].size = 131073,
            target => target.files[0].id = "Demo.Other",
            target => target.files[0].signature = "float()",
            target => target.resources = "other-version"
        })
        {
            var bad = Make(2, 101, 'b');
            mutate(bad);
            Publish(bad);
            await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });
        }
        Web.Responses[Latest] = new byte[RevPatchTrust.EnvelopeLimit + 1];
        await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });
        Check(!session.Pending && Web.ObjectRequests == 0, "无效清单不应访问对象");
        Active(1, 'a');
    }

    /// <summary>在方法文件中途取消、断点续传后让资源阶段失败，再次检查时只能下载缺失资源。</summary>
    private static async Task CheckDownload(RevPatchDelivery session)
    {
        var second = Make(2, 102, 'b');
        Publish(second);
        var stale = await session.CheckAsync();
        var update = await session.CheckAsync();
        await Reject<InvalidOperationException>(async () => { await session.DownloadAsync(stale); });
        Check(update.ChangedMethods == 1 && update.CodeBytes == Code(2).Length && update.ResourceBytes == 73, "首次差量错误");
        update.Target.files[0].sha256 = new string('f', 64);
        Check(update.Target.files[0].sha256 == second.files[0].sha256, "对外快照不应可变更已验签的目标");

        Web.CutNext = true;
        await Reject<OperationCanceledException>(async () => { await session.DownloadAsync(update, cancel: () => Web.Interrupted); });
        Check(!session.Busy && !session.Pending, "取消后不能提交版本");
        RevBundleGroups.RejectStage = true;
        await Reject<IOException>(async () => { await session.DownloadAsync(update); });
        Check(!session.Pending && Web.Resumed == 1, "资源失败不应提交，原断点必须复用");
        RevBundleGroups.RejectStage = false;
        Active(1, 'a');
        update = await session.CheckAsync();
        Check(update.CoreBytes == 73 && update.InstalledBytes == 0 && update.ChangedIds.Count == 1 &&
            update.ChangedIds[0] == Slot.Id, "核心资源与规则的显示预算错误");
        Check(update.CodeBytes == 0 && update.ResourceBytes == 73, "不应重复下载已校验方法");
        long received = 0;
        await session.DownloadAsync(update, (done, total) => received = done);
        Check(session.Pending && received == 73, "未正确写入待激活记录");
        int beforeCleanup = Web.Requests;
        await session.GetCacheStatsAsync();
        Check(RevBundleGroups.Protected.Length == 1 && RevBundleGroups.Protected[0] == "asset-proof-" + new string('b', 64),
            "统计漏掉了待启用的资源");
        await Reject<InvalidOperationException>(async () => { await session.ClearUnusedAsync(); });
        Check(session.Pending && Web.Requests == beforeCleanup, "清理不应联网或改变挂起指针");
        Active(1, 'a');
    }

    /// <summary>进入大厅前中断时必须恢复原版，同一失败发布不可反复安装，更新批次可复用已验证缓存。</summary>
    private static async Task<RevPatchDelivery> CheckRecovery()
    {
        // 已经写入 trial 后主动中止，下一次启动仍需从 pending 试运行同一版，不能误记为启动崩溃。
        int polls = 0;
        await Reject<OperationCanceledException>(async () => { await Boot(() => ++polls == 3); });
        Active(1, 'a');
        var session = await Boot();
        Check(session.IsTrial && !session.Pending, "新版本应处于未确认状态");
        Active(2, 'b');
        session = await Boot();
        Check(!session.IsTrial && session.LastError.Length > 0, "应识别未确认的上一次启动");
        Active(1, 'a');
        await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });

        Publish(Make(2, 103, 'b'));
        var cached = await session.CheckAsync();
        Check(cached.Available && cached.TotalBytes == 0, "零字节切换也必须生效");
        await session.DownloadAsync(cached);
        session = await Boot();
        session.ConfirmReady();
        session = await Boot();
        Check(!session.IsTrial && session.CanRollback && !session.IsBuiltin, "进入大厅后应可稳定重启");
        await session.ClearUnusedAsync();
        Check(RevBundleGroups.Protected.Length == 1 && RevBundleGroups.Protected[0] == string.Empty, "没有保护随包版的已安装内容");
        Active(2, 'b');
        return session;
    }

    /// <summary>覆盖资源挂载失败、代码缓存举证失败以及较旧网络清单。所有异常都不允许破坏已生效的一对版本。</summary>
    private static async Task<RevPatchDelivery> CheckBroken(RevPatchDelivery session)
    {
        Publish(Make(3, 104, 'c'));
        await session.DownloadAsync(await session.CheckAsync());
        RevBundleGroups.RejectMount = true;
        session = await Boot();
        Check(!session.IsTrial && session.LastError.Length > 0, "资源挂载失败应恢复原版本");
        Active(2, 'b');

        var next = Make(4, 105, 'd');
        Publish(next);
        await session.DownloadAsync(await session.CheckAsync());
        string path = Directory.GetFiles(Cache, next.files[0].sha256 + ".rvp", SearchOption.AllDirectories)[0];
        byte[] damaged = File.ReadAllBytes(path);
        damaged[^1] ^= 1;
        File.WriteAllBytes(path, damaged);
        session = await Boot();
        Check(!session.IsTrial && session.LastError.Length > 0, "启动前未复核同长度损坏");
        Active(2, 'b');

        Publish(Make(8, 104, 'c'));
        await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });
        Publish(Make(8, 105, 'd'));
        await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });
        return session;
    }

    /// <summary>从一个正常版本回到另一个正常版本，再恢复内置，验证人为回退不会降低远端防重放下限。</summary>
    private static async Task<RevPatchDelivery> CheckRollback(RevPatchDelivery session)
    {
        Publish(Make(5, 106, 'e'));
        await session.DownloadAsync(await session.CheckAsync());
        session = await Boot();
        session.ConfirmReady();
        Active(5, 'e');
        session.Rollback();
        Active(5, 'e');
        session = await Boot();
        session.ConfirmReady();
        Active(2, 'b');
        Publish(Make(4, 105, 'd'));
        await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });
        session.RestoreBuiltin();
        session.CancelPending();
        Check(!session.Pending, "撤销待启用版本失败");
        session.RestoreBuiltin();
        session = await Boot();
        session.ConfirmReady();
        Active(1, 'a');
        Check(session.IsBuiltin && session.History.Length > 0, "没有保留恢复记录");
        return session;
    }

    /// <summary>测试包验证独立公钥和私网范围，正式宏构建必须在发出网络请求之前拒绝预览。</summary>
    private static async Task CheckPreview(RevPatchDelivery session)
    {
        int before = Web.Requests;
#if REV_AUTOMATION
        Check(session.PreviewEnabled, "测试包没有开放预览");
        await Reject<InvalidDataException>(async () => { await session.CheckPreviewAsync("http://1.1.1.1/PC/latest.json"); });
        Check(before == Web.Requests, "公开 IP 不得发任何请求");
        var preview = Make(9, 1000, 'a', true);
        Publish(preview, Cloud, Local);
        await Reject<InvalidDataException>(async () => { await session.CheckPreviewAsync(Local); });
        Publish(preview, Lan, Local);
        await session.DownloadAsync(await session.CheckPreviewAsync(Local));
        int calls = 0;
        await Reject<OperationCanceledException>(async () => { await session.ActivatePreviewAsync(() => ++calls == 1); });
        Check(session.Pending && !session.IsTrial, "离开安全位置后不能切换预览");
        Active(1, 'a');
        await session.ActivatePreviewAsync(() => true);
        Check(session.IsTrial && session.IsPreviewTrial, "预览仍须等待宿主确认");
        Active(9, 'a');
        session.ConfirmReady();
        session = await Boot();
        Active(9, 'a');
#else
        Check(!session.PreviewEnabled, "生产宏不应允许局域网预览");
        await Reject<InvalidOperationException>(async () => { await session.CheckPreviewAsync(Local); });
        Check(before == Web.Requests, "正式构建尝试连接局域网");
#endif
        Publish(Make(6, 107, 'f'));
        await session.DownloadAsync(await session.CheckAsync());
        session = await Boot();
        session.ConfirmReady();
        Active(6, 'f');
    }

    /// <summary>按真实用户阶段串行推进。一次失败即可定位未履行的边界条件。</summary>
    private static async Task Run()
    {
        CatalogChecks.Run();
        // 初次安装先使用随包的首屏。只登记后续检查能力，不读远端、不挂载外部目录。
        Check(!RevPatchStore.HasJournal(Cache, Basis), "新安装不应进入冷恢复路径");
        var session = await Boot(installedOnly: true);
        Check(session.IsBuiltin && !session.Pending && !session.IsTrial, "首次登记应保持内置版本");
        await CheckTrust(session);
        await CheckDownload(session);
        // 探测后若出现待启用版本，晚登记也不能在已有 Loading 句柄的进程里试装，更不能丢掉待启用指针。
        Check(RevPatchStore.HasJournal(Cache, Basis), "已下载版本必须在下一次首屏前恢复");
        await Reject<InvalidOperationException>(async () => { await Boot(installedOnly: true); });
        Check(RevPatchStore.HasJournal(Cache, Basis), "晚登记不应清除待启用指针");
        Active(1, 'a');
        session = await CheckRecovery();
        session = await CheckBroken(session);
        session = await CheckRollback(session);
        await CheckPreview(session);

        // 纯代码变更可能同时回到安装目录，V2 仍应在确认前核对历史组的资源缺口。
        session = await Boot();
        RevBundleGroups.UsesCatalogV2 = true;
        Publish(Make(8, 108, 'a'));
        var returnToBase = await session.CheckAsync();
        Check(RevBundleGroups.BuiltinPlans == 1, "漏算了回到内置目录的已装玩法");
        await session.DownloadAsync(returnToBase);
        Check(RevBundleGroups.BuiltinPlans >= 2, "下载前没有复算已装玩法");
        session.CancelPending();

        // 已有活动版时再准备候选，模拟正式加载页不能打开。救援不得联网或降低已接受的批次。
        session = await Boot();
        Publish(Make(7, 109, 'b'));
        await session.DownloadAsync(await session.CheckAsync());
        session = await Boot(rescue: true);
        Check(session.IsBuiltin && !session.Pending && !session.IsTrial && session.CanRollback, "本机救援没有保留上一版");
        Active(1, 'a');
        session = await Boot();
        Active(1, 'a');
        Publish(Make(6, 107, 'f'));
        await Reject<InvalidDataException>(async () => { await session.CheckAsync(); });
    }
}
