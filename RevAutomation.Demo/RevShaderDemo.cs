// ============================================================
// RevShaderDemo.cs —— 通过实际画面验证共享材质隔离、模型驱动与复位。
//
// 挂在自动化样例的宿主上。GM只调用固定演示接口，创建的两个平面和材质
// 由本组件负责销毁，退出场景时不会留下跨场景观察。
// ============================================================

#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Revolution.Demo
{
    /// <summary>自动化样例中的两个色块，共用一份材质。左边跟随模型，右边作为未修改的对照。</summary>
    public sealed class RevShaderDemo : MonoBehaviour
    {
        /// <summary>把已经通过入口校验的能量值送给实际演示模型。</summary>
        private const string ColorCommand = "Shader演示/上色";
        /// <summary>清除左边覆盖并验证迟到的模型通知不能改色。</summary>
        private const string RestoreCommand = "Shader演示/还原";
        /// <summary>销毁这次样例的几何、材质和模型，保留可重复调用的GM。</summary>
        private const string ClearCommand = "Shader演示/清理";

        /// <summary>内置Unlit/Color使用的颜色属性。</summary>
        private static readonly int TintId = RevShader.Id("_Color");
        /// <summary>模拟另一个已有的绘制参数，用于验证绑定保留原覆盖。</summary>
        private static readonly int MarkerId = RevShader.Id("_RevShaderDemoMarker");
        /// <summary>用于读回实际已提交模型值的探针，与颜色在同一批提交。</summary>
        private static readonly int LevelId = RevShader.Id("_RevShaderDemoLevel");
        /// <summary>右侧与共享材质维持的原始颜色。</summary>
        private static readonly Color SharedColor = new Color(.18f, .40f, .89f);
        /// <summary>左侧在绑定之前已有的颜色，释放后应恢复到它。</summary>
        private static readonly Color BaselineColor = new Color(.10f, .70f, .57f);
        /// <summary>模型值从0到1时，左方块逐步接近这个颜色。</summary>
        private static readonly Color ChargedColor = new Color(1f, .42f, .09f);

        /// <summary>当前演示创建的父物体，离场或清理时一并销毁两个平面。</summary>
        private GameObject _root;
        /// <summary>左方块，持有Renderer级的覆盖，由当前演示绑定写入。</summary>
        private Renderer _left;
        /// <summary>右方块，与左边共用一个Material，保持默认绘制值以供比较。</summary>
        private Renderer _right;
        /// <summary>仅这次演示共用的源材质，释放几何引用后销毁。</summary>
        private Material _source;
        /// <summary>演示自己的写侧，GM只提交能量快照。</summary>
        private RevModelStore<float> _model;
        /// <summary>左方块当前写入租约，释放时恢复之前的原生覆盖。</summary>
        private RevShaderBinding _binding;
        /// <summary>临时读回缓冲，只在自检和查询时读取当前Renderer。</summary>
        private readonly RevShaderBlock _probe = new RevShaderBlock();
        /// <summary>模型投影实际执行次数，用来确认重复值没有重复提交。</summary>
        private int _projectionCount;
        /// <summary>已核对过材质槽覆盖继承与回收。</summary>
        private bool _slotVerified;
        /// <summary>已核对过单独的材质克隆不会写回模板。</summary>
        private bool _materialVerified;

        /// <summary>登记GM和只读状态入口。业务变更统一委托给演示方法。</summary>
        private void Awake()
        {
            RevGM.Register(ColorCommand, "输入0到1，让左方块跟随模型着色", args =>
            {
                Paint(args.Float(0));
                return RevGM.Done;
            }, RevGMArg.Float("能量", .75f));
            RevGM.Register(RestoreCommand, "释放左侧Shader绑定，保留对照画面", _ =>
            {
                Restore();
                return RevGM.Done;
            });
            RevGM.Register(ClearCommand, "释放本轮演示创建的对象和状态", _ =>
            {
                Clear();
                return RevGM.Done;
            });
            const string schema = "{\"type\":\"object\",\"additionalProperties\":false}";
            RevRuntimeAutomation.Register("demo.shader.state", "读取两个Renderer的真实覆盖与清理状态", schema,
                _ => ReadState(), readOnly: true, owner: this);
        }

        /// <summary>校验值域后提交模型。首次建立场景并接线，其后复用同一份模型和绑定。</summary>
        private void Paint(float level)
        {
            if (float.IsNaN(level) || level < 0f || level > 1f)
            {
                throw new RevGMUsageException("能量必须在0和1之间。");
            }

            EnsureVisuals();
            _model.Set(level);
            if (_binding == null)
            {
                _binding = RevShader.Bind(_left);
                _binding.Follow(_model.View, Project);
            }
        }

        /// <summary>把能量同时映射到颜色与只读验收值，参数由绑定统一提交。</summary>
        private void Project(RevShaderBlock block, float level)
        {
            _projectionCount++;
            block.SetColor(TintId, Color.Lerp(BaselineColor, ChargedColor, level));
            block.SetFloat(LevelId, level);
        }

        /// <summary>准备两个真实绘制对象、工作材质和模型。任一步失败都会回收已经创建的部分。</summary>
        private void EnsureVisuals()
        {
            if (_root != null)
            {
                return;
            }

            Shader shader = Shader.Find("Unlit/Color");
            // 既有演示场景只有一个未打MainCamera标签的相机，装配时找一次即可。
            Camera camera = FindObjectOfType<Camera>();
            if (camera == null || shader == null || !shader.isSupported)
            {
                throw new RevGMUsageException("需要自动化样例场景的相机及可用的Unlit/Color。");
            }

            try
            {
                _root = new GameObject("RevShaderDemo");
                _root.transform.SetParent(transform, false);
                _source = new Material(shader) { color = SharedColor };
                _left = CreateSwatch(camera, "Left - Follow", .29f);
                _right = CreateSwatch(camera, "Right - Shared", .71f);
                _probe.SetColor(TintId, BaselineColor);
                _probe.SetFloat(MarkerId, 7f);
                _probe.SetFloat(LevelId, -1f);
                _probe.ApplyTo(_left);
                _probe.Clear();

                VerifySlotAndMaterial();
                _model = RevModel.Create(0f, observerCapacity: 1);
            }
            catch
            {
                Clear();
                throw;
            }
        }

        /// <summary>在固定屏幕区域生成可见平面。共用相同材质，曝光和画幅同口径。</summary>
        private Renderer CreateSwatch(Camera camera, string label, float x)
        {
            GameObject swatch = GameObject.CreatePrimitive(PrimitiveType.Quad);
            swatch.name = label;
            swatch.transform.SetParent(_root.transform, false);
            float depth = Mathf.Max(camera.nearClipPlane + .5f, 2f);
            swatch.transform.position = camera.ViewportToWorldPoint(new Vector3(x, .30f, depth));
            swatch.transform.rotation = camera.transform.rotation;
            float width = Vector3.Distance(camera.ViewportToWorldPoint(new Vector3(.0f, .0f, depth)),
                camera.ViewportToWorldPoint(new Vector3(.25f, .0f, depth)));
            float height = Vector3.Distance(camera.ViewportToWorldPoint(new Vector3(.0f, .0f, depth)),
                camera.ViewportToWorldPoint(new Vector3(.0f, .19f, depth)));
            swatch.transform.localScale = new Vector3(width, height, 1f);
            var renderer = swatch.GetComponent<Renderer>();
            renderer.sharedMaterial = _source;
            return renderer;
        }

        /// <summary>真实读写0号材质槽，确认原Renderer级参数继承和释放。另验单独材质克隆回收。</summary>
        private void VerifySlotAndMaterial()
        {
            using (RevShaderBinding slot = RevShader.Bind(_left, 0))
            {
                if (!Mathf.Approximately(slot.Parameters.GetFloat(MarkerId), 7f))
                {
                    throw new InvalidOperationException("空材质槽没有读到Renderer级初值。");
                }

                slot.Parameters.SetFloat(MarkerId, 8f);
                slot.Apply();
                _probe.ReadFrom(_left, 0);
                if (!Mathf.Approximately(_probe.GetFloat(MarkerId), 8f))
                {
                    throw new InvalidOperationException("材质槽未出现本次提交。");
                }
            }

            _probe.ReadFrom(_left, 0);
            if (!_probe.IsEmpty)
            {
                throw new InvalidOperationException("材质槽没有归还原来的空覆盖。");
            }
            _slotVerified = true;

            using (RevShaderMaterial owned = RevShader.OwnMaterial(_source))
            {
                owned.Material.SetColor(TintId, ChargedColor);
                if (owned.Material == _source || _source.color != SharedColor)
                {
                    throw new InvalidOperationException("自有材质写回了模板。");
                }
            }
            _materialVerified = true;
        }

        /// <summary>摘除绑定并让模型再提交一次，验证已释放的观察者无法改回画面。</summary>
        private void Restore()
        {
            if (_binding == null)
            {
                return;
            }

            _binding.Dispose();
            _binding = null;
            _model.Set(_model.Read() < .5f ? 1f : 0f);
        }

        /// <summary>直接读取已发布的覆盖与对照材质。空场景分别带回未装配的值，供finally断言。</summary>
        private object ReadState()
        {
            if (_left == null || _right == null)
            {
                return new Dictionary<string, object> { ["active"] = false };
            }

            _probe.ReadFrom(_right);
            bool rightIsClear = _probe.IsEmpty;
            _probe.ReadFrom(_left);
            return new Dictionary<string, object>
            {
                ["active"] = true,
                ["following"] = _binding?.IsBound == true,
                ["modelLevel"] = _model.Read(),
                ["publishedLevel"] = _probe.GetFloat(LevelId),
                ["marker"] = _probe.GetFloat(MarkerId),
                ["sameMaterial"] = _left.sharedMaterial == _source && _right.sharedMaterial == _source,
                ["rightUnchanged"] = rightIsClear && _source.color == SharedColor,
                ["slotRestored"] = _slotVerified,
                ["ownedMaterialIsolated"] = _materialVerified,
                ["projectionCount"] = _projectionCount
            };
        }

        /// <summary>先摘监听与材质引用，再回收对象、材质和模型。尚未装配或再次清理时也安全。</summary>
        private void Clear()
        {
            _binding?.Dispose();
            _binding = null;
            _model?.Dispose();
            _model = null;
            if (_left != null)
            {
                RevShader.ClearOverrides(_left);
                _left.sharedMaterial = null;
            }
            if (_right != null)
            {
                _right.sharedMaterial = null;
            }
            if (_root != null)
            {
                _root.SetActive(false);
                Destroy(_root);
            }
            if (_source != null)
            {
                Destroy(_source);
            }
            _root = null;
            _left = null;
            _right = null;
            _source = null;
            _probe.Clear();
            _projectionCount = 0;
            _slotVerified = false;
            _materialVerified = false;
        }

        /// <summary>退出样例场景时归还演示资源和注册的命令。</summary>
        private void OnDestroy()
        {
            Clear();
            RevRuntimeAutomation.UnregisterAllOf(this);
            RevGM.Unregister(ColorCommand);
            RevGM.Unregister(RestoreCommand);
            RevGM.Unregister(ClearCommand);
        }
    }
}
#endif
