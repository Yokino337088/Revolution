using Revolution;

namespace Revolution.Samples
{
    /// <summary>三条基准的唯一源。它们不注册到业务，也不进入游戏逻辑清单。</summary>
    public static class SampleRules
    {
        /// <summary>一次布局的九宫格边距，覆盖小数乘法的专用执行路径。</summary>
        [RevPatchable("Bench.Border")]
        public static float Border(float source)
        {
            return source * .70f;
        }

        /// <summary>升级曲线，传入真实的四个整型参数，原生和补丁遵循相同乘加顺序。</summary>
        [RevPatchable("Bench.Growth")]
        public static int Growth(int level, int basis, int slope, int quadratic)
        {
            return basis + slope * level + quadratic * level * level;
        }

        /// <summary>超出原来专用模板的规则。按等级和章节额外判断，覆盖通用解释路径。</summary>
        [RevPatchable("Bench.Bonus")]
        public static int Bonus(int level, int chapter)
        {
            int points = level * 7 + chapter;
            if (level >= 20 && chapter >= 2)
            {
                return points + 11;
            }
            return points - 2;
        }
    }
}
