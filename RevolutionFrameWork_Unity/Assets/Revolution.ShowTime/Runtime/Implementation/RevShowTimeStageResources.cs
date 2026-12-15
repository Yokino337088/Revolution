using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Revolution.ShowTime
{
    /// <summary>舞台在主线程独占借来的组件。只在装配与拆除时访问，避免两张卡依次恢复对方的旧值。</summary>
    internal sealed class RevShowTimeLease : IDisposable
    {
        /// <summary>同一个组件只能被一份未释放的租约写入。</summary>
        private static readonly Dictionary<Object, RevShowTimeLease> Owners = new Dictionary<Object, RevShowTimeLease>();
        /// <summary>保留原引用，销毁后的 Unity 对象也能按身份摘除。</summary>
        private readonly Object[] _items;

        /// <summary>无域重载时也从空表开始，不继承上次 Play 的登记。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => Owners.Clear();

        /// <summary>先确认整组组件都可借用，再一次登记，避免中途占住一半。</summary>
        internal RevShowTimeLease(params Object[] items)
        {
            foreach (var item in items)
            {
                if (item && Owners.ContainsKey(item))
                {
                    throw new InvalidOperationException($"「{item.name}」已经被另一份舞台借用，请先释放。");
                }
            }
            _items = items;
            foreach (var item in items)
            {
                if (item)
                {
                    Owners[item] = this;
                }
            }
        }

        /// <summary>仅撤销自己的记录，重复释放不会影响新租户。</summary>
        public void Dispose()
        {
            foreach (var item in _items)
            {
                if (!ReferenceEquals(item, null) && Owners.TryGetValue(item, out var owner) && owner == this)
                {
                    Owners.Remove(item);
                }
            }
        }
    }

    /// <summary>创建并销毁舞台独占的长期纹理。不接管项目传入的材质、相机或目标图。</summary>
    internal static class RevShowTimeTextures
    {
        /// <summary>只接受设备支持的正尺寸，单边最多 4096。项目仍需自行设置显存预算。</summary>
        internal static void Check(int width, int height)
        {
            int limit = Mathf.Min(4096, SystemInfo.maxTextureSize);
            if (width < 1 || height < 1 || width > limit || height > limit)
            {
                throw new ArgumentOutOfRangeException(nameof(width), $"纹理宽高需要在 1 到 {limit} 像素之间。");
            }
        }

        /// <summary>只有底层资源成功创建才返回。历史图不带深度，卡片相机需要深度测试。</summary>
        internal static RenderTexture Create(string label, int width, int height, int depth, RenderTextureFormat format)
        {
            Check(width, height);
            if (!SystemInfo.SupportsRenderTextureFormat(format))
            {
                throw new NotSupportedException($"设备不支持 {format}。");
            }
            var texture = new RenderTexture(width, height, depth, format)
            {
                name = label,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            try
            {
                if (!texture.Create())
                {
                    throw new InvalidOperationException("无法创建舞台纹理，请降低分辨率或更换格式。");
                }
                return texture;
            }
            catch
            {
                Release(texture);
                throw;
            }
        }

        /// <summary>先释放显存再销毁外壳。只用于本模块创建的临时对象。</summary>
        internal static void Release(RenderTexture texture)
        {
            if (!texture)
            {
                return;
            }
            texture.Release();
            if (Application.isPlaying)
            {
                Object.Destroy(texture);
            }
            else
            {
                Object.DestroyImmediate(texture);
            }
        }
    }
}
