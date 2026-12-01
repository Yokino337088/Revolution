# RevMCP · 让 AI 替你操作 Unity 和游戏

⚡ AI 发出一条指令，回了 success。玩家到底有没有进场、棋局到底有没有清掉，还得问真实游戏。

**接单是接单。只有读到目标状态，用例才能交卷。**

📖 “通过实践而发现真理，又通过实践而证实真理和发展真理。” —— 毛泽东《实践论》

🔎 沿实际入口跑一遍，用可重复的结果确认判断。

## 🧭 为什么这样设计

🛠️ RevMCP 以发现、调用与计划为通路。发现提供当前实例登记，调用返回真实结果，计划把等待、业务断言、截图与收尾串成同一个用例。

## 🚀 照着做一遍

1. 🎯 绑定实际工程或授权的测试 Player（打包后的独立游戏程序） 端点。先用 rev_discover 查真实接口。
2. 🎯 单步用 rev_call。多步用 rev_run，将等待、期望和超时都放进计划。
3. 🎯 在 finally 走本轮合法的退出入口，确认回到干净状态。实际证据用项目原有截图路径。

## 🧩 RevGame 的实际代码

🔎 RevGame 的第一章真实 AB（供游戏加载的资源包） 计划先等大厅稳定，最后从收尾入口返回并断言首页。下面是两个真实计划片段。 片段来自固定版本的源码，行上方是说明。

```jsonc
{
  // 向真实 Play 实例发出查询。
  "target": "game",
  // 使用实际登记的无尽状态入口。
  "action": "endless.state",
  // 等业务过渡终态，最长 60 秒。
  "until": {"path": "/data/transitioning", "equals": false, "timeoutSeconds": 60},
  // 稳定后确实位于大厅才继续。
  "expect": [{"path": "/data/screen", "equals": "Home"}]
},
```

[first-chapter-delivery.json · 第 5–10 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/tools/automation/first-chapter-delivery.json#L5-L10)

```jsonc
// 主步骤失败或成功都要走这组收尾。
"finally": [
  // 调用实际返回首页的入口。
  {"target": "game", "action": "endless.home"},
  {
    // 继续向同一个 Play 实例查询。
    "target": "game",
    // 读取真实状态。
    "action": "endless.state",
    // 等过渡结束。
    "until": {"path": "/data/transitioning", "equals": false, "timeoutSeconds": 60},
    // 确实回到 Home 才认清理完成。
    "expect": [{"path": "/data/screen", "equals": "Home"}]
  }
```

[first-chapter-delivery.json · 第 68–75 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/tools/automation/first-chapter-delivery.json#L68-L75)

## 🧪 把结果拿回来

✅ 在隔离 Play（Unity 编辑器里的运行模式） 执行用例，从等待稳定首页到实际进入后退出。核对每条真实状态和最后的 Home，先区分业务拒绝与连接故障。

## 🔩 把它接进实际工程

🛠️ 把发现、提交、跨帧结果、业务断言和清理排成可观察的顺序。查询只要一个事实时用 rev_call；一次真实流程有多个状态和恢复动作时，用 rev_run 让计划自己做完核对。

| 阶段 | 怎么接 | 这一阶段交什么结果 |
| --- | --- | --- |
| 发现 | 绑定目标实例，先读身份。根据返回的能力、参数和只读标记选择动作。 | 确认处在预期工程、Player 或 Play。 |
| 受理 | 把可判定的输入发给业务。accepted 明确只说明可以开始。 | 能用状态接口追查同一请求。 |
| 完成 | until 用有上限的等待观察业务终态，expect 断言玩家实际结果。 | 屏幕、隔离标记与结果都满足本轮合同。 |
| 收尾 | 计划 finally 复位和离场，等已回到安全状态。 | 错误和取消也能进入下一轮。 |

### 🔎 从接单等到隔离局真正打开

```jsonc
{
  // 造局进入真实游戏目标。
  "target": "game",
  // 沿已有无尽模式交接入口发起。
  "action": "endless.enter",
  // 让这一轮用清楚的阵型参数。
  "arguments": {"formation": 0},
  // 先确认这次请求已受理。
  "expect": [{"path": "/data/accepted", "equals": true}]
},
{
  // 继续从同一个游戏会话观察。
  "target": "game",
  // 读取真正的无尽状态接口。
  "action": "endless.state",
  // 直到跨帧流程结束，最多等待六十秒。
  "until": {"path": "/data/transitioning", "equals": false, "timeoutSeconds": 60},
  // 接下来要逐个检查玩家实际收到的状态。
  "expect": [
    // 无尽界面是可观察终态。
    {"path": "/data/screen", "equals": "Endless"},
    // 测试仍在隔离会话。
    {"path": "/data/isolated", "equals": true}
  ]
},
```

[first-chapter-delivery.json · 第 21–35 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/tools/automation/first-chapter-delivery.json#L21-L35)

## 🔎 排错与验收

| 现场现象 | 先查哪里 | 通过要看到什么 |
| --- | --- | --- |
| 动作突然消失 | 先按域重载或切设备重新发现，并核对身份。 | 发现返回这个实例的真实注册。 |
| 收到 accepted 就算通过 | 加上真实状态查询和通过条件。 | 看得到结果到达的阶段。 |
| 断言失败后进入不了下一次 | 读 finally 结果及未回收的测试资源。 | 旧隔离场退出，流程重新可用。 |

## 📚 API 与操作参考

> **2026-10-29 更新**：Unity 控制台新增实时活动日志，用中文解释 AI 在做什么和有什么用，并独立显示 Agent 明确提供的 intent。连接设置收在单独页签。完整教程见 [活动日志与生成路径使用说明](RevMCP活动日志与生成路径使用说明.html)。RevResPath 支持自定义生成路径；RevSoundPath 保持原生成方式和位置。

> 一句话：**你说话，AI 动手**。你说“点一下增加按钮，再用 GM 加 2，确认计数是 3，截个图”，AI 会自己去发现接口、按顺序执行、把截图和结果给你。
>
> 它不是一个新软件，而是给 AI 装的一双“手”——这双手的肌肉，就是 `Revolution.RevCLI`。

## 0. 先搞清一件事：RevMCP 和 Automation 有啥区别？

很多人一上来就懵：仓库里怎么有两个自动化目录？其实它们是**上下游**，不是两个竞争品。

| | `Revolution.RevCLI` | `Revolution.RevMCP`（本文档） |
|---|---|---|
| 是什么 | **命令行工具**，真正执行动作的那一层 | **MCP 服务**，把 AI 的话翻译成动作 |
| 谁来用 | AI 客户端、CI 脚本、排障的你 | AI 客户端：CodeBuddy、Codex、Claude 等 |
| 入口 | `rev.py` / `rev.cmd` | `rev_mcp.py … serve`（stdio 协议） |
| 能做的事 | 125 个编辑器/打包/导表/GM 动作 | 上面这些 **＋** 游戏运行时（UI、状态、截图、业务接口） |
| 依赖关系 | 不依赖 RevMCP | **内部调用 Automation** 去执行 Editor 动作 |
| 配置成本 | 零（Python 3.10+ 直接跑） | 要在 AI 客户端里配一次 MCP |
| 你得到什么 | 一条命令的结果 | 一句自然语言的**测试结论 + 证据** |

```
你说：帮我测一下战斗能不能打起来
        ↓
   AI（CodeBuddy / Codex）+ Skill
        ↓  调用 MCP 工具
     RevMCP（本文档）───→ 游戏运行时能力（UI 点击、GM、断言、截图）
        ↓
   Revolution.RevCLI（真正干活的命令行）
        ↓
     Unity 编辑器 / 开发版 Player
```

### 按项目阶段选择工具

| 你的目的 | 建议 |
|---|---|
| 日常：测功能、跑流程、看截图、要测试结论 | **用 RevMCP**（让 AI 来） |
| 接 CI（Jenkins / GitHub Actions）跑固定脚本 | 用 Automation 的 CLI（CI 里没有 AI） |
| 底层排障：AI 说连不上，你想确认哪一层坏了 | 用 Automation 的 `doctor` / `editor.status` 单独试 |

**推荐路径**：**直接配 RevMCP**。不需要“先学会手敲命令”再上 AI——`doctor` 这类自检，让 AI 跑一遍就行，它跑不通会告诉你卡在哪。

手敲命令只留给两种情况：**CI 流水线**，以及 **AI 连不上时的底层排障**。

## 1. 3 分钟接线（以 CodeBuddy / Codex 为例）

MCP 服务就一条命令，本质是让客户端在后台启动它：

```
python <本仓库绝对路径>/Revolution.RevMCP/rev_mcp.py --project <Unity 工程绝对路径> serve
```

> ⚠️ 两个 `<…>` 是占位符，**必须换成你自己机器上的绝对路径**。MCP 客户端只接受绝对路径，这是客户端的硬要求，不是文档偷懒。文档不会写死任何人的机器目录。

**CodeBuddy**（`~/.codebuddy/mcp.json`）：

```json
{
  "mcpServers": {
    "revolution": {
      "type": "stdio",
      "command": "<Python 3.10+ 安装目录>/python.exe",
      "args": ["<本仓库绝对路径>/Revolution.RevMCP/rev_mcp.py",
               "--project", "<Unity 工程绝对路径>", "serve"],
      "env": { "PYTHONUTF8": "1", "PYTHONIOENCODING": "utf-8" },
      "description": "Revolution RevMCP：操作 Unity 编辑器与游戏运行时"
    }
  }
}
```

填完在 MCP 面板点 **Try to Run**，绿灯即成功。**不需要重启 IDE。**

**Codex**（`~/.codex/config.toml`）：

```toml
[mcp_servers.revolution]
command = '<Python 3.10+ 安装目录>/python.exe'
args = ['<本仓库绝对路径>/Revolution.RevMCP/rev_mcp.py', '--project', '<Unity 工程绝对路径>', 'serve']
startup_timeout_sec = 60
tool_timeout_sec = 300

[mcp_servers.revolution.env]
PYTHONUTF8 = '1'
PYTHONIOENCODING = 'utf-8'
```

验证：`codex mcp get revolution`，能看到 `enabled: true` 和正确的 args 就对了。

> **为什么要写死绝对路径？** 客户端是被别的程序（IDE/终端）拉起来的，工作目录不可控，相对路径会指到别的地方。所以这里必须绝对路径，正文其它地方一律用相对路径。

## 2. 接上之后先说这三句话（渐进式）

不要一上来就让它跑完整回归。按这个顺序：

**第 1 句——确认能连上：**

> 用 revolution 的 rev_discover 列出所有可用动作，告诉我一共多少个，并挑 3 个和编辑器状态相关的给我看。

**第 2 句——确认能操作编辑器：**

> 用 rev_call 调 editor.status，把 playing、compiling 报给我。

**第 3 句——确认能操作游戏：**

> 进入 Play，调 gm.list 看看有哪些 GM 指令，然后停掉。

三句话都通了，再让它测真实业务。

## 3. 三个稳定工具（AI 最常用的就这三个）

工具清单会变（当前 124 个），但下面三个是**稳定钉子**，名字永远不变：

| 工具 | 干什么 | 类比 |
|---|---|---|
| `rev_discover` | 列出真实可用的动作、参数、环境要求 | 先看菜单有什么菜 |
| `rev_call` | 调一个具体动作（target + action + 参数） | 点一道菜 |
| `rev_run` | 跑一份多步计划（准备→执行→断言→清理） | 点套餐 |

其余一百多个工具是**按动作动态生成**的，名字后面带一串哈希（例如 `editor_ab_build_d76143ddf55a0617`）。它们能用，但不适合让 AI 去记忆——**优先让 AI 用 `rev_discover` + `rev_call`**，这样接口变了也不会失效。

## 4. 让 AI 测你自己的游戏功能（关键一步）

AI 不可能凭空知道你的“背包加道具”怎么查。你得给游戏**注册能力**，AI 才有东西可调：

```csharp
// 在游戏侧登记一个可被自动化的业务能力（名称由你定）
RevRuntimeAutomation.Register("inventory.count", () => bag.Count);
RevRuntimeAutomation.Register("inventory.add", args => bag.Add(args.GetInt("id"), 1));
RevRuntimeAutomation.Register("inventory.reset", () => bag.Clear());
```

登记之后，AI 才可以说：

> 记录背包数量 → 加一个道具 → 断言数量 +1 → 截图 → 复位归零。

**这就是 RevMCP 的边界**：它负责“发现 + 调用 + 断言 + 证据”，业务接口必须由项目提供。工具不会猜你的游戏逻辑。

## 5. 常见问题（新手 90% 卡在这几条）

| 现象 | 原因 | 怎么办 |
|---|---|---|
| AI 说「没有在线 Unity 桥接」 | Unity 没开 / 还在编译 / 工程路径不对 | 打开工程等编译完；核对 `--project` |
| 客户端里看不到 revolution | JSON 写错（少逗号、BOM）或路径不存在 | 用 `python <路径>/rev_mcp.py --project <工程> discover` 手动验证能否跑 |
| 能发现动作，但一执行就失败 | 动作要求 Play 模式 / EditMode | 看动作的 `environment` 字段，先切到正确模式 |
| AI 跑完说“成功”但游戏没变 | 缺断言——它只调了动作，没验证结果 | 明确要求“断言 + 截图”，别只说“点一下” |
| 中文路径报错 | Python 默认编码不是 UTF-8 | 配置里加 `PYTHONUTF8=1` |
| 想用 WebGL 包做自动化 | **不支持** | WebGL 没有本机 HTTP 能力，只能用编辑器或开发版 Player |

## 6. 它做不到什么（提前说清，省得你试）

- **不能凭空理解未注册的业务**：没登记查询/动作/复位，AI 只能“点按钮”，无法断言业务结果；
- **WebGL 构建不支持**运行时测试接口；
- **正式发布的包默认不含这些接口**，只在 Development Build + 显式开启时存在；
- **两个 MCP 连接不能同时改同一个工程**（比如 Unity MCP 和 RevMCP 同时操作）；
- 断言失败、清理失败都会被记为失败——这是**故意的**，避免“跑完看起来绿了、其实脏了”。

## 7. 执行结果与按需导出的报告

默认在对话给出实测、业务断言与清理结果。想保存一份报告时，请明确告诉 AI，例如「测完请出一份自动化测试报告，保存到 `文档/自动化测试报告/登录验收`」。报告命名为 `<中文标题>_<日期>.html`。

- 报告样式沿用项目现有的工程手册。默认样式由 `revautomation/report.py` 的 `REPORT_CSS` 提供。
- 视觉验收附本次必要截图。动态效果可用实际连拍制作 GIF，附件压到网页可用体积。
- 结论基于实际业务断言，画面验证以本次截图为依据。

### 输出位置

日常用内联计划或 `rev_mcp.py run -`，结果直接返回。显式截图领取后临时 PNG 立即删除，MCP 在本次响应中提供画面。只把用户明确要求的报告、截图和 GIF 导出到指定文档位置。导出避开 `Revolution.RevMCP/results/` 和 `Library/RevolutionAutomation/jobs`、`activity`、`screenshots`。

活动窗口打开后才采集。窗口读完即删临时事件，关闭后停止采集。旧桥和后台请求临时文件在最后一次领取终态后删除。跨重载的 Test Runner 和旧 scenario 在完成并消费结果后清理。取消等待后用 `test.result` 领取仍在执行的测试结果。历史文件用 `storage.status` 预览，按 `storage.prune` 回收。 [缓存保留说明](RevMCP内存通道与缓存保留说明.md)

报告优先采用计划中的 `reportDirectory`。相对路径从绑定工程的仓库根计算，也可以传项目内绝对路径。明确要求报告但未指定路径时，用 `report: true` 从 Unity 工程逐级查找已有 `文档`、`Docs` 或 `Documentation`，优先已有测试报告子目录。未找到时返回 `evidenceError` 和本次实际结果。

CLI 的 `run` 与 MCP 的 `rev_run` 共用按需导出规则。`evidencePath` 指向生成的 HTML。每份最多附三张缩放截图和一份 GIF。截图查询直接返回画面。完整报告规范见 [AI 自动化 Skill](../../Skills/revolution-ai-automation/references/report.md)。

手动补也可以（同一个引擎）：

```powershell
python Revolution.RevCLI/rev.py evidence --directory "<本次项目文档目录>" --title "本次测试" --subtitle "截图与动图"
python Revolution.RevCLI/rev.py --project <工程> --mode live capture --out "<本次项目文档目录>/anim.gif" --frames 12 --interval 120 --report
```

## 8. 验证口径

2026-10-22 的验证：Python 自动化 19 项、RevMCP 13 项、Unity EditMode 24 项通过；真实 MCP stdio → Editor 文件桥，以及 stdio → 本机 HTTP → Windows Development Player 的“按钮 + GM + 断言 + 截图 + 归零”全链路已跑通。

**未**声称 Android、IL2CPP、小游戏真机通过。需要哪个平台结论，就在那个平台单独跑。

## 9. 相关文档

- [Revolution 自动化工具（命令行）](Revolution自动化工具使用说明.html) —— 底层那双手怎么用
- [RevMCP 架构解析](RevMCP架构解析.html) —— 写给维护者：线程、工单生命周期、扩展选型
- 仓库内：`Revolution.RevMCP/README.md`、`Revolution.RevCLI/README.md`
