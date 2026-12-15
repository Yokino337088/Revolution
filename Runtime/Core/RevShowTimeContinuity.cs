using System;

namespace Revolution.ShowTime
{
    /// <summary>在 CPU 上比较本帧与最近一次成功提交的画面。独立于 Unity 纹理，供离线 CI 使用同一套规则。</summary>
    internal readonly struct RevShowTimeContinuity
    {
        /// <summary>角色或内容的稳定身份，同一资源重新实例化时也应更新。</summary>
        private readonly string _source;
        /// <summary>当前镜头编号，硬切时由导演切换。</summary>
        private readonly string _shot;
        /// <summary>从本场开播算起的连续秒数。</summary>
        private readonly double _time;
        /// <summary>降采样后的实际输入宽度。</summary>
        private readonly int _width;
        /// <summary>降采样后的实际输入高度。</summary>
        private readonly int _height;

        /// <summary>建立候选帧。无效输入不影响正在使用的旧历史。</summary>
        internal RevShowTimeContinuity(string source, string shot, double time, int width, int height)
        {
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(shot) || time < 0 || double.IsNaN(time) ||
                double.IsInfinity(time) || width < 1 || height < 1)
            {
                throw new ArgumentException("需要有效的内容编号、镜头编号、非负秒数和正的输入尺寸。");
            }
            _source = source;
            _shot = shot;
            _time = time;
            _width = width;
            _height = height;
        }

        /// <summary>返回第一个失效原因，空串才允许读上帧。允许同一时刻重采，倒退须重建。</summary>
        internal string Reason(RevShowTimeContinuity previous, bool cameraCut, bool jumped, double maxGap)
        {
            if (_source != previous._source)
            {
                return "source-change";
            }
            if (_width != previous._width || _height != previous._height)
            {
                return "input-size";
            }
            if (_shot != previous._shot || cameraCut)
            {
                return "camera-cut";
            }
            if (_time < previous._time || _time - previous._time > maxGap)
            {
                return "time-jump";
            }
            return jumped ? "camera-discontinuity" : string.Empty;
        }

        /// <summary>将序号的进制位折到小数点右边。横纵分别使用 2 和 3，输出居中的亚像素偏移。</summary>
        internal static float Offset(int index, int radix)
        {
            float result = -.5f;
            float weight = 1f;
            while (index > 0)
            {
                weight /= radix;
                result += index % radix * weight;
                index /= radix;
            }
            return result;
        }
    }
}
