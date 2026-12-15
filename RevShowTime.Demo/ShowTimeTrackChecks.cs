// 用实际 Unity 组件验证内置轨道，以及归属到游戏域后的还原。

#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
using System;
using Revolution.ShowTime;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Revolution.Demo.ShowTime
{
    /// <summary>用实际 Unity 组件验证内置轨道和作用域清理，全部测试对象随本次验收释放。</summary>
    internal static class ShowTimeTrackChecks
    {
        /// <summary>先记录原属性，随后采样、回退并关闭域。实际组件值必须恢复到原样。</summary>
        internal static string Run()
        {
            var root = new GameObject("ShowTime tracks probe");
            root.transform.position = new Vector3(0f, 120f, 0f);
            var scope = RevScope.Enter("ShowTime.TracksProbe");
            Material material = null;
            AnimationClip clip = null;
            try
            {
                if (!scope.IsOpen)
                {
                    throw new InvalidOperationException("无法打开内置轨道的隔离验收域。");
                }

                var visual = GameObject.CreatePrimitive(PrimitiveType.Quad);
                visual.transform.SetParent(root.transform, false);
                Renderer renderer = visual.GetComponent<Renderer>();
                material = new Material(Shader.Find("Sprites/Default"));
                renderer.sharedMaterial = material;
                int property = RevShader.Id("_ShowTimeProbe");
                var block = new MaterialPropertyBlock();
                block.SetFloat(property, .2f);
                renderer.SetPropertyBlock(block);

                var panel = new GameObject("alpha", typeof(RectTransform), typeof(CanvasGroup));
                panel.transform.SetParent(root.transform, false);
                CanvasGroup alpha = panel.GetComponent<CanvasGroup>();
                alpha.alpha = .35f;

                var emitter = new GameObject("particles");
                emitter.transform.SetParent(root.transform, false);
                var particles = emitter.AddComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var settings = particles.main;
                settings.playOnAwake = false;
                settings.loop = false;
                settings.startLifetime = 2f;
                var emission = particles.emission;
                emission.rateOverTime = 24f;

                var model = new GameObject("animated");
                model.transform.SetParent(root.transform, false);
                Animator animator = model.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.fireEvents = true;
                var joint = new GameObject("joint").transform;
                joint.SetParent(model.transform, false);
#if UNITY_EDITOR
                clip = new AnimationClip();
                UnityEditor.AnimationUtility.SetEditorCurve(clip,
                    UnityEditor.EditorCurveBinding.FloatCurve("joint", typeof(Transform), "m_LocalPosition.y"),
                    AnimationCurve.Linear(0, 0, 1, 2));
#endif

                var program = RevShowTime.Create("内置轨道")
                    .Entrance(1, lane =>
                    {
                        lane.Fade("panel", 0, 1, 0, 1);
                        lane.ShaderFloat("quad", 0, 1, "_ShowTimeProbe", .4f, .8f);
                        lane.Particles("particles", 0, 1, 19u);
                        if (clip)
                        {
                            lane.Animation("model", 0, clip);
                        }
                    }).Build();
                var player = scope.Own(RevShowTime.Open(root, RevShowTimeClock.Manual));
                var bindings = new RevShowTimeBindings().Set("quad", renderer).Set("panel", alpha)
                    .Set("particles", particles).Set("model", animator);

                player.Play(program, bindings);
                player.Advance(.5);
                int count = particles.particleCount;
                renderer.GetPropertyBlock(block);
                Require(Mathf.Approximately(alpha.alpha, .5f) && Mathf.Approximately(block.GetFloat(property), .6f),
                    "淡入或材质的实际采样与时间不一致。");
                Require(count > 0, "粒子系统在 .5 秒没有实际发射粒子。");
                Require(!clip || Mathf.Abs(joint.localPosition.y - 1f) < .04f && !animator.fireEvents,
                    "Animator 未使用编排时间或仍派发原片段事件。");

                player.Seek(RevShowTimePhase.Entrance, .8);
                player.Seek(RevShowTimePhase.Entrance, .5);
                Require(particles.particleCount == count, "相同种子回退到 .5 秒后的粒子数不同。");

                scope.Close();
                renderer.GetPropertyBlock(block);
                Require(!player.HasPresentation, "关闭作用域后播放器仍持有演出。");
                Require(Mathf.Approximately(alpha.alpha, .35f), $"淡入未复位，当前 Alpha {alpha.alpha}。");
                Require(Mathf.Approximately(block.GetFloat(property), .2f),
                    $"材质参数未复位，当前浮点值 {block.GetFloat(property)}。");
                Require(particles.particleCount == 0, $"初始已停止的粒子仍有 {particles.particleCount} 个活粒子。");
                Require(animator.fireEvents && joint.localPosition == Vector3.zero,
                    $"动画未复位，fireEvents {animator.fireEvents}，骨骼位置 {joint.localPosition}。");
                return "tracks restored";
            }
            finally
            {
                scope.Close();
                if (clip)
                {
                    Object.Destroy(clip);
                }
                if (material)
                {
                    Object.Destroy(material);
                }
                Object.Destroy(root);
            }
        }

        /// <summary>从运行时属性得到的错误通过 GM 返回，避免只看日志文本宣告成功。</summary>
        private static void Require(bool correct, string reason)
        {
            if (!correct)
            {
                throw new InvalidOperationException(reason);
            }
        }
    }
}
#endif
