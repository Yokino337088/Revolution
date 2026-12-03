# Revolution 云端构建与发行

从 [统一发布入口](https://github.com/Yokino337088/Revolution/actions/workflows/release-bundle.yml) 选 `main`，手动启动一轮。所有构建都用这一轮的源码 SHA。各产物也有自己的手动工作流，单独构建时从 Actions 下载，完整发布从 [Releases](https://github.com/Yokino337088/Revolution/releases) 下载。

| 产物 | 用途 |
| --- | --- |
| `Revolution.unitypackage` | 框架本体。先导入它。 |
| `Revolution.Gal.unitypackage`、`Revolution.HotUpdate.unitypackage`、`Revolution.RevAsset.unitypackage` | 按需导入的扩展，分别运行独立工作流。 |
| RevCLI、RevMCP、Skills、Codex 插件、Android 电脑端工具 ZIP | 包含入口脚本。RevMCP 归档自带相邻的 RevCLI。 |
| Android 测试台桌面程序、Excel 导表、云存储发布 Windows ZIP | Windows x64 自包含程序。解压后运行相应 EXE。 |
| Android 测试台 APK | 调试构建。构建任务核对应用标识与 APK 签名。 |

Unity 安装包保留入库资产的路径、GUID 与 `.meta`，包含本体或扩展的 Assets 目录。RevAsset 还会在源码变更时更新 [独立 UPM 分支](https://github.com/Yokino337088/Revolution/tree/revasset)。各扩展和本体使用同一轮发行组合。

所有二进制和归档先作为同轮的 Actions 产物上传。总发布检查包内路径、入口和实际字节，生成 `release-manifest.json` 与 `SHA256SUMS.txt`，上传到草稿，再比对 GitHub 返回的附件大小及 SHA-256。缺包或校验失败时保留草稿，已公开的发行可从运行摘要打开。

工程更改资产时，可在 [发行包完整性回归](https://github.com/Yokino337088/Revolution/actions/workflows/release-package-check.yml) 追查 GUID、包内文件或打包不一致。首次接入目标 Unity 工程前，可参照 [不同 Unity 版本的导入验收](https://github.com/Yokino337088/Revolution/wiki/在不同-Unity-版本导入-Revolution)。
