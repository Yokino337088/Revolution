# RevMCP 内存通道与临时文件清理

⚡ 测试都跑完了，临时截图和工单还堆在库里，下一个人连哪张图属于自己的用例都要猜。

**谁领结果，谁确认消费。临时证据用完就回收。**

📖 “在我党的一切实际工作中，凡属正确的领导，必须是从群众中来，到群众中去。” —— 毛泽东《关于领导方法的若干问题》

🔎 从实际业务取得事实，再把能核对的结果送到需要它的地方。

## 🧭 为什么这样设计

🛠️ 正常请求优先走内存。执行端保存有期限的请求身份和回执。客户端确认领取后释放大结果，短时身份负责避免断线重试造成重复执行。旧文件通道和截图分别按各自的消费点清理。

## 🚀 照着做一遍

1. 🎯 从连好的 RevMCP 用内联计划执行，并按同一个请求身份领取结果。断线后先查原请求。
2. 🎯 看当前存储时，按项目通道用 RevCLI 查编辑器的 storage.status。要看可清理范围时用 storage.prune 的默认预览。
3. 🎯 有正式报告需求就在 rev_run 显式指定报告目录。游戏状态的恢复写进 finally，调用者自己创建的临时输入由调用者收尾。

## 🧩 RevGame 框架快照里的工单实现

🔎 这是 RevGame 所带框架快照的运行时确认入口。接收端拿到终态之后，清正文、留一个已领取标记。 片段来自固定版本的源码，行上方是说明。

```csharp
// 客户端拿请求 ID 确认已经读完结果。
public bool Ack(string id)
{
    // 在同一把锁内读取和更新工单。
    lock (_gate)
    {
        // 只确认已存在且已完成的工单。
        if (!_jobs.TryGetValue(id, out Job job) || job.finishedTicks == 0) { return false; }
        // 释放回执正文，保留已确认标记并回报成功。
        job.response = null; job.acknowledged = true; return true;
    }
}
```

[RevAutomationMemoryJobs.cs · 第 83–90 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/RevGame_Client/UnityProject/RevGame.Unity/Assets/Revolution/Runtime/RevAutomation/Core/RevAutomationMemoryJobs.cs#L83-L90)

## 🧪 把结果拿回来

✅ 保存成功及失败两类回执。确认响应领取后不再占用大 payload，仍在执行或还没过领取期限的工单仍受保护。历史 Windows 验证条件和清理范围见工程原文。

## 🔩 把它接进实际工程

🛠️ 一次调用需要两样东西，结果和可追问的身份。服务端结果在领取确认后可释放，去重身份在约定期限内仍能解释重试。自动化收尾要分别检查任务执行和材料消费。

| 阶段 | 怎么接 | 这一阶段交什么结果 |
| --- | --- | --- |
| 发起 | 让 RevCLI 或 RevMCP 使用当前的受支持通道。计划优先内联，记下这次工单身份。 | 出现断线还能追问原请求。 |
| 完成 | 服务保存终态和响应，释放原来用于执行的请求正文。 | 同一个 ID 能暂时返回已完成结果。 |
| 领取 | 客户端成功消费后确认。普通临时证据按载体消费点清理。 | 大结果从内存去掉，工单身份仍受短时保护。 |
| 留档 | 确需留报告明确指定路径；旧文件先用 storage.status 和 storage.prune 的预览查清归属。 | 需要移交的证据能找到，临时区可回收。 |

### 🔎 执行端先完成这只工单

```csharp
// 在动作执行结束时保存指定工单的结果。
public void Complete(string id, string response)
{
    // 用同一把锁更改工单状态。
    lock (_gate)
    {
        // 找不到已登记工单就结束。
        if (!_jobs.TryGetValue(id, out Job job)) { return; }
        // 保存响应和完成时间，释放原请求正文。
        job.response = response; job.finishedTicks = DateTime.UtcNow.Ticks; job.payload = null;
        // 按当前时间清理可回收的记录。
        Prune(DateTime.UtcNow);
    }
}
```

[RevAutomationMemoryJobs.cs · 第 74–82 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/Revolution/Runtime/RevAutomation/Core/RevAutomationMemoryJobs.cs#L74-L82)

### 🧰 从编辑器侧看清理范围

📋 先读取存储状态，再请求默认预览。使用本工程的 `rev.py`，连接目标在线编辑器。预览只列范围。

```powershell
py -3.13 rev.py --project "D:/MyUnityProject" --mode live call storage.status
py -3.13 rev.py --project "D:/MyUnityProject" --mode live call storage.prune
```

## 🔎 排错与验收

| 现场现象 | 先查哪里 | 通过要看到什么 |
| --- | --- | --- |
| 超时后再发导致重复动作 | 用原 ID 查就绪和终态，检查重试是否误建新请求。 | 同一业务动作最多执行一次。 |
| 读取过结果仍占空间 | 检查响应消费确认、读取者和待领取窗口。 | 释放正文与保护活跃工单同时成立。 |
| 日志中出现凭据 | 查摘要保留字段与真实报告内容，缩小到公开的身份。 | 报告能据此复盘，连接秘密保留在本机。 |

## 📚 操作细节与既有验证

## 运行过程

日常 RevCLI 和 RevMCP 查询领到终态就确认，Editor 释放响应，只保留有期限的去重身份。断线后查询原工单。旧版文件桥和批处理使用临时工单，读取回执和必要的诊断后立即永久删除。

| 临时文件 | 谁负责清理 |
| --- | --- |
| 场景与游戏截图 | RevCLI 和 RevMCP 在读取 PNG 后删除，独立 Player 在 HTTP 传输结束后删除。用户需要留图时使用显式导出。 |
| Test Runner 和旧 scenario | 调用端先消费终态和用户指定的报告，然后删除临时结果、标记和逐轮记录。取消等待的测试可用 `test.result` 领取终态。 |
| 旧文件桥和后台工单 | 领取终态后删除文件。批处理失败会附上日志尾部，随后删除临时日志。 |
| 活动事件 | 只有 RevMCP 窗口开启才创建。窗口读取后逐个删除，关闭时清掉待消费事件并停止采集。最多暂存 64 个事件，总计不超过 4 MiB。 |

AI 使用内联计划或标准输入。临时输入由创建者在 `finally` 删除。报告和长久证据导出到明确指定的文档目录，避开 Unity 的 `Library/RevolutionAutomation/jobs`、`activity`、`screenshots` 与工具的 `results`。

## 清理历史遗留

`storage.status` 查看工单、后台凭条、旧截图、待领取截图和旧活动分段。 `storage.prune` 默认预览，传 `dryRun=false` 才执行。升级后自动回收原先已停用的活动分段和过期工单。正在执行的请求、尚在领取窗口内的文件、`.keep`、自定义工单文件和链接会受到保护。兼容旧版本的天数和容量设置用于异常退出补偿，正常消费完成时即时清理。

更新 Unity 桥、RevCLI 和 RevMCP 到同一版本后重启常驻 RevMCP。配置与连接心跳在 `Library/RevolutionAutomation` 根目录，凭据只在本机使用。

## RevGame 验证

在 Unity 2022.3.15f1c1 的 RevGame 工程实测场景截图、Play 内截图、运行时 HTTP 截图、后台回执领取和旧 scenario。实时活动窗口仍能看到 Agent 和 Unity 的执行结果。领取后，工单、活动、截图和后台凭条目录的文件数均为 0。

用过期工单、活动分段、截图和后台凭条验证预览与回收，并核对带 `.keep` 的工单、自定义文件和期限内的凭条可以正常保留。
