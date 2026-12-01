# RevShader 架构解析

## 为什么抽出这个模块

RevGame 战斗背景每帧都要传时间、转场量和棋盘范围。换章节时还要换高清原画、图集地址、动效烘焙开关，旧资源需要等渲染器交接后才可释放。Boss 等集中特效则会把相同几何和共享材质分配给多个对象，各自带不同色值、形状与进度。这些是表现代码的共性。项目继续决定数值从哪里来、用哪个 Shader、哪张图何时就绪。

## 数据怎么走

业务提交状态 → 表现按项目 Shader 字段投影 → 写参数块 → 单次提交到 Renderer → Shader 在实际绘制时读值。

| 层 | 生命周期与责任 |
| --- | --- |
| `RevShader` | 静态门面。转换属性 ID，接管一个目标槽，或为确需直接改材质的路径创建克隆 |
| `RevShaderBlock` | 调用方独占、重复复用的原生 MaterialPropertyBlock 外观。写入与提交分离 |
| `RevShaderBinding` | 接管前抓取原始覆盖。每组参数一次发布，释放先退订再恢复 |
| `RevShaderMaterial` | 明确持有一个从模板复制的运行态材质。对象解绑后归还 |
| `RevModel` 与 `RevScope` | 使用框架已有的状态通知和可释放对象归属。表现不决定业务真值 |

## 选择显式属性和两条提交路径

C# 在表现脚本的字段记录 Shader 属性，用缓存的 ID 直接写入。读代码即可定位字段和单位，初始化之后没有名称反查或反射扫描，IL2CPP 也沿同一条公开 API。手动与事件驱动使用同一个参数缓冲。模型绑定的初值和后续变化都由同一个投影处理。

`Bind` 适合单个 Renderer 的长期显示。接管时记录原始块与实际生效的值。原单槽为空时拷入整 Renderer 的覆盖作为初值，释放时清除空槽的新增覆盖，由 Unity 重新应用整 Renderer 的值。写同一个槽的其它表现输入应汇入当前宿主。Unity 的属性块覆盖是整份提交，释放还原的是接管时的快照。

`RevShaderBlock` 适合热路径与自有生命周期。Unity 收到块时复制它，所以能用一块缓冲依次写多个 Renderer。资源批次、网格、图集分包和上传频率由生产路径决定。为接入框架增加几个命名接口，不需要每帧新建材质或附加 Update 组件。 [Unity Renderer 的覆盖与优先级](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Renderer.SetPropertyBlock.html)

## 失败与归还

- 面对空 Renderer 或无效材质槽，绑定在创建时拒绝接管。销毁或归还后的手动提交会提示绑定失效。
- 模型视图无效时拒绝跟随。初次投影抛出异常会注销新观察并回读已提交值。后续投影失败由 RevModel 报告，暂存块回到上次已发布的覆盖。
- 归还先取消观察，随后恢复原块并清空本地缓存。重复释放安全。纹理只是借用，仍要由业务按资源租约归还。专属材质克隆在 UI 或 Renderer 解绑后由租约销毁。
- 所有 Unity 对象和模型投影在主线程使用。参数层与 Shader 关键字、RenderQueue、Pass 和管线状态各有自己的所有者。

## 怎么看性能和正确性

固定画面和输入，核对每组提交次数、是否持续新建材质、回池之后真实 Renderer 的覆盖以及另一对象是否仍用原共享值。在 SRP 中属性块会影响 SRP Batcher，使用目标管线实际对照批次、CPU 与 GPU。章节背景保留已有真实纹理与平台条件，低端机收益以目标 APK 实测为准。 [Unity MaterialPropertyBlock](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/MaterialPropertyBlock.html)

[使用说明](RevShader使用说明.md) · [开发规范](https://github.com/Yokino337088/Revolution/blob/main/Skills/revolution-framework/references/revshader.md)
