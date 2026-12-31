"""从当前 Codex 实例读取插件设置。首次运行可直接使用 Codex 渠道。"""

from dataclasses import dataclass
import os
from pathlib import Path
import tomllib

from prediction import DEFAULT_MODEL, PredictionError, model_id


@dataclass(frozen=True)
class Settings:
    """一次工具调用使用的配置快照。插件设置只由安装者写入。"""

    # Codex 用户目录同时决定插件配置和默认模型供应商的来源。
    home: Path
    # codex 复用已有模型渠道，relay 直连安装者配置的兼容 API。
    backend: str
    # 工具调用省略 model 时使用的 ID。
    model: str
    # 可选的 Codex 可执行文件名或绝对路径。
    codex_command: str
    # 直连渠道使用的参数，凭据只在发出请求时读取。
    relay: dict


def load_settings():
    """逐次读取 next-prompt.toml，使模型和渠道设置即时生效。"""
    home = Path(os.environ.get("CODEX_HOME") or Path.home() / ".codex").expanduser().resolve()
    path = home / "next-prompt.toml"
    try:
        values = tomllib.loads(path.read_text(encoding="utf-8-sig"))
    except FileNotFoundError:
        values = {}
    except (OSError, ValueError) as error:
        raise PredictionError("无法读取当前 Codex 目录中的 next-prompt.toml。") from error
    backend = values.get("backend", "codex")
    if backend not in ("codex", "relay"):
        raise PredictionError('next-prompt.toml 的 backend 可设为 "codex" 或 "relay"。')
    relay = values.get("relay", {})
    if not isinstance(relay, dict):
        raise PredictionError("请把直连渠道配置放在 next-prompt.toml 的 [relay] 表。")
    command = values.get("codex_command", "codex")
    if not isinstance(command, str) or not command.strip():
        raise PredictionError("codex_command 应为 Codex 可执行文件名或绝对路径。")
    return Settings(home, backend, model_id(values.get("model", DEFAULT_MODEL)), command, relay)
