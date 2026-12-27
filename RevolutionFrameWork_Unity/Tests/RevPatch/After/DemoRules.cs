using Revolution;

namespace Revolution.Demo.Patch
{
    /// <summary>只用于生成框架演示的内置补丁，这份源文件不会参与 Unity Player 编译。</summary>
    public static class DemoRules
    {
        /// <summary>玩家达到第 20 级后减缓经验增长，保持前 20 级原有规则。</summary>
        [RevPatchable("Demo.ExperienceNeeded")]
        public static int ExperienceNeeded(int level)
        {
            if (level >= 20)
            {
                return 300 + level * 10;
            }
            return 100 + level * 20;
        }
    }
}
