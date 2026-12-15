using System;
using Revolution.ShowTime;

/// <summary>CI 直接编译生产代码中的时间与镜头连续性判断。Unity 纹理和实际绘制由场景自检覆盖。</summary>
internal static class Program
{
    /// <summary>锁定上一个已提交帧。所有拒读例子都以它为对照。</summary>
    private static readonly RevShowTimeContinuity Previous = new RevShowTimeContinuity("A", "wide", 1, 720, 405);

    /// <summary>同一刻只改一个条件，外加同时换肤和切镜时的优先级。</summary>
    private static void Main()
    {
        Check("");
        Check("", time: 1);
        Check("camera-cut", shot: "close");
        Check("camera-cut", cut: true);
        Check("source-change", source: "B", shot: "close");
        Check("input-size", width: 721);
        Check("input-size", height: 406);
        Check("camera-discontinuity", jump: true);
        Check("time-jump", time: .999);
        Check("time-jump", time: 1.121);
        if (RevShowTimeContinuity.Offset(1, 2) != 0f || RevShowTimeContinuity.Offset(2, 2) != -.25f ||
            Math.Abs(RevShowTimeContinuity.Offset(1, 3) + 1f / 6f) > 1e-6f)
        {
            throw new InvalidOperationException("抖动未居中");
        }
        foreach (double bad in new[] { -1, double.NaN, double.PositiveInfinity })
        {
            try
            {
                Check("", time: bad);
            }
            catch (ArgumentException)
            {
                continue;
            }
            throw new InvalidOperationException("非法时间未拒绝");
        }
        Console.WriteLine("ShowTime continuity passed");
    }

    /// <summary>比较实际原因，空字符串表示允许读取上一帧。</summary>
    private static void Check(string expected, string source = "A", string shot = "wide", double time = 1.016,
        int width = 720, int height = 405, bool cut = false, bool jump = false)
    {
        var next = new RevShowTimeContinuity(source, shot, time, width, height);
        string actual = next.Reason(Previous, cut, jump, .12);
        if (actual != expected)
        {
            throw new InvalidOperationException($"预期 {expected}，实际 {actual}");
        }
    }
}
