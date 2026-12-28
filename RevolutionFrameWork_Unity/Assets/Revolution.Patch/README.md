# RevPatch · 可撤销的 C# 规则补丁

RevPatch 用一组只读输入计算一个值。游戏仍负责实际修改角色、账本和存档。例如，章末奖励页先由宿主检查眼位石是否已经解锁，通过后再请规则决定它这次能否列入候选。**没有补丁时调用原生 C#，补丁失败时也能安全调用这份原函数。**

## 工程边界

- Unity 2022.3，程序集 `Revolution.Patch.Runtime` 依赖同版 `Revolution.Runtime`。先安装 Revolution 的 package，再从 patch 分支取扩展到 `Assets/Revolution.Patch`。编译工具在源仓库 `Revolution.PatchCompiler/`，需要 .NET 8 SDK。Roslyn 只在构建机运行。
- PC 和 Android 使用同一种 RVP1 格式，按平台、渠道、宿主、规则表和资源版本分别确认。下载工具不接收外部 DLL、动态 C# 或原生机器码。受支持的纯函数可增加分支，注册新入口、改变参数、增加 Unity 组件或更改基础依赖需要新客户端。
- 业务层接入时先把可变计算抽到独立目录。只允许公开静态规则类和标记的方法，ID 不随显示名变化。只读参数和返回值使用 int、float、bool，最多 8 个参数。离线工具遇到不支持的内容会报告源码位置并停止。
- **性能敏感路径一律禁止热更新。** 仅允许开发中常调整、运行时低频、只读输入且已获项目登记的业务决策。逐帧、刷怪、经验、实时计分、布局、渲染与动画均走宿主。即使能命中预编译模板也不例外。RevGame 的五项范围看 [项目登记](https://github.com/Yokino337088/RevGame/blob/main/tools/RevPolicy/revpatch_allowlist.json)。

## 从一个例子开始

**下面的经验公式仅用于独立教材和编译实验，不能把 RevGame 的升级、战斗或渲染代码接进补丁。** 新项目先读 [RevPatch 专项技能](https://github.com/Yokino337088/Revolution/blob/main/Skills/revolution-revpatch/SKILL.md)。

在 Revolution 源仓库进入 `Revolution.PatchCompiler`。以下调用仅生成编译结果，不发布。

```powershell
dotnet run -c Release -- build --source ../RevolutionFrameWork_Unity/Assets/Revolution.Demo/RevPatch.Demo/Rules --out ../RevolutionFrameWork_Unity/Library/RevPatch --bridge ../RevolutionFrameWork_Unity/Library/RevPatch/DemoRulesPatch.g.cs
```

- 第一版把生成桥放在规则目录**外**，随同原函数编译进安装包。以后调用 `DemoRulesPatch.ExperienceNeeded(30)`。直接调用 `DemoRules.ExperienceNeeded(30)` 始终得到内置结果。
- 让编译工具再读 `../RevolutionFrameWork_Unity/Tests/RevPatch/After`，核对 index.json 中 contract 不变、方法摘要变化。客户端下载通过发布签名保护的内容，信任根来自安装包。
- Unity 框架示例仅在开发环境注册 GM。依次使用 `补丁演示/经验 30`、`补丁演示/启用`、`补丁演示/撤销`，按两版公式应读到 700、600、700。示例直接使用随包编译的测试向量，**没有任意文件执行入口**。生产环境由 RevPatchDelivery 验签和恢复。
- 计时使用 `dotnet run -c Release -- bench`，或在工程空闲编辑态由 RevCLI 调用 `call patch.benchmark`。对照三条执行路径的返回值、P50、P95 和分配，独立记录运行时、设备与输入。`call patch.build` 按 ProjectSettings/RevPatch.json 的 compiler、source、bridge 路径生成到 Library，仅比较桥文件，不写源代码。

## 接入生命周期

1. 新原生工程先显示独立的启动保障页，调用 `RevPatchPlayer.PrepareLocalAsync(RevPatchCatalog.RegisterAll, latest, rootTemplate, rescue, progress, token)`。此时不能提前初始化资源后端、图集或正式 Loading。只恢复随包离线内容和本地已签版本。WebGL 沿用网页交付。
2. 等待上一步后执行 `RevInitialize.Initialize()`，正式 Loading、中文字体、共享图集和第一份数据表共同使用当前版本。进入可操作大厅后调用 `ConfirmReady()`。先前装配的版本若没有通过试用，下次启动恢复原稳定版。旧 V1 的单独 OpenAsync 不能照搬成 V2 的首屏后挂载。
3. 仅在大厅空闲且用户主动选择时 `CheckAsync`。显示新增方法字节数、资源缺口和变动说明。用户同意后，将原检查结果传给同一实例的 `DownloadAsync`。失效、取消或失败不会切换活动表。进战斗前等待所有下载和文件写入收尾。
4. 下载成功后进入 pending。下次启动按同一版本挂载代码和资源。可用 `CancelPending()`、`Rollback()` 和 `RestoreBuiltin()` 管理下一次启动。运行中仅允许带独立预览签名、未改资源且宿主两次许可的开发态局域网快速预览。
5. V2 允许核心内容变化、兼容的新增包和合法依赖图迁移。禁止已知路径失效、权限缩小、核心依赖可选、未知组、环和缺失依赖。旧签名版本降级、同版本替换、损坏文件、跨渠道和错误方法签名一律拒绝。资源目录仍需通过独立资源公钥验证。

## 设计取舍和出处

- [SQLite VDBE](https://sqlite.org/opcode.html) 把准备与反复执行分开。RevPatch 在挂载前完成格式、签名、读写寄存器和跳转校验。
- [Luau 性能设计](https://luau.org/performance/) 对常用操作采用专用路径。这里在加载时识别完整指令形状，通过已编译的运算执行，保留未知组合的普通解释路径。
- [Wasmtime fuel](https://docs.wasmtime.dev/api/wasmtime/struct.Config.html#method.consume_fuel) 启发了每次调用的指令上限。耗尽时立即交还控制权，不让规则挂死主线程。
- [Bazel 远程缓存](https://bazel.build/remote/caching) 的内容寻址适合多个版本共用同一方法文件。[TUF 更新规范](https://theupdateframework.github.io/specification/latest/) 里的降级防护用于区分网络重放和玩家主动退回。这里实现的是本项目的双签名协议，未实现 TUF 的整套角色、过期和密钥轮换机制。

更多实操参阅 [Revolution Wiki · 增量热更新](https://github.com/Yokino337088/Revolution/wiki/增量热更新)。


## 全量资源目录与手动更新

原生 PC/Android 启动只恢复本机，禁止自动查询版本或下载。玩家在空闲大厅手动检查、确认才传输。Core 始终内置且能兼容覆盖，Lite 只补已安装组。 代码信封 schema 1 负责配套版本，资源信封 schema 2 提供完整文件、直接依赖与 RVMP 索引。业务不直接读远端字节。V2 下载缓存单独放在各平台 HotUpdate 子目录的 v2 下，旧 V1 缓存不自动迁入。技术细节见 [V2 指南](../../../Skills/revolution-revpatch/references/catalog-v2.md)。
