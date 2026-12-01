# RevMCP 活动日志与 RevResPath 生成路径

⚡ 工具说“调用完成”，可这句话是哪次工单的？同一个资源名到底从哪个根目录生成？先把这两条记录对齐。

**动作查工单，资源查生成源。靠猜出来的路径迟早找不到文件。**

📖 “调查就是解决问题。” —— 毛泽东《反对本本主义》

🔎 先读真实回执，找到现场再下结论。

## 🧭 为什么这样设计

🛠️ 实时活动保留请求阶段与结构化结果，生成路径沿项目实际资源根和配置生成。诊断记录与生产内容各有用途，写明实际动作、结果和生效路径。

## 🚀 照着做一遍

1. 🎯 在允许的开发场景打开活动窗口，按工单和阶段读取需要的记录。
2. 🎯 查资源配置与实际 AssetDatabase 路径，沿正式的映射和生成入口更新。
3. 🎯 核对日志关闭、动作失败与生成结果的真实状态。临时证据按项目目录约定归还。

## 🧩 RevGame 的活动记录与资源配置入口

🔎 RevGame 的 RevMCP 活动收尾只保存所需证据，查询活动本身只保留摘要。资源生成从项目明确的 GameRes 根开始。 片段来自固定版本的源码，行上方是说明。

```python
# 同一次活动返回后进入终态上报。
def finish(self, ticket, response=None, error=None):
    """上报一次完成或失败，保留开始时的身份和步骤上下文。"""
    # 没有订阅票据时直接返回。
    if ticket is None:
        # 日常操作可以无活动记录。
        return
    # 取开始时的活动标识与计时起点。
    row, started = ticket
    # 统一处理缺回执情况。
    response = response or {}
    # 用真实返回和错误共同判定成功。
    success = not error and bool(response.get("success"))
    # 识别取消或超时类异常。
    cancelled = error and type(error).__name__ in ("RevCancelled", "KeyboardInterrupt", "TimeoutError")
    # 默认保留这次实际结果。
    result = response
    # 活动查询的结果本身包含日志，不能又把整份账本复制进账本，否则递归膨胀。
    # 如果这次动作是在查活动日志。
    if row.get("action") == "editor.activity":
        # 只写成功与条目数，避免把账本完整抄进自己。
        result = {"success": response.get("success"), "total": response.get("data", {}).get("total")}
    # 写入成功、失败或取消的最终状态。
    self.write(dict(row, state="Cancelled" if cancelled else "Succeeded" if success else "Failed",
                    # 记录从本次开始到结束的毫秒数。
                    elapsedMs=(time.monotonic() - started) * 1000,
                    # 限长保存真实返回消息。
                    message=safe_text(str(error) if error else response.get("message", "调用完成"), 512),
                    # 附实际错误类型或错误字段。
                    error=type(error).__name__ if error else response.get("error", ""),
                    # 保留可追查的工单号。
                    jobId=response.get("id", ""),
                    # 生成有上限的结果摘要。
                    resultJson=safe_text(json.dumps(safe_value(result), ensure_ascii=False, default=str), 8192)))
```

[activity.py · 第 73–90 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/RevGame_Client/UnityProject/Revolution.RevMCP/revmcp/activity.py#L73-L90)

```csharp
// 取得项目实际使用的 AB 构建配置。
ABBuildConfig config = ABBuildConfig.Instance;
// 定下本项目的真实资源根。
config.resRoot = "Assets/GameRes";
// 按已有标记收集。
config.markMode = ABMarkMode.ScanExisting;
// 打开未标记检查，后续由项目配置定义各路径处理方式。
config.checkUnmarkedAssets = true;
```

[GameResourceBuild.cs · 第 76–79 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/RevGame_Client/UnityProject/RevGame.Unity/Assets/Editor/RevGame/ResourceBuild/GameResourceBuild.cs#L76-L79)

## 🧪 把结果拿回来

✅ 对一次正式动作核对开始、完成、工单和耗时。另查同一资源的已生成地址与实际资源映射是否对应。

## 🔩 把它接进实际工程

🛠️ 活动窗口负责解释一次调用的来龙去脉，生成代码负责可查的资源路径。遇到操作失败先追原工单。看生成路径时沿出包配置和生成入口找到事实，项目业务资源以自己的实际 AB 规则为准。

| 阶段 | 怎么接 | 这一阶段交什么结果 |
| --- | --- | --- |
| 查看 | 打开现有活动窗口并找到本次调用的目标、阶段、jobId 和耗时。 | 可找到这一轮开始及结束。 |
| 定位 | 失败时从活动摘要回查原结果与实际业务状态。避免仅靠截断的摘要下结论。 | 错误阶段和原工单一致。 |
| 生成 | 从项目资源根与 AB 标记策略确认资产归属，再运行生成入口。 | 生成路径可按逻辑名字回查实际资产。 |
| 清理 | 确认窗口退出和临时证据释放。必要报告到用户指定目录。 | 普通运行的临时状态可归还。 |

### 🔎 只在窗口订阅时准备活动

```python
# 准备开始记录一个面向窗口的动作。
def start(self, target, action, arguments=None):
    """实时窗口订阅后才构造摘要，普通自动化不分配日志 JSON。"""
    # 窗口发布关闭时立即跳过。
    if self.publish is None or (self.enabled is not None and not self.enabled()):
        # 普通调用在这里保持轻量。
        return None
    # 构造新的活动身份和实际目标。
    row = dict(id=uuid.uuid4().hex, source="Agent", target=target, action=action,
               # 参数先安全处理，再截成窗口需要的长度。
               argumentsJson=safe_text(json.dumps(safe_value(arguments or {}), ensure_ascii=False), 8192),
               # 保留当前计划和步骤上下文。
               **getattr(self.context, "values", {}))
    # 在开始时登记 Running。
    self.write(dict(row, state="Running"))
    # 返回同一个条目和计时起点给结束阶段。
    return row, time.monotonic()
```

[activity.py · 第 63–71 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/Revolution.RevMCP/revmcp/activity.py#L63-L71)

## 🔎 排错与验收

| 现场现象 | 先查哪里 | 通过要看到什么 |
| --- | --- | --- |
| 活动条目重复 | 对照是否出现不同 jobId、同一次执行的开始结束，或窗口筛选重复。 | 每次执行的身份可以追溯。 |
| 活动摘要成功但业务失败 | 取完整动作回执，对照游戏实际状态。 | 同一动作的协议状态和业务状态都能解释。 |
| 手改生成文件又恢复 | 查资源根、标记和生成器的输入。 | 重跑生成得到一致结果。 |

## 📚 API 与操作参考

更新：2026-10-29。适用 Unity 2022.3、Python 3.10+。本次增强让你看得懂 AI 的操作，并可以选择 RevResPath.cs 的生成位置。RevSoundPath 的生成方式与位置沿用原版。

## 1. 打开窗口，先看 AI 在做什么

Unity 菜单：`Revolution.Tools/AI/RevMCP 控制台`。默认打开“活动日志”，另一页是“连接设置”。顶栏显示工程和游戏状态，常用的“复制 Agent 配置”就在右上方。

每条记录先用中文说明操作，再说明用途，例如：

| 原始命令 | 窗口里的说明 | 有什么用 |
|---|---|---|
| editor.status | 检查编辑器是否就绪 | 确认工程、编译和游戏状态，判断能否继续测试 |
| editor.refresh | 重新导入修改后的资源 | 让 Unity 发现代码与资源变化；还需等待编译完成 |
| ui.click | 模拟玩家点击控件 | 经真实 EventSystem 触发 UI，检查玩家能否完成操作 |
| gm.exec | 执行 GM 指令：自动化演示/增加 2 | 显示实际注册指令的说明和完整参数 |
| runtime.screenshot | 截取游戏画面作为证据 | 保存本次画面，配合业务数值断言验收 |
| rev_run | 执行一份测试计划 | 按步骤操作、核对断言，最后执行清理 |

时间、来源、执行中/成功/失败/取消和耗时在每条记录底部。点击一条记录，查看“在做什么”“有什么用”“AI 说明的目的”、原命令、参数和结果摘要。工单正在使用临时目录时，可点“临时工单”查看。

运行时 GM 记录明确标注“游戏运行时 · GM 指令”，直接显示实际完整指令与参数。通过 Editor 的 gm.exec、runtime.call 或 MCP 的 rev_call 转发时，也按具体 GM 识别；“游戏运行时”和“GM 指令”筛选都可以找到这些记录。详情另外显示“执行环境”和“具体 GM 指令与参数”。结构化 arg0/args 原样以 JSON 展示，避免重拼引号改变中文、空格等参数；仅查询 GM 列表不标成执行指令。

## 2. AI 的目的与接口用途怎样区分

接口名称和 Description 能解释动作的用途，但不能知道 Agent 心里的想法。所以窗口明确区分两种来源：

- “有什么用”：来自确定的内置说明或接口注册的 Description。
- “AI 说明的目的”：来自 Agent 显式提供的 intent；没传时显示“Agent 没有提供目的说明”。

新版 `rev_call` 和动态工具可传外层 `intent`（最多 512 字符）：

```json
{
  "target": "editor",
  "action": "editor.status",
  "intent": "确认脚本编译完成后，再测试增加按钮",
  "arguments": {}
}
```

intent 只用于说明，不进入业务 arguments，不改变权限，也不会被当作另一条执行指令。外部 Agent 的思考、编辑文件或通过其它工具做的事情，不属于 RevMCP 日志覆盖范围。

测试计划也可以说明目的，步骤的 intent 优先于计划。finally 是收尾阶段，独立记录，不因失败或取消跳过。

```json
{
  "name": "检查编辑器就绪",
  "intent": "确认当前工程可以继续自动化测试",
  "steps": [
    {
      "target": "editor",
      "action": "editor.status",
      "intent": "核对编译状态",
      "expect": [{"path": "/data/compiling", "equals": false}]
    }
  ],
  "finally": []
}
```

## 3. 日志查看与筛选

可以按来源、执行状态筛选，搜索中文说明、原命令、参数、计划名或 intent。“自动跟随最新”会滚动到最新记录，点选历史记录后暂停跟随。“复制可见日志”只复制筛选结果，“清空视图”只清屏，不删工单与证据。

Agent 请求、Unity Editor 实际执行、游戏运行时、GM、外部 CLI、计划断言分别显示。一次跨层调用可能出现数条相关记录，这是同一次请求的不同执行层；每层自己的开始与完成使用同一 id 合并。HTTP 接单、单条调用成功和计划断言通过是不同结果。

打开窗口后才启用实时采集。窗口每 250 ms 读取临时活动，逐个读取后立即删除文件，视图最多显示 500 行。若写入太快，待消费的 64 个固定槽位会覆盖最旧事件。窗口关闭或编辑器重载时清理待消费文件，随后停止本轮采集。独立 Player 默认无需写活动文件。升级后旧版本以进程命名的分段可以用 `storage.status` 检查并回收。

CLI 也可只读查询：

```powershell
python Revolution.RevCLI/rev.py --project <工程绝对路径> --mode live call editor.activity --set limit=20
python Revolution.RevMCP/rev_mcp.py --project <工程绝对路径> call editor editor.status --intent "确认本工程编译完毕"
```

`editor.activity` 返回 entries 和 summaries（中文 operation、purpose、agentIntent）。窗口关闭时返回 `recording: false`。窗口开启时可用 `pending` 检查当前读取是否达到预算，用 `scope` 核对当前视图边界。清空视图会释放当前显示和待消费事件。

## 4. 连接设置更简单了

默认连接可调用 Editor，也可在 Play 中操作 GM/UI，无须启动 HTTP。按“复制默认连接配置”，把 JSON 添加到 Agent 客户端，然后先让 Agent 调用 rev_discover 确认工程。

“高级连接”提供 Python 命令、rev_mcp.py 文件选择和 HTTP 启停。脚本会在当前工程及上级目录中查找明确命名的 Revolution.RevMCP；找不到时可以选择实际文件。端口、凭据路径与命令行细节收在高级区，初次使用不需要先理解所有技术项。暂停游戏时也可停止 HTTP 服务。

升级需要同步 Unity 桥、Revolution.RevMCP 和相邻 Revolution.RevCLI，再重启 Agent 的 MCP 会话并重新发现工具。仅更新 Unity 时仍可看到 Unity 实际执行；外部 CLI、计划断言和 intent 需要新版 Python 服务。

## 5. 指定 RevResPath.cs 的生成路径

打开 RevAB 打包工具 → “打包” → “代码生成”。新增的“RevResPath 生成路径”支持：

| 输入 | 实际输出 |
|---|---|
| 留空或点“默认” | Assets/Revolution/Generation/RevResPath.cs |
| Assets/GameScripts/Generated | Assets/GameScripts/Generated/RevResPath.cs |
| Assets/GameScripts/Generated/RevResPath.cs | 这个文件 |
| 当前工程 Assets 内的绝对目录 | 自动转成 Assets/.../RevResPath.cs |

“选择…”用于选择目录；“实际输出”显示最终落点。点击生成，“打开 RevResPath.cs”打开同一位置。配置保存在 ABBuildConfig.resPathCodePath，重编译/重启不会丢。菜单生成、一键打包、仅生成映射、自动重生成和 CLI 使用相同位置。

输出路径放的是 C# 文件；资源根目录 resRoot 是生成器扫描资源的位置，两者不要混淆。类名继续是 Revolution.RevResPath。若自定义目录属于另一个 asmdef，使用常量的业务程序集要引用它；不能让 Runtime 反向依赖业务程序集。

迁移时只移动带本生成器标记的旧文件并保留 GUID，避免出现两份同名类。已有手写代码不覆盖，新旧位置都有生成物时明确报错。不能生成到工程外、Editor 目录、../ 路径或改成其它文件名。框架以只读 UPM 包安装时沿用原生成限制，先用 Assets 安装方式验证。

Agent 设置示例：

```json
{"configJson":"{\"resPathCodePath\":\"Assets/GameScripts/Generated\"}"}
```

将这份参数文件传给 `ab.configure`，再执行 `ab.res-paths`。传空 resPathCodePath 后再次生成，即移动回默认位置。RevSoundPath 仍使用原有音效配置和默认生成路径，本次不改音效加载接线。

## 6. 相关文档

- [RevMCP 完整使用说明](RevMCP使用说明.html)
- [RevMCP 架构解析](RevMCP架构解析.html)
- [本次验证记录](验证记录/RevMCP活动日志与生成路径测试_2026-10-29.html)
