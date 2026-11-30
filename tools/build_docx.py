#!/usr/bin/env python3
"""docs/baseline.md -> docs/script_baseline.docx

把结构化基线源渲染成一份带「标题 1 / 标题 2」样式的 Word 文档，
交给剧本作者在这份文件上续写。

规则：
  # 文本      -> 标题 1（场景）
  ## 文本     -> 标题 2（节点 ID）
  > 文本      -> Note 样式（开发备注，不进游戏）
  其余非空行  -> 正文段落（每行一段）
"""
from __future__ import annotations

import sys
from pathlib import Path

from docx import Document
from docx.enum.style import WD_STYLE_TYPE
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml.ns import qn
from docx.shared import Cm, Pt, RGBColor

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "docs" / "baseline.md"
DST = ROOT / "docs" / "script_baseline.docx"

CJK_FONT = "Microsoft YaHei"


def force_cjk(style, size: float, bold: bool = False, color=None):
    style.font.name = CJK_FONT
    style.font.size = Pt(size)
    style.font.bold = bold
    if color is not None:
        style.font.color.rgb = color
    rpr = style.element.get_or_add_rPr()
    rfonts = rpr.get_or_add_rFonts()
    rfonts.set(qn("w:ascii"), CJK_FONT)
    rfonts.set(qn("w:hAnsi"), CJK_FONT)
    rfonts.set(qn("w:eastAsia"), CJK_FONT)


def build() -> None:
    if not SRC.exists():
        raise SystemExit(f"找不到基线源：{SRC}")

    doc = Document()

    # 页面
    sec = doc.sections[0]
    sec.page_width = Cm(21.0)
    sec.page_height = Cm(29.7)
    sec.top_margin = Cm(2.5)
    sec.bottom_margin = Cm(2.5)
    sec.left_margin = Cm(3.0)
    sec.right_margin = Cm(3.0)

    styles = doc.styles
    force_cjk(styles["Normal"], 11)
    styles["Normal"].paragraph_format.line_spacing = 1.5
    styles["Normal"].paragraph_format.space_after = Pt(6)

    force_cjk(styles["Heading 1"], 20, bold=True, color=RGBColor(0x1F, 0x3A, 0x5F))
    styles["Heading 1"].paragraph_format.space_before = Pt(24)
    styles["Heading 1"].paragraph_format.space_after = Pt(12)

    force_cjk(styles["Heading 2"], 13, bold=True, color=RGBColor(0x33, 0x33, 0x33))
    styles["Heading 2"].paragraph_format.space_before = Pt(16)
    styles["Heading 2"].paragraph_format.space_after = Pt(8)

    note = styles.add_style("Note", WD_STYLE_TYPE.PARAGRAPH)
    note.base_style = styles["Normal"]
    force_cjk(note, 9, color=RGBColor(0x88, 0x88, 0x88))
    note.font.italic = True

    counts = {"h1": 0, "h2": 0, "note": 0, "body": 0}

    for raw in SRC.read_text(encoding="utf-8").splitlines():
        line = raw.rstrip()
        stripped = line.strip()
        if not stripped:
            continue

        if stripped.startswith("## "):
            doc.add_paragraph(stripped[3:].strip(), style="Heading 2")
            counts["h2"] += 1
        elif stripped.startswith("# "):
            doc.add_paragraph(stripped[2:].strip(), style="Heading 1")
            counts["h1"] += 1
        elif stripped.startswith("> "):
            doc.add_paragraph(stripped[2:].strip(), style="Note")
            counts["note"] += 1
        else:
            p = doc.add_paragraph(stripped)
            if stripped == "[翻页]":
                p.alignment = WD_ALIGN_PARAGRAPH.CENTER
                p.runs[0].font.bold = True
                p.runs[0].font.color.rgb = RGBColor(0xB0, 0xB0, 0xB0)
            counts["body"] += 1

    doc.save(DST)
    print(f"[ok] {DST}")
    print(
        f"     标题1={counts['h1']}  标题2={counts['h2']}  "
        f"备注={counts['note']}  正文段={counts['body']}"
    )


if __name__ == "__main__":
    try:
        build()
    except Exception as exc:  # noqa: BLE001
        print(f"[fail] {exc}", file=sys.stderr)
        raise SystemExit(1) from exc
