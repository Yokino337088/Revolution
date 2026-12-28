#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
using System;
using UnityEngine;

namespace Revolution.Demo.Patch
{
    /// <summary>
    /// 只在框架示例工程中运行的 GM 演示。接受等级数字，补丁字节固定随包交付，不能传网址或任意文件。
    /// 对应的原始和更新源码分别见本目录 Rules 和 Tests/RevPatch/After。
    /// </summary>
    public static class RevPatchDemo
    {
        /// <summary>由离线编译器从 After 源码生成。CI 每次都重新编译并逐字节核对。</summary>
        private const string NewRule = "UlZQMRUICwANAERlbW8uRXhwZXJpZW5jZU5lZWRlZGludChpbnQpAQEDAQEBAQEBAQEBAQAAFAAAABcCAAEAAAAAJgACAAgAAAABAwAALAEAAAEEAAAKAAAACgUABAAAAAAIBgMFAAAAACcABgAAAAAAAQcAAGQAAAABCAAAFAAAAAoJAAgAAAAACAoHCQAAAAAnAAoAAAAAAA==";

        /// <summary>注册查询、切换和清理命令，不改变其他项目的资源与存档。</summary>
        [RevGMEntry("RevPatch 独立演示")]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            RevGM.Register("补丁演示/经验", "查看某一级的升级经验，默认 30 级", args => Read(args.Int(0, 30)), RevGMArg.Int("等级", 30));
            RevGM.Register("补丁演示/启用", "把 20 级以后的经验增长改为每级 10 点", _ => Install());
            RevGM.Register("补丁演示/撤销", "恢复示例内置公式", _ => Revert());
        }

        /// <summary>通过生成桥调用，与游戏使用同一种入口。参数范围只用于保护演示的输出可读性。</summary>
        public static string Read(int level)
        {
            if (level < 0 || level > 1000)
            {
                throw new ArgumentOutOfRangeException(nameof(level));
            }
            return $"等级={level} 升级经验={DemoRulesPatch.ExperienceNeeded(level)} " + RevPatch.Details("Demo.ExperienceNeeded");
        }

        /// <summary>仅接受内置的一条演示规则。正式更新必须在验签后由 RevPatchDelivery 统一提交。</summary>
        public static string Install()
        {
            RevPatchCatalog.RegisterAll();
            var set = RevPatch.Prepare(new[] { Convert.FromBase64String(NewRule) });
            RevPatch.Activate(set);
            return Read(30);
        }

        /// <summary>恢复每一个示例入口的内置实现。框架示例程序集不随扩展包一起分发。</summary>
        public static string Revert()
        {
            RevPatch.Reset();
            return Read(30);
        }
    }
}
#endif
