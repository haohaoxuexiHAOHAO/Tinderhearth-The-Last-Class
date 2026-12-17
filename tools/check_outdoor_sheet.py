#!/usr/bin/env python3
"""室外图块表的交图检查：地面那张（outdoor_<季节>.png）与岸边那张（outdoor_<季节>_shore.png）。

为什么要这个：一套 16 格是可互换的，哪两格挨在一起取决于玩家在地里怎么刷，画的时候定不了；
一格摆错了位置、交界错开好几像素，在 Godot 里只看得出「接缝不好看」，看不出是哪一张的哪一格，所以要机器判。
整块要平涂一种颜色：着色器只认那一种底色往上加花纹，整块里画了别的颜色，那几个像素就一直是死的。

每一块在表上哪里，读规则层 rules/Foundation/Terrain/OutdoorSheetLayout.cs（经 sheetlib），本文件不抄位置。判这几件事：
  一、宽高：宽等于排法的宽，高至少到排法的最后一行，都是整格
  二、整块（地面那张）：每一块整块不透明、只有一种颜色
  三、套（地面那张）：每一格四个角是不是这一套的地形照四角编码；同一侧、两端格角一样的格边，
      两端一样的整条边透明度一样，两端不一样的交界点前后错开不超过 2 像素
  四、岸边块（岸边那张）：排法里的每一格都画了东西；每一块四个角是不是陆地照它的四角编码（崖面挂到格底的那两个角不判）；
      两角都是陆地的边整条不透明，两角都是水的边整条透明；能挨着的两块，草边在接缝上前后错开不超过 2 像素
      （崖面不算：带崖面的块里，北、西、东三面那几块没用过的颜色算崖面，跟游戏里认崖面是同一个办法）
  五、排法以外：排法没写到的格全透明。画了东西却没写进排法的格，游戏读不到

色板与硬边不归它，照旧由 check_art.py 核，跟别的素材一样。崖那张（outdoor_<季节>_cliff.png）是作者在 Godot 里手摆的，
代码不读，这里也不判。

用法（从代码仓根目录跑）：
    python tools/check_outdoor_sheet.py                 判 assets/self-drawn/tiles/ 下每一张 outdoor_*.png
    python tools/check_outdoor_sheet.py <图块表.png>…   只判给的这几张（交图之前先核一遍用）

本脚本没有自证入口。它是 verify.py 的一步。
"""

from __future__ import annotations

import re
import sys
from collections import defaultdict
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
TERRAIN_NAMES = {"Dirt": "裸土", "Grass": "草", "Shallow": "浅水", "Deep": "深水"}
SHORE_NAMES = {0b0001: "西北角", 0b0010: "东北角", 0b0100: "西南角（崖面左端）", 0b1000: "东南角（崖面右端）",
               0b0011: "北岸", 0b1100: "南岸崖面", 0b0101: "西岸", 0b1010: "东岸",
               0b0111: "左上是水的那一块", 0b1011: "右上是水的那一块", 0b1101: "左下是水的那一块", 0b1110: "右下是水的那一块"}
NAME_RE = re.compile(r"^outdoor_([a-z0-9]+)(?:_(shore|cliff))?\.png$")
CORNER_NAMES = ("左上角", "右上角", "左下角", "右下角")
JOG = 2  # 两端不一样的格边，交界点前后错开不超过几像素：拼出来看不出断开

fails: list[str] = []


def fail(msg: str) -> None:
    print(f"  [FAIL] {msg}")
    fails.append(msg)


def ok(msg: str) -> None:
    print(f"  [OK]   {msg}")


def where(cell: tuple[int, int]) -> str:
    return f"第 {cell[0]} 列第 {cell[1]} 行"


def opaque(img: Image.Image, x: int, y: int) -> bool:
    return img.getpixel((x, y))[3] > 0


def check_size(path: Path, img: Image.Image, layout: sheetlib.Layout, rows: int, u: int) -> bool:
    w, h = img.size
    problems = []
    if w != layout.width * u:
        problems.append(f"宽 {w} 像素，排法是 {layout.width} 格、{layout.width * u} 像素")
    if h < rows * u:
        problems.append(f"高 {h} 像素，排法用到第 {rows} 行，至少要 {rows * u} 像素")
    if h % u:
        problems.append(f"高 {h} 像素不是整格（一格 {u} 像素）")
    for p in problems:
        fail(f"{path.name}：{p}；以下几关这一张不判")
    return not problems


def check_blocks(name: str, img: Image.Image, layout: sheetlib.Layout, u: int) -> int:
    """每一块整块不透明、只有一种颜色。交回核了几块。"""
    for t in layout.terrains:
        b = t.block
        box = img.crop((b.column * u, b.row * u, b.right * u, b.bottom * u))
        colours = {p for p in box.getdata()}
        clear = sum(1 for p in colours if p[3] == 0)
        if clear or len(colours) != 1:
            fail(f"{name}：{TERRAIN_NAMES[t.name]}那块整块（{where((b.column, b.row))}起 {b.width}×{b.height} 格）"
                 f"有 {len(colours)} 种颜色{'，还有透明的像素' if clear else ''}：整块要平涂一种颜色，着色器只认那一种")
    return len(layout.terrains)


def edge(img: Image.Image, u: int, cell: tuple[int, int], side: str) -> tuple[bool, ...]:
    """一格的一条边上每个像素透明不透明，从左到右、从上到下。"""
    ox, oy = cell[0] * u, cell[1] * u
    points = {"上边": [(t, 0) for t in range(u)], "下边": [(t, u - 1) for t in range(u)],
              "左边": [(0, t) for t in range(u)], "右边": [(u - 1, t) for t in range(u)]}[side]
    return tuple(opaque(img, ox + x, oy + y) for x, y in points)


def check_sets(name: str, img: Image.Image, layout: sheetlib.Layout, u: int, grid: list[list[int]]) -> int:
    """每一格四个角照四角编码；同一类格边透明度对得上。交回核了几条边。"""
    count = 0
    for t in layout.terrains:
        if t.set is None:
            continue
        terrain = TERRAIN_NAMES[t.name]
        groups: dict[tuple[str, tuple[int, int]], list[tuple[str, tuple[bool, ...]]]] = defaultdict(list)
        for y in range(layout.set_side):
            for x in range(layout.set_side):
                bits = sheetlib.corners(grid, x, y)
                cell = (t.set[0] + x, t.set[1] + y)
                ox, oy = cell[0] * u, cell[1] * u
                points = ((ox, oy), (ox + u - 1, oy), (ox, oy + u - 1), (ox + u - 1, oy + u - 1))
                for corner, bit, (px, py) in zip(CORNER_NAMES, bits, points):
                    if opaque(img, px, py) != bool(bit):
                        fail(f"{name}：{terrain}那一套{where(cell)}的{corner}{'该' if bit else '不该'}是{terrain}"
                             f"（照四角编码 {''.join(map(str, bits))}）：这一格是不是摆错了位置")
                tl, tr, bl, br = bits
                for side, pair in (("上边", (tl, tr)), ("下边", (bl, br)), ("左边", (tl, bl)), ("右边", (tr, br))):
                    groups[(side, pair)].append((where(cell), edge(img, u, cell, side)))
                    count += 1
        for (side, pair), items in groups.items():
            if pair[0] == pair[1]:
                bad = [n for n, e in items if any(e) != bool(pair[0]) or len(set(e)) != 1]
                if bad:
                    fail(f"{name}：{terrain}那一套的{side}两端都{'是' if pair[0] else '不是'}{terrain}，"
                         f"整条边该{'不透明' if pair[0] else '透明'}，这几格不是：{'、'.join(bad)}")
                continue
            filled = [(n, sum(e)) for n, e in items]
            low, high = min(v for _n, v in filled), max(v for _n, v in filled)
            if high - low > JOG:
                fail(f"{name}：{terrain}那一套的{side}（两端一头是{terrain}一头不是）交界点错开了 {high - low} 像素，"
                     f"超过 {JOG}：{'、'.join(f'{n}（{v} 像素是{terrain}）' for n, v in filled)}")
    return count


def check_pieces(name: str, img: Image.Image, layout: sheetlib.Layout, u: int) -> int:
    """排法里的每一格岸边块都画了东西。交回核了几格。"""
    alpha = img.getchannel("A")
    empty = [p for p in layout.pieces
             if alpha.crop((p.cell[0] * u, p.cell[1] * u, p.cell[0] * u + u, p.cell[1] * u + u)).getextrema()[1] == 0]
    for p in empty:
        fail(f"{name}：{where(p.cell)}是{shore_name(p)}那一块，这一格什么都没画")
    return len(layout.pieces)


def shore_name(piece: sheetlib.Piece) -> str:
    return SHORE_NAMES.get(piece.corners, f"四角 {piece.corners:04b}")


def check_shore(name: str, img: Image.Image, layout: sheetlib.Layout, u: int) -> int:
    """每一块的四个角与两端一样的边照四角编码；能挨着的两块草边接得上。交回核了几对接缝。"""
    tiles = {p.cell: img.crop((p.cell[0] * u, p.cell[1] * u, p.cell[0] * u + u, p.cell[1] * u + u)) for p in layout.pieces}
    rim = {px[:3] for p in layout.pieces if not p.has_face for px in tiles[p.cell].getdata() if px[3]}

    def kind(piece: sheetlib.Piece, px: tuple[int, int, int, int]) -> str:
        if px[3] == 0:
            return "水"
        return "崖面" if piece.has_face and px[:3] not in rim else "草"

    def side(piece: sheetlib.Piece, which: str) -> list[str]:
        t = tiles[piece.cell]
        points = {"上边": [(i, 0) for i in range(u)], "下边": [(i, u - 1) for i in range(u)],
                  "左边": [(0, i) for i in range(u)], "右边": [(u - 1, i) for i in range(u)]}[which]
        return [kind(piece, t.getpixel(xy)) for xy in points]

    for p in layout.pieces:
        tl, tr, bl, br = p.corner_bits()
        t = tiles[p.cell]
        for corner, land, above, xy in (("左上角", tl, 0, (0, 0)), ("右上角", tr, 0, (u - 1, 0)),
                                        ("左下角", bl, tl, (0, u - 1)), ("右下角", br, tr, (u - 1, u - 1))):
            opaque = t.getpixel(xy)[3] > 0
            if opaque != bool(land) and not (opaque and above):
                fail(f"{name}：{where(p.cell)}是{shore_name(p)}那一块，它的{corner}该是{'陆地' if land else '水'}"
                     "：这一块是不是摆错了位置")
        for which, pair in (("上边", (tl, tr)), ("下边", (bl, br)), ("左边", (tl, bl)), ("右边", (tr, br))):
            if pair == (1, 1) and "水" in side(p, which):
                fail(f"{name}：{where(p.cell)}是{shore_name(p)}那一块，{which}两端都是陆地，整条边该不透明")
            if pair == (0, 0) and not (which == "下边" and p.has_face) and set(side(p, which)) != {"水"}:
                fail(f"{name}：{where(p.cell)}是{shore_name(p)}那一块，{which}两端都是水，整条边该透明")

    count = 0
    for a in layout.pieces:
        ta, tra, bla, bra = a.corner_bits()
        for b in layout.pieces:
            tlb, trb, blb, brb = b.corner_bits()
            for joined, edge_a, edge_b, how in (((tra, bra) == (tlb, blb), "右边", "左边", "右边接"),
                                                ((bla, bra) == (tlb, trb), "下边", "上边", "下边接")):
                if not joined:
                    continue
                count += 1
                jog = sum(1 for x, y in zip(side(a, edge_a), side(b, edge_b)) if {x, y} == {"草", "水"})
                if jog > JOG:
                    fail(f"{name}：{where(a.cell)}（{shore_name(a)}）的{how}{where(b.cell)}（{shore_name(b)}）的{edge_b}，"
                         f"草边错开了 {jog} 像素，超过 {JOG}")
    return count


def check_outside(name: str, img: Image.Image, u: int, declared: set[tuple[int, int]]) -> int:
    """排法没写到的格全透明。交回核了几格。"""
    alpha = img.getchannel("A")
    outside = [(c, r) for r in range(img.height // u) for c in range(img.width // u) if (c, r) not in declared]
    drawn = [cell for cell in outside
             if alpha.crop((cell[0] * u, cell[1] * u, cell[0] * u + u, cell[1] * u + u)).getextrema()[1] > 0]
    if drawn:
        fail(f"{name}：这几格画了东西，排法里没写：{'、'.join(where(c) for c in drawn)} —— 新画的块先写进"
             " rules/Foundation/Terrain/OutdoorSheetLayout.cs，游戏与这里才读得到；示例拼图不放进这张图")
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
    ground_cells = {c for t in layout.terrains for c in t.block.cells()}
    ground_cells |= {c for t in layout.terrains if t.set for c in layout.set_rect(t).cells()}
    shore_cells = {p.cell for p in layout.pieces}

    paths = [Path(a) for a in argv] if argv else sorted(TILES.glob("outdoor_*.png"))
    if not paths:
        fail(f"{TILES.relative_to(ROOT).as_posix()} 下没有 outdoor_*.png")
    seasons: dict[str, set[str]] = defaultdict(set)
    checked = blocks = edges = pieces = seams = outside = 0
    for path in paths:
        print(f"\n########## {path.name} ##########")
        found = NAME_RE.match(path.name)
        if not path.exists() or found is None:
            fail(f"{path.name}：{'找不到这张图' if not path.exists() else '认不出是哪一张：要叫 outdoor_<季节>.png 或 outdoor_<季节>_shore.png'}")
            continue
        season, kind = found.group(1), found.group(2) or "ground"
        seasons[season].add(kind)
        if kind == "cliff":
            print("  [跳过] 崖顶的高台与楼梯是作者在 Godot 里手摆的，代码不读")
            continue
        before = len(fails)
        img = Image.open(path).convert("RGBA")
        rows = layout.ground_rows if kind == "ground" else layout.shore_rows
        if not check_size(path, img, layout, rows, u):
            continue
        checked += 1
        if kind == "ground":
            blocks += check_blocks(path.name, img, layout, u)
            edges += check_sets(path.name, img, layout, u, grid)
            outside += check_outside(path.name, img, u, ground_cells)
        else:
            pieces += check_pieces(path.name, img, layout, u)
            seams += check_shore(path.name, img, layout, u)
            outside += check_outside(path.name, img, u, shore_cells)
        if len(fails) == before:
            ok(f"{path.name}：宽高对，" + ("整块平涂、套里格角与交界对得上" if kind == "ground"
                                          else "岸边块都画了、四个角照编码、接缝上草边对得上")
               + "，排法以外全透明")
    if not argv:
        for season, kinds in sorted(seasons.items()):
            for kind, file in (("ground", f"outdoor_{season}.png"), ("shore", f"outdoor_{season}_shore.png")):
                if kind not in kinds:
                    fail(f"{season} 那一季少了 {file}：地面与岸边两张要一起交")
    print()
    print(f"覆盖量：检查 {checked} 张图块表：整块 {blocks} 块、套里 {edges} 条格边、岸边块 {pieces} 格、"
          f"岸边块接缝 {seams} 对、排法以外 {outside} 格")
    if fails:
        print(f"结果：{len(fails)} 项必须修复")
        print("EXIT=1")
        return 1
    print("结果：0 项必须修复")
    print(f"[OK] {checked} 张图块表的整块、套、岸边块与接缝都对得上")
    print("EXIT=0")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
