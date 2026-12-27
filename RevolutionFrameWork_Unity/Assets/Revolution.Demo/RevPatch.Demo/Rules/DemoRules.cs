using Revolution;

namespace Revolution.Demo.Patch
{
    /// <summary>安装包保留的原始升级公式，先用它演示撤销补丁后的结果。</summary>
    public static class DemoRules
    {
        /// <summary>等级从零开始，输出下一次升级所需经验。示例不写入游戏存档。</summary>
        [RevPatchable("Demo.ExperienceNeeded")]
        public static int ExperienceNeeded(int level)
        {
            return 100 + level * 20;
        }
    }
}
