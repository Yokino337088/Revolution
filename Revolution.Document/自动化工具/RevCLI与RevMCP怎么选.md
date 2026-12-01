# RevCLI 与 RevMCP 怎么选

⚡ 改棋盘 Prefab（能反复使用的物体模板）、进 Play（Unity 编辑器里的运行模式）、验落子是三步。要改场景时找到编辑器，要验落子时去问正在运行的游戏。

**以阶段划工具，拿实际状态交卷。**

📖 “捉住了这个主要矛盾，一切问题就迎刃而解了。” —— 毛泽东《矛盾论》

🔎 先查哪一步决定整个流程的成败。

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

## 🔩 把它接进实际工程

🛠️ 先问你要动 Unity 工程，还是要验证已经跑起来的游戏。编辑事务由 RevCLI 给真实回执。进 Play 后，RevMCP 负责发现、调用、断言和清理。工具分工建立在所有权和阶段上，报告有无只是结果选项。

| 阶段 | 怎么接 | 这一阶段交什么结果 |
| --- | --- | --- |
| 先认工程 | 用项目 RevCLI 的 online live 模式读当前编辑器状态。确认工程和会话。 | 资产、脚本、编译和 Play 的每次操作都能关联目标。 |
| 改工程 | 场景、资源、设置或进出 Play 用 RevCLI。最后一次改 C# 后按刷新、重编、等候和诊断走完整编译。 | 同一请求的终态成功才进 Play。 |
| 玩游戏 | RevMCP 先发现当前 Play 或 Player 的能力，通用业务单步用 rev_call，多步用 rev_run。 | 进入实际模式、UI 和数据可按状态验证。 |
| 收场 | 在 finally 退还测试状态，等回到正常首页。需要退出 Play 时回到 RevCLI。 | 还原成功，结论来自业务最终结果。 |

### 🔎 Play 阶段的提交边界

```jsonc
{
  // 以游戏能力为目标发送一次请求。
  "target": "game",
  // 沿无尽模式登记的正式进入动作。
  "action": "endless.enter",
  // 提供该计划使用的阵型参数。
  "arguments": {"formation": 0},
  // 先核对接单，后续步骤要另查交接。
  "expect": [{"path": "/data/accepted", "equals": true}]
},
```

[first-chapter-delivery.json · 第 21–26 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/tools/automation/first-chapter-delivery.json#L21-L26)

### 🧰 可以照抄的两种请求

🖥️ 从 RevGame 根目录把 Unity 工程的身份查清。下面这条只读编辑器状态，编辑态与进出 Play 都沿该工具。

```powershell
py -3.13 .\RevGame_Client\UnityProject\Revolution.RevCLI\rev.py --project .\RevGame_Client\UnityProject\RevGame.Unity --mode live editor status
```

🎮 用项目 RevCLI 进入 Play 并用 RevMCP 完成发现后，下列参数交给 `rev_run`。从已完成初始化的首页开始，读取当前游戏状态。此计划只读；带实际修改的计划应保留实际复位动作。

```json
{
  "plan": {
    "name": "读取隔离 Play 的首页状态",
    "steps": [
      {
        "target": "game",
        "action": "endless.state",
        "until": {
          "path": "/data/transitioning",
          "equals": false,
          "timeoutSeconds": 20
        },
        "expect": [
          {
            "path": "/data/screen",
            "equals": "Home"
          }
        ]
      }
    ]
  }
}
```

## 🔎 排错与验收

| 现场现象 | 先查哪里 | 通过要看到什么 |
| --- | --- | --- |
| 复用上一次 compile success | 查本次请求号、finished 和错误级别。 | 最后一次改动确实编译过。 |
| 发现刷的是另一个 Player | 比较实际 endpoint 的会话、Build ID 或运行环境。 | 能力目录来自当前目标。 |
| 用例接受后画面在过渡 | 等 until 并检查具体屏幕。 | 真正到达目标，清理后重回原页。 |
