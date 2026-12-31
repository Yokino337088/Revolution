# 建议下一句

在任意 Codex 对话里手动生成一条可复制的下一步消息。插件通过当前 Codex 实例的模型渠道发起独立文本请求，也可以直连自选的 OpenAI 兼容 API。默认预测模型为 **GPT-6.2 Sol**。

Ask “Suggest my next prompt” after a reply, or “Suggest my next prompt with `gpt-6.3-astra`” to select a model for one prediction.

## 安装

需要 Codex 和 PATH 上的 `python`（Python 3.11 或更新版本）。复用 Codex 渠道需要支持隔离文本会话的 Codex CLI，基准版本为 0.180.0。请在目标 Codex 实例的环境中运行，`CODEX_HOME` 会决定安装位置。

```powershell
codex plugin marketplace add Yokino337088/Revolution --ref codex-plugin
codex plugin add next-prompt@revolution-tools
```

使用源码时，从 Revolution 仓库根目录执行 `codex plugin marketplace add .`，再安装同名插件。

## 使用

安装后打开新的 Codex 会话。完成一轮对话后，可直接这样问。

- 用「建议下一句」给我一条可以复制的追问草稿。
- 用「建议下一句」和 `gpt-6.3-astra` 预测下一条消息。
- 列出「建议下一句」可选的模型。

草稿显示在插件调用后的回复里，由你复制、修改和发送。Codex 的原生灰字预测由桌面应用设置控制。

## 模型和中转站设置

默认渠道取自当前实例用户级配置 `$CODEX_HOME/config.toml`。插件会让 Codex 使用已有的供应商设置和登录方式。模型列表由该渠道返回。若供应商通过自定义变量提供密钥，在 Codex 的 MCP 配置中将该变量加入 `next_prompt` 服务的 `env_vars`，或使用下方的直连配置。标准安装找不到 CLI 时，可把 `codex_command` 设为可执行文件的绝对路径。

要调整预测默认模型，在同一用户目录新建 `next-prompt.toml`。未设置 `CODEX_HOME` 时，这个目录是 `~/.codex`。每次调用重新读取配置。

```toml
model = "gpt-6.2-sol"
```

若用独立的中转站，把以下示例写入该文件。API 根地址保留站点要求的路径前缀，例如 `/v1`。服务端会追加实际接口路径。

```toml
backend = "relay"
model = "gpt-6.2-sol"

[relay]
base_url = "https://relay.example.com/v1"
api = "chat_completions"
```

- `api` 支持 `responses` 和 `chat_completions`。旧版 Chat Completions 接口可设 `chat_limit_field = "max_tokens"`。
- 用启动 Codex 时可见的 `NEXT_PROMPT_API_KEY` 提供密钥。也可将 `api_key` 填入本机的 `[relay]`。如有密钥，以插件进程能读取的环境变量优先。需要鉴权的站点请用其 HTTPS API 地址，并把配置文件保存在自己的 Codex 目录中。
- 部分站点未开放 `/models`。此时可在调用中直接输入站点支持的模型 ID。

两种渠道都只发送技能传入的近期对话文字。选择自定义中转站时，该站点会收到这些文字和所选模型。预测每次单独请求模型，额度和计费取决于所用渠道。
