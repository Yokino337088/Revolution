#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
using System;
using Revolution.ShowTime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Revolution.Demo.ShowTime
{
    /// <summary>演出/展台自检使用的真实 Unity 组件。只在显式调用时创建，成功和失败都销毁。</summary>
    internal static class ShowTimeStageChecks
    {
        /// <summary>在隔离节点检查注册冲突、首次提交、热换拒绝、跨段和恢复。</summary>
        internal static string Run()
        {
            var root = new GameObject("ShowTime stage probe");
            var mesh = new Mesh();
            Material material = null;
            try
            {
                var camera = Child<Camera>(root);
                camera.enabled = false;
                var card = new GameObject("Card", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                card.transform.SetParent(root.transform, false);
                var pivot = Child<Light>(root).transform;
                pivot.GetComponent<Light>().enabled = false;
                var rotation = Quaternion.Euler(0, 19, 0);
                pivot.localRotation = rotation;
                using (var preview = RevShowTime.Portrait(camera, pivot, card, 64, 64))
                {
                    Reject(() => RevShowTime.Portrait(camera, pivot), "不允许两张卡共用一个相机");
                    Require(preview.BeginDrag(-1, Vector2.zero) && !preview.BeginDrag(1, Vector2.zero), "第二指抢占");
                    preview.Drag(-1, new Vector2(.25f, 0));
                    preview.EndDrag(-1);
                    Require(preview.Snapshot().yaw == 30 && !preview.Snapshot().dragging, "拖动角度或输入释放");
                    var old = preview.Texture;
                    preview.Resize(64, 64);
                    Require(old == preview.Texture, "同尺寸重复分配");
                    preview.Resize(96, 64);
                    Require(old != preview.Texture && card.texture == camera.targetTexture && preview.Snapshot().connected, "调整尺寸后断开");
                    CheckHistory(camera);
                }
                Require(!camera.targetTexture && !card.texture && pivot.localRotation == rotation, "预览未归还原值");

                var key = Child<Light>(root);
                var fill = Child<Light>(root);
                var rim = Child<Light>(root);
                key.type = fill.type = rim.type = LightType.Directional;
                key.intensity = .35f;
                using (var lighting = RevShowTime.Lighting(key, fill, rim))
                {
                    lighting.Blend(.5f);
                    Require(Mathf.Approximately(key.intensity, .9f), "三点布光中间值");
                    lighting.Restore();
                    Require(Mathf.Approximately(key.intensity, .35f), "三点布光未还原");
                }

                var face = Child<SkinnedMeshRenderer>(root);
                mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
                mesh.triangles = new[] { 0, 1, 2 };
                mesh.AddBlendShapeFrame("Blink", 100, new[] { Vector3.up, Vector3.zero, Vector3.zero }, null, null);
                face.sharedMesh = mesh;
                face.SetBlendShapeWeight(0, 7f);
                material = new Material(Shader.Find("Sprites/Default"));
                face.sharedMaterial = material;
                CheckTracks(root, face, key);
                return "stage restored";
            }
            finally
            {
                Object.Destroy(material);
                Object.Destroy(mesh);
                Object.Destroy(root);
            }
        }

        /// <summary>用清屏和实际拷贝提交纹理，检查读写方向、拒读、取消和旧凭据。</summary>
        private static void CheckHistory(Camera camera)
        {
            using var player = RevShowTime.Open(camera.gameObject, RevShowTimeClock.Manual);
            player.Play(RevShowTime.Create("manual").Entrance(1, null).Build(), new RevShowTimeBindings());
            using var history = RevShowTime.History(RenderTextureFormat.ARGB32, player);
            var first = history.Begin(camera, "A", "wide", 0, 32, 32);
            Require(!first.Previous && first.ResetReason == "new-session", "首帧读取了历史");
            var active = RenderTexture.active;
            try
            {
                RenderTexture.active = first.Write;
                GL.Clear(false, true, Color.cyan);
                RenderTexture.active = camera.targetTexture;
                GL.Clear(true, true, Color.blue);
            }
            finally
            {
                RenderTexture.active = active;
            }
            history.Commit(first);
            var second = history.Begin(camera, "A", "wide", .01, 32, 32);
            Require(second.Previous == first.Write && second.Write != second.Previous, "历史方向错误");
            Reject(() => history.Commit(first), "过期凭据不能提交下一帧");
            Reject(history.Reset, "写入中不能强制重置");
            history.Cancel(second);
            var retry = history.Begin(camera, "A", "wide", .02, 32, 32);
            Require(!retry.Previous && retry.ResetReason == "cancelled", "取消后误读");
            history.Cancel(retry);
            history.Record(camera, camera.targetTexture, "A", "wide", .03);
            var cut = history.Begin(camera, "A", "close", .04, 96, 64);
            Require(!cut.Previous && cut.ResetReason == "camera-cut", "切镜误读");
            history.Cancel(cut);
            history.Record(camera, camera.targetTexture, "A", "close", .05);
            player.Seek(RevShowTimePhase.Entrance, .06);
            var seek = history.Begin(camera, "A", "close", .06, 96, 64);
            Require(!seek.Previous && seek.ResetReason == "playback-change", "短距离定位误读");
            history.Cancel(seek);
        }

        /// <summary>前向轨不能被随机跳转。普通属性轨保留按秒重建的能力。</summary>
        private static void CheckTracks(GameObject root, SkinnedMeshRenderer face, Light key)
        {
            using var player = RevShowTime.Open(root, RevShowTimeClock.Manual);
            var bindings = new RevShowTimeBindings().Set("face", face).Set("key", key);
            var baseline = key.color;
            var values = RevShowTime.Create("props").Entrance(1, lane => lane
                .LightIntensity("key", 0, 1, 0, 2).LightColor("key", 0, 1, Color.black, Color.red)
                .BlendShape("face", 0, 1, "Blink", 0, 100).ShaderColor("face", 0, 1, "_Color", Color.black, Color.red)).Build();
            player.Play(values, bindings);
            player.Seek(RevShowTimePhase.Entrance, .5);
            var block = new MaterialPropertyBlock();
            face.GetPropertyBlock(block);
            Require(key.intensity == 1f && key.color.r == .5f && face.GetBlendShapeWeight(0) == 50f && block.GetColor("_Color").r == .5f, "轨道中间帧");
            int frames = 0;
            int releases = 0;
            var forward = RevShowTime.Create("forward")
                .Entrance(1, lane => lane.Frame<Light>("key", (_, frame) => frames++, _ => releases++).Cue(.5, _ => { }))
                .Idle(1, lane => lane.Frame<Light>("key", (_, frame) => frames++, _ => releases++))
                .Build();
            player.Play(forward, bindings);
            Require(key.intensity == .35f && key.color == baseline && face.GetBlendShapeWeight(0) == 7f && !face.HasPropertyBlock(), "旧会话未恢复");
            player.Advance(2.25);
            player.Pause();
            player.RefreshFrame();
            Reject(() => player.Seek(RevShowTimePhase.Idle, .1), "不可跳转前向轨");
            Reject(() => player.Play(forward, bindings, true), "不可继承前向轨位置");
            var state = player.Snapshot();
            Require(frames == 3 && state.frames == 3 && state.cycles == 1 && state.seconds == .25 && state.cues == 1, "跨段、重采或通知次数");
            player.Stop();
            Require(releases == 2, "两份已采样的轨道都应归还一次");
        }

        /// <summary>在本次临时根节点下创建真实组件。</summary>
        private static T Child<T>(GameObject root) where T : Component
        {
            var node = new GameObject(typeof(T).Name);
            node.transform.SetParent(root.transform, false);
            return node.AddComponent<T>();
        }

        /// <summary>预期拒绝的调用必须抛出指定类型，别的故障直接传播。</summary>
        private static void Reject(Action operation, string reason)
        {
            try
            {
                operation();
            }
            catch (InvalidOperationException)
            {
                return;
            }
            throw new InvalidOperationException(reason);
        }

        /// <summary>把第一处不符的业务条件交给调用方。</summary>
        private static void Require(bool condition, string reason)
        {
            if (!condition)
            {
                throw new InvalidOperationException(reason);
            }
        }
    }
}
#endif
