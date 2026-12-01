# RevCLI 与 RevMCP 怎么选

⚡ 改棋盘 Prefab（能反复使用的物体模板）、进 Play（Unity 编辑器里的运行模式）、验落子是三步。要改场景时找到编辑器，要验落子时去问正在运行的游戏。

**以阶段划工具，拿实际状态交卷。**

📖 毛泽东在《矛盾论》写道“捉住了这个主要矛盾”。先抓决定交付成败的那一步。 [篇目与出处](https://news.12371.cn/2017/08/29/ARTI1504001209326173.shtml)

## 🧭 为什么这样设计

🛠️ RevCLI 负责编辑器操作与进入、退出 Play。RevMCP 为 AI 提供运行实例发现、业务动作调用和多步骤验收。两边都可返回回执，各自的回执证明各自的事情。

## 🚀 照着做一遍

1. 🎯 编辑场景、资源、编译或切换 Play 时，用 RevGame 项目 RevCLI 的 live 模式，核对当前编辑器。
2. 🎯 Play 或独立测试 Player（打包后的独立游戏程序） 连上 RevMCP 后先做 rev_discover。单次读取用 rev_call，多步和有写入的验收用带断言与 finally 的 rev_run。
3. 🎯 根据验收对象取证。编辑器检查编译请求编号和终态，游戏核对玩家能看见的状态、交付结果和清理。

## 🧩 RevGame 的实际代码

🔎 RevGame 已入库的第一章验收计划先观察无尽模式交接完成，再读真实场景和隔离标记。 片段来自固定版本的源码，行上方是说明。

```jsonc
{
  // Play 内找实际的游戏动作。
  "target": "game",
  // 读取无尽模式状态接口。
  "action": "endless.state",
  // 最多等六十秒，直到跨帧交接结束。
  "until": {"path": "/data/transitioning", "equals": false, "timeoutSeconds": 60},
  // 继续检查玩家真正收到的结果。
  "expect": [
    // 界面状态必须是无尽局。
    {"path": "/data/screen", "equals": "Endless"},
    // 确认正在使用隔离环境。
    {"path": "/data/isolated", "equals": true}
  ]
},
```

[first-chapter-delivery.json · 第 27–35 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/tools/automation/first-chapter-delivery.json#L27-L35)

## 🧪 把结果拿回来

✅ 发现后读取身份。分别核对编辑器编译回执和独立 Play 中的业务状态。对于无尽关卡这一计划，要看到游戏真的走到 Endless、使用隔离局并在最后回到 Home。

📚 [RevGame 编辑器工作流](https://github.com/Yokino337088/Revolution/wiki/RevCLI%E4%BC%98%E5%85%88%E5%B7%A5%E4%BD%9C%E6%B5%81%E4%BD%BF%E7%94%A8%E8%AF%B4%E6%98%8E) · [RevMCP 发现、调用、断言](https://github.com/Yokino337088/Revolution/wiki/RevMCP%E4%BD%BF%E7%94%A8%E8%AF%B4%E6%98%8E)
