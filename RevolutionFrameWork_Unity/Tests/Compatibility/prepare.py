"""从框架源码创建一个隔离的 Unity 导入宿主。不读取 Demo、项目资源或本机编辑器配置。"""

import argparse
import json
from pathlib import Path
import shutil


# 每个发行包各有正式包名，在 UPM 验收中按嵌入包安装。
PACKAGES = {
    "Revolution": "com.yokino.revolution",
    "Revolution.Gal": "com.revolution.gal",
    "Revolution.HotUpdate": "com.revolution.hotupdate",
    "Revolution.RevAsset": "com.revolution.revasset",
    "Revolution.ShowTime": "com.revolution.showtime",
}
# 这些 Unity 内置模块用于编译框架能力；宿主无需复制原来示例工程的第三方包。
MODULES = ("animation", "assetbundle", "audio", "director", "imageconversion", "imgui", "jsonserialize",
           "particlesystem", "physics", "physics2d", "screencapture", "ui", "uielements", "unitywebrequest",
           "unitywebrequestassetbundle", "unitywebrequestaudio", "unitywebrequesttexture")


def prepare(target, version, mode, input_backend):
    """写入新工程和验证入口。已存在的目标直接拒绝，以免把夹具混进开发工程。"""
    source = Path(__file__).resolve().parents[2] / "Assets"
    target.mkdir()
    assets = target / "Assets"
    packages = target / "Packages"
    settings = target / "ProjectSettings"
    for directory in (assets, packages, settings):
        directory.mkdir()
    dependencies = {f"com.unity.modules.{module}": "1.0.0" for module in MODULES}
    if mode == "assets":
        dependencies["com.unity.ugui"] = "1.0.0"
    if input_backend == "new":
        dependencies["com.unity.inputsystem"] = "1.7.0"
    (packages / "manifest.json").write_text(json.dumps({"dependencies": dependencies}, indent=2) + "\n", encoding="utf-8")
    (settings / "ProjectVersion.txt").write_text(f"m_EditorVersion: {version}\n", encoding="utf-8")
    (settings / "ProjectSettings.asset").write_text(
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!129 &1\nPlayerSettings:\n"
        f"  activeInputHandler: {int(input_backend == 'new')}\n", encoding="utf-8")
    for folder, package in PACKAGES.items():
        destination = packages / package if mode == "upm" else assets / folder
        shutil.copytree(source / folder, destination, ignore=shutil.ignore_patterns("Tests", "Tests.meta"))
    editor = assets / "Editor"
    editor.mkdir()
    shutil.copyfile(Path(__file__).with_name("RevCompatibilityProbe.cs"), editor / "RevCompatibilityProbe.cs")


def main():
    """接收经过矩阵固定的版本和安装方式，创建独立导入工程。"""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("target", type=Path)
    parser.add_argument("version")
    parser.add_argument("mode", choices=("assets", "upm"))
    parser.add_argument("input_backend", choices=("legacy", "new"))
    args = parser.parse_args()
    prepare(args.target, args.version, args.mode, args.input_backend)


if __name__ == "__main__":
    main()
