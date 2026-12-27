"""技术美术临时预览只出现在当前工单，读取成功后回收原图。"""
import base64
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from revautomation.client import consume_editor_result
from revautomation.media import encode_rgb_png


class TechnicalArtTransportTests(unittest.TestCase):
    """对真实的 PNG 传输字节和临时文件生命周期做回归。"""

    def test_single_and_batch_render_deliver_original_png_and_release_files(self):
        """同一消费入口覆盖直接响应与同帧批处理中的技术美术截图。"""
        png = encode_rgb_png(1, 1, [b"\x14\x58\x88"])
        with tempfile.TemporaryDirectory() as root:
            work = Path(root) / "job"
            work.mkdir()
            source = work / ("ta-render-" + "a" * 32 + ".png")
            source.write_bytes(png)
            image = {"path": str(source), "mimeType": "image/png", "width": 1, "height": 1}
            response = consume_editor_result({"success": True, "data": dict(image)}, work, "ta.render")
            self.assertTrue(response["success"])
            self.assertFalse(source.exists())
            self.assertNotIn("path", response["data"])
            self.assertEqual(base64.b64decode(response["data"]["base64"]), png)

            work.mkdir(exist_ok=True)
            source.write_bytes(png)
            step = {"action": "ta.render", "success": True, "dataJson": json.dumps(image)}
            consume_editor_result({"success": True, "data": {"results": [step]}}, work, "batch.call")
            self.assertFalse(source.exists())
            self.assertEqual(base64.b64decode(json.loads(step["dataJson"])["base64"]), png)

    def test_render_rejects_png_outside_its_job_even_with_matching_name(self):
        """即便文件名合法，也不能通过离屏预览读写另一个工单的文件。"""
        with tempfile.TemporaryDirectory() as root:
            work = Path(root) / "current-job"
            work.mkdir()
            external = Path(root) / ("ta-render-" + "b" * 32 + ".png")
            external.write_bytes(encode_rgb_png(1, 1, [bytes(3)]))
            result = consume_editor_result(
                {"success": True, "data": {"path": str(external), "mimeType": "image/png"}}, work, "ta.render")
            self.assertFalse(result["success"])
            self.assertEqual(result["error"], "CaptureReadFailed")
            self.assertTrue(external.exists())

    def test_frame_analysis_keeps_event_data_and_only_consumes_its_capture(self):
        """帧事件预览使用独立文件名前缀，领取 PNG 后仍保留选中事件的证据。"""
        png = encode_rgb_png(1, 1, [bytes(3)])
        with tempfile.TemporaryDirectory() as root:
            work = Path(root) / "job"
            work.mkdir()
            unrelated = work / ("ta-render-" + "a" * 32 + ".png")
            unrelated.write_bytes(png)
            rejected = consume_editor_result({"success": True, "data": {"path": str(unrelated)}}, work, "ta.frame-analyze")
            self.assertEqual(rejected["error"], "CaptureReadFailed")
            self.assertTrue(unrelated.is_file())

            source = work / ("ta-frame-" + "b" * 32 + ".png")
            source.write_bytes(png)
            data = {"path": str(source), "selected": {"index": 7}, "shader": {"pass": "FORWARD"}}
            result = consume_editor_result({"success": True, "data": data}, work, "ta.frame-analyze")
            self.assertTrue(result["success"])
            self.assertEqual(result["data"]["selected"], {"index": 7})
            self.assertEqual(result["data"]["shader"]["pass"], "FORWARD")
            self.assertEqual(base64.b64decode(result["data"]["base64"]), png)
            self.assertFalse(source.exists())
            self.assertTrue(unrelated.is_file())
