"""从同一 Git 检出构建、核对并汇总 Revolution 的发行产物。"""

import argparse
from dataclasses import dataclass
import gzip
import hashlib
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tarfile
import uuid
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo


# 工具与发行源始终从同一个检出读取，独立构建也沿用相同布局。
ROOT = Path(__file__).resolve().parents[2]
ASSETS = "RevolutionFrameWork_Unity/Assets"
# 客户端解压后可以找到原有工具入口，Unity 包则保留 Assets 相对路径。
IGNORED = {"Tests", "tests", "__pycache__", "results"}


@dataclass(frozen=True)
class Product:
    """一个独立构建的交付物。Unity 目录、源文件或已编译入口按类型使用。"""

    # Releases 上的固定下载名。
    name: str
    # 可直接归档的多个 Git 路径。
    sources: tuple[str, ...] = ()
    # Unity 工程 Assets 下安装用的目录名。
    unity: str = ""
    # 自包含 Windows 发布的主程序名。
    exe: str = ""


# 独立工作流和总发布共同读取此清单，附件缺任何一项都不得公开发布。
PRODUCTS = {
    "core": Product("Revolution.unitypackage", unity="Revolution"),
    "gal": Product("Revolution.Gal.unitypackage", unity="Revolution.Gal"),
    "showtime": Product("Revolution.ShowTime.unitypackage", unity="Revolution.ShowTime"),
    "hotupdate": Product("Revolution.HotUpdate.unitypackage", unity="Revolution.HotUpdate"),
    "revasset": Product("Revolution.RevAsset.unitypackage", unity="Revolution.RevAsset"),
    "revcli": Product("Revolution.RevCLI.zip", ("Revolution.RevCLI",)),
    "revmcp": Product("Revolution.RevMCP.zip", ("Revolution.RevMCP", "Revolution.RevCLI")),
    "skills": Product("Revolution.Skills.zip", ("Skills",)),
    "plugins": Product("Revolution.Codex-Plugins.zip", (
        ".agents/plugins/marketplace.json", "Plugin/revolution", "Plugin/revgame", "Plugin/next-prompt", "Plugin/README.md")),
    "android-tools": Product("Revolution.Android-Tools.zip", (
        "Revolution.Android/README.md", "Revolution.Android/rev_android.py", "Revolution.Android/revandroid",
        "Revolution.Android/examples", "Revolution.Android/Android_APP/connect.py",
        "Revolution.Android/Android_APP/host_trust.py", "Revolution.Android/Android_APP/operation_log.py",
        "Revolution.Android/Android_APP/requirements.txt", "Revolution.Android/Android_APP/start-test-service.cmd",
        "Revolution.Android/Android_APP/README.md", "Revolution.Android/Android_APP/examples",
        "Revolution.RevCLI", "Revolution.RevMCP")),
    "android-desktop": Product("Revolution.Android.Desktop-win-x64.zip", exe="Revolution.Android.Desktop.exe"),
    "android-apk": Product("Revolution-Android-Test-Companion.apk"),
    "excel": Product("Revolution.ExcelTool-win-x64.zip", exe="Revolution.ExcelTool.exe"),
    "cloud": Product("Revolution.Could-win-x64.zip", exe="Revolution.Could.exe"),
}

# 归档必须包含实际启动入口。RevMCP 自带相邻的 RevCLI，宿主不必再单独下载。
ZIP_ENTRIES = {
    "Revolution.RevCLI.zip": ("Revolution.RevCLI/rev.py", "Revolution.RevCLI/commands.json"),
    "Revolution.RevMCP.zip": ("Revolution.RevMCP/rev_mcp.py", "Revolution.RevCLI/rev.py"),
    "Revolution.Skills.zip": ("Skills/revolution-framework/SKILL.md",),
    "Revolution.Codex-Plugins.zip": (
        ".agents/plugins/marketplace.json", "Plugin/revolution/.codex-plugin/plugin.json", "Plugin/revgame/.codex-plugin/plugin.json",
        "Plugin/next-prompt/.codex-plugin/plugin.json", "Plugin/next-prompt/server/serve.py"),
    "Revolution.Android-Tools.zip": ("Revolution.Android/rev_android.py", "Revolution.Android/Android_APP/connect.py"),
}


def tracked(*roots):
    """只读取入库文件。忽略开发测试和临时结果，拒绝链接到检出之外的内容。"""
    raw = subprocess.check_output(["git", "ls-files", "-z", "--", *roots], cwd=ROOT)
    for name in raw.decode("utf-8").split("\0"):
        if not name:
            continue
        path = Path(name)
        if set(path.parts) & IGNORED or path.name == "Tests.meta":
            continue
        file = ROOT / path
        if not file.is_file() or file.is_symlink():
            raise ValueError(f"发行文件不是检出内的普通文件：{name}")
        yield file


def unity_entries(folder):
    """按 Unity 的资产 GUID 收集数据和元文件。只有实际参与发行的目录才会进入包。"""
    prefix = f"{ASSETS}/{folder}"
    files = set(tracked(prefix, prefix + ".meta"))
    assets = {file for file in files if file.suffix != ".meta"}
    if not assets:
        raise ValueError(f"Unity 发行目录为空：{folder}")
    directories = {parent for file in assets for parent in file.parents if parent.is_relative_to(ROOT / prefix)}
    guids = set()
    for path in sorted(assets | directories):
        meta = path.with_name(path.name + ".meta")
        if meta not in files:
            raise ValueError(f"缺少入库的 Unity .meta：{path.relative_to(ROOT)}")
        metadata = meta.read_bytes()
        match = re.search(rb"(?m)^guid: ([a-f0-9]{32})\s*$", metadata)
        if match is None or match[1] in guids:
            raise ValueError(f"Unity GUID 缺失或重复：{meta.relative_to(ROOT)}")
        guids.add(match[1])
        yield match[1].decode(), path.relative_to(ROOT / "RevolutionFrameWork_Unity").as_posix(), metadata, path if path in assets else None

    # 包内带上与仓库相同的授权文本。确定性 GUID 让重装时 Unity 仍识别同一个许可证资产。
    notice = f"Assets/{folder}/Revolution-LICENSE.txt"
    guid = uuid.uuid5(uuid.NAMESPACE_URL, f"https://github.com/Yokino337088/Revolution/{notice}").hex
    if (ROOT / "RevolutionFrameWork_Unity" / notice) in assets or guid.encode() in guids:
        raise ValueError(f"许可证资产和现有条目冲突：{notice}")
    yield guid, notice, f"fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n".encode(), ROOT / "LICENSE"


def write_unitypackage(destination, product):
    """以 Unity 可导入的 gzip/tar 布局保存原始资产，输出不依赖工作站时间。"""
    with destination.open("xb") as file, gzip.GzipFile(filename="", fileobj=file, mode="wb", mtime=0) as compressed:
        with tarfile.open(fileobj=compressed, mode="w|", format=tarfile.USTAR_FORMAT) as archive:
            for guid, path, meta, asset in unity_entries(product.unity):
                directory = tarfile.TarInfo(guid + "/")
                directory.type = tarfile.DIRTYPE
                directory.mode = 0o755
                archive.addfile(directory)
                for name, body in (("pathname", path.encode("utf-8")), ("asset.meta", meta)):
                    entry = tarfile.TarInfo(f"{guid}/{name}")
                    entry.size = len(body)
                    archive.addfile(entry, io.BytesIO(body))
                if asset is not None:
                    entry = tarfile.TarInfo(f"{guid}/asset")
                    entry.size = asset.stat().st_size
                    with asset.open("rb") as stream:
                        archive.addfile(entry, stream)


def write_zip(destination, files, relative_to):
    """写入可重跑的安装目录。只从显式文件集合读取数据并保留启动脚本的运行权限。"""
    with ZipFile(destination, "x", ZIP_DEFLATED, compresslevel=4) as archive:
        for file in sorted(set(files)):
            if not file.is_file() or file.is_symlink():
                raise ValueError(f"归档路径不是普通文件：{file.name}")
            entry = ZipInfo(file.relative_to(relative_to).as_posix())
            entry.compress_type = ZIP_DEFLATED
            entry.external_attr = (file.stat().st_mode & 0xFFFF) << 16
            with file.open("rb") as data, archive.open(entry, "w", force_zip64=True) as target:
                shutil.copyfileobj(data, target)


def pack(product, output, binary):
    """按工作流指定的唯一产品打包。桌面程序目录必须来自本次 dotnet publish。"""
    output.mkdir(parents=True, exist_ok=True)
    destination = output / product.name
    if product.unity:
        write_unitypackage(destination, product)
    elif product.exe:
        if binary is None or not (binary / product.exe).is_file():
            raise ValueError(f"未找到本次发布的主程序：{product.exe}")
        shutil.copyfile(ROOT / "LICENSE", binary / "LICENSE.txt")
        write_zip(destination, (f for f in binary.rglob("*") if f.is_file()), binary)
    else:
        write_zip(destination, (*tracked(*product.sources), ROOT / "LICENSE"), ROOT)
    verify_artifact(destination, product, set())
    return destination


def digest(path):
    """计算文件实际 SHA-256，不把大体积二进制加载到内存。"""
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def verify_artifact(path, product, used_guids):
    """回读本轮归档，Unity 包同时查路径、GUID 和文件字节。"""
    if product.unity:
        with tarfile.open(path, "r:gz") as archive:
            entries = archive.getnames()
            members = set(entries)
            expected = set()
            for guid, pathname, meta, source in unity_entries(product.unity):
                if guid in used_guids:
                    raise ValueError(f"多个发行包共享 Unity GUID：{pathname}")
                used_guids.add(guid)
                expected.update((guid, f"{guid}/pathname", f"{guid}/asset.meta"))
                if (archive.extractfile(f"{guid}/pathname").read() != pathname.encode() or
                        archive.extractfile(f"{guid}/asset.meta").read() != meta):
                    raise ValueError(f"Unity 安装路径或 GUID 不符：{pathname}")
                if source is not None:
                    expected.add(f"{guid}/asset")
                    with archive.extractfile(f"{guid}/asset") as body:
                        if hashlib.file_digest(body, "sha256").hexdigest() != digest(source):
                            raise ValueError(f"Unity 包内容与本轮源码不符：{pathname}")
            if expected != members or len(entries) != len(members):
                raise ValueError(f"Unity 包存在额外或缺失条目：{path.name}")
    else:
        with ZipFile(path) as archive:
            required = ("AndroidManifest.xml", "classes.dex") if path.suffix == ".apk" else (
                (product.exe, "LICENSE.txt") if product.exe else ("LICENSE", *ZIP_ENTRIES[product.name]))
            if not set(required).issubset(archive.namelist()) or archive.testzip() is not None:
                raise ValueError(f"归档缺少入口或文件 CRC 有误：{path.name}")


def prepare(downloads, output, sha):
    """核对本轮每一份产物，生成独立的版本清单和下载摘要。"""
    if re.fullmatch(r"[a-f0-9]{40}", sha) is None:
        raise ValueError("需要本轮源码完整 SHA。")
    output.mkdir()
    guids = set()
    rows = []
    for key, product in PRODUCTS.items():
        source = downloads / f"revolution-release-{key}" / product.name
        if key == "android-apk":
            source = downloads / "Revolution-Android-Test-Companion" / "app-debug.apk"
        if not source.is_file() or not 0 < source.stat().st_size < 2 * 1024**3:
            raise ValueError(f"本轮缺少成品或文件超出 Release 限制：{product.name}")
        destination = output / product.name
        shutil.copyfile(source, destination)
        verify_artifact(destination, product, guids)
        rows.append({"name": product.name, "sha256": digest(destination), "sizeBytes": destination.stat().st_size})
    manifest = output / "release-manifest.json"
    manifest.write_text(json.dumps({"sourceCommit": sha, "products": rows}, indent=2) + "\n", encoding="utf-8")
    checksums = [f"{row['sha256']}  {row['name']}" for row in rows]
    checksums.append(f"{digest(manifest)}  {manifest.name}")
    (output / "SHA256SUMS.txt").write_text("\n".join(checksums) + "\n", encoding="utf-8")


def verify_remote(output, assets):
    """公开草稿前逐项比对 GitHub 已接收的附件名称、大小与 SHA-256。"""
    files = json.loads(assets.read_text(encoding="utf-8"))
    expected = {file.name: (file.stat().st_size, "sha256:" + digest(file)) for file in output.iterdir()}
    remote = {row["name"]: (row["size"], row["digest"]) for row in files if row["state"] == "uploaded"}
    if len(files) != len(expected) or remote != expected:
        raise ValueError("Release 附件清单或 SHA-256 与本轮成品不一致。")


def main():
    """为独立构建、整理成品及公开前复核提供命令行入口。"""
    parser = argparse.ArgumentParser(description=__doc__)
    command = parser.add_subparsers(dest="action", required=True)
    packing = command.add_parser("pack")
    packing.add_argument("product", choices=sorted(set(PRODUCTS) - {"android-apk"}))
    packing.add_argument("output", type=Path)
    packing.add_argument("--binary", type=Path)
    preparing = command.add_parser("prepare")
    preparing.add_argument("downloads", type=Path)
    preparing.add_argument("output", type=Path)
    checking = command.add_parser("verify-remote")
    checking.add_argument("output", type=Path)
    checking.add_argument("assets", type=Path)
    args = parser.parse_args()
    if args.action == "pack":
        print(pack(PRODUCTS[args.product], args.output, args.binary))
    elif args.action == "prepare":
        prepare(args.downloads, args.output, os.environ["GITHUB_SHA"])
    else:
        verify_remote(args.output, args.assets)


if __name__ == "__main__":
    main()
