#!/usr/bin/env python3
"""穷举所有分支组合，检查计分模型是否健康。

读 runtime/game_data.json，对每个分支点取 4 个选项做笛卡尔积（4^8 = 65536 条路径），
统计类型码分布、每个字母的可达区间、每对的胜负是否被固定。

用法：python3 tools/analyze.py [--csv out.csv]
"""
from __future__ import annotations

import argparse
import csv
import itertools
import json
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "runtime" / "game_data.json"


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--csv", default="")
    args = ap.parse_args()

    data = json.loads(DATA.read_text(encoding="utf-8"))
    pairs = data["dims"]["pairs"]
    letters = list(data["dims"]["letters"].keys())

    branch_nodes = [(nid, n["choices"]) for nid, n in data["nodes"].items() if n["choices"]]
    if not branch_nodes:
        print("[fail] 没有分支点", file=sys.stderr)
        return 1

    print(f"分支点 {len(branch_nodes)} 个，选项数 {[len(c) for _, c in branch_nodes]}")
    total_paths = 1
    for _, c in branch_nodes:
        total_paths *= len(c)
    print(f"路径总数 {total_paths}\n")

    type_counter: Counter[str] = Counter()
    letter_min = {L: 10**9 for L in letters}
    letter_max = {L: -(10**9) for L in letters}
    pair_win: Counter[str] = Counter()

    for combo in itertools.product(*[c for _, c in branch_nodes]):
        score = {L: 0 for L in letters}
        for choice in combo:
            for eff in choice["effects"]:
                L, rest = eff[0], eff[1:]
                score[L] = score.get(L, 0) + int(rest)

        code = []
        for p in pairs:
            a, b = score[p["a"]], score[p["b"]]
            win = p["tie_break"] if a == b else (p["a"] if a > b else p["b"])
            code.append(win)
            pair_win[f'{p["id"]}:{win}'] += 1
        type_counter["".join(code)] += 1

        for L in letters:
            letter_min[L] = min(letter_min[L], score[L])
            letter_max[L] = max(letter_max[L], score[L])

    print("字母可达区间：")
    print(f"  {'字母':<4}{'最小':>5}{'最大':>5}{'跨度':>6}")
    for L in letters:
        print(f"  {L:<4}{letter_min[L]:>5}{letter_max[L]:>5}{letter_max[L] - letter_min[L]:>6}")

    print("\n每对胜负分布（某一侧 100% = 该维度被固定，等于废掉）：")
    for p in pairs:
        a = pair_win[f'{p["id"]}:{p["a"]}']
        b = pair_win[f'{p["id"]}:{p["b"]}']
        na = a / total_paths * 100
        nb = b / total_paths * 100
        flag = "  ← 固定" if na < 0.5 or nb < 0.5 else ("  ← 偏斜" if min(na, nb) < 15 else "")
        print(f"  {p['id']}  {p['a']} {na:6.1f}%   {p['b']} {nb:6.1f}%{flag}")

    print(f"\n类型码分布（共 {len(type_counter)} 种）：")
    for code, cnt in type_counter.most_common():
        print(f"  {code}  {cnt:6d}  {cnt / total_paths * 100:5.2f}%")

    if args.csv:
        with open(args.csv, "w", encoding="utf-8-sig", newline="") as fh:
            w = csv.writer(fh)
            w.writerow(["type", "count", "pct"])
            for code, cnt in type_counter.most_common():
                w.writerow([code, cnt, round(cnt / total_paths * 100, 2)])
        print(f"\n[ok] 已写出 {args.csv}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
