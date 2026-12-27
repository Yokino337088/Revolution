"""CI 确认演示中的只读补丁由本仓库的 After 源码生成，生成桥仍对应同一接口。"""
import base64
import hashlib
import json
import sys
from pathlib import Path


def read_one(folder):
    """直接对照字节和清单，不能只比较演示输出中的数字。"""
    index = json.loads((folder / "index.json").read_text(encoding="utf-8-sig"))
    item, = index["files"]
    blob = (folder / (item["sha256"] + ".rvp")).read_bytes()
    if len(blob) != item["size"] or hashlib.sha256(blob).hexdigest() != item["sha256"]:
        raise ValueError("编译产物的内容与索引不符")
    return index["contract"], blob


def main(original, candidate, demo, bench, runtime):
    """两个方法仅允许实现不同，备用 C# 和新指令始终使用完全相同的参数。"""
    before, native = read_one(original)
    after, updated = read_one(candidate)
    if before != after or native == updated:
        raise ValueError("示例应使用同一个方法入口和两个不同的实现")
    if base64.b64encode(updated).decode("ascii") not in demo.read_text(encoding="utf-8-sig"):
        raise ValueError("请用当前编译器重新导出 Unity 演示中的受信补丁")


    # 计时示例也必须取自编译器，禁止把原生方法结果冒充补丁命中。
    cases = json.loads((bench / "index.json").read_text(encoding="utf-8-sig"))["files"]
    sample = runtime.read_text(encoding="utf-8-sig")
    if len(cases) != 3 or any(base64.b64encode((bench / (item["sha256"] + ".rvp")).read_bytes()).decode("ascii")
                               not in sample for item in cases):
        raise ValueError("请重建性能对照规则")


if __name__ == "__main__":
    main(*map(Path, sys.argv[1:]))
