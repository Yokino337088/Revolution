"""通过 Codex 插件的 stdio MCP 入口提供模型目录与提示词草稿。"""

import json
import sys

from codex_channel import connect
from prediction import MODEL_ID, PredictionError, clean_suggestion, conversation_input, model_id
from relay import Relay
from settings import load_settings

# 支持已由本机 Codex 和 MCP 发布的 stdio 握手版本。
SUPPORTED_PROTOCOLS = ("2025-03-26", "2025-06-18", "2025-11-25")

# 工具参数保持为结构化的短对话和一个可选模型 ID。
TOOLS = [
    {
        "name": "suggest_next",
        "description": "根据当前可见对话生成一条下一句草稿。用户请求建议时调用。省略 model 时使用插件预设。",
        "inputSchema": {
            "type": "object",
            "properties": {
                "messages": {
                    "type": "array", "minItems": 1, "maxItems": 8,
                    "items": {
                        "type": "object",
                        "properties": {
                            "role": {"enum": ["user", "assistant"]},
                            "content": {"type": "string", "minLength": 1, "maxLength": 4000},
                        },
                        "required": ["role", "content"],
                        "additionalProperties": False,
                    },
                },
                "model": {"type": "string", "maxLength": 160, "description": "可选模型 ID，例如 gpt-6.2-sol。"},
            },
            "required": ["messages"],
            "additionalProperties": False,
        },
        "annotations": {"readOnlyHint": True, "destructiveHint": False, "openWorldHint": True},
    },
    {
        "name": "list_models",
        "description": "查看当前预测渠道可选的模型 ID 及插件默认模型。",
        "inputSchema": {"type": "object", "additionalProperties": False},
        "annotations": {"readOnlyHint": True, "destructiveHint": False, "openWorldHint": True},
    },
]


def call_tool(name, arguments):
    """按当前配置选路，成功时返回模型 ID 与候选或目录。"""
    if not isinstance(arguments, dict):
        raise PredictionError("工具参数应为对象。")
    if name == "list_models":
        if arguments:
            raise PredictionError("list_models 无需参数。")
        settings = load_settings()
        if settings.backend == "codex":
            with connect(settings) as (server, _):
                ids = server.list_models()
        else:
            ids = Relay(settings.relay).list_models()
        models = sorted({value for value in ids if isinstance(value, str) and MODEL_ID.fullmatch(value)})
        return {"defaultModel": settings.model, "models": models, "backend": settings.backend}

    if name != "suggest_next":
        raise PredictionError("未知的预测工具。")
    if set(arguments) - {"messages", "model"}:
        raise PredictionError("suggest_next 接收 messages 和可选的 model。")
    conversation = conversation_input(arguments.get("messages"))
    settings = load_settings()
    model = model_id(arguments.get("model", settings.model))
    if settings.backend == "codex":
        with connect(settings) as (server, cwd):
            text = server.generate(model, conversation, cwd)
    else:
        text = Relay(settings.relay).generate(model, conversation)
    return {"model": model, "suggestion": clean_suggestion(text)}


def rpc_error(request_id, code, message):
    """构造保留客户端请求 ID 的协议级错误。"""
    return {"jsonrpc": "2.0", "id": request_id, "error": {"code": code, "message": message}}


def dispatch(request):
    """处理 MCP 握手、探活、工具目录和调用。通知无需回复。"""
    if not isinstance(request, dict) or request.get("jsonrpc") != "2.0" or not isinstance(request.get("method"), str):
        return rpc_error(None, -32600, "Invalid Request")
    if "id" not in request:
        return None
    request_id = request["id"]
    method = request["method"]
    params = request.get("params", {})
    if not isinstance(params, dict):
        return rpc_error(request_id, -32602, "Invalid params")
    if method == "initialize":
        requested_version = params.get("protocolVersion")
        result = {
            "protocolVersion": requested_version if requested_version in SUPPORTED_PROTOCOLS else SUPPORTED_PROTOCOLS[-1],
            "capabilities": {"tools": {}},
            "serverInfo": {"name": "next_prompt", "version": "0.1.0"},
        }
    elif method == "ping":
        result = {}
    elif method == "tools/list":
        result = {"tools": TOOLS}
    elif method == "tools/call":
        try:
            data = call_tool(params.get("name"), params.get("arguments", {}))
            result = {
                "content": [{"type": "text", "text": json.dumps(data, ensure_ascii=False)}],
                "structuredContent": data,
            }
        except PredictionError as error:
            result = {"isError": True, "content": [{"type": "text", "text": str(error)}]}
    else:
        return rpc_error(request_id, -32601, "Method not found")
    return {"jsonrpc": "2.0", "id": request_id, "result": result}


def serve():
    """按 MCP 约定通过 stdout 逐行输出 UTF-8 消息，主机关闭管道时退出。"""
    for line in sys.stdin.buffer:
        try:
            request = json.loads(line)
        except ValueError:
            response = rpc_error(None, -32700, "Parse error")
        else:
            try:
                response = dispatch(request)
            except Exception:
                # 上游响应或配置可能含敏感信息，工具错误只返回稳定的描述。
                request_id = request.get("id") if isinstance(request, dict) else None
                response = rpc_error(request_id, -32603, "预测工具未能处理当前响应。请核对渠道和模型设置。")
        if response is not None:
            try:
                sys.stdout.buffer.write(json.dumps(response, ensure_ascii=True).encode("ascii") + b"\n")
                sys.stdout.buffer.flush()
            except BrokenPipeError:
                return


if __name__ == "__main__":
    serve()
