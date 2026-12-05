# 用 RevGame 工作流验收改动

从仓库根读 `.codex/skills/revgame-development/references/github-actions.md`。以当前提交的 `.github/workflows` 为执行来源。排查失败时拿同一 SHA 的 run、job、step 和第一条实际错误。分清编译依赖、配置装配、规则断言、Unity 导入和产物验收。 [项目完整工作流索引](https://github.com/Yokino337088/RevGame/blob/main/.codex/skills/revgame-development/references/github-actions.md)

- **改远征与 Boss 规则。** 用 .NET 10 执行 `dotnet run --project RevGame_Client/Tests/CombatAttackRegression/CombatAttackRegression.csproj -c Release`。默认入口用正式导表和生产代码。可调值从配置推导，出招顺序、命中、提交、冷却起算点和清理仍按契约检查。诊断用单项复现，交付跑默认全量。改框架门面时同时查测试链接和 `OfflineHost.cs` 的签名。 [远征测试入口](https://github.com/Yokino337088/RevGame/tree/main/RevGame_Client/Tests/CombatAttackRegression)
- **跟常规检查。** 在 `revgame-policy.yml` 查规范、远征及围棋离线、Windows 决斗和服务规则。Unity 编译、框架兼容矩阵另有对应工作流。不要用某个绿的 job 推断同次未运行的测试。
- **跟资源回写。** 原工程验收源资源与 `.meta` 后，跟 `revgame-asset-bundles.yml` 的三端同来源构建、合验及机器人回写。原生 DLL 跟 `revgame-native-windows.yml`。检查实际回写提交和对应后续 CI，通过后才采用该版 AB 或原生库。
- **跟游戏包及服务端产物。** 项目的手动 GameCI 入口区分平台、测试包与正式包。预检核对同 SHA 的检查，验包后核对 Build ID、资源摘要和实际下载项。WebGL 另有浏览器首屏，服务端另有双平台构建和标签发布。游戏出包按本轮明确授权执行。 [实际工作流](https://github.com/Yokino337088/RevGame/tree/main/.github/workflows)
