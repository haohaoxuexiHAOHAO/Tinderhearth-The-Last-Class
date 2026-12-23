"""写寒冷、诅咒、露出破绽换色的那张对照表：data/config/status_recolor.json。

用法（代码仓根目录）：
    python tools/status_recolor.py           补上色板里还没有那一行的颜色与行里还没写的那一格，已写的一个字不动
    python tools/status_recolor.py --check   只看缺几行、几格，有没有写了色板里没有的名字，什么都不写

起步那一格怎么配：寒冷配到冷色那几条（ice、snow，暗的那一头借 night 1–3）里明暗最近的一档，诅咒配到紫色那几条
（plum、lavender）里明暗最近的一档，露出破绽配到灰的那一条（ash）里明暗最近的一档；描边（outline）那两档不换，
轮廓照旧。明暗照 0.299R + 0.587G + 0.114B 算。作者看了哪格不顺眼直接改那一格；色板加了颜色重跑一次，只补新的。
规则在工作区根 desc/战斗规则.md 的「状态在身上的样子」，代码那一侧在 rules/UI/StatusRecolor.cs。
"""

from __future__ import annotations

import argparse
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import palettelib  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parent.parent
TABLE = ROOT / "data" / "config" / "status_recolor.json"
KEEP = {"outline"}

# 每一列配到哪几条色带里：（整条借的色带，另外单借的几项）。
COLUMNS = {
    "chill": (["ice", "snow"], ["night 1", "night 1.5", "night 2", "night 2.5", "night 3"]),
    "cursed": (["plum", "lavender"], []),
    "exposed": (["ash"], []),
}

NOTE = (
    "寒冷、诅咒、露出破绽让整个人换色的对照表：一个颜色一行，from 是原来的那一个，chill、cursed、exposed 是挂着寒冷、诅咒、"
    "露出破绽时换成的那一个，都写色板里那一项的名字。起步那一格由 tools/status_recolor.py 照明暗最近配，描边不换；"
    "看了哪格不顺眼直接改那一格，色板加了颜色重跑那个入口，只补新的。规则在工作区根 desc/战斗规则.md 的「状态在身上的样子」。"
)


def luma(rgb: tuple[int, int, int]) -> float:
    return 0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]


def ramp_of(name: str) -> str:
    return name.rsplit(" ", 1)[0]


def candidates(palette: dict[str, tuple[int, int, int]], spec: tuple[list[str], list[str]]) -> list[str]:
    ramps, extra = spec
    return [name for name in palette if ramp_of(name) in ramps or name in extra]


def nearest(rgb: tuple[int, int, int], names: list[str], palette: dict[str, tuple[int, int, int]]) -> str:
    target = luma(rgb)
    return min(names, key=lambda name: (abs(luma(palette[name]) - target), name))


def pick(name: str, column: str, palette: dict[str, tuple[int, int, int]], pools: dict[str, list[str]]) -> str:
    return name if ramp_of(name) in KEEP else nearest(palette[name], pools[column], palette)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true", help="只看，不写")
    args = parser.parse_args()

    palette = palettelib.read_palette()
    existing = json.loads(TABLE.read_text(encoding="utf-8")) if TABLE.exists() else {"//": NOTE, "rows": []}
    rows = existing.get("rows", [])
    keys = ["from", *COLUMNS]
    wrong = [
        f"第 {i + 1} 行「{row.get(key)}」"
        for i, row in enumerate(rows)
        for key in keys
        if row.get(key) is not None and row.get(key) not in palette
    ]
    blank = sum(1 for row in rows for key in COLUMNS if row.get(key) is None)
    have = {row.get("from") for row in rows}
    missing = [name for name in palette if name not in have]

    if args.check:
        print(f"[对照表] {len(rows)} 行，缺 {len(missing)} 行、{blank} 格，写了色板里没有的 {len(wrong)} 处")
        for item in wrong:
            print("  " + item)
        return 1 if missing or blank or wrong else 0

    if wrong:
        print("[对照表] 有几格写了色板里没有的名字，先改掉再补：")
        for item in wrong:
            print("  " + item)
        return 1

    pools = {column: candidates(palette, spec) for column, spec in COLUMNS.items()}
    for row in rows:
        if row.get("from") not in palette:
            continue
        for column in COLUMNS:
            if row.get(column) is None:
                row[column] = pick(row["from"], column, palette, pools)
    for name in missing:
        rows.append({"from": name, **{column: pick(name, column, palette, pools) for column in COLUMNS}})

    existing["//"] = NOTE
    existing["rows"] = rows
    lines = ["{", f'  "//": {json.dumps(existing["//"], ensure_ascii=False)},', '  "rows": [']
    for i, row in enumerate(rows):
        comma = "," if i < len(rows) - 1 else ""
        cells = ", ".join(f'"{key}": {json.dumps(row[key])}' for key in keys)
        lines.append(f"    {{ {cells} }}{comma}")
    lines += ["  ]", "}", ""]
    TABLE.write_text("\n".join(lines), encoding="utf-8", newline="\n")
    print(f"[对照表] 写好 {TABLE.relative_to(ROOT).as_posix()}：{len(rows)} 行，这一次补了 {len(missing)} 行、{blank} 格")
    return 0


if __name__ == "__main__":
    sys.exit(main())
