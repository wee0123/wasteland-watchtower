#!/usr/bin/env python3
"""docs/script_baseline.docx + data/*.csv + data/dims.json -> runtime/game_data.json

严格模式：任何错误都中止构建并列出全部问题，绝不静默跳过。
"""
from __future__ import annotations

import csv
import json
import re
import sys
from datetime import datetime
from pathlib import Path

from docx import Document

ROOT = Path(__file__).resolve().parent.parent
DOCX = ROOT / "docs" / "script_baseline.docx"
DATA = ROOT / "data"
OUT = ROOT / "runtime" / "game_data.json"

RE_CHOICE = re.compile(r"^([A-D])[.．]\s*(.+)$")
RE_TOKEN = re.compile(r"\[([^\[\]]+)\]")
RE_EFFECT = re.compile(r"^([A-Z])\s*([+-])\s*(\d+)$")

errors: list[str] = []
warnings: list[str] = []


def err(code: str, msg: str) -> None:
    errors.append(f"{code} {msg}")


def warn(code: str, msg: str) -> None:
    warnings.append(f"{code} {msg}")


def read_csv(name: str) -> list[dict]:
    path = DATA / name
    if not path.exists():
        err("E0", f"缺少文件 {path}")
        return []
    with path.open(encoding="utf-8-sig", newline="") as fh:
        return [{k: (v or "").strip() for k, v in row.items()} for row in csv.DictReader(fh)]


def parse_docx() -> dict[str, dict]:
    """返回 {node_id: node}，同时收集场景顺序。"""
    doc = Document(DOCX)
    nodes: dict[str, dict] = {}
    scene_ids: list[str] = []

    cur_scene: str | None = None
    cur_node: str | None = None
    page: list[str] = []
    pages: list[list[str]] = []

    def flush_page() -> None:
        nonlocal page
        if page:
            pages.append(page)
            page = []

    def flush_node() -> None:
        nonlocal pages, cur_node
        flush_page()
        if cur_node is None:
            return
        n = nodes[cur_node]
        if pages:
            n["pages"] = pages
        pages = []

    for idx, p in enumerate(doc.paragraphs):
        text = p.text.strip()
        style = p.style.name if p.style is not None else "Normal"

        if style == "Note":
            continue

        if style == "Heading 1":
            flush_node()
            cur_node = None
            parts = text.split(None, 1)
            cur_scene = parts[0]
            scene_ids.append(cur_scene)
            continue

        if style == "Heading 2":
            flush_node()
            cur_node = text
            if cur_node in nodes:
                err("E2", f"节点 ID 重复：{cur_node}")
            pages = []
            nodes[cur_node] = {
                "scene": cur_scene or "",
                "pages": [],
                "choices": [],
                "effects": [],
                "flags": [],
                "goto": "",
                "end": False,
            }
            continue

        if not text:
            continue

        if cur_node is None:
            err("E1", f"第 {idx + 1} 段不属于任何节点（样式={style}）：「{text[:20]}」")
            continue

        node = nodes[cur_node]

        # 选项行
        m = RE_CHOICE.match(text)
        if m:
            letter, body = m.group(1), m.group(2)
            effects, flags, goto, end, clean = split_tokens(body, f"{cur_node} 选项 {letter}")
            if any(c["letter"] == letter for c in node["choices"]):
                warn("W12", f"{cur_node} 的选项 {letter} 重复出现")
            node["choices"].append(
                {
                    "letter": letter,
                    "text": clean,
                    "effects": effects,
                    "flags": flags,
                    "goto": goto,
                    "end": end,
                }
            )
            continue

        # 正文 / 指令行
        effects, flags, goto, end, clean = split_tokens(text, cur_node)
        if clean == "" and (effects or flags or goto or end):
            # 纯指令行：作用在节点上
            node["effects"] += effects
            node["flags"] += flags
            node["goto"] = goto or node["goto"]
            node["end"] = node["end"] or end
            continue
        if end:
            node["end"] = True
        if goto:
            node["goto"] = goto
        page.append(clean)

    flush_node()
    return {"nodes": nodes, "scenes": scene_ids}


def split_tokens(text: str, where: str) -> tuple[list[str], list[str], str, bool, str]:
    """把 [S+2] [set:x] [转场:Y] [结束] [翻页] 从文本里剥出来。"""
    effects: list[str] = []
    flags: list[str] = []
    goto = ""
    end = False
    pagemark = False

    for raw in RE_TOKEN.findall(text):
        tok = raw.strip()
        if tok == "翻页":
            pagemark = True
            continue
        if tok == "结束":
            end = True
            continue
        if tok.startswith("set:"):
            name = tok[4:].strip()
            if not name:
                err("E13", f"{where}：set 指令缺少名字")
            flags.append(name)
            continue
        if tok.startswith("转场:"):
            goto = tok[3:].strip()
            continue
        m = RE_EFFECT.match(tok)
        if m:
            letter, sign, value = m.group(1), m.group(2), int(m.group(3))
            effects.append(f"{letter}{sign}{value}")
            continue
        err("E14", f"{where}：无法识别的指令 [{tok}]")

    clean = RE_TOKEN.sub("", text).strip()
    if pagemark:
        clean = f"{clean}\x00PAGE" if clean else "\x00PAGE"
    return effects, flags, goto, end, clean


def main() -> int:
    if not DOCX.exists():
        print(f"[fail] 找不到 {DOCX}，先跑 tools/build_docx.py", file=sys.stderr)
        return 1

    dims = json.loads((DATA / "dims.json").read_text(encoding="utf-8"))
    letters = set(dims["letters"].keys())
    pairs = dims["pairs"]

    scenes = read_csv("scenes.csv")
    hotspots = read_csv("hotspots.csv")
    endings = read_csv("endings.csv")

    parsed = parse_docx()
    nodes: dict[str, dict] = parsed["nodes"]
    doc_scenes: list[str] = parsed["scenes"]

    # ---- E4 场景一致性 ----
    csv_scene_ids = {s["id"] for s in scenes}
    for sid in csv_scene_ids:
        if sid not in doc_scenes:
            err("E4", f"scenes.csv 的场景 {sid} 在文档中没有对应的标题 1")
    for sid in doc_scenes:
        if sid not in csv_scene_ids:
            err("E4", f"文档的标题 1「{sid}」不在 scenes.csv 里")

    # ---- 拆分分页标记 ----
    for nid, node in nodes.items():
        new_pages: list[list[str]] = []
        for pg in node["pages"]:
            buf: list[str] = []
            for line in pg:
                if line.endswith("\x00PAGE"):
                    head = line[: -len("\x00PAGE")]
                    if head:
                        buf.append(head)
                    if buf:
                        new_pages.append(buf)
                        buf = []
                else:
                    buf.append(line)
            if buf:
                new_pages.append(buf)
        node["pages"] = new_pages

    # ---- E5 效果字母 ----
    for nid, node in nodes.items():
        for eff in node["effects"]:
            if eff[0] not in letters:
                err("E5", f"{nid}：效果 {eff} 的字母不在 dims.json")
        for c in node["choices"]:
            for eff in c["effects"]:
                if eff[0] not in letters:
                    err("E5", f"{nid} 选项 {c['letter']}：效果 {eff} 的字母不在 dims.json")

    # ---- 收集 flag 全集 ----
    all_flags: set[str] = set()
    for node in nodes.values():
        all_flags.update(node["flags"])
        for c in node["choices"]:
            all_flags.update(c["flags"])

    # ---- 引用完整性 ----
    referenced: set[str] = set()

    for h in hotspots:
        nid = h.get("node_id", "")
        if nid:
            referenced.add(nid)
            if nid not in nodes:
                err("E3", f"热点 {h['id']} 引用的节点 {nid} 不存在")
        if h.get("type") == "exit":
            target = h.get("target_scene", "")
            if not target:
                err("E15", f"出口热点 {h['id']} 缺少 target_scene")
            elif target not in csv_scene_ids:
                err("E3", f"出口热点 {h['id']} 指向的场景 {target} 不存在")
        elif h.get("type") not in ("hotspot", "exit"):
            err("E15", f"热点 {h['id']} 的 type 非法：{h.get('type')}")
        vif = h.get("visible_if", "")
        if vif:
            check_condition(vif, all_flags, letters, f"热点 {h['id']} 的 visible_if")

    for s in scenes:
        en = s.get("entry_node", "")
        if en:
            referenced.add(en)
            if en not in nodes:
                err("E3", f"场景 {s['id']} 的 entry_node {en} 不存在")

    seen_priority: set[int] = set()
    for e in endings:
        nid = e.get("node_id", "")
        if not nid or nid not in nodes:
            err("E3", f"结局 {e.get('id')} 引用的节点 {nid} 不存在")
        referenced.add(nid)
        p = e.get("priority", "")
        if p.isdigit():
            if int(p) in seen_priority:
                warn("E8", f"结局 {e.get('id')} 的 priority={p} 与其他结局重复")
            seen_priority.add(int(p))
        else:
            err("E16", f"结局 {e.get('id')} 的 priority 不是整数")
        types = e.get("types", "")
        for t in [x.strip() for x in types.split(",") if x.strip()]:
            if len(t) != len(pairs):
                err("E17", f"结局 {e.get('id')} 的类型码 {t} 长度应为 {len(pairs)}")
        cond = e.get("condition", "")
        if cond:
            check_condition(cond, all_flags, letters, f"结局 {e.get('id')} 的 condition")

    for nid, node in nodes.items():
        if node["goto"] and node["goto"] not in nodes and node["goto"] not in csv_scene_ids:
            err("E3", f"{nid} 的转场目标 {node['goto']} 既不是节点也不是场景")
        for c in node["choices"]:
            if c["goto"] and c["goto"] not in nodes and c["goto"] not in csv_scene_ids:
                err("E3", f"{nid} 选项 {c['letter']} 的转场目标 {c['goto']} 既不是节点也不是场景")

    # ---- E7 同一节点被多个热点引用 ----
    node_owner: dict[str, str] = {}
    for h in hotspots:
        nid = h.get("node_id", "")
        if not nid:
            continue
        if nid in node_owner:
            err("E7", f"节点 {nid} 同时被热点 {node_owner[nid]} 和 {h['id']} 引用（会重复加分）")
        else:
            node_owner[nid] = h["id"]

    # ---- E9 互斥组 ----
    groups: dict[str, list[str]] = {}
    for h in hotspots:
        g = h.get("exclusive_group", "")
        if g:
            groups.setdefault(g, []).append(h["id"])
    for g, members in groups.items():
        if len(members) < 2:
            warn("E9", f"互斥组 {g} 只有 1 个成员：{members[0]}")

    # ---- E10 场景无热点 ----
    by_scene: dict[str, int] = {}
    for h in hotspots:
        by_scene[h["scene_id"]] = by_scene.get(h["scene_id"], 0) + 1
    for s in scenes:
        if by_scene.get(s["id"], 0) == 0:
            warn("E10", f"场景 {s['id']} 没有任何热点（靠 entry_node 或结局驱动）")

    # ---- E11 孤儿节点 ----
    for nid in nodes:
        if nid not in referenced:
            warn("E11", f"节点 {nid} 没有被任何热点 / 场景入口 / 结局引用")

    # ---- 输出 ----
    out = {
        "meta": {
            "built_at": datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
            "source": str(DOCX.relative_to(ROOT)).replace("\\", "/"),
        },
        "dims": dims,
        "scenes": [
            {
                "id": s["id"],
                "name": s["name"],
                "bg": s.get("bg", ""),
                "initial_visible": s.get("initial_visible", "false").lower() == "true",
                "sort": int(s["sort"]) if s.get("sort", "").isdigit() else 0,
                "entry_node": s.get("entry_node", ""),
            }
            for s in scenes
        ],
        "hotspots": [
            {
                "id": h["id"],
                "scene_id": h["scene_id"],
                "node_id": h.get("node_id", ""),
                "x": float(h.get("x") or 0),
                "y": float(h.get("y") or 0),
                "w": float(h.get("w") or 0),
                "h": float(h.get("h") or 0),
                "exclusive_group": h.get("exclusive_group", ""),
                "visible_if": h.get("visible_if", ""),
                "type": h.get("type", "hotspot"),
                "target_scene": h.get("target_scene", ""),
                "label": h.get("label", ""),
            }
            for h in hotspots
        ],
        "endings": [
            {
                "id": e["id"],
                "priority": int(e["priority"]) if e.get("priority", "").isdigit() else 999,
                "types": [t.strip() for t in e.get("types", "").split(",") if t.strip()],
                "condition": e.get("condition", ""),
                "node_id": e["node_id"],
                "title": e.get("title", ""),
            }
            for e in endings
        ],
        "nodes": nodes,
    }

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")

    print(f"[ok] {OUT.relative_to(ROOT)}")
    print(
        f"     场景={len(out['scenes'])} 热点={len(out['hotspots'])} "
        f"节点={len(nodes)} 结局={len(out['endings'])} 分支点="
        f"{sum(1 for n in nodes.values() if n['choices'])}"
    )
    if warnings:
        print(f"\n警告 {len(warnings)} 条：")
        for w in warnings:
            print("  " + w)
    if errors:
        print(f"\n错误 {len(errors)} 条（构建产物已写出，但不可用）：", file=sys.stderr)
        for e in errors:
            print("  " + e, file=sys.stderr)
        return 1
    print("\n校验通过。")
    return 0


def check_condition(expr: str, flags: set[str], letters: set[str], where: str) -> None:
    """极简表达式：原子 = flag | !flag | 字母 比较符 数字，用 且/或 连接，不支持括号。"""
    body = expr.replace("且", "|").replace("或", "|")
    for atom in [a.strip() for a in body.split("|") if a.strip()]:
        if atom.startswith("!"):
            name = atom[1:].strip()
            if name not in flags:
                err("E6", f"{where}：引用了未定义的状态标记 {name}")
            continue
        m = re.match(r"^([A-Z])\s*(>=|<=|==|>|<)\s*(-?\d+)$", atom)
        if m:
            if m.group(1) not in letters:
                err("E6", f"{where}：字母 {m.group(1)} 未定义")
            continue
        if atom in flags:
            continue
        err("E6", f"{where}：无法解析的原子「{atom}」")


if __name__ == "__main__":
    raise SystemExit(main())
