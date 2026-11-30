#!/usr/bin/env python3
"""从 Godot 官方 mono_export_templates.tpz 里按字节区间取出指定条目。

整包 1.2GB，本机网络（沙箱代理）单连接 ~29kB/s 且会周期性断连，所以：
- 只取需要的 entry（windows_release_x86_64.exe 等）
- 切成 1MB 小片并发拉，每片单独落盘
- 已存在且大小正确的片直接跳过 —— 断了重跑能接着下
- 全部到齐后 raw-inflate，并用 zip 中央目录里的 CRC32 校验
"""
from __future__ import annotations

import concurrent.futures as cf
import shutil
import struct
import subprocess
import sys
import time
import zlib
from pathlib import Path

URL = ("https://github.com/godotengine/godot/releases/download/"
       "4.7.2-stable/Godot_v4.7.2-stable_mono_export_templates.tpz")

WANT = [
    "templates/windows_release_x86_64.exe",
    "templates/windows_release_x86_64_console.exe",
    "templates/version.txt",
]

DEST = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(
    r"C:/Users/wee/AppData/Roaming/Godot/export_templates/4.7.2.stable.mono")

PIECE = 1024 * 1024
WORKERS = 10
PER_PIECE_RETRY = 5


def fetch(start: int, end: int, target: Path) -> None:
    """拉一个区间到 target；已有完整文件则跳过。"""
    want = end - start + 1
    if target.exists() and target.stat().st_size == want:
        return

    last = None
    for attempt in range(PER_PIECE_RETRY):
        try:
            proc = subprocess.run(
                ["curl", "-s", "-L", "--max-time", "120",
                 "-r", f"{start}-{end}", "-o", str(target), URL],
                capture_output=True, text=True)
            if proc.returncode != 0:
                raise IOError(f"curl {proc.returncode}")
            if target.stat().st_size != want:
                raise IOError(f"短读 {target.stat().st_size}/{want}")
            return
        except Exception as exc:  # noqa: BLE001
            last = exc
            time.sleep(1.0 + attempt)
    raise RuntimeError(f"{start}-{end} 失败：{last}")


def piece_ranges(size: int) -> list[tuple[int, int]]:
    out = []
    off = 0
    while off < size:
        out.append((off, min(off + PIECE, size) - 1))
        off += PIECE
    return out


def read_cd() -> dict[str, dict]:
    total = 1202598411
    tail_tmp = DEST / ".tail.bin"
    fetch(total - 200000, total - 1, tail_tmp)
    tail = tail_tmp.read_bytes()
    i = tail.rfind(b"PK\x05\x06")
    if i < 0:
        raise RuntimeError("找不到 EOCD")
    cd_size, cd_off = struct.unpack("<II", tail[i + 12:i + 20])
    cd_tmp = DEST / ".cd.bin"
    fetch(cd_off, cd_off + cd_size - 1, cd_tmp)
    cd = cd_tmp.read_bytes()

    p, out = 0, {}
    while p < len(cd) - 4 and cd[p:p + 4] == b"PK\x01\x02":
        f = struct.unpack("<HHHHHHIIIHHHHHII", cd[p + 4:p + 46])
        nlen, elen, clen = f[9], f[10], f[11]
        name = cd[p + 46:p + 46 + nlen].decode("utf-8", "replace")
        out[name] = {"name": name, "method": f[3], "crc": f[6],
                     "csize": f[7], "usize": f[8], "off": f[15]}
        p += 46 + nlen + elen + clen
    tail_tmp.unlink(missing_ok=True)
    cd_tmp.unlink(missing_ok=True)
    return out


def data_offset(entry: dict) -> int:
    head = DEST / ".head.bin"
    fetch(entry["off"], entry["off"] + 511, head)
    hb = head.read_bytes()
    head.unlink(missing_ok=True)
    if hb[:4] != b"PK\x03\x04":
        raise RuntimeError(f"本地头损坏：{entry['name']}")
    nlen, elen = struct.unpack("<HH", hb[26:30])
    return entry["off"] + 30 + nlen + elen


def grab(entry: dict) -> bytes:
    start = data_offset(entry)
    size = entry["csize"]
    parts_dir = DEST / f".parts_{Path(entry['name']).name}"
    parts_dir.mkdir(parents=True, exist_ok=True)

    ranges = piece_ranges(size)
    todo = []
    for idx, (a, b) in enumerate(ranges):
        f = parts_dir / f"{idx:04d}.bin"
        if not (f.exists() and f.stat().st_size == b - a + 1):
            todo.append((start + a, start + b, f))

    have = len(ranges) - len(todo)
    print(f"  {entry['name']}: {size/1048576:.1f}MB / {len(ranges)} 片，"
          f"已有 {have} 片，待下 {len(todo)} 片")

    if todo:
        t0 = time.time()
        done = 0
        with cf.ThreadPoolExecutor(max_workers=WORKERS) as pool:
            futures = {pool.submit(fetch, a, b, f): (a, b) for a, b, f in todo}
            for fut in cf.as_completed(futures):
                fut.result()
                done += 1
                if done % 4 == 0 or done == len(todo):
                    el = time.time() - t0
                    print(f"    {done}/{len(todo)} 片  {el:.0f}s  "
                          f"~{done*PIECE/1048576/max(el,1)*1000:.0f} kB/s")
        print(f"  下载完成 {time.time()-t0:.0f}s")

    blob = b"".join((parts_dir / f"{i:04d}.bin").read_bytes() for i in range(len(ranges)))
    if len(blob) != size:
        raise RuntimeError(f"拼装长度 {len(blob)} != {size}")

    data = blob if entry["method"] == 0 else zlib.decompress(blob, -15)
    crc = zlib.crc32(data) & 0xFFFFFFFF
    if len(data) != entry["usize"] or crc != entry["crc"]:
        print(f"  ! 校验失败 len={len(data)}/{entry['usize']} "
              f"crc={crc:08x}/{entry['crc']:08x}，清片重来")
        shutil.rmtree(parts_dir, ignore_errors=True)
        raise RuntimeError("CRC 不匹配，已清掉分片，重跑即可重新下载")

    print(f"  CRC 通过：{len(data)/1048576:.1f}MB 解压")
    shutil.rmtree(parts_dir, ignore_errors=True)
    return data


def main() -> int:
    DEST.mkdir(parents=True, exist_ok=True)
    print(f"目标目录 {DEST}")
    for stale in DEST.glob(".chunk_*.bin"):
        stale.unlink(missing_ok=True)

    entries = read_cd()
    print(f"包内条目 {len(entries)}")

    ok = True
    for name in WANT:
        entry = entries.get(name)
        if entry is None:
            print(f"[skip] 包内没有 {name}", file=sys.stderr)
            continue
        try:
            data = grab(entry)
        except Exception as exc:  # noqa: BLE001
            print(f"[fail] {name}: {exc}", file=sys.stderr)
            ok = False
            continue
        target = DEST / Path(name).name
        target.write_bytes(data)
        print(f"[ok] {target.name}  {len(data)/1048576:.1f}MB")
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
