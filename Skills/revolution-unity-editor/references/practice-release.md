# 从资源提交到下载验包与缓存排错

## 先找到第一处身份不一致

从玩家设备往回查，按下面各层记录身份。遇到第一次不一致就停在该层修复，避免用全量重建掩盖来源错误。

| 层 | 取证与判断 |
| --- | --- |
| 玩家启动的版本 | 读运行时 Build ID、平台和资源模式。浏览器同时核对入口 HTML 与它引用的加载器、数据文件、Wasm 的实际响应，分开查本地缓存和站点发布 |
| 下载的产物 | 对照该次 Actions 的运行标识、源码提交、产物编号、包内构建记录与目标平台 AB 摘要。Windows 看实际数据目录，Android 核验最终签名包，WebGL 对照转换前后的实际文件 |
| 云端构建 | 记录所选提交、目标、脚本后端和包型。出包和部署分开验。服务端还需核对部署配置、运行进程和对外连接，Pages 上的客户端不能证明服务端已运行 |
| 资源来源 | 从逻辑路径查映射、主包、跨包依赖与实体文件，再比 SHA-256。贴图更新还要核实图集页和真正使用的材质。看见同名文件只说明路径相同 |

RevGame 的具体入口是 tools/UnityCI/release_asset_bundles.py 与 .github/workflows/revgame-asset-bundles.yml。按项目根约定先用 local-input 记录暂存的 GameRes、GameShader 和目录元数据，再在原工程同一目标构建、查映射、发布并用 stamp-local 核版。源码、源资产、配套元数据与本机产物同推。云端仅补缺版平台。外部构建回调等未纳入指纹的输入要单独评估。其他项目先确认 CI 的实际输入范围和资源后端。

## 第二次构建为什么没变快

把日志拆成检出、恢复缓存、Unity 导入、脚本与原生编译、封装、上传。比较同一目标与相同输入的冷轮和热轮。导入仍慢时同时查缓存键、恢复条目、AssetDB 与重新导入数。曾有 iOS 高刷配置变动牵连 WebGL 的导入缓存。先查 ProjectSettings 的参与范围，不能为了命中率直接排除整份项目设置。

只有证实某字段不影响目标产物并有同输入对照，才缩窄缓存键。命中后仍要查新改动是否实际出现在最终包内。若时间主要花在 IL2CPP，就继续拆原生编译和链接，增加导入缓存无助于定位该段。

## 失败收尾

构建失败保留首次失败步骤和对应日志，恢复临时平台隔离与配套元数据。发布权限失败先确认产物已经生成到哪一步，按授权从失败阶段恢复。游戏出包与部署权限按目标项目规则单独判断。

## 复核来源

RevGame 本地代码 `cbfd92e7`，Wiki 快照 `4c89d54`。先按文中的文件或符号查本地对应版本。以下链接供追溯，案例中的平台、数字和业务约束只适用于原项目。

[构建总论](https://github.com/Yokino337088/RevGame/wiki/构建总论) · [云端自动出包](https://github.com/Yokino337088/RevGame/wiki/云端自动出包) · [素材推送后怎样自动补齐三端AB](https://github.com/Yokino337088/RevGame/wiki/素材推送后怎样自动补齐三端AB) · [怎样让下一次云端出包更快](https://github.com/Yokino337088/RevGame/wiki/怎样让下一次云端出包更快) · [一项iOS设置为什么让WebGL重新导入](https://github.com/Yokino337088/RevGame/wiki/一项iOS设置为什么让WebGL重新导入) · [下载到的游戏包怎么验](https://github.com/Yokino337088/RevGame/wiki/下载到的游戏包怎么验) · [技术实战07-怎样验出云端包里的资源是不是新版](https://github.com/Yokino337088/RevGame/wiki/技术实战07-怎样验出云端包里的资源是不是新版) · [WebGL正式包怎样自动发布到GitHubPages](https://github.com/Yokino337088/RevGame/wiki/WebGL正式包怎样自动发布到GitHubPages) · [服务端怎样从出包走到正式发布](https://github.com/Yokino337088/RevGame/wiki/服务端怎样从出包走到正式发布)
