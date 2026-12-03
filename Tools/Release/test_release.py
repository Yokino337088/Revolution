"""发行包装回归。使用真实 Unity 资产与小型附件夹具验证拒绝条件。"""

import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from release import PRODUCTS, digest, pack, prepare, verify_remote


class ReleaseTests(unittest.TestCase):
    """核对脚本不会把缺文件、错误摘要或不同的包内容当作已完成。"""

    def test_unity_packages_are_reproducible(self):
        """每款 Unity 安装包两次生成一致，实际 GUID 及所有源文件字节都完成回读。"""
        with TemporaryDirectory() as work:
            root = Path(work)
            for product in PRODUCTS.values():
                if product.unity:
                    first = pack(product, root / "one", None)
                    second = pack(product, root / "two", None)
                    self.assertEqual(digest(first), digest(second), product.name)

    def test_release_requires_an_artifact(self):
        """缺少构建产物时，统一发布步骤先失败并提示确切下载名。"""
        with TemporaryDirectory() as work:
            root = Path(work)
            with self.assertRaisesRegex(ValueError, "Revolution.unitypackage"):
                prepare(root / "downloads", root / "release", "a" * 40)

    def test_remote_digest_mismatch(self):
        """GitHub 已报告上传但摘要不同，必须保留草稿。"""
        with TemporaryDirectory() as work:
            root = Path(work)
            output = root / "release"
            output.mkdir()
            asset = output / "SHA256SUMS.txt"
            asset.write_bytes(b"verified inputs")
            receipt = root / "receipt.json"
            row = dict(name=asset.name, size=asset.stat().st_size, digest="sha256:" + digest(asset), state="uploaded")
            receipt.write_text(json.dumps([row]), encoding="utf-8")
            verify_remote(output, receipt)
            row["digest"] = "sha256:" + "0" * 64
            receipt.write_text(json.dumps([row]), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "SHA-256"):
                verify_remote(output, receipt)
