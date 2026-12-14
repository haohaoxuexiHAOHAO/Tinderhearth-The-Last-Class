"""室外图块表的样板：画一张带说明的放大样板，加一张 1:1 底稿，给作者对着画。

每一块在表上哪里、是哪一种块，读规则层 rules/Foundation/Terrain/OutdoorSheetLayout.cs（经 sheetlib），
这里不另存：显示层的画法、崖的载入核对与交图检查读的是同一份，挪了一块，重跑一次样板就跟着对上。
它不画任何素材 —— 只画格子、四角归属、交界线、框、文字与几张示意，颜色刻意都不在色板里：
底稿上的颜色漏删了，交图时的色板检查会报出来。

两张都写到工作区 art-source/self-material/tiles-template/，不进代码仓：作者画图时垫着用，游戏不读。

跑法（代码仓根目录）：python tools/outdoor_sheet_guide.py；加 --explain 另出一张「按顺序叠」的说明图到工作区 temp/。
"""
from __future__ import annotations

import math
import struct
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

import sheetlib
from palettelib import read_palette

ROOT = Path(__file__).resolve().parent.parent
WS = ROOT.parent
OUT = WS / "art-source" / "self-material" / "tiles-template"
FONT = ROOT / "assets" / "fonts" / "fusion-pixel-12px-proportional-zh_hans.ttf"

try:
    SHEET = sheetlib.read_layout()
    U = sheetlib.cell_px()
except sheetlib.SheetLayoutError as error:
    raise SystemExit(f"[FAIL] 读不出图块表的排法：{error}") from error
SIDE = SHEET.set_side              # 一套 16 格排成几格见方
S = 4                              # 样板图放大几倍
CELL = U * S

# 叠放顺序照排法：前面的在下面。每种只挨着它左右那一种（场景绘制约定「基地要画哪几套」那条地图纪律），
# 所以每一套都只会叠在它前面那一种上。名字与颜色只给样板用，颜色刻意不在色板里。
LOOKS = {
    "Dirt": ("dirt", "裸土", (205, 150, 100)),
    "Grass": ("grass", "草", (140, 190, 90)),
    "Shallow": ("shallow", "浅水", (110, 180, 220)),
    "Deep": ("deep", "深水", (60, 100, 190)),
}
if unknown := [t.name for t in SHEET.terrains if t.name not in LOOKS]:
    raise SystemExit(f"[FAIL] 排法里有样板不认得的地形：{unknown}（在 LOOKS 里给它一个名字与占位色）")
TERRAINS = [LOOKS[t.name] for t in SHEET.terrains]

# 每一套的交界在哪个方向画什么，见下面的 LINES（放在样板用的那几种颜色后面）。
CLOSING = "，。、；：？！）」』》"

# 地形那一片：每种一列，上面一套、下面一块整块。样板只会画一样大的方块整块。
SET_Y = min(t.set[1] for t in SHEET.terrains if t.set)
TERRAIN_W = SHEET.width
TERRAIN_H = max(t.block.bottom for t in SHEET.terrains) - SET_Y
_BLOCKS = {(t.block.width, t.block.height) for t in SHEET.terrains}
if len(_BLOCKS) != 1 or len(set(next(iter(_BLOCKS)))) != 1:
    raise SystemExit(f"[FAIL] 几块整块不一样大或者不是方的（{sorted(_BLOCKS)}）：样板还只会画一样大的方块")
BLOCK = next(iter(_BLOCKS))[0]


def column_of(i: int) -> int:
    """第 i 种地形在图块表上那一列从第几格起：有那一套照那一套，裸土照它的整块。"""
    t = SHEET.terrains[i]
    return t.set[0] if t.set else t.block.column

# ── 崖与楼梯：普通格子（不是双网格），分两层，作者在 Godot 里照格拼 ─────────────────────
# 底下一层：顶面（顶上那种地形的整块）、崖面（崖顶、中间、崖脚三行，4 格一循环）、楼梯（左中右，一格三级）。
# 上面一层「崖边」：盖在高处最外一圈上，曲线外面是草色，挨着曲线一道描边、一道边，再往里透明，露出底下那一层。
# 崖那一片里每一格是哪种块读排法；下面这几个数都从排法里量出来，样板照它们拼出图块表上那一块高处，
# main() 再逐格核拼出来的与排法写的一样。行号相对崖那一片最上面一行，列号就是图块表上的列。
CLIFF_PIECES = SHEET.rims + SHEET.bases
CLIFF_Y = min(p.area.row for p in CLIFF_PIECES)
CLIFF_H = max(p.area.bottom for p in CLIFF_PIECES) - CLIFF_Y


def _parts(*names: str) -> list[sheetlib.Rect]:
    found = [p.area for p in CLIFF_PIECES if p.part in names]
    if not found:
        raise SystemExit(f"[FAIL] 排法的崖那一片里没有 {'、'.join(names)}")
    return found


def _span(rects: list[sheetlib.Rect]) -> tuple[int, int, int, int]:
    """几块合起来的左、上、右、下（右与下不含）。"""
    return (min(r.column for r in rects), min(r.row for r in rects),
            max(r.right for r in rects), max(r.bottom for r in rects))


_DIRT = [p.area for p in CLIFF_PIECES if not p.part.startswith("Grass")]
PLATEAU_X, _plateau_top, _plateau_right, _ = _span(_DIRT)
PLATEAU_W = _plateau_right - PLATEAU_X                          # 土顶那一块几列
TOP_ROWS = _span(_parts("Top"))[3] - _plateau_top               # 顶面几行（含北边那一圈）
FACE_ROWS = _span(_parts("FaceFoot"))[3] - _span(_parts("FaceCap"))[1]   # 崖面几行：崖顶、中间、崖脚
STAIR_X = (_span(_parts("StairLeft"))[0] - PLATEAU_X, _span(_parts("StairRight"))[0] - PLATEAU_X)
GRASS_RING_X, _ring_top, _ring_right, _ = _span(_parts("GrassNorthWestRim", "GrassNorthRim", "GrassNorthEastRim"))
GRASS_RING_Y = _ring_top - CLIFF_Y                              # 草顶北沿那一行
GRASS_RING_W = _ring_right - GRASS_RING_X                       # 草顶北沿：西北角、北沿、东北角
_cap = _parts("GrassFaceCap")
GRASS_CAP_Y = _span(_cap)[1] - CLIFF_Y                          # 草顶的崖顶那一行
GRASS_CAP_X = range(_span(_cap)[0], _span(_cap)[2])
if _plateau_top != CLIFF_Y:
    raise SystemExit("[FAIL] 崖那一片最上面一行该是土顶那一块高处的北边：样板照这个拼")
STONE_PH = (150, 146, 138)
STONE_TOP = (192, 188, 178)
STONE_SIDE = (100, 96, 90)
RAMP_PH = (196, 168, 120)
OUTLINE_PH = (60, 52, 46)     # 崖边那道描边
GRASS_LIP = (190, 222, 150)   # 草顶那道亮边
BAND_PX = 4      # 崖脚最下面那几行画草（高处立在草上）
STAIR_PX = 4     # 楼梯左右那一列外侧那道墙多宽
# 崖边那几格：描边离格子外边 EDGE_B 像素，两头都是这个数，所以几种起伏随便挨着。北边两个角、崖脚两个角圆多大。
EDGE_B, R_TOP, R_FOOT = 3, 11, 6
# 几种起伏（示意，跟参考图上的一样）：正数往里收，负数往外鼓
N_AMPS = [0, 2, -2, 3, 0, -2, 2, 0, 3, -2, 0, 2, -2, 3]
W_AMPS = [0, 2, -2, 3, 0]
E_AMPS = [2, 0, 3, -2, 0]
NG_AMPS = [0, 2, -2, 3]

def stair_part(x: int, first: int, last: int) -> str | None:
    """第 x 列在楼梯里横着是哪一格：L 左、M 中、R 右；不在楼梯里返回 None。"""
    if x == first:
        return "L"
    if x == last:
        return "R"
    if first < x < last:
        return "M"
    return None


def plateau(width: int, depth: int, mids: int, top: str,
            stair: tuple[int, int] | None) -> dict[tuple[int, int], tuple[str, str | None]]:
    """一块方高处每一格两层各放什么：{(x, y): (底下那一层, 崖边那一层或 None)}，坐标相对它的左上角。

    depth 是顶面几行（含最外一圈），mids 是崖面中间叠几行，stair 是楼梯占的第一列与最后一列（不开楼梯写 None）。
    崖边只在最外一圈：北边一行、西边东边各一列、崖脚两个角。起伏从 N_AMPS 这几种里轮着取。
    """
    last = width - 1
    rows = ["top"] * depth + ["cap"] + ["mid"] * mids + ["foot"]
    out: dict[tuple[int, int], tuple[str, str | None]] = {}
    for y, row in enumerate(rows):
        for x in range(width):
            s = stair_part(x, *stair) if stair else None
            if s and y >= depth - 2:
                base = f"stair:{s}"
            elif row == "top":
                base = f"top:{top}"
            elif row == "cap" and top == "grass":
                base = "gcap"
            else:
                base = f"face:{row}"
            edge = None
            if y == 0:
                edge = "edge:NW:" + top if x == 0 else "edge:NE:" + top if x == last else \
                    f"edge:N:{top}:{(N_AMPS if top == 'dirt' else NG_AMPS)[x % 4]}"
            elif y == len(rows) - 1 and x in (0, last):
                edge = "edge:SW" if x == 0 else "edge:SE"
            elif x == 0:
                edge = f"edge:W:{W_AMPS[y % len(W_AMPS)]}"
            elif x == last:
                edge = f"edge:E:{E_AMPS[y % len(E_AMPS)]}"
            out[(x, y)] = (base, edge)
    return out


def family(kind: str) -> str:
    """去掉起伏那一位：几种起伏算同一种格。"""
    parts = kind.split(":")
    return ":".join(parts[:-1]) if parts[0] == "edge" and parts[1] in ("N", "W", "E") else kind


def kit() -> list[tuple[int, int, str, str | None, list[str]]]:
    """崖那一片每一格：(x, y, 底下那一层, 崖边那一层, 格里的标签)。图块表上底下那一层只在崖边以里；
    崖边那几格底下是空的（交上来是透明），这里记下它盖在什么上面，样板上画出来好看清。"""
    labels = {(0, 0): ["西北"], (1, 0): ["北沿"], (PLATEAU_W - 1, 0): ["东北"], (0, 1): ["西边"],
              (PLATEAU_W - 1, 1): ["东边"], (0, TOP_ROWS + FACE_ROWS - 1): ["西南"],
              (PLATEAU_W - 1, TOP_ROWS + FACE_ROWS - 1): ["东南"], (2, 2): ["顶面"], (2, TOP_ROWS): ["崖顶"],
              (2, TOP_ROWS + 1): ["中间"], (2, TOP_ROWS + 2): ["崖脚"], (STAIR_X[0] + 1, TOP_ROWS): ["楼梯"]}
    out = []
    for (x, y), (base, edge) in plateau(PLATEAU_W, TOP_ROWS, FACE_ROWS - 2, "dirt", STAIR_X).items():
        if edge and edge.startswith("edge:N:"):
            edge = f"edge:N:dirt:{N_AMPS[(x - 1) % len(N_AMPS)]}"
        elif edge and edge.startswith("edge:W:"):
            edge = f"edge:W:{W_AMPS[(y - 1) % len(W_AMPS)]}"
        elif edge and edge.startswith("edge:E:"):
            edge = f"edge:E:{E_AMPS[(y - 1) % len(E_AMPS)]}"
        out.append((PLATEAU_X + x, y, base, edge, labels.get((x, y), [])))
    for i in range(GRASS_RING_W):
        edge = "edge:NW:grass" if i == 0 else "edge:NE:grass" if i == GRASS_RING_W - 1 else \
            f"edge:N:grass:{NG_AMPS[(i - 1) % len(NG_AMPS)]}"
        out.append((GRASS_RING_X + i, GRASS_RING_Y, "top:grass", edge, ["草顶", "北沿"] if i == 1 else []))
    for x in GRASS_CAP_X:
        out.append((x, GRASS_CAP_Y, "gcap", None, ["草顶", "崖顶"] if x == GRASS_CAP_X.start else []))
    return out


# 排法里每一种崖的块在样板里叫什么。样板照拼高处的规矩拼出图块表上那一块（kit），
# 再逐格跟排法比：一格对不上，就是排法与拼崖的规矩说的不是同一块高处。
KIND_OF_PART = {
    "NorthWestRim": "edge:NW:dirt", "NorthRim": "edge:N:dirt", "NorthEastRim": "edge:NE:dirt",
    "GrassNorthWestRim": "edge:NW:grass", "GrassNorthRim": "edge:N:grass", "GrassNorthEastRim": "edge:NE:grass",
    "WestRim": "edge:W", "EastRim": "edge:E", "SouthWestRim": "edge:SW", "SouthEastRim": "edge:SE",
    "Top": "top:dirt", "FaceCap": "face:cap", "FaceMid": "face:mid", "FaceFoot": "face:foot",
    "GrassFaceCap": "gcap", "StairLeft": "stair:L", "StairMiddle": "stair:M", "StairRight": "stair:R",
}


def kit_mismatch(kit_cells: list[tuple[int, int, str, str | None, list[str]]]) -> list[str]:
    """拼出来的那一块与排法逐格比：哪几格种类不一样、哪一层不对、哪几格只有一边有。"""
    if unknown := sorted({p.part for p in CLIFF_PIECES} - KIND_OF_PART.keys()):
        return [f"样板不认得这几种块：{unknown}（在 KIND_OF_PART 里给它一个名字与画法）"]
    rims = {p.part for p in SHEET.rims}
    sheet: dict[tuple[int, int], str] = {}
    for p in CLIFF_PIECES:
        for c, r in p.area.cells():
            sheet[(c, r - CLIFF_Y)] = p.part
    built = {(x, y): (family(edge) if edge else base) for x, y, base, edge, _l in kit_cells}
    bad = [f"({x}, {CLIFF_Y + y}) 排法写 {sheet.get((x, y), '空')}，拼出来是 {built.get((x, y), '空')}"
           for x, y in sorted(set(sheet) | set(built))
           if KIND_OF_PART.get(sheet.get((x, y), ""), None) != built.get((x, y))]
    bad += [f"{part} 写在了{'崖边' if part in rims else '底下'}那一层"
            for part in sorted({p.part for p in CLIFF_PIECES})
            if (part in rims) != KIND_OF_PART[part].startswith("edge:")]
    return bad


CLIFF = kit()
# 图块表上交哪几种格：底下那一层只交崖边以里那几格（顶面整块另在上面），崖边那一层交最外一圈
KIT_KINDS = {family(edge) for *_xy, base, edge, _l in CLIFF if edge} | \
            {base for x, y, base, edge, _l in CLIFF if not edge and base != "top:grass"}
# (x, y, 宽, 高, 标题)：每一组的框与标题。标题写在框上面那一行。
CLIFF_GROUPS = [
    (PLATEAU_X, 0, PLATEAU_W, TOP_ROWS + FACE_ROWS, "土顶的高处：粉框那一圈是崖边，盖在底下那一层上"),
    (GRASS_RING_X, GRASS_RING_Y, GRASS_RING_W, GRASS_CAP_Y - GRASS_RING_Y + 1,
     "草顶另画的几格：北沿、两个北角（崖边那一层），崖顶那一行（底下那一层）"),
]

# ── 拼好的样子：只用上面那几种格，拼两块大小不一样的高处（示意）──────────────────────────────────
# 一格一块，坐标是格。地面一律刷草：高处立在草上。两块的宽窄、顶面深浅、崖高、楼梯宽窄都跟图块表上那块不一样
# （提案「验收」照这张图拼测试图，靠的就是这一条；main() 里核）。
# (左上角 x, y, 宽, 顶面几行（含最外一圈）, 崖面中间叠几行, 顶上的地形, 楼梯占的第一列与最后一列)
DEMO_BLOCKS = [(1, 1, 9, 5, 2, "dirt", (3, 5)),      # A：土顶
               (12, 2, 6, 3, 0, "grass", (2, 4))]    # B：草顶，开楼梯的顶面最少三行
DEMO_W, DEMO_H = 19, 11
DZ = 3   # 拼好的样子放大几倍


def cliff_demo() -> tuple[dict[tuple[int, int], tuple[str, str | None]], list[tuple[float, float, str]]]:
    """拼好的样子：每一格两层各放什么、哪几处标字（标字的位置是格坐标里的中心点）。"""
    p: dict[tuple[int, int], tuple[str, str | None]] = {}
    for x0, y0, width, depth, mids, top, stair in DEMO_BLOCKS:
        for (x, y), pair in plateau(width, depth, mids, top, stair).items():
            at = (x0 + x, y0 + y)
            if at in p or not (0 <= at[0] < DEMO_W and 0 <= at[1] < DEMO_H):
                raise SystemExit(f"[FAIL] 拼好的样子里 {at} 放了两块，或者出了图")
            p[at] = pair
    labels = [(2.5, 2.5, "土顶"), (14.0, 3.0, "草顶"), (5.5, 7.5, "楼梯"), (9.5, 1.5, "崖边")]
    return p, labels


CLEAR = (0, 0, 0, 0)


def base_piece(kind: str) -> Image.Image:
    """底下那一层一格的示意（1:1）：顶面、崖面、楼梯各涂哪种占位色。"""
    img = Image.new("RGBA", (U, U), CLEAR)
    d = ImageDraw.Draw(img)
    last = U - 1
    part, rest = kind.split(":", 1) if ":" in kind else (kind, "")
    if part == "top":
        d.rectangle((0, 0, last, last), fill=(TERRAINS[0][2] if rest == "dirt" else TERRAINS[1][2]) + (255,))
    elif part in ("face", "gcap"):
        d.rectangle((0, 0, last, last), fill=STONE_PH + (255,))
        if part == "gcap":
            d.rectangle((0, 0, last, 1), fill=GRASS_LIP + (255,))
        elif rest == "cap":
            d.rectangle((0, 0, last, 1), fill=STONE_TOP + (255,))
        elif rest == "foot":
            d.rectangle((0, U - BAND_PX, last, last), fill=TERRAINS[1][2] + (255,))
    elif part == "stair":
        d.rectangle((0, 0, last, last), fill=RAMP_PH + (255,))
        if rest == "L":
            d.rectangle((0, 0, STAIR_PX - 1, last), fill=STONE_SIDE + (255,))
        elif rest == "R":
            d.rectangle((U - STAIR_PX, 0, last, last), fill=STONE_SIDE + (255,))
    else:
        raise SystemExit(f"[FAIL] 不认得这种格：{kind}")
    return img


def wave(amp: int, t: int) -> int:
    """一格里的起伏：两头是 0，中间到 amp。"""
    return round(amp * math.sin(math.pi * (t + 0.5) / U))


def far(x: int, y: int, cx: float, cy: float, r: float) -> bool:
    return math.hypot(x + 0.5 - cx, y + 0.5 - cy) > r


def edge_inside(kind: str):
    """崖边那一格里哪些像素在高处里面：返回 (inside(x, y), 这个像素挨着的是北边的亮边还是两边的暗边)。"""
    parts = kind.split(":")
    where = parts[1]
    amp = int(parts[-1]) if where in ("N", "W", "E") else 0
    b, last = EDGE_B, U - 1
    if where == "N":
        return (lambda x, y: y >= b + wave(amp, x)), (lambda x, y: "lip")
    if where == "W":
        return (lambda x, y: x >= b + wave(amp, y)), (lambda x, y: "side")
    if where == "E":
        return (lambda x, y: x <= last - b - wave(amp, y)), (lambda x, y: "side")
    if where == "NW":
        c = b + R_TOP
        return (lambda x, y: x >= b and y >= b and not (x + .5 < c and y + .5 < c and far(x, y, c, c, R_TOP))), \
            (lambda x, y: "lip" if y <= x else "side")
    if where == "NE":
        c = U - b - R_TOP
        return (lambda x, y: x <= last - b and y >= b and
                not (x + .5 > c and y + .5 < b + R_TOP and far(x, y, c, b + R_TOP, R_TOP))), \
            (lambda x, y: "lip" if y <= last - x else "side")
    if where == "SW":
        c = b + R_FOOT
        return (lambda x, y: x >= b and not (x + .5 < c and y + .5 > U - R_FOOT and far(x, y, c, U - R_FOOT, R_FOOT))), \
            (lambda x, y: "side")
    if where == "SE":
        c = U - b - R_FOOT
        return (lambda x, y: x <= last - b and
                not (x + .5 > c and y + .5 > U - R_FOOT and far(x, y, c, U - R_FOOT, R_FOOT))), \
            (lambda x, y: "side")
    raise SystemExit(f"[FAIL] 不认得这种崖边：{kind}")


_EDGE_CACHE: dict[str, Image.Image] = {}


def edge_piece(kind: str) -> Image.Image:
    """崖边一格的示意（1:1）：曲线外面涂草色，挨着曲线一道描边，往里一道亮边（北）或暗边（两边），再往里透明。
    返回的图别改：同一种格只算一次。"""
    if kind not in _EDGE_CACHE:
        _EDGE_CACHE[kind] = _edge_piece(kind)
    return _EDGE_CACHE[kind]


def _edge_piece(kind: str) -> Image.Image:
    inside, which = edge_inside(kind)
    lip = GRASS_LIP if kind.endswith(":grass") or ":grass:" in kind else STONE_TOP
    ins = [[inside(x, y) for x in range(U)] for y in range(U)]
    img = Image.new("RGBA", (U, U), CLEAR)
    for y in range(U):
        for x in range(U):
            if not ins[y][x]:
                img.putpixel((x, y), TERRAINS[1][2] + (255,))
                continue
            near = min((abs(x - nx) + abs(y - ny) for ny in range(U) for nx in range(U) if not ins[ny][nx]),
                       default=99)
            if near == 1:
                img.putpixel((x, y), OUTLINE_PH + (255,))
            elif near <= 3:
                img.putpixel((x, y), (lip if which(x, y) == "lip" else STONE_SIDE) + (255,))
    return img


def cliff_cell(base: str, edge: str | None) -> Image.Image:
    """样板与拼好的样子里一格看上去的样子：底下那一层，上面盖崖边。"""
    img = base_piece(base)
    if edge:
        img.alpha_composite(edge_piece(edge))
    return img

BG = (246, 244, 238)
INK = (34, 34, 34)
DIM = (120, 116, 108)
LINE = (196, 192, 184)
EDGE = (70, 66, 60)
CHECK = ((236, 234, 228), (252, 251, 248))

# 一套里交界经过哪个方向时画什么。放大样板与底稿上用这个颜色的线标出那一段，样板上那张表逐行说明；
# 下面的示意图把每一段画的东西也涂成这个颜色。方向说的是「这一套的地形在交界的哪一侧」：北 = 这种地形在下、
# 左边那一种在上（交界是它的北边），南反过来；西 = 这种地形在右（交界是它的西边），东反过来。
# 每一套四个方向都要列到，main() 会核。颜色只给样板用，刻意不在色板里。
BROWN, RED, YELLOW, PURPLE, ORANGE = (110, 70, 40), (220, 60, 40), (235, 185, 30), (150, 80, 190), (240, 120, 30)
# (方向, 颜色, 在哪, 画什么, 画在交界哪一侧)
LINES = {
    "grass": [
        (("南",), BROWN, "草的南边", "草簇，加上草落在土上的影", "土那侧"),
        (("北", "西", "东"), DIM, "草的北、东、西边", "只有草簇，没有影", "土那侧"),
    ],
    "shallow": [
        (("北",), RED, "水塘北岸", "石壁的正面：一层层石块、墙脚水线、倒影", "水那侧，墙顶可伸进草"),
        (("西", "东"), PURPLE, "水塘东、西岸", "同一道石壁的侧面：一窄条暗石头，墙脚也有水线", "水那侧，墙顶可伸进草"),
        (("南",), YELLOW, "水塘南岸", "石壁背着你看不见，只有草簇压在水上", "水那侧"),
    ],
    "deep": [
        (("北",), ORANGE, "深水北边", "水下的坑壁：浅水底落到深水底那一段，隔着水看得见", "深水那侧"),
        (("南", "西", "东"), DIM, "深水南、东、西边", "看不见坑壁，只有坑沿一道细线", "深水那侧"),
    ],
}

# 草边：草这一层自己的那一圈收边，草到哪里收都一样（作者画的：贴着交界一道深的，往草里渐亮，星星点点伸进草的整块）。
# 它跟着草走、不跟着哪一套走：草是这一套自己的地形时标在自己那侧，草是它下面那一种时标在下面那侧 —— 浅水叠在草上，
# 浅水底下那一层草在岸边是满的整块，画不出这一圈，只能画在浅水那一套里。样板上没标这一圈时，作者交来的浅水那一套
# 南岸草边画到一半、石壁直接贴着平的草色，所以这一圈要跟交界线一样画进样板与底稿。
# 立在草上的东西（崖、石头、房子）脚下不收草边，崖边那几格曲线外面照旧是平的草色。
RIM_TERRAINS = ("grass",)
RIM_DARK, RIM_LIGHT = (62, 120, 44), (178, 214, 104)
RIM_PX = ((2, 3, RIM_DARK), (4, 5, RIM_LIGHT))   # 离交界第几到第几个像素、什么色；第 1 个像素是交界那道线
RIM_ROW = ("草到头的地方", "草边：贴着交界一道深的，往草里渐亮，伸进草的整块", "草那侧")


# ── 一套 16 格的排法：从映射表推出每个格角是不是这一套自己的地形 ──────────────

def corner_grid(table: list[tuple[int, int]]) -> list[list[int]]:
    """映射表推出每个格角是不是这一套自己的地形（1 是），推法在 sheetlib；推不出一致的格角就停。"""
    try:
        return sheetlib.corner_grid(table, SIDE)
    except sheetlib.SheetLayoutError as error:
        raise SystemExit(f"[FAIL] {error}") from error


corners = sheetlib.corners


def layout_report(table: list[tuple[int, int]], grid: list[list[int]]) -> list[str]:
    wraps = grid[0] == grid[SIDE] and all(row[0] == row[SIDE] for row in grid)
    full = table[15]
    empty = table[0]
    return [
        f"一格 {U} 像素；一套 {SIDE}x{SIDE}；开阔地整块 {BLOCK}x{BLOCK}",
        f"映射表推得出一致的格角：这张 {SIDE}x{SIDE} 能当一整张画；上下左右{'首尾相接' if wraps else '不首尾相接'}",
        f"满格在 {full}，空格在 {empty}",
    ]


# ── 文字：项目那套 12 像素字，按整数倍放大，不抗锯齿 ─────────────────────────

USED_TEXT: list[str] = []


def font(times: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(str(FONT), 12 * times)


def text(draw: ImageDraw.ImageDraw, xy: tuple[int, int], s: str, times: int = 2,
         fill: tuple[int, int, int] = INK) -> int:
    """画一行字，返回占的宽度。"""
    USED_TEXT.append(s)
    f = font(times)
    draw.text(xy, s, font=f, fill=fill)
    return int(draw.textlength(s, font=f))


def wrap(draw: ImageDraw.ImageDraw, s: str, width: int, times: int = 2) -> list[str]:
    """按字折行：中文没有词间空格，逐字累加到放不下为止。"""
    f = font(times)
    lines, line = [], ""
    for ch in s:
        # 收尾的标点不放到行首：放不下也跟在上一行末尾
        if draw.textlength(line + ch, font=f) > width and line and ch not in CLOSING:
            lines.append(line)
            line = ""
        line += ch
    if line:
        lines.append(line)
    return lines


def para(draw: ImageDraw.ImageDraw, xy: tuple[int, int], s: str, width: int, times: int = 2,
         fill: tuple[int, int, int] = INK, gap: int = 6) -> int:
    """画一段会折行的字，返回下一段的 y。"""
    x, y = xy
    step = 16 * times + gap
    for line in wrap(draw, s, width, times):
        text(draw, (x, y), line, times, fill)
        y += step
    return y


def missing_glyphs() -> list[str]:
    """样板上写过的字里，项目那套字体没有的那几个。Pillow 画一个没有的字照样画出一个方框，不报错，所以要查表。"""
    has = glyph_lookup(FONT.read_bytes())
    chars = sorted({ch for s in USED_TEXT for ch in s if not ch.isspace()})
    return [ch for ch in chars if not has(ord(ch))]


def glyph_lookup(data: bytes):
    """读 TrueType 字体的 cmap 表，交回「这个码位有没有字」。只认 format 12（全 Unicode）与 format 4（基本平面），
    项目那套字体用的就是这两种；认不出就停，不当成都有。"""
    def u16(at: int) -> int:
        return struct.unpack_from(">H", data, at)[0]

    def u32(at: int) -> int:
        return struct.unpack_from(">I", data, at)[0]

    if data[:4] == b"ttcf":
        raise SystemExit("[FAIL] 字体是一个字体集（.ttc），查不了缺哪几个字")
    tables = {data[12 + 16 * i:16 + 16 * i]: u32(20 + 16 * i) for i in range(u16(4))}
    if b"cmap" not in tables:
        raise SystemExit("[FAIL] 字体里没有 cmap 表，查不了缺哪几个字")
    cmap = tables[b"cmap"]
    subs = {(u16(cmap + 4 + 8 * i), u16(cmap + 6 + 8 * i)): cmap + u32(cmap + 8 + 8 * i) for i in range(u16(cmap + 2))}
    for key in ((3, 10), (0, 6), (0, 4), (3, 1), (0, 3)):
        at = subs.get(key)
        if at is not None and u16(at) == 12:
            groups = [(u32(at + 16 + 12 * g), u32(at + 20 + 12 * g), u32(at + 24 + 12 * g)) for g in range(u32(at + 12))]

            def in_groups(cp: int) -> bool:
                return any(start <= cp <= end and first + cp - start != 0 for start, end, first in groups)
            return in_groups
        if at is not None and u16(at) == 4:
            seg = u16(at + 6) // 2
            ends, starts = at + 14, at + 16 + 2 * seg
            deltas, offsets = starts + 2 * seg, starts + 4 * seg

            def in_segments(cp: int) -> bool:
                for i in range(seg):
                    if u16(ends + 2 * i) < cp:
                        continue
                    start = u16(starts + 2 * i)
                    if start > cp:
                        return False
                    ro = u16(offsets + 2 * i)
                    glyph = cp if ro == 0 else u16(offsets + 2 * i + ro + 2 * (cp - start))
                    return glyph != 0 and (glyph + u16(deltas + 2 * i)) & 0xFFFF != 0
                return False
            return in_segments
    raise SystemExit(f"[FAIL] 字体的 cmap 里没有认得的子表（只认 format 12 与 4），有的是 {sorted(subs)}")


# ── 放大样板里的几样图形 ──────────────────────────────────────────────────────

def checker(draw: ImageDraw.ImageDraw, box: tuple[int, int, int, int], size: int = 8) -> None:
    """格子图案表示透明：游戏里这里露出下面那一种。"""
    x0, y0, x1, y1 = box
    for y in range(y0, y1, size):
        for x in range(x0, x1, size):
            c = CHECK[((x - x0) // size + (y - y0) // size) % 2]
            draw.rectangle((x, y, min(x + size, x1) - 1, min(y + size, y1) - 1), fill=c)


def tag_box(draw: ImageDraw.ImageDraw, cx: int, cy: int, labels: list[str]) -> None:
    """在一格正中叠几行标签，底下垫一块底色，压在四角颜色上也读得清。"""
    f = font(2)
    widths = [int(draw.textlength(s, font=f)) for s in labels]
    h = 26 * len(labels)
    w = max(widths) + 8
    x0, y0 = cx - w // 2, cy - h // 2
    draw.rectangle((x0, y0, x0 + w - 1, y0 + h - 1), fill=BG, outline=EDGE)
    for i, (s, lw) in enumerate(zip(labels, widths)):
        text(draw, (cx - lw // 2, y0 + 1 + 26 * i), s, 2)


def own_px(quads: tuple[int, int, int, int], x: int, y: int) -> bool:
    """1:1 一格里 (x, y) 那个像素是不是这一套自己的地形。

    拐角那几格（一个角或三个角是自己的，或者对角两个）画成半径半格、圆心在格角的四分之一圆，圆弧从同样那两个
    格边中点进出；两个相邻的角是自己的那几格是一条直边。所以格边上交界从哪儿穿过去，跟直角的画法一样。
    """
    tl, tr, bl, br = quads
    n = tl + tr + bl + br
    u, v, half = x + .5, y + .5, U / 2
    quad = tl if u < half and v < half else tr if v < half else bl if u < half else br
    if n in (0, 4) or (n == 2 and tl != br):
        return bool(quad)
    near = [c for cx, cy, c in ((0, 0, tl), (U, 0, tr), (0, U, bl), (U, U, br)) if math.hypot(u - cx, v - cy) <= half]
    return all(c == 1 for c in near) if n == 3 else any(c == 1 for c in near)


def own_grown(quads: tuple[int, int, int, int], x: int, y: int, r: int) -> bool:
    """own_px 那一块往外长 r 像素（r 为负就往里缩）之后，(x, y) 那个像素在不在里面。r 为 0 时跟 own_px 一样。

    直边平移 r；拐角照旧是圆心在格角的四分之一圆，半径加 r（三个角是自己的那种减 r）。所以格边上，长过之后的边照样
    落在同一处（格边中点往外挪 r），同一类格边逐像素一样那条照旧成立。|r| 不到半格时，满格与空格里也长不进去。
    """
    tl, tr, bl, br = quads
    n = tl + tr + bl + br
    u, v, half = x + .5, y + .5, U / 2
    if n in (0, 4):
        return n == 4
    if n == 2 and tl != br:
        if tl and tr:
            return v < half + r
        if bl and br:
            return v > half - r
        return u < half + r if tl and bl else u > half - r
    corner = ((0, 0, tl), (U, 0, tr), (0, U, bl), (U, U, br))
    if n == 3:
        cx, cy, _ = next(c for c in corner if c[2] == 0)
        return math.hypot(u - cx, v - cy) > half - r
    return any(c and math.hypot(u - cx, v - cy) < half + r for cx, cy, c in corner)


def rim_sides(key: str) -> list[int]:
    """这一套里草边标在哪侧：+1 这一套自己那侧（草就是这一套），-1 下面那一种那侧（草在它下面）。"""
    i = [k for k, _n, _c in TERRAINS].index(key)
    return [s for s, k in ((+1, key), (-1, TERRAINS[i - 1][0] if i else None)) if k in RIM_TERRAINS]


def rim_px(key: str, quads: tuple[int, int, int, int]) -> dict[tuple[int, int], tuple[int, int, int]]:
    """这一套里一格（1:1）的草边像素：{(x, y): 颜色}，离交界第几个像素用什么色照 RIM_PX。"""
    out: dict[tuple[int, int], tuple[int, int, int]] = {}
    for side in rim_sides(key):
        for a, b, colour in RIM_PX:
            for y in range(U):
                for x in range(U):
                    if side > 0:
                        hit = own_grown(quads, x, y, 1 - a) and not own_grown(quads, x, y, -b)
                    else:
                        hit = own_grown(quads, x, y, b) and not own_grown(quads, x, y, a - 1)
                    if hit:
                        out[(x, y)] = colour
    return out


def draw_set(draw: ImageDraw.ImageDraw, ox: int, oy: int, key: str, color: tuple[int, int, int],
             table: list[tuple[int, int]], grid: list[list[int]]) -> None:
    code_at = {xy: code for code, xy in enumerate(table)}
    half = CELL // 2
    for y in range(SIDE):
        for x in range(SIDE):
            px, py = ox + x * CELL, oy + y * CELL
            quads = corners(grid, x, y)
            checker(draw, (px, py, px + CELL, py + CELL))
            for qy in range(U):
                for qx in range(U):
                    if own_px(quads, qx, qy):
                        draw.rectangle((px + qx * S, py + qy * S, px + qx * S + S - 1, py + qy * S + S - 1), fill=color)
            for (qx, qy), colour in rim_px(key, quads).items():
                draw.rectangle((px + qx * S, py + qy * S, px + qx * S + S - 1, py + qy * S + S - 1), fill=colour)
            draw.rectangle((px, py, px + CELL - 1, py + CELL - 1), outline=LINE)
            boundary(draw, px, py, key, quads)
            code = code_at[(x, y)]
            if code in (0, 15):
                tag_box(draw, px + half, py + half, ["满" if code == 15 else "空"])
    draw.rectangle((ox - 1, oy - 1, ox + SIDE * CELL, oy + SIDE * CELL), outline=EDGE, width=2)


def crossings(quads: tuple[int, int, int, int]) -> list[tuple[str, str]]:
    """一格里交界从哪几条格边的中点穿过：(格边, 这种地形在交界的哪一侧)。

    格边是左、右、上、下，顺序固定；哪一侧的说法同 LINES 里的方向。放大样板与 1:1 底稿都照这一份画线，
    两张上的线才一段对一段。
    """
    tl, tr, bl, br = quads
    found = []
    for edge, a, b, axis in (("左", tl, bl, "竖"), ("右", tr, br, "竖"), ("上", tl, tr, "横"), ("下", bl, br, "横")):
        if a != b:
            found.append((edge, ("北" if b else "南") if axis == "竖" else ("西" if b else "东")))
    return found


def line_look(key: str, side: str) -> tuple[tuple[int, int, int], bool]:
    """这一段交界的线用什么颜色；第二项为真是灰线以外那几种（放大样板里画粗线）。"""
    for sides, colour, *_words in LINES[key]:
        if side in sides:
            return colour, colour != DIM
    raise SystemExit(f"[FAIL] LINES 里「{key}」那一套没列「{side}」这个方向")


EDGE_MID = {"左": (0, U / 2), "右": (U, U / 2), "上": (U / 2, 0), "下": (U / 2, U)}


def arcs(quads: tuple[int, int, int, int]) -> list[tuple[str, str, tuple[int, int] | None]]:
    """一格里交界每一段怎么走：(格边, 这种地形在交界哪一侧, 圆心)。圆心是那一段四分之一圆的圆心（格角，1:1 坐标）：
    一个角或对角两个角是自己的，圆心在自己的那个角上；三个角是自己的，圆心在空出来的那个角上。None 是直边，
    从格边中点连到格心。每一段只画半条圆弧，从格边中点到圆弧正中，另一半归另一条格边。"""
    tl, tr, bl, br = quads
    n = tl + tr + bl + br
    ends = {"左": ((0, 0, tl), (0, U, bl)), "右": ((U, 0, tr), (U, U, br)),
            "上": ((0, 0, tl), (U, 0, tr)), "下": ((0, U, bl), (U, U, br))}
    out = []
    for edge, side in crossings(quads):
        if n == 2 and tl != br:
            out.append((edge, side, None))
            continue
        want = 0 if n == 3 else 1
        a, b = ends[edge]
        cx, cy, _ = a if a[2] == want else b
        out.append((edge, side, (cx, cy)))
    return out


def half_arc(edge: str, centre: tuple[int, int]) -> tuple[float, float]:
    """那半条圆弧的角度范围：从格边中点那一头到圆弧正中（朝格心那一头），差 45 度。"""
    cx, cy = centre
    mx, my = EDGE_MID[edge]
    start = math.atan2(my - cy, mx - cx)
    mid = math.atan2(U / 2 - cy, U / 2 - cx)
    sweep = (mid - start + math.pi) % (2 * math.pi) - math.pi
    return start, sweep


def boundary(draw: ImageDraw.ImageDraw, px: int, py: int, key: str,
             quads: tuple[int, int, int, int]) -> None:
    """放大样板：交界从格边中点穿过去。直边从格边中点连到格心；拐角画半径半格的圆弧。按每一段在哪一侧上色。"""
    for edge, side, centre in arcs(quads):
        colour, special = line_look(key, side)
        width = 7 if special else 3
        if centre is None:
            mx, my = EDGE_MID[edge]
            draw.line(((px + mx * S, py + my * S), (px + CELL // 2, py + CELL // 2)), fill=colour, width=width)
            continue
        start, sweep = half_arc(edge, centre)
        pts = [(px + (centre[0] + U / 2 * math.cos(start + sweep * k / 12)) * S,
                py + (centre[1] + U / 2 * math.sin(start + sweep * k / 12)) * S) for k in range(13)]
        draw.line(pts, fill=colour, width=width, joint="curve")


def band(draw: ImageDraw.ImageDraw, px: int, py: int, key: str,
         quads: tuple[int, int, int, int]) -> None:
    """1:1 底稿：同样那几段线，两像素宽，骑在交界上（两侧各一像素），颜色同放大样板。直边从格边连到格心，拐角沿圆弧。"""
    h, last = U // 2, U - 1
    boxes = {"左": (0, h - 1, h, h), "右": (h - 1, h - 1, last, h), "上": (h - 1, 0, h, h), "下": (h - 1, h - 1, h, last)}
    for edge, side, centre in arcs(quads):
        fill = line_look(key, side)[0] + (255,)
        if centre is None:
            x0, y0, x1, y1 = boxes[edge]
            draw.rectangle((px + x0, py + y0, px + x1, py + y1), fill=fill)
            continue
        start, sweep = half_arc(edge, centre)
        for y in range(U):
            for x in range(U):
                r = math.hypot(x + .5 - centre[0], y + .5 - centre[1])
                if not h - 1 <= r < h + 1:
                    continue
                a = (math.atan2(y + .5 - centre[1], x + .5 - centre[0]) - start + math.pi) % (2 * math.pi) - math.pi
                if min(0, sweep) - 0.02 <= a <= max(0, sweep) + 0.02:
                    draw.point((px + x, py + y), fill=fill)


TABLE_X = (48, 264, 880)   # 表里三栏从哪儿起（相对左边距）：在哪、画什么、画在交界哪一侧


def line_table(draw: ImageDraw.ImageDraw, y: int, inner: int) -> int:
    """每种颜色的线一行：在哪、画什么、画在交界哪一侧。字压到下一栏就停。"""
    f = font(2)
    ends = [*TABLE_X[1:], inner]
    for x, head in zip(TABLE_X, ("在哪", "画什么", "画在交界哪一侧")):
        text(draw, (M + x, y), head, 2, DIM)
    y += 40

    def row(words: tuple[str, ...]) -> None:
        for x, end, s in zip(TABLE_X, ends, words):
            if x + draw.textlength(s, font=f) > end - 12:
                raise SystemExit(f"[FAIL] 表里「{s}」这一栏放不下")
            text(draw, (M + x, y), s, 2)

    for key, _name, _colour in TERRAINS:
        for _sides, colour, *words in LINES.get(key, []):
            draw.line((M, y + 14, M + 32, y + 14), fill=colour, width=7 if colour != DIM else 3)
            row(tuple(words))
            y += 38
    # 草边那一行：样板上是一道深的挨着交界、一道浅的在外面，图例也画成这样
    draw.rectangle((M, y + 8, M + 15, y + 20), fill=RIM_DARK)
    draw.rectangle((M + 16, y + 8, M + 32, y + 20), fill=RIM_LIGHT)
    row(RIM_ROW)
    return y + 38


# ── 四条边为什么画的不一样：画面像从南边斜上方往下看 ─────────────────────────────
# 几张示意：每一段画的东西涂成它那条线的颜色（高处那张没有线，用崖那几块的石色）。只示意在哪、什么形状，不是素材。

FZ = 4                                   # 示意图放大几倍
SCENE_W, SCENE_H, CUT_H = 64, 48, 28     # 俯视示意与剖面示意多大（1:1 像素）


def scene_pond() -> Image.Image:
    """水塘往下凹：北岸露整面墙，东西两岸只露一窄条，南岸看不见墙、只有草簇压在水上。"""
    img = Image.new("RGBA", (SCENE_W, SCENE_H), TERRAINS[1][2] + (255,))
    d = ImageDraw.Draw(img)
    d.rectangle((12, 10, 51, 39), fill=TERRAINS[2][2] + (255,))
    d.rectangle((12, 10, 51, 15), fill=RED + (255,))
    d.rectangle((12, 16, 13, 39), fill=PURPLE + (255,))
    d.rectangle((50, 16, 51, 39), fill=PURPLE + (255,))
    for tx in range(17, 48, 6):
        d.polygon(((tx - 2, 39), (tx, 36), (tx + 2, 39)), fill=YELLOW + (255,))
    d.rectangle((11, 9, 52, 40), outline=RIM_DARK + (255,))     # 水塘四周草那侧的草边，画在浅水那一套里
    d.rectangle((10, 8, 53, 41), outline=RIM_LIGHT + (255,))
    return img


def scene_deep() -> Image.Image:
    """深水是浅水底下的坑：北边露坑壁，别的边只有坑沿一道细线。"""
    img = Image.new("RGBA", (SCENE_W, SCENE_H), TERRAINS[2][2] + (255,))
    d = ImageDraw.Draw(img)
    d.rectangle((14, 12, 49, 37), fill=TERRAINS[3][2] + (255,))
    d.rectangle((14, 12, 49, 16), fill=ORANGE + (255,))
    for box in ((14, 17, 14, 37), (49, 17, 49, 37), (14, 37, 49, 37)):
        d.rectangle(box, fill=DIM + (255,))
    return img


def scene_high() -> Image.Image:
    """高处往上凸，跟水塘反过来：南边露整面崖，东西只露一窄条暗石，北边只有石沿。"""
    img = Image.new("RGBA", (SCENE_W, SCENE_H), TERRAINS[1][2] + (255,))
    d = ImageDraw.Draw(img)
    d.rectangle((12, 24, 51, 35), fill=STONE_PH + (255,))
    d.rectangle((12, 24, 51, 25), fill=STONE_TOP + (255,))
    d.rectangle((12, 6, 51, 7), fill=STONE_TOP + (255,))
    d.rectangle((12, 6, 13, 35), fill=STONE_SIDE + (255,))
    d.rectangle((50, 6, 51, 35), fill=STONE_SIDE + (255,))
    return img


def scene_grass() -> Image.Image:
    """草比土高一点：四边都有探出去的草簇，影只落在南边。"""
    img = Image.new("RGBA", (SCENE_W, SCENE_H), TERRAINS[0][2] + (255,))
    d = ImageDraw.Draw(img)
    d.rectangle((12, 10, 51, 37), fill=TERRAINS[1][2] + (255,))
    d.rectangle((12, 10, 51, 37), outline=RIM_DARK + (255,))     # 草自己那一圈草边
    d.rectangle((13, 11, 50, 36), outline=RIM_LIGHT + (255,))
    d.rectangle((12, 38, 51, 39), fill=BROWN + (255,))
    for tx in range(17, 48, 6):
        d.polygon(((tx - 2, 9), (tx, 6), (tx + 2, 9)), fill=DIM + (255,))
        d.polygon(((tx - 2, 38), (tx, 41), (tx + 2, 38)), fill=BROWN + (255,))
    for ty in range(15, 34, 6):
        d.polygon(((11, ty - 2), (8, ty), (11, ty + 2)), fill=DIM + (255,))
        d.polygon(((52, ty - 2), (55, ty), (52, ty + 2)), fill=DIM + (255,))
    return img


def hidden(d: ImageDraw.ImageDraw, box: tuple[int, int, int, int], gap: tuple[int, int, int]) -> None:
    """剖面里背着你、看不见的那一面画成虚线：灰一段、gap 一段（gap 用那一面旁边的颜色）。"""
    x0, y0, x1, y1 = box
    for y in range(y0, y1 + 1):
        d.rectangle((x0, y, x1, y), fill=(DIM if (y - y0) % 2 == 0 else gap) + (255,))


def cut_pond() -> Image.Image:
    """水塘南北剖开（左北右南）：北岸那面墙朝着你，南岸那面背着你。"""
    img = Image.new("RGBA", (SCENE_W, CUT_H), BG + (255,))
    d = ImageDraw.Draw(img)
    dirt, grass = TERRAINS[0][2] + (255,), TERRAINS[1][2] + (255,)
    for x0, x1 in ((0, 11), (52, 63)):
        d.rectangle((x0, 10, x1, 27), fill=dirt)
        d.rectangle((x0, 10, x1, 11), fill=grass)
    d.rectangle((12, 24, 51, 27), fill=dirt)
    d.rectangle((14, 16, 49, 23), fill=TERRAINS[2][2] + (255,))
    d.rectangle((12, 16, 13, 23), fill=STONE_PH + (255,))
    d.rectangle((50, 16, 51, 23), fill=STONE_PH + (255,))
    d.rectangle((12, 10, 13, 15), fill=RED + (255,))
    hidden(d, (50, 10, 51, 15), BG)
    return img


def cut_deep() -> Image.Image:
    """深水南北剖开（左北右南）：水面平的一整片，坑的北壁朝着你，南壁背着你。"""
    img = Image.new("RGBA", (SCENE_W, CUT_H), BG + (255,))
    d = ImageDraw.Draw(img)
    dirt = TERRAINS[0][2] + (255,)
    d.rectangle((0, 6, 63, 27), fill=TERRAINS[2][2] + (255,))
    d.rectangle((14, 14, 49, 23), fill=TERRAINS[3][2] + (255,))
    d.rectangle((0, 14, 13, 27), fill=dirt)
    d.rectangle((50, 14, 63, 27), fill=dirt)
    d.rectangle((14, 24, 49, 27), fill=dirt)
    d.rectangle((14, 14, 15, 23), fill=ORANGE + (255,))
    hidden(d, (48, 14, 49, 23), TERRAINS[3][2])
    return img


def cut_high() -> Image.Image:
    """高处南北剖开（左北右南）：南边那面崖朝着你，北边那面背着你，只看得到高处边上那道石沿。"""
    img = Image.new("RGBA", (SCENE_W, CUT_H), BG + (255,))
    d = ImageDraw.Draw(img)
    dirt, grass = TERRAINS[0][2] + (255,), TERRAINS[1][2] + (255,)
    d.rectangle((0, 22, 63, 27), fill=dirt)
    d.rectangle((0, 22, 63, 23), fill=grass)
    d.rectangle((12, 8, 51, 21), fill=dirt)
    d.rectangle((12, 8, 51, 9), fill=grass)
    hidden(d, (12, 10, 13, 21), BG)
    d.rectangle((12, 8, 13, 9), fill=STONE_TOP + (255,))
    d.rectangle((50, 8, 51, 21), fill=STONE_PH + (255,))
    return img


def paste_zoomed(img: Image.Image, piece: Image.Image, xy: tuple[int, int]) -> None:
    big = piece.resize((piece.width * FZ, piece.height * FZ), Image.NEAREST)
    img.paste(big.convert("RGB"), xy)
    ImageDraw.Draw(img).rectangle((xy[0] - 1, xy[1] - 1, xy[0] + big.width, xy[1] + big.height), outline=EDGE)


def eye_and_arrow(draw: ImageDraw.ImageDraw, x: int, y: int, target: tuple[float, float]) -> None:
    """剖面右上角一只眼睛（看的人在南边斜上方），一条视线指到看得见的那一面。target 是 1:1 像素坐标。"""
    ex, ey = x + 60 * FZ, y + 3 * FZ
    draw.ellipse((ex - 10, ey - 6, ex + 10, ey + 6), outline=INK, width=2)
    draw.ellipse((ex - 3, ey - 3, ex + 3, ey + 3), fill=INK)
    sx, sy = ex - 12, ey + 4
    tx, ty = x + target[0] * FZ, y + target[1] * FZ
    draw.line((sx, sy, tx, ty), fill=INK, width=2)
    angle = math.atan2(ty - sy, tx - sx)
    for turn in (2.6, -2.6):
        draw.line((tx, ty, tx + 12 * math.cos(angle + turn), ty + 12 * math.sin(angle + turn)), fill=INK, width=2)


def draw_faces(img: Image.Image, d: ImageDraw.ImageDraw, y: int, inner: int) -> int:
    text(d, (M, y), "四条边为什么画的不一样", 3)
    y += 60
    y = para(d, (M, y), "画面像从南边斜上方往下看：朝南的面整面看得见，朝东、朝西的面只露一窄条，朝北的面看不见。",
             inner) + 4
    y = para(d, (M, y), "下面几张只是示意：每一段要画的部分涂成它那条线的颜色，只说在哪、什么形状；多宽、什么花纹你定。",
             inner, fill=DIM) + 16
    scenes = [
        ("水塘 · 往下凹", scene_pond(), cut_pond(), (14, 12),
         "北岸的墙面朝着你，整面看得见；南岸的背着你，看不见。"),
        ("深水 · 浅水底下的坑", scene_deep(), cut_deep(), (16, 18),
         "水面是平的一整片。坑的北壁朝着你，隔着水看得见；南壁背着你。"),
        ("高处 · 往上凸", scene_high(), cut_high(), (52, 14),
         "南边的崖面朝着你，看得见；北边的背着你，只看到一道石沿。"),
        ("草 · 比土高一点", scene_grass(), None, None,
         "光从画面正上方照下来，影都落在正下方，所以草只有南边有影。"),
    ]
    sw = SCENE_W * FZ
    gap = (inner - len(scenes) * sw) // (len(scenes) - 1)
    f = font(2)
    top = y + 36
    bottom = top
    for i, (title, view, cut, target, note) in enumerate(scenes):
        x = M + i * (sw + gap)
        if d.textlength(title, font=f) > sw:
            raise SystemExit(f"[FAIL] 示意图标题「{title}」一行放不下")
        text(d, (x, y), title, 2)
        paste_zoomed(img, view, (x, top))
        cy = top + SCENE_H * FZ + 16
        if cut is not None:
            paste_zoomed(img, cut, (x, cy))
            eye_and_arrow(d, x, cy, target)
            tag_box(d, x + 18, cy + CUT_H * FZ - 18, ["北"])
            tag_box(d, x + sw - 18, cy + CUT_H * FZ - 18, ["南"])
            cy += CUT_H * FZ + 12
        bottom = max(bottom, para(d, (x, cy), note, sw))
    return bottom + 24


def draw_block(draw: ImageDraw.ImageDraw, ox: int, oy: int, color: tuple[int, int, int]) -> None:
    draw.rectangle((ox, oy, ox + BLOCK * CELL - 1, oy + BLOCK * CELL - 1), fill=color)
    for i in range(1, BLOCK):
        for j in range(0, BLOCK * CELL, 8):
            draw.point((ox + i * CELL, oy + j), fill=EDGE)
            draw.point((ox + j, oy + i * CELL), fill=EDGE)
    draw.rectangle((ox - 1, oy - 1, ox + BLOCK * CELL, oy + BLOCK * CELL), outline=EDGE, width=2)
    tag_box(draw, ox + BLOCK * CELL // 2, oy + BLOCK * CELL // 2, ["开阔地整块", f"{BLOCK}×{BLOCK} 格起步", "四边无缝"])



def checker_tile(piece: Image.Image) -> Image.Image:
    """把一块 1:1 的示意放大，透明的地方垫格子图案。"""
    tile = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    checker(ImageDraw.Draw(tile), (0, 0, CELL, CELL))
    tile.alpha_composite(piece.resize((CELL, CELL), Image.NEAREST))
    return tile.convert("RGB")


def demo_image(pieces: dict[tuple[int, int], tuple[str, str | None]]) -> Image.Image:
    """1:1 拼好的样子：地面一律刷草（高处立在草上），先叠底下那一层，再叠崖边。"""
    img = Image.new("RGBA", (DEMO_W * U, DEMO_H * U), TERRAINS[1][2] + (255,))
    for (x, y), (base, edge) in pieces.items():
        img.alpha_composite(cliff_cell(base, edge), (x * U, y * U))
    return img


def draw_demo(img: Image.Image, d: ImageDraw.ImageDraw, y: int, inner: int) -> int:
    """崖那一片下面：只用那几种格拼两块大小不一样的高处，格线画成虚点，几处标字。"""
    pieces, labels = cliff_demo()
    text(d, (M, y), "拼好的样子（示意）", 2)
    y += 36
    cell = U * DZ
    w, h = DEMO_W * cell, DEMO_H * cell
    if w > inner:
        raise SystemExit(f"[FAIL] 拼好的样子 {w} 像素宽，放不下 {inner}")
    img.paste(demo_image(pieces).resize((w, h), Image.NEAREST).convert("RGB"), (M, y))
    for gx in range(1, DEMO_W):
        for gy in range(0, h, 6):
            d.point((M + gx * cell, y + gy), fill=EDGE)
    for gy in range(1, DEMO_H):
        for gx in range(0, w, 6):
            d.point((M + gx, y + gy * cell), fill=EDGE)
    d.rectangle((M - 1, y - 1, M + w, y + h), outline=EDGE, width=2)
    for cx, cy, s in labels:
        tag_box(d, M + int(cx * cell), y + int(cy * cell), [s])
    y += h + 12
    return para(d, (M, y), "两块都只用上面那几种格：左边土顶、崖面中间叠两行，右边草顶、崖面中间不叠。",
                inner, fill=DIM) + 10


EDGE_MARK = (230, 90, 160)   # 样板上崖边那几格的框


def draw_cliffs(img: Image.Image, d: ImageDraw.ImageDraw, y: int, inner: int) -> int:
    text(d, (M, y), "崖与楼梯", 3)
    y += 60
    y = para(d, (M, y), "照星露谷：顶面能走，崖面挡人，从南边的楼梯上去。崖在 Godot 里是两层普通格子，"
             "底下一层刷顶面、崖面、楼梯，上面一层「崖边」刷在高处最外一圈。", inner, fill=DIM) + 10
    top = y + 36
    for x, cy, base, edge, labels in CLIFF:
        px, py = M + x * CELL, top + cy * CELL
        img.paste(checker_tile(cliff_cell(base, edge)), (px, py))
        d.rectangle((px, py, px + CELL - 1, py + CELL - 1), outline=LINE)
        if edge:
            d.rectangle((px + 2, py + 2, px + CELL - 3, py + CELL - 3), outline=EDGE_MARK, width=2)
        if labels:
            tag_box(d, px + CELL // 2, py + CELL // 2, labels)
    for gx, gy, w, h, title in CLIFF_GROUPS:
        x0, y0 = M + gx * CELL, top + gy * CELL
        d.rectangle((x0 - 1, y0 - 1, x0 + w * CELL, y0 + h * CELL), outline=EDGE, width=2)
        # 紧挨着上一组的那一组，标题写在框的右边，免得压在上一组最后一行的字上
        text(d, (x0, y0 - 32) if gy == 0 else (x0 + w * CELL + 16, y0 + 8), title, 2)
    y = top + CLIFF_H * CELL + 30
    y = draw_demo(img, d, y, inner)
    return bullets(d, M, y, inner, [
        "底下那一层：顶面就是上面那块整块（土顶用裸土，草顶用草），崖面三行 4 格一循环，楼梯一格三级。",
        "崖顶、崖脚各一行，中间那一行叠几行崖就多高；楼梯左、中、右，中间那一列接几次楼梯就多宽。",
        "崖边那几格（粉框）：曲线外面画平的草色、不收草边，挨着曲线一道描边，北边一道亮边、两边一道暗边，再往里留透明。",
        "北沿、西边、东边每一格两头一样宽，几种起伏随便挨着；四个角一格画完。",
        "草顶另画北沿、两个北角和崖顶那一行；西边、东边、崖脚两个角跟土顶共用。",
        "高处是方的、互不挨着，四周至少留一格草；楼梯只开在南边，两边各留一格崖面；崖不挨水，顶上不放水。",
        "画崖边时在最底下垫一层顶面与崖面，看得到曲线里面露出来的样子；交图前删掉那一层。",
        "碰撞在 Godot 里画：崖面整格挡；楼梯的路不挡；北沿与两边贴着曲线挡一窄条。",
    ])


def bullets(draw: ImageDraw.ImageDraw, x: int, y: int, width: int, items: list[str]) -> int:
    for s in items:
        text(draw, (x, y), "·", 2, DIM)
        y = para(draw, (x + 20, y), s, width - 20) + 6
    return y


M = 48
FREE = U // 2 - 1   # 交界一侧最多几个像素：半格减掉格角那一个


def render_guide(table: list[tuple[int, int]], grid: list[list[int]]) -> Image.Image:
    width = 2 * M + TERRAIN_W * CELL
    img = Image.new("RGB", (width, 5200), BG)
    d = ImageDraw.Draw(img)
    d.fontmode = "1"
    inner = width - 2 * M
    y = M
    # 画的是夏天那一张：草走 moss（夏季以它为主），别的季节照换色表从这一张换（设计仓《季节换色重着色贴图》）
    text(d, (M, y), "基地室外图块表 · 样板（夏）", 3)
    y += 60
    rows = CLIFF_Y + CLIFF_H
    y = para(d, (M, y), f"1:1 导出，一格 {U} 像素，整张 {TERRAIN_W}×{rows} 格（{TERRAIN_W * U}×{rows * U} 像素）。"
             f"色块只占位，颜色都不在色板里；每块的位置照这张画，定了不挪；以后加块只往下加行，宽度不变。", inner, fill=DIM)
    y += 10
    y = para(d, (M, y), "叠放：裸土 → 草 → 浅水 → 深水，右边的叠在左边上。", inner)
    lx = M
    d.rectangle((lx, y + 4, lx + 31, y + 27), fill=TERRAINS[1][2], outline=EDGE)
    lx += 40 + text(d, (lx + 40, y), "这一套自己的地形，不透明", 2) + 40
    checker(d, (lx, y + 4, lx + 32, y + 28))
    d.rectangle((lx, y + 4, lx + 31, y + 27), outline=EDGE)
    lx += 40 + text(d, (lx + 40, y), "透明，游戏里露出左边那一种的整块", 2) + 40
    d.rectangle((lx, y + 4, lx + 15, y + 27), fill=RIM_DARK)
    d.rectangle((lx + 16, y + 4, lx + 31, y + 27), fill=RIM_LIGHT)
    if lx + 40 + text(d, (lx + 40, y), "草边：草到哪里收都画这一圈", 2) > M + inner:
        raise SystemExit("[FAIL] 样板最上面那一行图例放不下")
    y += 56
    for i, (key, name, color) in enumerate(TERRAINS):
        sheet = SHEET.terrains[i]
        ox = M + column_of(i) * CELL
        head = f"{name} · 最下面" if i == 0 else f"{name} · 叠在{TERRAINS[i - 1][1]}上"
        text(d, (ox, y), head, 2)
        top = y + 36
        if sheet.set is None:
            d.rectangle((ox, top, ox + SIDE * CELL - 1, top + SIDE * CELL - 1), outline=LINE)
            para(d, (ox + 16, top + 70), "裸土在最下面，只要下面那一块。", SIDE * CELL - 32)
        else:
            draw_set(d, ox, top + (sheet.set[1] - SET_Y) * CELL, key, color, table, grid)
        draw_block(d, M + sheet.block.column * CELL, top + (sheet.block.row - SET_Y) * CELL, color)
    y += 36 + TERRAIN_H * CELL + 30
    y = line_table(d, y, inner) + 16
    rim_sets = "、".join(f"{name}那一套" for key, name, _c in TERRAINS if rim_sides(key))
    y = para(d, (M, y), f"草边跟着草走：草到哪里收都一样，草在哪一套里到头就画在哪一套里，{rim_sets}都标了这一圈。"
             "叠在草上的那一套，草那侧的草边也归它画：草那一层在交界上是满的整块，画不出这一圈。"
             "立在草上的东西（崖、石头、房子）脚下不收草边。", inner, fill=DIM) + 24
    y = draw_faces(img, d, y, inner)
    return finish_guide(img, d, y, inner)


def finish_guide(img: Image.Image, d: ImageDraw.ImageDraw, y: int, inner: int) -> Image.Image:
    y = bullets(d, M, y, inner, [
        "彩线标的是交界从哪儿过，那一段画什么看上面那张表；彩线旁边一深一浅那一道是草边。格子图案是透明，游戏里露出左边那一种。",
        "交界只定死它从格边中点穿过去；拐角那几格画成圆弧，格子里面怎么弯你定。",
        f"交界每一侧最多画 {FREE} 像素：半格减掉格角那一个。",
        "「满」整格是这种地形，「空」整格透明。一套 16 格可以当一整张画，相邻的格本来就接得上。",
    ])
    y += 24
    y = draw_cliffs(img, d, y, inner) + 24
    text(d, (M, y), "都要守的", 3)
    y += 56
    y = bullets(d, M, y, inner, [
        "只用色板色；像素只有全透明、全不透明；1:1 导出。",
        "三套里同一侧、两端地形一样的格边逐像素一样，透明也算；崖边北沿、西边、东边那几格两头一样宽。",
        "开阔地整块四边无缝、崖面那一条左右无缝：Aseprite 里 View → Tiled Mode 边画边看。",
        "块的位置别挪：Aseprite 里格线设成 16×16、偏移 0（View → Grid → Grid Settings），挪完看边还压在原来那条线上。",
        "1:1 底稿 outdoor-sheet-template.png 放最底层对着画，交图前删掉。",
        "画完放 art-source/self-material/ 下，告诉我文件名。",
    ])
    return img.crop((0, 0, img.width, y + M))


def render_template(grid: list[list[int]]) -> Image.Image:
    """1:1 底稿：每一套的四角归属与交界线、每一块整块、崖那几块的示意。没有字，放在最底下一层对着画。

    放大样板画在格子里的标记，底稿上都要有，只少字、框与格线：作者对着底稿画，样板上有、底稿上没有的，
    他就得两张来回对。
    """
    img = Image.new("RGBA", (TERRAIN_W * U, (CLIFF_Y + CLIFF_H) * U), (0, 0, 0, 0))
    # 崖那一片：底下那一层的格照占位色；崖边那几格只画曲线外面的草色与描边、亮边暗边，里面透明（交上来也是透明）
    for x, y, base, edge, _labels in CLIFF:
        img.alpha_composite(edge_piece(edge) if edge else base_piece(base), (x * U, (CLIFF_Y + y) * U))
    d = ImageDraw.Draw(img)
    for i, (key, _name, color) in enumerate(TERRAINS):
        sheet = SHEET.terrains[i]
        if sheet.set is not None:
            for y in range(SIDE):
                for x in range(SIDE):
                    px, py = (sheet.set[0] + x) * U, (sheet.set[1] + y) * U
                    quads = corners(grid, x, y)
                    for qy in range(U):
                        for qx in range(U):
                            if own_px(quads, qx, qy):
                                d.point((px + qx, py + qy), fill=color + (255,))
                    for (qx, qy), colour in rim_px(key, quads).items():
                        d.point((px + qx, py + qy), fill=colour + (255,))
                    band(d, px, py, key, quads)
        bx, by = sheet.block.column * U, sheet.block.row * U
        d.rectangle((bx, by, bx + BLOCK * U - 1, by + BLOCK * U - 1), fill=color + (255,))
    return img


# ── 「按顺序叠」是什么意思：一小片构造的地图，按层拆开再叠起来 ─────────────────
# 地图守着那条纪律：水与裸土之间总隔一圈草，深水四周总是浅水。画法只示意，不是素材。

DEMO = [
    "DDDDGGGGGGGG",
    "DDDGGGGGGGGG",
    "DDGGGSSSSGGG",
    "DDGGSSWWSSGG",
    "DDGGSSWWSSGG",
    "DDDGGSSSSGGG",
    "DDDDGGGGGGGG",
    "DDDDDGGGGGGG",
]
ORDER = "DGSW"     # 裸土、草、浅水、深水
DS = 2             # 说明图放大几倍
DC = U * DS
BAND = DS * 3
STONE = (165, 160, 150)
STONE_DARK = (100, 98, 92)
SHADOW = (140, 95, 60)
DROP = (35, 60, 130)


def demo_at(x: int, y: int) -> int | None:
    if 0 <= y < len(DEMO) and 0 <= x < len(DEMO[0]):
        return ORDER.index(DEMO[y][x])
    return None


def demo_layer(level: int) -> Image.Image:
    """单独画出第 level 层（0 裸土 … 3 深水）：透明的地方就是透明。"""
    img = Image.new("RGBA", (len(DEMO[0]) * DC, len(DEMO) * DC), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    colour = TERRAINS[level][2] + (255,)
    for y in range(len(DEMO)):
        for x in range(len(DEMO[0])):
            t, px, py = demo_at(x, y), x * DC, y * DC
            if t >= level:
                d.rectangle((px, py, px + DC - 1, py + DC - 1), fill=colour)
            north, south = demo_at(x, y - 1), demo_at(x, y + 1)
            if level == 1 and t == 0 and north is not None and north >= 1:
                d.rectangle((px, py, px + DC - 1, py + BAND - 1), fill=SHADOW + (255,))
            if level == 2 and t >= 2:
                if demo_at(x - 1, y) == 1:
                    d.rectangle((px, py, px + BAND - 1, py + DC - 1), fill=STONE_DARK + (255,))
                if demo_at(x + 1, y) == 1:
                    d.rectangle((px + DC - BAND, py, px + DC - 1, py + DC - 1), fill=STONE_DARK + (255,))
                if north == 1:
                    d.rectangle((px, py, px + DC - 1, py + 2 * BAND - 1), fill=STONE + (255,))
                if south == 1:
                    d.rectangle((px, py + DC - BAND, px + DC - 1, py + DC - 1), fill=TERRAINS[1][2] + (255,))
            if level == 3 and t == 3 and north == 2:
                d.rectangle((px, py, px + DC - 1, py + BAND - 1), fill=DROP + (255,))
    return img


def panel(base: Image.Image, layer: Image.Image, xy: tuple[int, int], checkered: bool) -> None:
    w, h = layer.size
    tile = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    if checkered:
        checker(ImageDraw.Draw(tile), (0, 0, w, h))
    tile.alpha_composite(layer)
    base.paste(tile.convert("RGB"), xy)
    ImageDraw.Draw(base).rectangle((xy[0] - 1, xy[1] - 1, xy[0] + w, xy[1] + h), outline=EDGE)


def render_explain() -> Image.Image:
    pw, ph = len(DEMO[0]) * DC, len(DEMO) * DC
    gap = 40
    width = 2 * M + 3 * pw + 2 * gap
    img = Image.new("RGB", (width, 2600), BG)
    d = ImageDraw.Draw(img)
    d.fontmode = "1"
    inner = width - 2 * M
    y = M
    text(d, (M, y), "「按顺序叠」是什么意思", 3)
    y += 60
    y = para(d, (M, y), "跟 Aseprite 的图层一样：每种地形一层，上面那一层透明的地方露出下面那一层。"
             "下面是一小片构造的地图，先按层拆开，再叠起来。颜色与石墙、影都只是示意。", inner, fill=DIM) + 16
    layers = [demo_layer(i) for i in range(len(TERRAINS))]
    captions = [
        "第 1 层 裸土：一整块铺满",
        "第 2 层 草：只画草，土的地方透明；草落在土上的影画在这一层",
        "第 3 层 浅水：只画水，草的地方透明；石墙、暗的侧面、压在水上的草簇画在这一层",
        "第 4 层 深水：只画深水，浅水的地方透明；落下去的那一面画在这一层",
    ]
    composite = layers[0].copy()
    for layer in layers[1:]:
        composite.alpha_composite(layer)
    cells = [(layers[0], captions[0], False), (layers[1], captions[1], True), (layers[2], captions[2], True),
             (layers[3], captions[3], True), (composite, "游戏里从下往上叠起来，就是这样", False)]
    for row in (cells[:3], cells[3:]):
        top = y
        bottom = y
        for i, (layer, caption, checkered) in enumerate(row):
            x = M + i * (pw + gap)
            cy = para(d, (x, top), caption, pw)
            panel(img, layer, (x, cy + 4), checkered)
            bottom = max(bottom, cy + 4 + ph)
        y = bottom + 36
    return finish_explain(img, d, y, inner)


def finish_explain(img: Image.Image, d: ImageDraw.ImageDraw, y: int, inner: int) -> Image.Image:
    text(d, (M, y), "同一格，两种画法", 3)
    y += 60
    big = U * 8
    half = big // 2
    water, grass = TERRAINS[2][2], TERRAINS[1][2]
    options = [
        ("A 按顺序叠（推荐）", True,
         "浅水那一套里，北岸这一格只画水和石墙，草那一半留透明，游戏里露出第 2 层的草。"
         "所以草只在草那一层画：草那一套和草的整块。"),
        ("B 照旧配对", False,
         "这一格的草也要你画满。同一片草在「草与裸土」那一套里还要再画一遍，两处画得不一样也不报错。"),
    ]
    colw = inner // 2
    bottom = y
    for i, (title, transparent, note) in enumerate(options):
        x = M + i * colw
        text(d, (x, y), title, 2)
        ty = y + 36
        tile = Image.new("RGBA", (big, big), (0, 0, 0, 0))
        td = ImageDraw.Draw(tile)
        if transparent:
            checker(td, (0, 0, big, half))
        else:
            td.rectangle((0, 0, big - 1, half - 1), fill=grass + (255,))
        td.rectangle((0, half, big - 1, big - 1), fill=water + (255,))
        td.rectangle((0, half, big - 1, half + BAND * 4 - 1), fill=STONE + (255,))
        img.paste(tile.convert("RGB"), (x, ty))
        d.rectangle((x - 1, ty - 1, x + big, ty + big), outline=EDGE)
        bottom = max(bottom, para(d, (x + big + 20, ty), note, colw - big - 40))
        bottom = max(bottom, ty + big)
    return img.crop((0, 0, img.width, bottom + M))


def template_seam_errors(template: Image.Image, grid: list[list[int]]) -> list[str]:
    """底稿上每一套：同一侧、两端地形一样的格边要逐像素一样（作者对着底稿画，底稿自己先得守这一条）。"""
    bad = []
    for i, (_key, name, _c) in enumerate(TERRAINS):
        at = SHEET.terrains[i].set
        if at is None:
            continue
        groups: dict[tuple[str, tuple[int, int]], set] = {}
        for y in range(SIDE):
            for x in range(SIDE):
                ox, oy = (at[0] + x) * U, (at[1] + y) * U
                tl, tr, bl, br = corners(grid, x, y)
                for side, pair, line in (("上", (tl, tr), [(t, 0) for t in range(U)]),
                                         ("下", (bl, br), [(t, U - 1) for t in range(U)]),
                                         ("左", (tl, bl), [(0, t) for t in range(U)]),
                                         ("右", (tr, br), [(U - 1, t) for t in range(U)])):
                    groups.setdefault((side, pair), set()).add(
                        tuple(template.getpixel((ox + px, oy + py)) for px, py in line))
        bad += [f"{name}{side}{pair}" for (side, pair), seen in groups.items() if len(seen) > 1]
    return bad


def main() -> int:
    table = SHEET.code_to_set_cell
    grid = corner_grid(table)
    bad = kit_mismatch(CLIFF)
    if bad:
        print(f"[FAIL] 排法写的崖那一片与照规矩拼出来的那一块高处对不上：{bad}")
        return 1
    print(f"[OK]   排法写的崖那一片与照规矩拼出来的那一块高处逐格一样（{len(CLIFF)} 格）")
    for line in layout_report(table, grid):
        print(f"[OK]   {line}")
    palette = set(read_palette().values())
    for key, rows in LINES.items():
        listed = sorted(s for sides, *_rest in rows for s in sides)
        if listed != sorted("北南西东"):
            print(f"[FAIL] LINES 里「{key}」那一套的方向要北南西东各一次，现在是 {listed}")
            return 1
    print("[OK]   每一套的交界四个方向都写了画什么")
    # 草顶的顶面用的是草的整块（地形那一片里的），不算崖那一片的格
    demo_kinds = {family(k) for base, edge in cliff_demo()[0].values() for k in (base, edge)
                  if k and k != "top:grass"}
    if demo_kinds - KIT_KINDS:
        print(f"[FAIL] 拼好的样子里用了崖那一片没有的格：{sorted(demo_kinds - KIT_KINDS)}")
        return 1
    if KIT_KINDS - demo_kinds:
        print(f"[FAIL] 崖那一片有几种格拼好的样子里没用上：{sorted(KIT_KINDS - demo_kinds)}")
        return 1
    print(f"[OK]   拼好的样子把崖那一片 {len(KIT_KINDS)} 种格都用上了（起伏不同的算一种），没有用到片外的格")
    sheet_dims = (PLATEAU_W, TOP_ROWS, FACE_ROWS - 2, STAIR_X[1] - STAIR_X[0] + 1)
    boxes = []
    for x0, y0, width, depth, mids, _top, stair in DEMO_BLOCKS:
        dims = (width, depth, mids, stair[1] - stair[0] + 1 if stair else 0)
        same = [n for n, a, b in zip(("宽窄", "顶面深浅", "崖高", "楼梯宽窄"), dims, sheet_dims) if a == b]
        if same:
            print(f"[FAIL] 拼好的样子里 ({x0},{y0}) 那一块的{'、'.join(same)}跟图块表上那块一样：提案「验收」要它们都不一样")
            return 1
        boxes.append((x0, y0, x0 + width - 1, y0 + depth + mids + 1))
    for i, (ax0, ay0, ax1, ay1) in enumerate(boxes):
        if ax0 < 1 or ay0 < 1 or ax1 > DEMO_W - 2 or ay1 > DEMO_H - 2 or any(
                ax0 - 1 <= bx1 and bx0 <= ax1 + 1 and ay0 - 1 <= by1 and by0 <= ay1 + 1
                for j, (bx0, by0, bx1, by1) in enumerate(boxes) if j != i):
            print(f"[FAIL] 拼好的样子里 ({ax0},{ay0}) 那一块四周没留满一格草")
            return 1
    if sorted(b[5] for b in DEMO_BLOCKS) != ["dirt", "grass"]:
        print("[FAIL] 拼好的样子要一块土顶、一块草顶")
        return 1
    print("[OK]   拼好的样子两块的宽窄、顶面深浅、崖高、楼梯宽窄都跟图块表上那块不一样，一块土顶一块草顶，四周各留一格草")
    groups = {"N:dirt": [], "N:grass": [], "W": [], "E": []}
    for x, y, base, edge, _l in CLIFF:
        if edge and family(edge).split(":", 1)[1] in groups:
            groups[family(edge).split(":", 1)[1]].append(edge_piece(edge))
    for name, pieces in groups.items():
        if name.startswith("N"):
            ends = {tuple(p.getpixel((ex, t)) for t in range(U)) for p in pieces for ex in (0, U - 1)}
        else:
            ends = {tuple(p.getpixel((t, ey)) for t in range(U)) for p in pieces for ey in (0, U - 1)}
        if len(ends) != 1:
            print(f"[FAIL] 崖边「{name}」那几格两头不一样：换个顺序挨着就接不上")
            return 1
    print("[OK]   崖边北沿、西边、东边那几格两头都一样，几种起伏随便挨着")
    lines = [colour for rows in LINES.values() for _sides, colour, *_words in rows]
    used = [c for _k, _n, c in TERRAINS] + [STONE_PH, STONE_TOP, STONE_SIDE, RAMP_PH, OUTLINE_PH, GRASS_LIP,
                                           EDGE_MARK, RIM_DARK, RIM_LIGHT] + lines
    clash = [c for c in used if c in palette]
    if clash:
        print(f"[FAIL] 样板用的颜色撞上了色板：{clash}")
        return 1
    print("[OK]   样板与底稿用的颜色都不在色板里")
    quads_all = [corners(grid, x, y) for y in range(SIDE) for x in range(SIDE)]
    if any(own_grown(q, x, y, 0) != own_px(q, x, y) for q in quads_all for y in range(U) for x in range(U)):
        print("[FAIL] own_grown 不长不缩时跟 own_px 不一样：草边会跟交界对不上")
        return 1
    where = [f"{name}那一套的{'自己那侧' if s > 0 else TERRAINS[i - 1][1] + '那侧'}"
             for i, (key, name, _c) in enumerate(TERRAINS) for s in rim_sides(key)]
    print(f"[OK]   草边跟着草走，标在：{'、'.join(where)}")
    OUT.mkdir(parents=True, exist_ok=True)
    guide = render_guide(table, grid)
    template = render_template(grid)
    bad = template_seam_errors(template, grid)
    if bad:
        print(f"[FAIL] 底稿上同一类格边不一样（交界线或草边画歪了）：{bad}")
        return 1
    print("[OK]   底稿上每一套同一侧、两端地形一样的格边逐像素一样（交界线与草边都算）")
    # 「按顺序叠」那张说明图只在要讲给作者看时出（--explain），平时不往 temp/ 里留文件
    explain = render_explain() if "--explain" in sys.argv else None
    missing = missing_glyphs()
    if missing:
        print(f"[FAIL] 字体里没有这几个字：{''.join(missing)}")
        return 1
    guide.save(OUT / "outdoor-sheet-guide.png")
    template.save(OUT / "outdoor-sheet-template.png")
    print(f"[OK]   outdoor-sheet-guide.png {guide.size}（放大 {S} 倍）")
    print(f"[OK]   outdoor-sheet-template.png {template.size}（1:1）")
    if explain:
        explain.save(WS / "temp" / "stacking-explained.png")
        print(f"[OK]   temp/stacking-explained.png {explain.size}（说明图）")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
