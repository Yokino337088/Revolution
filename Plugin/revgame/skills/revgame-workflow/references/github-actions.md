# 用 RevGame 工作流验收改动

从仓库根读 `.codex/skills/revgame-development/references/github-actions.md`。以当前提交的 `.github/workflows` 为执行来源。排查失败时拿同一 SHA 的 run、job、step 和第一条实际错误。分清编译依赖、配置装配、规则断言、Unity 导入和产物验收。 [项目完整工作流索引](https://github.com/Yokino337088/RevGame/blob/main/.codex/skills/revgame-development/references/github-actions.md)

- **改远征与 Boss 规则。** 用 .NET 10 执行 `dotnet run --project RevGame_Client/Tests/CombatAttackRegression/CombatAttackRegression.csproj -c Release`。默认入口用正式导表和生产代码。可调值从配置推导，出招顺序、命中、提交、冷却起算点和清理仍按契约检查。诊断用单项复现，交付跑默认全量。改框架门面时同时查测试链接和 `OfflineHost.cs` 的签名。 [远征测试入口](https://github.com/Yokino337088/RevGame/tree/main/RevGame_Client/Tests/CombatAttackRegression)
- **跟常规检查。** 在 `revgame-policy.yml` 查规范、远征及围棋离线、Windows 决斗和服务规则。Unity 编译、框架兼容矩阵另有对应工作流。不要用某个绿的 job 推断同次未运行的测试。
- **跟资源与原生库。** 资源改动按下文的本机首推和云端补包流程执行。原生 DLL 跟 `revgame-native-windows.yml`，核对实际回写提交和对应检查。
- **跟游戏包及服务端产物。** 项目的手动 GameCI 入口区分平台、测试包与正式包。预检核对同 SHA 的检查，验包后核对 Build ID、资源摘要和实际下载项。WebGL 另有浏览器首屏，服务端另有双平台构建和标签发布。游戏出包按本轮明确授权执行。 [实际工作流](https://github.com/Yokino337088/RevGame/tree/main/.github/workflows)

## Android 完整离线压缩

仅 Android 测试包、正式包和总出包中的 Android 项可选 `offline_android`，默认关闭。普通构建、预热和三端自动补包不转换。按 [项目专题](https://github.com/Yokino337088/RevGame/blob/main/.codex/skills/revgame-development/references/offline-android.md) 查 `ui_loading`、`offline_delivery.py` 和双清单验包。检查是否回退，再读签名 APK 字节；100 MB 告警，80 MB 目标。真机缓存用无参 GM `资源/离线首包状态`。只在明确委托时触发出包或运行本地回归。

## 资源改动与同版 AB

先从 RevGame 仓库读取 `.codex/skills/revgame-development/references/gameci-build-delivery.md`。命令在原工程执行。Windows 的 Unity 目标为 `StandaloneWindows64`，发布目录为 `PC`。Android 与 WebGL 的目标和目录同名。 [项目构建与验包命令](https://github.com/Yokino337088/RevGame/blob/main/.codex/skills/revgame-development/references/gameci-build-delivery.md#gameres-%E6%8E%A8%E9%80%81%E5%90%8E%E8%87%AA%E5%8A%A8%E8%A1%A5%E9%BD%90%E4%B8%89%E7%AB%AF-ab)

1. 暂存本轮用到的资源和导入标记，跑项目资源预检及 `tools/font-subset.py --check-resources`。用 `tools/UnityCI/release_asset_bundles.py local-input` 保存构建前的资源指纹。指纹覆盖 `GameRes`、`GameShader` 和两者的目录 `.meta`。
2. 用项目 RevCLI `--mode live` 依次执行 `ab build-incremental`、`ab check-map`、`ab publish-incremental`，三步都明确指定同一 Unity 目标。用 `stamp-local <平台目录> <构建前指纹>` 校验发布产物及资源版本。将该目标的 `Assets/StreamingAssets/<平台目录>`、构建清单、配套 `.meta` 和本次生成的公共映射与同版源码一起提交。推送前运行 RevPolicy `--staged`。
3. 本机目标验收通过并推送成功，即完成默认交付。`revgame-asset-bundles.yml` 复用同版 AB，补齐其余缺版目标并自动合验回写。用户明确委托核对云端或实测其他平台时，再用回写提交的 `RevGame-AB-Source` 和目标清单确认版本。 [自动补包工作流](https://github.com/Yokino337088/RevGame/blob/main/.github/workflows/revgame-asset-bundles.yml)
