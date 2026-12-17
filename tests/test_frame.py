"""覆盖帧分析的坐标、对照条件、判错与离线导出。"""
import contextlib
import io
import json
from pathlib import Path
import struct
import sys
import tempfile
import unittest
import zlib

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from revautomation import cli, frame
from revautomation.media import encode_capture, encode_rgb_png, read_png


def capture(width, height, rows, **metadata):
    """构造与 Unity 领取结果同结构的内联 PNG。"""
    result = dict(width=width, height=height, **metadata)
    encode_capture(result, encode_rgb_png(width, height, rows))
    return result


class FrameTests(unittest.TestCase):
    def test_roi_uses_png_top_left_and_identifies_suspicious_pixels(self):
        image = capture(2, 2, [bytes((255, 0, 255, 255, 255, 255)), bytes((0, 0, 0, 0, 0, 40))])
        stats = frame.inspect(image, [0, 0, 1, 2])
        self.assertEqual(stats["meanRgb"], [127.5, 0, 127.5])
        self.assertEqual(stats["magentaBounds"], [0, 0, 1, 1])
        self.assertEqual(stats["magentaRatio"], .5)
        self.assertEqual(stats["darkPixels"], 1)
        self.assertEqual(stats["highlightPixels"], 0)
        with self.assertRaisesRegex(ValueError, "超出"):
            frame.inspect(image, [1, 1, 2, 1])

    def test_threshold_is_strict_and_uses_original_coordinates(self):
        reference = capture(2, 2, [bytes(6), bytes(6)], context={"graphicsApi": "Direct3D11"}, cameras=[{"fov": 60}])
        candidate = capture(2, 2, [bytes(6), bytes((8, 0, 0, 9, 0, 0))],
                            context={"graphicsApi": "Direct3D11"}, cameras=[{"fov": 58}])
        diff = frame.compare(reference, candidate, [0, 1, 2, 1], 8, True)
        self.assertEqual(diff["metrics"], dict(mae=2.833333, rmse=4.915960, maxChannelError=9,
                                               changedPixels=1, changedRatio=.5, changedBounds=[1, 1, 1, 1]))
        self.assertEqual(diff["alignment"]["mismatches"], ["cameras[0].fov"])
        self.assertEqual(frame.inspect(diff["heatmap"])["rect"], [0, 0, 2, 1])
        with self.assertRaisesRegex(ValueError, "分辨率"):
            frame.compare(reference, capture(1, 1, [bytes(3)]))

    def test_png_claimed_dimensions_and_inflated_size_are_bounded(self):
        def chunk(kind, data):
            return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

        def malformed(width, data):
            header = struct.pack(">IIBBBBB", width, 1, 8, 2, 0, 0, 0)
            return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(data))
                    + chunk(b"IEND", b""))

        with self.assertRaisesRegex(ValueError, "尺寸"):
            read_png(malformed(100_000_000, bytes(4)))
        with self.assertRaisesRegex(ValueError, "长度"):
            read_png(malformed(1, bytes(256)))
        with self.assertRaisesRegex(ValueError, "过滤器"):
            read_png(malformed(1, b"\x05" + bytes(3)))

    def test_cli_executes_png_comparison_without_unity(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            png = root / "before.png"
            png.write_bytes(encode_rgb_png(1, 1, [bytes(3)]))
            output = root / "diff.png"
            stream = io.StringIO()
            with contextlib.redirect_stdout(stream):
                self.assertEqual(cli.main(["--project", str(root / "missing-project"), "frame", "compare",
                                           str(png), str(png), "--diff", str(output)]), 0)
            data = json.loads(stream.getvalue())["data"]
            self.assertEqual(data["metrics"]["mae"], 0)
            self.assertEqual(read_png(output), (1, 1, [bytes(3)]))

    def test_cli_compares_saved_receipts_with_camera_metadata(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            (root / "frame.png").write_bytes(encode_rgb_png(1, 1, [bytes(3)]))
            first, second = root / "before.json", root / "after.json"
            for path, fov in ((first, 55), (second, 60)):
                path.write_text(json.dumps(dict(success=True, data=dict(
                    path="frame.png", captureKind="game", cameras=[{"fov": fov}]))), encoding="utf-8")
            stream = io.StringIO()
            with contextlib.redirect_stdout(stream):
                self.assertEqual(cli.main(["frame", "compare", str(first), str(second)]), 0)
            self.assertEqual(json.loads(stream.getvalue())["data"]["alignment"]["mismatches"], ["cameras[0].fov"])
