using System;
using UnityEngine;

namespace Revolution.ShowTime
{
    /// <summary>三点布光的一盏方向灯。角度相对灯架父节点，强度单位沿用当前管线。</summary>
    public readonly struct RevShowTimeLamp
    {
        /// <summary>灯光照射方向，以本地旋转表示。</summary>
        public Quaternion Rotation { get; }
        /// <summary>灯光颜色，不改灯的色温开关。</summary>
        public Color Color { get; }
        /// <summary>非负亮度，零表示不贡献照明。</summary>
        public float Intensity { get; }

        /// <summary>从常用的俯仰角、水平角和灯色构建一个可复用灯位。</summary>
        public RevShowTimeLamp(float pitch, float yaw, Color color, float intensity)
        {
            if (!RevShowTimeLane.Finite(pitch) || !RevShowTimeLane.Finite(yaw) || intensity < 0 || !RevShowTimeLane.Finite(intensity)
                || !RevShowTimeLane.Finite(color.r) || !RevShowTimeLane.Finite(color.g) || !RevShowTimeLane.Finite(color.b) || !RevShowTimeLane.Finite(color.a))
            {
                throw new ArgumentException("布光需要有限的角度、颜色和非负强度。");
            }
            Rotation = Quaternion.Euler(pitch, yaw, 0f);
            Color = color;
            Intensity = intensity;
        }

        /// <summary>只在装配时保存原始灯位，保留美术设置的滚转角。</summary>
        internal RevShowTimeLamp(Light light)
        {
            Rotation = light.transform.localRotation;
            Color = light.color;
            Intensity = light.intensity;
        }

        /// <summary>相对两端直接求值，反复拖动同一个比例不会越调越偏。</summary>
        internal void Apply(Light light, RevShowTimeLamp to, float t)
        {
            light.transform.localRotation = Quaternion.Slerp(Rotation, to.Rotation, t);
            light.color = Color.Lerp(Color, to.Color, t);
            light.intensity = Mathf.Lerp(Intensity, to.Intensity, t);
        }
    }

    /// <summary>按主光、补光、轮廓光组织的不可变配方。可跨舞台复用，不持有场景引用。</summary>
    public readonly struct RevShowTimeLook
    {
        /// <summary>主光给脸部定朝向。</summary>
        public RevShowTimeLamp Key { get; }
        /// <summary>补光抬起暗面。</summary>
        public RevShowTimeLamp Fill { get; }
        /// <summary>背后打来的轮廓光负责与背景分离。</summary>
        public RevShowTimeLamp Rim { get; }

        /// <summary>同时提供三个灯位，默认空结构会在使用前拒绝。</summary>
        public RevShowTimeLook(RevShowTimeLamp key, RevShowTimeLamp fill, RevShowTimeLamp rim)
        {
            Key = key;
            Fill = fill;
            Rim = rim;
        }

        /// <summary>灯架本地正 Z 指向镜头前方，主光偏暖，暗面用蓝色衬托。</summary>
        public static RevShowTimeLook Day => new RevShowTimeLook(
            new RevShowTimeLamp(32, -32, new Color(1f, .86f, .67f), 1.1f),
            new RevShowTimeLamp(12, 48, new Color(.58f, .77f, 1f), .45f),
            new RevShowTimeLamp(22, 154, new Color(1f, .69f, .3f), 1.3f));

        /// <summary>降低正面主光，保留蓝紫色边缘。仅作为项目调色的起点。</summary>
        public static RevShowTimeLook Night => new RevShowTimeLook(
            new RevShowTimeLamp(38, -48, new Color(.53f, .74f, 1f), .7f),
            new RevShowTimeLamp(8, 32, new Color(.94f, .49f, .58f), .23f),
            new RevShowTimeLamp(16, 138, new Color(.49f, .6f, 1f), 1.65f));

        /// <summary>校验每个灯位都通过构造函数创建，避免全零旋转写入 Transform。</summary>
        internal void Validate()
        {
            if (Key.Rotation.Equals(default(Quaternion)) || Fill.Rotation.Equals(default(Quaternion)) || Rim.Rotation.Equals(default(Quaternion)))
            {
                throw new ArgumentException("请为主光、补光和轮廓光分别指定灯位。");
            }
        }
    }

    /// <summary>读取三盏灯的实际亮度，用于复拍时区分设定的比例与真实场景状态。</summary>
    [Serializable]
    public sealed class RevShowTimeLightingState
    {
        /// <summary>最后一次混合的比例，未写入或已恢复为 -1。</summary>
        public float mix;
        /// <summary>主光当前强度。</summary>
        public float key;
        /// <summary>补光当前强度。</summary>
        public float fill;
        /// <summary>轮廓光当前强度。</summary>
        public float rim;
        /// <summary>三盏灯是否都处于开启且在活动层级中。</summary>
        public bool active;
    }

    /// <summary>借三盏灯进行布光。页面拥有会话，停止相关播放器后 Dispose 归还原始灯位。</summary>
    public sealed class RevShowTimeLighting : IDisposable
    {
        /// <summary>三盏灯的排他登记。</summary>
        private readonly RevShowTimeLease _lease;
        /// <summary>三个灯位被接管之前的原值。</summary>
        private readonly RevShowTimeLook _original;
        /// <summary>比例为零的起始配方。</summary>
        private RevShowTimeLook _from = RevShowTimeLook.Day;
        /// <summary>比例为一的目标配方。</summary>
        private RevShowTimeLook _to = RevShowTimeLook.Night;
        /// <summary>负值表示仍然使用原始布光。</summary>
        private float _mix = -1;
        /// <summary>防止重复归还后再次动到别人的灯。</summary>
        private bool _disposed;
        /// <summary>演员前侧的主光，可绑定给 ShowTime 灯光轨。</summary>
        public Light Key { get; }
        /// <summary>演员另一侧的补光。</summary>
        public Light Fill { get; }
        /// <summary>演员后侧的轮廓光。</summary>
        public Light Rim { get; }

        /// <summary>预检三盏独立方向灯，记录原值，不改开关、阴影、层和环境光。</summary>
        internal RevShowTimeLighting(Light key, Light fill, Light rim)
        {
            if (!key || !fill || !rim || key.transform == fill.transform || key.transform == rim.transform || fill.transform == rim.transform ||
                key.type != LightType.Directional || fill.type != LightType.Directional || rim.type != LightType.Directional)
            {
                throw new ArgumentException("主、补、轮廓光需要分别挂在三个节点上，类型为方向光。");
            }
            Key = key;
            Fill = fill;
            Rim = rim;
            _original = new RevShowTimeLook(new RevShowTimeLamp(key), new RevShowTimeLamp(fill), new RevShowTimeLamp(rim));
            _lease = new RevShowTimeLease(key, fill, rim, key.transform, fill.transform, rim.transform);
        }

        /// <summary>热换自定义配方并应用指定比例。任何无效参数都在改动前拒绝。</summary>
        public void SetLooks(RevShowTimeLook from, RevShowTimeLook to, float mix = 0f)
        {
            from.Validate();
            to.Validate();
            Check(mix);
            _from = from;
            _to = to;
            Blend(mix);
        }

        /// <summary>在两份配方间按 0 到 1 的绝对值混合。可从 UI 或单独的帧回调传入。</summary>
        public void Blend(float mix)
        {
            Check(mix);
            _from.Key.Apply(Key, _to.Key, mix);
            _from.Fill.Apply(Fill, _to.Fill, mix);
            _from.Rim.Apply(Rim, _to.Rim, mix);
            _mix = mix;
        }

        /// <summary>读取真实灯值，丢失组件时拒绝返回假状态。</summary>
        public RevShowTimeLightingState Snapshot()
        {
            Check(0f);
            return new RevShowTimeLightingState
            {
                mix = _mix,
                key = Key.intensity,
                fill = Fill.intensity,
                rim = Rim.intensity,
                active = Key.isActiveAndEnabled && Fill.isActiveAndEnabled && Rim.isActiveAndEnabled
            };
        }

        /// <summary>仅恢复本次改过的灯。即使其中一盏提前销毁，其余灯仍然可以归还。</summary>
        public void Restore()
        {
            if (_disposed || _mix < 0)
            {
                return;
            }
            if (Key)
            {
                _original.Key.Apply(Key, _original.Key, 0);
            }
            if (Fill)
            {
                _original.Fill.Apply(Fill, _original.Fill, 0);
            }
            if (Rim)
            {
                _original.Rim.Apply(Rim, _original.Rim, 0);
            }
            _mix = -1;
        }

        /// <summary>恢复现场并允许下一个舞台接管。</summary>
        public void Dispose()
        {
            Restore();
            _disposed = true;
            _lease.Dispose();
        }

        /// <summary>在写入第一盏灯前确认整套装置还在。</summary>
        private void Check(float mix)
        {
            if (_disposed || !Key || !Fill || !Rim)
            {
                throw new ObjectDisposedException(nameof(RevShowTimeLighting));
            }
            if (!(mix >= 0 && mix <= 1))
            {
                throw new ArgumentOutOfRangeException(nameof(mix), "混合比例只能是 0 到 1。");
            }
        }
    }
}
