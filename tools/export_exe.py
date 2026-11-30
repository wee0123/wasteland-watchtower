#!/usr/bin/env python3
"""一键导出 Windows exe。

前提：%APPDATA%/Godot/export_templates/<版本>/ 下要有对应的模板文件。
本机网络下整包 tpz 下不动，用 fetch_template.py 只取需要的条目。

用法：
    python3 tools/export_exe.py            # release
    python3 tools/export_exe.py --debug    # debug
"""
from __future__ import annotations

import argparse
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
GODOT = Path(r"C:/Users/wee/Godot/Godot_v4.7.2-stable_mono_win64/"
             r"Godot_v4.7.2-stable_mono_win64_console.exe")
TEMPLATE_DIR = Path(os.environ["APPDATA"]) / "Godot" / "export_templates" / "4.7.2.stable.mono"
TEMPLATE_FILES = ["windows_release_x86_64.exe", "windows_release_x86_64_console.exe", "version.txt"]
BUILD = ROOT / "build"
EXE = BUILD / "WatchTower.exe"


def fail(msg: str) -> int:
    print(f"[fail] {msg}", file=sys.stderr)
    return 1


def check_templates() -> list[str]:
    missing = [f for f in TEMPLATE_FILES if not (TEMPLATE_DIR / f).exists()]
    return missing


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--debug", action="store_true")
    args = ap.parse_args()

    if not GODOT.exists():
        return fail(f"找不到引擎：{GODOT}")

    missing = check_templates()
    if missing:
        return fail(
            f"导出模板缺失：{', '.join(missing)}\n"
            f"        目录 {TEMPLATE_DIR}\n"
            f"        整包 1.2GB 在本机网络下不现实，用：\n"
            f"        python3 tools/fetch_template.py"
        )
    print(f"[ok] 模板齐全：{TEMPLATE_DIR}")

    # v3 引擎的剧情数据在 data/chapters/ 与 data/items.json，由 export_filter 打进 pck；
    # 这里只检查它们在不在，避免导出一个跑不起来的包。
    chapters = ROOT / "data" / "chapters"
    if not chapters.exists() or not any(chapters.glob("*.json")):
        return fail(f"找不到章节数据：{chapters}")
    if not (ROOT / "data" / "items.json").exists():
        return fail("找不到 data/items.json（全局物品表）")
    print(f"[ok] 章节数据：{[p.name for p in sorted(chapters.glob('*.json'))]}")

    BUILD.mkdir(exist_ok=True)
    preset = "Windows Desktop"
    mode = "--export-debug" if args.debug else "--export-release"
    cmd = [str(GODOT), "--headless", "--path", str(ROOT), mode, preset, str(EXE)]

    print(f"[run] {Path(cmd[0]).name} {mode} \"{preset}\" {EXE.name}")
    proc = subprocess.run(cmd, capture_output=True, text=True)
    out = (proc.stdout or "") + (proc.stderr or "")
    for line in out.splitlines():
        if any(k in line for k in ("ERROR", "error:", "WARNING", "Savepack", "export")):
            print("   " + line.strip())

    if proc.returncode != 0 or not EXE.exists():
        print(out[-3000:], file=sys.stderr)
        return fail(f"导出失败，退出码 {proc.returncode}")

    print(f"[ok] {EXE}  {EXE.stat().st_size / 1048576:.1f}MB")

    # .NET 导出会把托管程序集和 .NET 运行时放在 data_<项目名>_windows_x86_64/ 里
    total = EXE.stat().st_size
    data_dirs = sorted(BUILD.glob("data_*_windows_x86_64"))
    for data_dir in data_dirs:
        files = sorted(p for p in data_dir.rglob("*") if p.is_file())
        size = sum(p.stat().st_size for p in files)
        total += size
        print(f"[ok] {data_dir.name}/  {len(files)} 个文件  {size / 1048576:.1f}MB")
        runtime = [p.name for p in files if p.name.lower() in
                   ("hostfxr.dll", "coreclr.dll", "clrjit.dll", "mscorlib.dll")]
        print(f"     .NET 运行时随包：{'是' if runtime else '否'}  {', '.join(sorted(runtime))}")
    pck = BUILD / "WatchTower.pck"
    if pck.exists():
        total += pck.stat().st_size
        print(f"[ok] {pck.name}  {pck.stat().st_size / 1024:.0f}KB")
    print(f"[sum] 整个 build/ 约 {total / 1048576:.1f}MB")
    print("[next] 分发时把 WatchTower.exe + WatchTower.pck + data_shouwang_windows_x86_64/ 一起打包")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
