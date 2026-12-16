"""框架发行回归：在临时目录合成 UnityFS 存储块，不运行游戏或依赖下载。"""

import json
from pathlib import Path
import struct
import sys
import tempfile
import unittest
import zlib


sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "Revolution.RevCLI"))
from revautomation import offline_bundle as codec


def example(name, body):
    """构造一个包含单个原始数据块和一个节点的最小 UnityFS 8 文件。"""
    header = codec._PREFIX + b"5.x.x\0" + b"2022.3.15f1\0"
    nodes = struct.pack(">IQQI", 1, 0, len(body), 4) + name.encode() + b"\0"
    info = bytes(16) + struct.pack(">IIIH", 1, len(body), len(body), 0) + nodes
    start = codec._aligned(len(header) + 20)
    end = codec._aligned(start + len(info))
    header += struct.pack(">QIII", end + len(body), len(info), len(info), 0x240)
    return (header.ljust(start, b"\0") + info).ljust(end, b"\0") + body


def fixture(folder):
    """清单含遮罩、其依赖和独立玩法包，源内容相似但不同。"""
    folder.mkdir(parents=True)
    manifest = dict(platform="Android", integrityVersion=1, bundles=[])
    for name in ["Android", "loading", "font", "battle"]:
        body = name.encode() * 18000
        content = example(name, body)
        deps = "\n- /build/Android/font" if name == "loading" else " []"
        meta = f"CRC: {zlib.crc32(body)}\nDependencies:{deps}\n".encode()
        (folder / name).write_bytes(content)
        (folder / (name + ".manifest")).write_bytes(meta)
        if name == "Android":
            manifest.update(mainSha256=codec._sha(content), mainManifestSha256=codec._sha(meta))
        else:
            manifest["bundles"].append(dict(name=name, size=len(content), sha256=codec._sha(content),
                                             manifestSha256=codec._sha(meta)))
    (folder / "BuildManifest.json").write_text(json.dumps(manifest), encoding="utf-8")


class OfflineBundleTests(unittest.TestCase):
    """验证解码边界、启动闭包、独立恢复和损坏拒绝。"""

    def test_overlap_and_bad_offset(self):
        """LZ4 重叠引用会重复刚写入的数据，零距离或越界必须被拒绝。"""
        self.assertEqual(codec._lz4(b"\x14x\x01\x00", 9), b"x" * 9)
        for data in (b"\x14x\0\0", b"\xf0", b"\x14x\x02\x00", b"\x14x\x01"):
            with self.assertRaises(ValueError):
                codec._lz4(data, 9)

    def test_offline_identity(self):
        """封装前后节点和内容完全一致，启动资源不变，破坏一字节即拒绝。"""
        with tempfile.TemporaryDirectory() as temp:
            source = Path(temp) / "source/Android"
            target = Path(temp) / "delivery/Android"
            fixture(source)
            original = {p.name: p.read_bytes() for p in source.iterdir()}
            self.assertGreater(codec.prepare(source, target, ["loading"]), 0)
            self.assertEqual(original, {p.name: p.read_bytes() for p in source.iterdir()})
            for name in ("loading", "font", "Android"):
                self.assertEqual(original[name], (target / name).read_bytes())
            packed = target / "battle"
            self.assertEqual(codec._read(original["battle"]), codec._read(packed.read_bytes(), True))
            packed.write_bytes(packed.read_bytes()[:-1])
            with self.assertRaises(ValueError):
                codec.verify(source, target)

    def test_reject_changed_source(self):
        """源包摘要异常时不得产生可交付目录。"""
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp) / "Android"
            fixture(folder)
            (folder / "battle").write_bytes(b"changed")
            target = Path(temp) / "out"
            with self.assertRaises(ValueError):
                codec.prepare(folder, target)
            self.assertFalse(target.exists())
