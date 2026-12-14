#!/usr/bin/env python3
"""室外图块表的交图检查。

为什么要这个：一套 16 格是可互换的 —— 哪两格挨在一起取决于玩家在地里怎么刷，画的时候定不了；
崖边那几格的几种起伏也是随便挨着拼的。所以「同一类格边逐像素一样」是硬约束，违反它的表现是接缝处错开几像素。
**这件事在 Godot 里只看得出「接缝不好看」，看不出是哪一张的哪一格哪条边**，所以要机器判。

每一块在表上哪里，读规则层 rules/Foundation/Terrain/OutdoorSheetLayout.cs（经 sheetlib），本文件不抄位置。判这几件事：
  一、宽高：宽等于排法的宽，高至少到排法的最后一行，都是整格
  二、套：每一套里同一侧、两端地形一样的格边逐像素一样，透明的像素也算
  三、崖边：北沿、西边、东边每一种格两头那条边都一样，四个角挨着它们的那条边也一样；草顶另画的那几格同样
  四、排法以外：排法没写到的格全透明。画了东西却没写进排法的格，游戏读不到，这里也判不到它的边

色板与硬边不归它，照旧由 check_art.py 核，跟别的素材一样。

用法（从代码仓根目录跑）：
    python tools/check_outdoor_sheet.py                 判 assets/self-drawn/tiles/ 下每一张 outdoor_*.png
    python tools/check_outdoor_sheet.py <图块表.png>…   只判给的这几张（交图之前先核一遍用）

本脚本没有自证入口。它是 verify.py 的一步。
"""

from __future__ import annotations

import sys
from collections import Counter
from pathlib import Path

if sys.stdout.encoding and sys.stdout.encoding.lower() != "utf-8":
    sys.stdout.reconfigure(encoding="utf-8")

try:
    from PIL import Image
except ImportError:
    print("[FAIL] 需要 Pillow：pip install -r tools/requirements.txt")
    print("EXIT=1")
    raise SystemExit(1)

import sheetlib

ROOT = Path(__file__).resolve().parent.parent
TILES = ROOT / "assets" / "self-drawn" / "tiles"
SIDES = ("上边", "下边", "左边", "右边")
TERRAIN_NAMES = {"Dirt": "裸土", "Grass": "草", "Shallow": "浅水", "Deep": "深水"}

# 崖边那几种格的两头：一种格排成一串时，每一格这两条边都要是同一条，几种起伏才随便挨着
RUNS = {"NorthRim": ("左边", "右边"), "GrassNorthRim": ("左边", "右边"),
        "WestRim": ("上边", "下边"), "EastRim": ("上边", "下边")}
RUN_NAMES = {"NorthRim": "土顶的北沿", "GrassNorthRim": "草顶的北沿", "WestRim": "西边", "EastRim": "东边"}
# 四个角挨着哪一串：(角, 它的哪条边, 挨着的那一串)。草顶的两个北角往下接的是两种顶共用的西边与东边
CORNERS = [("NorthWestRim", "右边", "NorthRim"), ("NorthWestRim", "下边", "WestRim"),
           ("NorthEastRim", "左边", "NorthRim"), ("NorthEastRim", "下边", "EastRim"),
           ("SouthWestRim", "上边", "WestRim"), ("SouthEastRim", "上边", "EastRim"),
           ("GrassNorthWestRim", "右边", "GrassNorthRim"), ("GrassNorthWestRim", "下边", "WestRim"),
           ("GrassNorthEastRim", "左边", "GrassNorthRim"), ("GrassNorthEastRim", "下边", "EastRim")]
CORNER_NAMES = {"NorthWestRim": "土顶的西北角", "NorthEastRim": "土顶的东北角", "SouthWestRim": "西南角",
                "SouthEastRim": "东南角", "GrassNorthWestRim": "草顶的西北角", "GrassNorthEastRim": "草顶的东北角"}

fails: list[str] = []


def fail(msg: str) -> None:
    print(f"  [FAIL] {msg}")
    fails.append(msg)


def ok(msg: str) -> None:
    print(f"  [OK]   {msg}")


def strip(img: Image.Image, u: int, cell: tuple[int, int], side: str) -> tuple:
    """一格的一条边：那一行或那一列的像素，带透明度，从左到右、从上到下。"""
    ox, oy = cell[0] * u, cell[1] * u
    points = {"上边": [(t, 0) for t in range(u)], "下边": [(t, u - 1) for t in range(u)],
              "左边": [(0, t) for t in range(u)], "右边": [(u - 1, t) for t in range(u)]}[side]
    return tuple(img.getpixel((ox + x, oy + y)) for x, y in points)


def where(cell: tuple[int, int]) -> str:
    return f"第 {cell[0]} 列第 {cell[1]} 行"


def first_diff(a: tuple, b: tuple) -> int:
    return next(i for i, (p, q) in enumerate(zip(a, b)) if p != q) + 1


def odd_ones(items: list[tuple[str, tuple]]) -> list[str]:
    """一组本该一样的边里，跟最多的那一种不一样的几条：写清是哪一条、从第几个像素起不一样。"""
    common, _ = Counter(s for _n, s in items).most_common(1)[0]
    return [f"{name}（从第 {first_diff(s, common)} 个像素起）" for name, s in items if s != common]


def ends(side: str, pair: tuple[int, int], terrain: str) -> str:
    """一条格边两头的格角是不是这一套的地形，写成作者对着图认得出的样子。"""
    a, b = ("左端", "右端") if side in ("上边", "下边") else ("上端", "下端")

    def say(bit: int) -> str:
        return f"是{terrain}" if bit else f"不是{terrain}"
    return f"{a}{say(pair[0])}、{b}{say(pair[1])}"


def check_size(path: Path, img: Image.Image, layout: sheetlib.Layout, u: int) -> bool:
    w, h = img.size
    problems = []
    if w != layout.width * u:
        problems.append(f"宽 {w} 像素，排法是 {layout.width} 格、{layout.width * u} 像素")
    if h < layout.rows * u:
        problems.append(f"高 {h} 像素，排法用到第 {layout.rows} 行，至少要 {layout.rows * u} 像素")
    if h % u:
        problems.append(f"高 {h} 像素不是整格（一格 {u} 像素）")
    for p in problems:
        fail(f"{path.name}：{p}；以下几关这一张不判")
    return not problems


def check_sets(name: str, img: Image.Image, layout: sheetlib.Layout, u: int, grid: list[list[int]]) -> int:
    """每一套里同一侧、两端格角一样的格边逐像素一样。交回核了几条边。"""
    count = 0
    for t in layout.terrains:
        if t.set is None:
            continue
        terrain = TERRAIN_NAMES.get(t.name, t.name)
        groups: dict[tuple[str, tuple[int, int]], list[tuple[str, tuple]]] = {}
        for y in range(layout.set_side):
            for x in range(layout.set_side):
                tl, tr, bl, br = sheetlib.corners(grid, x, y)
                cell = (t.set[0] + x, t.set[1] + y)
                for side, pair in (("上边", (tl, tr)), ("下边", (bl, br)), ("左边", (tl, bl)), ("右边", (tr, br))):
                    groups.setdefault((side, pair), []).append((where(cell), strip(img, u, cell, side)))
                    count += 1
        for (side, pair), items in groups.items():
            if len({s for _n, s in items}) > 1:
                fail(f"{name}：{terrain}那一套的{side}（{ends(side, pair, terrain)}）本该一样，有几格不一样："
                     f"{'、'.join(odd_ones(items))}")
    return count


def check_rims(name: str, img: Image.Image, layout: sheetlib.Layout, u: int) -> int:
    """崖边北沿、西边、东边那几串两头一样，四个角挨着它们的那条边也一样。交回核了几条边。"""
    cells_of: dict[str, list[tuple[int, int]]] = {}
    for p in layout.rims:
        cells_of.setdefault(p.part, []).extend(p.area.cells())
    missing = sorted((set(RUNS) | {c for c, _s, _r in CORNERS}) - cells_of.keys())
    if missing:
        fail(f"{name}：排法的崖边那一层里没有 {missing}，两头那一关没法判")
        return 0
    count = 0
    profile = {}
    for part, sides in RUNS.items():
        items = [(f"{where(cell)}的{side}", strip(img, u, cell, side)) for cell in cells_of[part] for side in sides]
        count += len(items)
        if len({s for _n, s in items}) > 1:
            fail(f"{name}：崖边{RUN_NAMES[part]}那几格两头不一样，换个顺序挨着就接不上：{'、'.join(odd_ones(items))}")
        profile[part] = Counter(s for _n, s in items).most_common(1)[0][0]
    for corner, side, run in CORNERS:
        for cell in cells_of[corner]:
            s = strip(img, u, cell, side)
            count += 1
            if s != profile[run]:
                fail(f"{name}：崖边{CORNER_NAMES[corner]}（{where(cell)}）的{side}跟{RUN_NAMES[run]}那几格的两头不一样"
                     f"（从第 {first_diff(s, profile[run])} 个像素起），挨着就接不上")
    return count


def check_outside(name: str, img: Image.Image, layout: sheetlib.Layout, u: int) -> int:
    """排法没写到的格全透明。交回核了几格。"""
    declared: set[tuple[int, int]] = set()
    for t in layout.terrains:
        if t.set:
            declared |= set(sheetlib.Rect(t.set[0], t.set[1], layout.set_side, layout.set_side).cells())
        declared |= set(t.block.cells())
    for p in layout.rims + layout.bases:
        declared |= set(p.area.cells())
    alpha = img.getchannel("A")
    outside = [(c, r) for r in range(img.height // u) for c in range(img.width // u) if (c, r) not in declared]
    drawn = [cell for cell in outside
             if alpha.crop((cell[0] * u, cell[1] * u, cell[0] * u + u, cell[1] * u + u)).getextrema()[1] > 0]
    if drawn:
        fail(f"{name}：这几格画了东西，排法里没写：{'、'.join(where(c) for c in drawn)} —— 新画的块先写进"
             " rules/Foundation/Terrain/OutdoorSheetLayout.cs，游戏与这里才读得到")
    return len(outside)


def main(argv: list[str]) -> int:
    try:
        layout = sheetlib.read_layout()
        u = sheetlib.cell_px()
        grid = sheetlib.corner_grid(layout.code_to_set_cell, layout.set_side)
    except sheetlib.SheetLayoutError as error:
        fail(f"图块表的排法读不出来：{error}")
        print("\n覆盖量：排法读不出来，一张图块表都没判")
        print(f"结果：{len(fails)} 项必须修复")
        print("EXIT=1")
        return 1
    paths = [Path(a) for a in argv] if argv else sorted(TILES.glob("outdoor_*.png"))
    if not paths:
        fail(f"{TILES.relative_to(ROOT).as_posix()} 下没有 outdoor_*.png")
    edges = ends_checked = outside = 0
    for path in paths:
        print(f"\n########## {path.name} ##########")
        if not path.exists():
            fail(f"找不到 {path}")
            continue
        before = len(fails)
        img = Image.open(path).convert("RGBA")
        if not check_size(path, img, layout, u):
            continue
        edges += check_sets(path.name, img, layout, u, grid)
        ends_checked += check_rims(path.name, img, layout, u)
        outside += check_outside(path.name, img, layout, u)
        if len(fails) == before:
            ok(f"{path.name}：宽高对，每一套同一类格边一样，崖边两头接得上，排法以外全透明")
    print()
    print(f"覆盖量：检查 {len(paths)} 张图块表：套里 {edges} 条格边、崖边 {ends_checked} 条两头、排法以外 {outside} 格")
    if fails:
        print(f"结果：{len(fails)} 项必须修复")
        print("EXIT=1")
        return 1
    print("结果：0 项必须修复")
    print(f"[OK] {len(paths)} 张图块表的格边与崖边都对得上")
    print("EXIT=0")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
