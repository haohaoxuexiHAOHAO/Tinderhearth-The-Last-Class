#!/usr/bin/env python3
"""界面素材生成器：把作者一件一个文件画的界面件原样拷进来，从剩下那几张模板切件，补齐没画的状态与小件，写进 assets/self-drawn/ui/。

为什么是生成器而不是手切：模板是几张整图（一整张面板、一条 8 格栏、32 个图标按钮挤在一张上），
游戏要的是一件一个文件、九宫格拉得开、几种状态同一张画布。每改一次模板就得重切一遍。

件按来源分：
  切   —— 从模板原样取，像素不动；九宫格件按边距拼回最小画布。
  派生 —— 同一件的其他状态或配套的那一层，由原件算出来：按色板换档（形状不变），或取线稿围住的格。
  手画 —— 早先画的一批小件，字符格在 ui_art_sprites.py，原样留着由作者审查修改。作者修过的那几张
          照作者那一版誊回了字符格，格子上方注明「作者修过」。**往后不再加新的手画件**：要画的东西
          由作者画，生成器只做拆解与拼接（设计仓 production/界面绘制约定.md「界面件从哪来」）。
  誊   —— 作者画在模板里、却没法原样切的件（图标按钮上的图标与按钮底画在一起），照作者那一版
          逐像素誊成字符格，也在 ui_art_sprites.py。
  作者件 —— 作者一件一个文件画的那一套（工作区根 ui-component/、ui-high-component/），像素原样拷，
          换进游戏时沿用清单里的名字；换上一件，生成器里画它的那一段就删掉。
  作者件切出 —— 从作者画的上层件里切出来的一块，像素不动：资源条那几张每张画着满、一半、空三条，
          切出槽与填充，切之前核对三条对得上（gauge_fill）。

写盘之前每一张判三件事：每个不全透明的像素都是色板里的一档、尺寸与清单一致、
九宫格件沿拉伸方向那几行几列一色。透明度不判。有一张不过就停，不写半套。

模板在工作区根的 art-source/self-material/ui/，不在任何仓库里（见那里的 README）。

谁改过一张图靠像素指纹认：生成器写出的每张 PNG 里记一条按像素算的指纹（见 FINGERPRINT_KEY）。
磁盘上那张的像素与它记的指纹对得上，就是生成器自己写的、没人动过，可以换成新的；没有指纹或对不上，
就是作者手改过，跳过并列出来。要换回生成器那一版，删掉那张再跑。

用法（从代码仓根目录跑）：
    python tools/ui_art.py                   生成、校验、写盘
    python tools/ui_art.py --list            列每一件的尺寸、九宫格边距、来源与用途（不写盘）
    python tools/ui_art.py --preview <png>   另写一张带名字的总览图（放大 3 倍）给人看（界面件不写盘）
    python tools/ui_art.py --grid panel/coin 把磁盘上那张誊成字符格打出来（作者改过的图跟进生成器时用）
    python tools/ui_art.py --dry-run         只生成与校验，报每张会写、认领、不变还是跳过，不写盘

本脚本不是守卫，不进 verify.py：它判的是它自己生成的东西。本脚本没有自证入口。
"""

from __future__ import annotations

import argparse
import hashlib
import re
import sys
from collections import Counter, deque
from dataclasses import dataclass
from pathlib import Path

from PIL import Image, ImageDraw, ImageOps
from PIL.PngImagePlugin import PngInfo

import ui_art_sprites as sp
from palettelib import ROOT, luma, pick, read_palette

if sys.stdout.encoding and sys.stdout.encoding.lower() != "utf-8":
    sys.stdout.reconfigure(encoding="utf-8")

TEMPLATES = ROOT.parent / "art-source" / "self-material" / "ui"
OUT = ROOT / "assets" / "self-drawn" / "ui"
PAL = read_palette()
CLEAR = (0, 0, 0, 0)
Pt = tuple[int, int]


# ── 取色、取模板、基本的像素操作 ─────────────────────────────────────────────

def rgba(name: str) -> tuple[int, int, int, int]:
    """按色板项名取色。拼错项名当场停，所以这里写不出色板外的颜色。"""
    return pick(PAL, name) + (255,)


def blank(w: int, h: int) -> Image.Image:
    return Image.new("RGBA", (w, h), CLEAR)


def tpl(name: str) -> Image.Image:
    path = TEMPLATES / name
    if not path.exists():
        raise SystemExit(f"[FAIL] 找不到模板 {path} —— 模板放在工作区根的 art-source/self-material/ui/")
    return Image.open(path).convert("RGBA")


# 作者一件一个文件画的那一套：工作区根这两个文件夹，不在任何仓库里（设计仓 production/界面绘制约定.md 的「界面件从哪来」）。
AUTHOR_DIRS = (ROOT.parent / "ui-component", ROOT.parent / "ui-high-component")


def author_piece(name: str) -> Image.Image:
    """取作者画的一件，像素原样不动。文件名是作者起的（带连字符），写进游戏时沿用清单里那个名字。"""
    for folder in AUTHOR_DIRS:
        path = folder / f"{name}.png"
        if path.exists():
            return Image.open(path).convert("RGBA")
    raise SystemExit(f"[FAIL] 找不到作者件 {name}.png —— 作者件放在工作区根的 ui-component/ 或 ui-high-component/")


def crop(im: Image.Image, x: int, y: int, w: int, h: int) -> Image.Image:
    return im.crop((x, y, x + w, y + h))


def paint(im: Image.Image, pts, name: str) -> Image.Image:
    color = rgba(name)
    for p in pts:
        im.putpixel(p, color)
    return im


def recolor(im: Image.Image, mapping: dict[str, str]) -> Image.Image:
    """按色板项名换档。映射同时生效（按原图的颜色查），所以 A→B、B→C 不会连锁成 A→C。"""
    table = {rgba(k): rgba(v) for k, v in mapping.items()}
    out = im.copy()
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            if px[x, y] in table:
                px[x, y] = table[px[x, y]]
    return out


def flood_clear(im: Image.Image, names: set[str]) -> Image.Image:
    """从四边出发，把与边相连、颜色属于 names 的像素清成透明（4 邻接，透明像素也可穿过）。

    模板里的件是画在面板底色上的，切下来时外面那圈底色要去掉，而件里面同色的部分（被描边围住的）
    要留着 —— 「与边相连」正好分开这两样。
    """
    targets = {rgba(n) for n in names} | {CLEAR}
    out = im.copy()
    px = out.load()
    w, h = out.size
    queue = deque([(x, y) for x in range(w) for y in (0, h - 1)]
                  + [(x, y) for y in range(h) for x in (0, w - 1)])
    seen: set[Pt] = set()
    while queue:
        x, y = queue.popleft()
        if (x, y) in seen or not (0 <= x < w and 0 <= y < h):
            continue
        seen.add((x, y))
        if px[x, y] not in targets:
            continue
        px[x, y] = CLEAR
        queue.extend(((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)))
    return out


def diff_layer(a: Image.Image, b: Image.Image) -> Image.Image:
    """a 里与 b 不同的那些像素，其余透明。用来从「满」减「空」得到填充那一层。"""
    out = blank(*a.size)
    pa, pb, po = a.load(), b.load(), out.load()
    for y in range(a.height):
        for x in range(a.width):
            if pa[x, y] != pb[x, y]:
                po[x, y] = pa[x, y]
    return out


def compose(base: Image.Image, top: Image.Image, x: int = 0, y: int = 0) -> Image.Image:
    """把 top 叠到 base 上：top 不透明的像素盖上去，全透明的露出底。

    top 里半透明的像素会跟底下那一色叠出插值色，那一张过不了色板那一项，当场停。
    """
    out = base.copy()
    out.paste(top, (x, y), top)
    return out


def from_grid(rows: list[str], legend: dict[str, str] | None = None) -> Image.Image:
    """字符格 → 图。行宽不齐、字符不在图例里都当场停。"""
    table = dict(sp.LEGEND)
    table.update(legend or {})
    w = len(rows[0])
    out = blank(w, len(rows))
    for y, row in enumerate(rows):
        if len(row) != w:
            raise SystemExit(f"[FAIL] 字符格第 {y} 行宽 {len(row)}，应为 {w}：{row!r}")
        for x, ch in enumerate(row):
            if ch == ".":
                continue
            if ch not in table:
                raise SystemExit(f"[FAIL] 字符格里有图例没有的字符 {ch!r}（第 {y} 行）")
            out.putpixel((x, y), rgba(table[ch]))
    return out


def outline(im: Image.Image, name: str, diagonal: bool = True) -> Image.Image:
    """给不透明像素外面补一圈描边。只给迷你字用 —— 别的小件描边是手画的。"""
    out = im.copy()
    src = im.load()
    steps = [(1, 0), (-1, 0), (0, 1), (0, -1)]
    if diagonal:
        steps += [(1, 1), (1, -1), (-1, 1), (-1, -1)]
    color = rgba(name)
    for y in range(im.height):
        for x in range(im.width):
            if src[x, y][3]:
                continue
            for dx, dy in steps:
                nx, ny = x + dx, y + dy
                if 0 <= nx < im.width and 0 <= ny < im.height and src[nx, ny][3]:
                    out.putpixel((x, y), color)
                    break
    return out


def to_gray(im: Image.Image) -> Image.Image:
    """把每个看得见的像素换成 ash 那条里明度最近的一档，透明度照原样 —— 置灰仍在色板里，不靠代码乘色。

    代码那一侧的 modulate 是乘法，乘出来的颜色不在色板里，所以「灰着」要画出来。
    """
    ash = [rgba(f"ash {i}") for i in range(1, 9)]
    out = im.copy()
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            if px[x, y][3]:
                lum = luma(px[x, y][:3])
                grey = min(ash, key=lambda c: abs(luma(c[:3]) - lum))
                px[x, y] = (*grey[:3], px[x, y][3])
    return out


def edge(pts: set[Pt]) -> set[Pt]:
    """集合里与集合外 4 邻接的那一圈。"""
    return {(x, y) for x, y in pts
            if any((x + ax, y + ay) not in pts for ax, ay in ((1, 0), (-1, 0), (0, 1), (0, -1)))}


def grid_points(rows: list[str]) -> set[Pt]:
    """字符格里不是 `.` 的那些格。只要形状、颜色由调用方给的时候用。"""
    return {(x, y) for y, row in enumerate(rows) for x, ch in enumerate(row) if ch != "."}


def inside(im: Image.Image) -> set[Pt]:
    """线稿围住的格：从画布外一圈沿透明格 4 邻接灌进去，灌不到的透明格就是里面。

    品质星的填充就取这一片 —— 填充与线稿各抄一份，改了线稿就会对不上（线里漏填、填到线下）。
    """
    w, h = im.size
    seen: set[Pt] = set()
    todo = [(-1, -1)]
    while todo:
        x, y = todo.pop()
        if (x, y) in seen or not (-1 <= x <= w and -1 <= y <= h):
            continue
        if 0 <= x < w and 0 <= y < h and im.getpixel((x, y))[3]:
            continue
        seen.add((x, y))
        todo += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    return {(x, y) for y in range(h) for x in range(w)
            if (x, y) not in seen and not im.getpixel((x, y))[3]}


def tip(im: Image.Image) -> Pt:
    """最上一行最左那个不透明像素：箭头的箭尖、手形的食指尖，就是它们的热点。

    从图上取、不另抄一份：作者把箭头挪了位置，热点跟着走。
    """
    for y in range(im.height):
        for x in range(im.width):
            if im.getpixel((x, y))[3]:
                return x, y
    raise SystemExit("[FAIL] 指针整张透明，取不到热点")


def shrink9(im: Image.Image, l: int, t: int, r: int, b: int, cw: int = 4, ch: int = 4,
            sx: int | None = None, sy: int | None = None) -> Image.Image:
    """把一张大图收成最小的九宫格：四角原样，四边各取一条重复，中间取一个像素铺满。

    sx、sy 指定从哪一列、哪一行取边 —— 作者的大图在边的中段偶尔有装饰（内容区底边那一段凹进去的），
    取到那里拉出来就是错的，所以由调用方挑一条干净的。t 或 b 为 0 时那一侧没有角。
    """
    w, h = im.size
    sx = l + (w - l - r) // 2 if sx is None else sx
    sy = t + (h - t - b) // 2 if sy is None else sy
    out = blank(l + cw + r, t + ch + b)

    def put(src_box: tuple[int, int, int, int], at: Pt) -> None:
        x0, y0, x1, y1 = src_box
        if x1 > x0 and y1 > y0:
            out.paste(im.crop(src_box), at)

    put((0, 0, l, t), (0, 0))
    put((w - r, 0, w, t), (l + cw, 0))
    put((0, h - b, l, h), (0, t + ch))
    put((w - r, h - b, w, h), (l + cw, t + ch))
    for i in range(cw):
        put((sx, 0, sx + 1, t), (l + i, 0))
        put((sx, h - b, sx + 1, h), (l + i, t + ch))
    for j in range(ch):
        put((0, sy, l, sy + 1), (0, t + j))
        put((w - r, sy, w, sy + 1), (l + cw, t + j))
    center = im.getpixel((sx, sy))
    for i in range(cw):
        for j in range(ch):
            out.putpixel((l + i, t + j), center)
    return out


def shrink3h(im: Image.Image, l: int, r: int, cw: int = 4, sx: int | None = None) -> Image.Image:
    """只沿横向拉的三段件：左右两头整列原样，中间取一列重复。"""
    w, h = im.size
    sx = l + (w - l - r) // 2 if sx is None else sx
    out = blank(l + cw + r, h)
    out.paste(im.crop((0, 0, l, h)), (0, 0))
    out.paste(im.crop((w - r, 0, w, h)), (l + cw, 0))
    for i in range(cw):
        out.paste(im.crop((sx, 0, sx + 1, h)), (l + i, 0))
    return out


# ── 清单 ─────────────────────────────────────────────────────────────────────

@dataclass
class Piece:
    group: str
    name: str
    image: Image.Image
    use: str
    source: str                                   # 切／派生／手画／誊／作者件，见文件开头
    nine: tuple[int, int, int, int] | None = None  # 九宫格边距：左、上、右、下；None 是不拉的件
    text: bool = False                             # 里面放字：清单里多打一格「放一行字至少高多少」
    hotspot: Pt | None = None                      # 鼠标指针的热点；不是指针的件是 None
    glyphs: str | None = None                      # 字形表从左到右是哪几个字；不是字形表的件是 None
    # 中段按 Tile 平铺的方向：h 横着、v 竖着；空是两个方向都 Stretch。check_art.py 照它放过那个方向的
    # 「沿拉伸方向同一色」；引擎那一侧用到这件的地方照同一个方向设 Tile（src/UI/GaugeBar.cs、src/UI/BaseHud.cs）。
    tile: str = ""
    # 边上随机撒（羊皮纸）：四个角原样，边上的装饰由代码搬到随机位置（src/UI/ParchmentBox.cs）。不是九宫格，
    # 素材资源里那一格是 ParchmentPiece，角多大与每一段的范围填在那一格里。
    scatter: bool = False


PIECES: list[Piece] = []


def add(group: str, name: str, image: Image.Image, use: str, source: str,
        nine: tuple[int, int, int, int] | None = None, size: Pt | None = None,
        text: bool = False, hotspot: Pt | None = None, glyphs: str | None = None,
        tile: str = "", scatter: bool = False) -> Image.Image:
    if size is not None and image.size != size:
        raise SystemExit(f"[FAIL] {group}/{name} 尺寸 {image.size}，清单要求 {size}")
    if any(p.group == group and p.name == name for p in PIECES):
        raise SystemExit(f"[FAIL] 清单里 {group}/{name} 出现了两次")
    if text and nine is None and not scatter:
        raise SystemExit(f"[FAIL] {group}/{name} 标了放字却不是九宫格，撑不开就放不下字")
    if scatter and nine is not None:
        raise SystemExit(f"[FAIL] {group}/{name} 标了随机撒又给了九宫格边距：随机撒的角多大填在素材资源那一格里")
    if hotspot is not None and not (0 <= hotspot[0] < image.width and 0 <= hotspot[1] < image.height):
        raise SystemExit(f"[FAIL] {group}/{name} 的热点 {hotspot} 落在 {image.size} 的画布外面")
    if glyphs is not None and image.width % len(glyphs):
        raise SystemExit(f"[FAIL] {group}/{name} 宽 {image.width} 分不成 {len(glyphs)} 个等宽的字形")
    if tile and (nine is None or set(tile) - {"h", "v"}):
        raise SystemExit(f"[FAIL] {group}/{name} 的平铺方向写成 {tile!r}：只许 h、v，而且只有九宫格件才平铺")
    if tile and nine is not None and (("h" in tile and not nine[0] + nine[2])
                                      or ("v" in tile and not nine[1] + nine[3])):
        raise SystemExit(f"[FAIL] {group}/{name} 标了往一个方向平铺，可那个方向没有边距，根本不拉")
    PIECES.append(Piece(group, name, image, use, source, nine, text, hotspot, glyphs, tile, scatter))
    return image


def rules_const(cls: str, name: str) -> int:
    """排版里那几个数的家在代码仓 rules/UI/<cls>.cs，这里只读它、不另存一份；找不到就停。"""
    source = (ROOT / "rules" / "UI" / f"{cls}.cs").read_text(encoding="utf-8")
    found = re.search(rf"public const int {name} = (\d+);", source)
    if found is None:
        raise SystemExit(f"[FAIL] rules/UI/{cls}.cs 里找不到 {name}")
    return int(found.group(1))


def ui_metric(name: str) -> int:
    """排版单位的家在代码仓 rules/UI/UIMetrics.cs。"""
    return rules_const("UIMetrics", name)


# ── kit/：框与盒子 ───────────────────────────────────────────────────────────

def build_kit_frames() -> None:
    # 来源是「作者件」的那几张是作者一件一个文件画的（设计仓 production/界面绘制约定.md 的「界面件从哪来」），原样拷。
    # 放置区域四周各 8：代码里给的内容边距都不小于它（rules/UI/ 下 GameMenuLayout、BagPageLayout、HudLayout、
    # SkillInfoLayout 那几个数）。
    add("kit", "frame_thick_dark", author_piece("main-window-frame"),
        "面板外壳：游戏菜单与几个大页的外框，那一套顶层页签就搭在它顶边上", "作者件", nine=(8, 9, 8, 8),
        size=(32, 32))
    add("kit", "parchment", author_piece("parchment-display-board"),
        "羊皮纸：子页签下面的内容区、压在面板上的弹窗；浅底，字用深色", "作者件",
        size=(32, 32), text=True, scatter=True)
    add("kit", "inner_panel", author_piece("inner-panel"),
        "装格子的底板，不放字：背包、货物箱、订货与收购页上格子那一片", "作者件", nine=(8, 8, 8, 8),
        size=(32, 32))
    add("kit", "box_title", author_piece("name-tag"), "名字带：金底，字用 outline 1；角色名、小标题", "作者件",
        nine=(3, 3, 3, 3), size=(24, 22), text=True)

    add("kit", "frame_thin_light", author_piece("suspension-information-display-panel"),
        "说明框，浅底深字：战斗日志、技能说明、角色信息面板、角色面板左栏的个人介绍与数值区；分区用 divider_h_light／divider_v_light",
        "作者件", nine=(8, 8, 8, 8), size=(32, 32), text=True)
    add("kit", "frame_thin_dark", author_piece("outer-panel"),
        "HUD 各块的深色底：资源块、讨伐那一屏左上角第几轮那一块与右上角的目标", "作者件", nine=(8, 8, 8, 8),
        size=(32, 32), text=True)
    add("kit", "popup_dark", author_piece("concave-suspension-information-display-panel"),
        "深色的小弹层：顶层页签的名字", "作者件", nine=(8, 8, 8, 8), size=(32, 32), text=True)

    add("kit", "ribbon", shrink3h(crop(tpl("box5.png"), 83, 22, 90, 26), 15, 15),
        "标题绸带：页标题、升档提示", "切", nine=(15, 0, 15, 0), size=(34, 26))

    add("kit", "divider_h", author_piece("divider-thin-dark-h"), "深底上的细分隔线：横的", "作者件",
        nine=(2, 0, 2, 0), size=(8, 2))
    add("kit", "divider_v", author_piece("divider-thin-dark-v"), "深底上的细分隔线：竖的", "作者件",
        nine=(0, 2, 0, 2), size=(1, 8))
    add("kit", "divider_h_light", author_piece("divider-thin-light-h"), "浅底上的细分隔线：横的", "作者件",
        nine=(2, 0, 2, 0), size=(8, 2))
    add("kit", "divider_v_light", author_piece("divider-thin-light-v"), "浅底上的细分隔线：竖的", "作者件",
        nine=(0, 2, 0, 2), size=(1, 8))
    # 中间那块左右各压住两段的一列：两段紧挨菱形的那一列跟中间那块头尾一列是同一列
    add("kit", "divider_line_left", author_piece("divider-line-left"),
        "标题下面、两组之间的装饰线：左段，拉自己那截杆子", "作者件", nine=(6, 0, 12, 0), size=(26, 6))
    add("kit", "divider_line_center", author_piece("divider-line-center"),
        "装饰线中间那块菱形：原样放正中，左右各压住两段的一列", "作者件", size=(10, 10))
    add("kit", "divider_line_right", author_piece("divider-line-right"),
        "装饰线：右段，拉自己那截杆子", "作者件", nine=(12, 0, 6, 0), size=(26, 6))


# ── kit/：按钮、图标按钮与它们的图标 ─────────────────────────────────────────

def build_kit_buttons() -> None:
    # 带字的按钮：按钮面 20×16 在 (2,2)，面以下那 6 行是厚边；按下那一张的面多出底下三行，字由代码往下挪一像素
    # （代码仓 rules/UI/ButtonLayout.cs）。字取 outline 1；不可用那一张图标按钮也用。
    for state, source, use in (
            ("normal", "button3", "带字的按钮：常态；字摆在按钮面上，字色 outline 1"),
            ("focus", "button2", "带字的按钮：悬停与焦点同一张"),
            ("pressed", "button1", "带字的按钮：按下；面多出底下三行，字往下挪一像素"),
            ("disabled", "button4", "带字的按钮与图标按钮：不可用")):
        add("kit", f"button_{state}", author_piece(source), use, "作者件", nine=(2, 2, 2, 6), size=(24, 24),
            text=True)

    # 图标按钮的底比带字按钮深一档，不拉；16×16 的图标放在 (4,2)，按下那一态往下挪一像素。不可用那一态用 button_disabled
    for state, source, use in (
            ("normal", "icon-button3", "图标按钮的底：常态；图标放在 (4,2)"),
            ("focus", "icon-button2", "图标按钮的底：悬停与焦点同一张"),
            ("pressed", "icon-button1", "图标按钮的底：按下；图标往下挪一像素")):
        add("kit", f"iconbutton_{state}", author_piece(source), use, "作者件", size=(24, 24))
    for name, rows in sp.BUTTON_ICONS.items():
        use = "对话的「跳过」；与快进分得开" if name == "skip" else "叠在图标按钮底上的那一层"
        add("kit", f"button_icon_{name}", from_grid(rows), use, "誊", size=(16, 16))

    add("kit", "check_off", author_piece("checkbox-off"), "勾选框：没勾", "作者件", size=(16, 16))
    add("kit", "check_on", author_piece("checkbox-on"), "勾选框：勾上", "作者件", size=(16, 16))
    add("kit", "text_field", author_piece("text-field"), "起名那一页的输入框：平常；浅底深字，光标那一竖由代码画",
        "作者件", nine=(3, 3, 3, 3), size=(24, 22), text=True)
    add("kit", "text_field_focus", author_piece("text-field-focus"), "输入框：正在输入", "作者件",
        nine=(3, 3, 3, 3), size=(24, 22), text=True)


# ── kit/：格子、孔、页签、列表行 ─────────────────────────────────────────────

# 格子各态是作者画的 22×22：描边与里面那一圈各一像素，上边多一行暗边，按 2/3/2/2 切。背包网格里大东西占的那几格就是
# 这一张拉开的大框，悬停、拿起来、暂时用不了那几张照同一个边距跟着拉（设计仓 production/界面绘制约定.md 的「尺寸阶梯」
# 一节）；图放在 (3,3)。一格大的用处照旧原尺寸贴，不受这个边距影响。
GRID_NINE = (2, 3, 2, 2)


def build_kit_slots() -> None:
    add("kit", "slot_normal", author_piece("grid1"),
        "背包、仓库、宝物栏与背包页上随身栏那一排的一格；图标放在 (3,3)；大东西那几格按九宫格拉成一个大框",
        "作者件", nine=GRID_NINE, size=(22, 22))
    add("kit", "slot_disabled", author_piece("grid-disabled"), "格子：暂时用不了", "作者件", nine=GRID_NINE,
        size=(22, 22))
    add("kit", "slot_held", author_piece("grid-held"), "格子：拿起来的那一堆、选着的那一样；指着它时不换成悬停那一张",
        "作者件", nine=GRID_NINE, size=(22, 22))
    add("kit", "slot_locked", author_piece("grid2"), "格子：还没开的格（背包下一级才开的那几格），不拉", "作者件",
        size=(22, 22))
    add("kit", "slot_focus", author_piece("grid-hover"), "格子：悬停与焦点，一整张盖在格子框上、压在图下面", "作者件",
        nine=GRID_NINE, size=(22, 22))
    add("kit", "rarity_edge", author_piece("grid-rarity-ring"), "稀有度：紧贴图标那一圈，纯白、代码按档染", "作者件",
        nine=(3, 3, 3, 3), size=(22, 22))

    add("kit", "socket_open", author_piece("socket"), "宝石孔：圆的，外圈上半亮、下半暗，与装物品的方格分得开",
        "作者件", size=(22, 22))
    add("kit", "socket_locked", author_piece("socket-locked"), "宝石孔：还没开，孔里是格子上那把锁", "作者件",
        size=(22, 22))

    for i, name in enumerate(("pip", "pip_large")):
        add("kit", name, paint(blank(2 + i, 2 + i), {(x, y) for x in range(2 + i) for y in range(2 + i)},
                                "highlight 2"),
            "品质点：纯白、代码染，落在格子左下角", "手画", size=(2 + i, 2 + i))
    star_line = from_grid(sp.STAR_LINE)
    add("kit", "star_fill", paint(blank(8, 8), inside(star_line), "highlight 2"),
        "品质星的填充：纯白、代码染；取线稿围住的格", "派生", size=(8, 8))
    add("kit", "star_line", star_line, "品质星的线稿：叠在填充上，不染", "手画", size=(8, 8))
    for name, rows in (("heart_empty", sp.HEART_EMPTY), ("heart_full", sp.HEART_FULL),
                       ("heart_entrust_empty", sp.ENTRUST_EMPTY), ("heart_entrust_full", sp.ENTRUST_FULL),
                       ("pip_enhance_empty", sp.ENHANCE_EMPTY), ("pip_enhance_full", sp.ENHANCE_FULL)):
        add("kit", name, from_grid(rows), "关系爱心／托付／强化点；每一对外轮廓一样", "手画", size=(8, 8))


def build_kit_tabs() -> None:
    # 四态同一个外形，靠底色分，像牌子一样放在面板上。顶层页签照原尺寸贴、图标放 (2,2)；子页签是同一组横着拉宽，
    # 字色照每一态的底挑（代码仓 src/UI/PixelTheme.cs）
    for state, source, use in (
            ("normal", "tab3", "页签：没选中；顶层页签图标放 (2,2)，子页签横着拉宽、字色 soil 8"),
            ("selected", "tab1", "页签：选中；子页签的字色 outline 1"),
            ("disabled", "tab4", "页签：不可用"),
            ("focus", "tab2", "页签：悬停与焦点同一张；子页签的字色 highlight 2")):
        add("kit", f"tab_{state}", author_piece(source), use, "作者件", nine=(2, 2, 2, 2), size=(20, 21), text=True)

    add("kit", "row_selected", author_piece("list-row-selected"), "列表里选中的那一行；字是深色", "作者件",
        nine=(4, 1, 4, 1), size=(12, 16))
    add("kit", "row_focus", author_piece("list-row-hover"),
        "列表里悬停与焦点的那一行：只有一圈边，可以叠在选中行上", "作者件", nine=(4, 1, 4, 1), size=(12, 16))


def build_kit_sliders() -> None:
    # 对应 Godot 滑条的 slider（空槽，中间透明）、grabber_area（钮那一边的金色段）、grabber（钮）
    add("kit", "slider_track", author_piece("horizontal-slider-track"), "横滑条：空槽", "作者件",
        nine=(3, 0, 3, 0), size=(17, 9))
    add("kit", "slider_fill", author_piece("horizontal-slider-fill"), "横滑条：钮左边的金色段", "作者件",
        nine=(3, 0, 0, 0), size=(17, 9))
    add("kit", "slider_knob", author_piece("horizontal-slider-knob"), "横滑条的钮", "作者件", size=(6, 11))
    add("kit", "vslider_track", author_piece("vertical-slider-track"), "竖滑条：空槽", "作者件",
        nine=(0, 3, 0, 3), size=(9, 18))
    add("kit", "vslider_fill", author_piece("vertical-slider-fill"), "竖滑条：钮下面的金色段", "作者件",
        nine=(0, 0, 0, 3), size=(9, 15))
    add("kit", "vslider_knob", author_piece("vertical-slider-knob"), "竖滑条的钮", "作者件", size=(13, 6))
    # 对应 Godot 滚动条的 decrement、increment、scroll、grabber；滑块 9 宽，摆在 13 宽的槽正中
    add("kit", "scroll_up", author_piece("vertical-scroll-bar-up"), "列表的竖滚动条：上箭头", "作者件",
        size=(13, 10))
    add("kit", "scroll_down", author_piece("vertical-scroll-bar-down"), "竖滚动条：下箭头", "作者件",
        size=(13, 10))
    add("kit", "scroll_track", author_piece("vertical-scroll-bar-track"), "竖滚动条：槽，每一行一样，竖着拉",
        "作者件", nine=(0, 1, 0, 1), size=(13, 6))
    add("kit", "scroll_knob", author_piece("vertical-scroll-bar-thumb"), "竖滚动条的滑块：中段每 3 行一道纹，竖着平铺",
        "作者件", nine=(0, 2, 0, 3), size=(9, 14), tile="v")
    add("kit", "scroll_slim_track", author_piece("thin-scroll-bar-track"),
        "文字区的细滚动条：槽；只在字超出那一块时出现，位置一直留着", "作者件", nine=(0, 3, 0, 3), size=(6, 8))
    add("kit", "scroll_slim_knob", author_piece("thin-scroll-bar-thumb"),
        "细滚动条的钮：长短按看得见的那一段占全文多少拉", "作者件", nine=(0, 3, 0, 3), size=(6, 8))


# ── kit/：字、指针、迷你记号 ─────────────────────────────────────────────────

def build_kit_glyphs() -> None:
    cells = blank(5 * len(sp.FONT_MINI_ORDER), 7)
    for i, ch in enumerate(sp.FONT_MINI_ORDER):
        glyph = from_grid([row.replace("#", "y") for row in sp.FONT_MINI[ch]])
        cell = blank(5, 7)
        cell.paste(glyph, (1, 1))
        cells.paste(outline(cell, "ember 1"), (i * 5, 0))
    add("kit", "font_mini", cells,
        f"迷你字：一格 5×7（字形 3×5 加一圈描边），顺序 {sp.FONT_MINI_ORDER}；格子角上的件数与键名",
        "手画", size=(5 * len(sp.FONT_MINI_ORDER), 7), glyphs=sp.FONT_MINI_ORDER)

    digits = tpl("button2.png")
    strip = blank(10 * 10, 12)
    for n in range(10):
        region = crop(digits, (n % 4) * 32, 96 + (n // 4) * 32, 16, 16)
        glyph = region.crop(region.getbbox())
        if glyph.width > 10 or glyph.height != 12:
            raise SystemExit(f"[FAIL] 大数字 {n} 是 {glyph.size}，放不进 10×12 一格")
        strip.paste(glyph, (n * 10 + (10 - glyph.width) // 2, 0))
    add("kit", "font_digits", strip, "面板上的大数字（属性值、等级）：一格 10×12，顺序 0–9", "切",
        size=(100, 12), glyphs="".join(str(n) for n in range(10)))

    for name in ("cursor_arrow", "cursor_hand", "cursor_blocked"):
        image = from_grid(getattr(sp, name.upper()))
        hx, hy = sp.CURSOR_HOTSPOT.get(name) or tip(image)
        add("kit", name, image, f"鼠标指针，1× 原图，代码按整数倍放大；热点 ({hx},{hy})", "手画",
            size=(16, 16), hotspot=(hx, hy))

    for name, rows in sp.MINI.items():
        add("kit", f"mini_{name}", from_grid(rows), "迷你记号", "手画", size=(8, 8))
        if name in ("right", "up"):
            twin = "left" if name == "right" else "down"
            flipped = ImageOps.mirror(from_grid(rows)) if name == "right" else ImageOps.flip(from_grid(rows))
            add("kit", f"mini_{twin}", flipped, "迷你记号", "手画", size=(8, 8))


# ── hud/ ─────────────────────────────────────────────────────────────────────

# 资源条与精力条：作者那几张（ui-high-component/ 的 resource-bar1–5、small-resource-bar1–5）每张画着满、一半、空三条，
# 1–4 是生命、法力、行动力、经验四根横条，5 是竖条。同一个目录里的 mini-resource-bar1–5 是迷你那一套，还没有地方用，不切。
# 横条从上往下排、竖条从左往右排。槽里放填充的那一片是这一档；代码按它认出那一片（代码仓 rules/UI/HudPalette.cs 的
# GaugeChannel），生成器按它切出填充。
GAUGE_CHANNEL = "rust 2"
# 16 高那几条与精力条的槽就是 progress-bar 按这个边距拉开，不另存一张
GAUGE_TRACK_NINE = (4, 3, 4, 3)


def bar_states(name: str, vertical: bool) -> tuple[Image.Image, Image.Image, Image.Image]:
    """一张资源条图里的满、一半、空三条：横条从上往下、竖条从左往右，中间隔着透明的几行（几列）。"""
    sheet = author_piece(name)
    w, h = sheet.size
    px = sheet.load()
    span = w if vertical else h
    used = [any(px[(k, j) if vertical else (j, k)][3] for j in range(h if vertical else w)) for k in range(span)]
    runs, start = [], None
    for k, on in enumerate(used + [False]):
        if on and start is None:
            start = k
        elif not on and start is not None:
            runs.append((start, k))
            start = None
    if len(runs) != 3:
        raise SystemExit(f"[FAIL] {name} 里认出 {len(runs)} 条，应当是满、一半、空三条"
                         f"（{'从左往右' if vertical else '从上往下'}排、中间隔着透明）")
    bars = []
    for a, b in runs:
        band = sheet.crop((a, 0, b, h)) if vertical else sheet.crop((0, a, w, b))
        bars.append(band.crop(band.getbbox()))
    if len({im.size for im in bars}) != 1:
        raise SystemExit(f"[FAIL] {name} 那三条不一样大：{'、'.join(str(im.size) for im in bars)}")
    full, half, empty = bars
    return full, half, empty


def channel_of(empty: Image.Image, name: str) -> tuple[int, int, int, int]:
    """空的那条槽里放填充的那一片：GAUGE_CHANNEL 那几格围成的方块 (x0, y0, x1, y1)，不是一整块方的就停。"""
    color = rgba(GAUGE_CHANNEL)
    pts = [(x, y) for y in range(empty.height) for x in range(empty.width) if empty.getpixel((x, y)) == color]
    if not pts:
        raise SystemExit(f"[FAIL] {name} 空的那条里认不出放填充的那一片（{GAUGE_CHANNEL}）")
    x0, x1 = min(x for x, _ in pts), max(x for x, _ in pts) + 1
    y0, y1 = min(y for _, y in pts), max(y for _, y in pts) + 1
    if len(pts) != (x1 - x0) * (y1 - y0):
        raise SystemExit(f"[FAIL] {name} 空的那条里 {GAUGE_CHANNEL} 那一片不是一整块方的")
    return x0, y0, x1, y1


def gauge_fill(name: str, vertical: bool, track: Image.Image | None = None) -> tuple[Image.Image, Image.Image]:
    """从一张资源条图里切出填充，连同空的那条一起交回。

    只从满的那条切，一半那条拿来核对：满的那条在填充以外跟空的那条一样，一半那条是空的那条从左（竖条从下）铺一半填充。
    填充沿着长的那个方向每一列（每一行）都一样，代码才能按数值拉长裁短。给了 track 的，空的那条要是它按
    GAUGE_TRACK_NINE 拉开的样子。有一条对不上就停，说清是哪一条。
    """
    full, half, empty = bar_states(name, vertical)
    x0, y0, x1, y1 = channel_of(empty, name)
    fill = full.crop((x0, y0, x1, y1))
    lines = ([fill.crop((0, y, fill.width, y + 1)).tobytes() for y in range(fill.height)] if vertical
             else [fill.crop((x, 0, x + 1, fill.height)).tobytes() for x in range(fill.width)])
    problems = []
    if len(set(lines)) != 1:
        problems.append(f"满的那条里填充每一{'行' if vertical else '列'}不一样")
    whole = empty.copy()
    whole.paste(fill, (x0, y0))
    if whole.tobytes() != full.tobytes():
        problems.append("满的那条在填充以外跟空的那条不一样")
    part = empty.copy()
    if vertical:
        n = fill.height // 2
        part.paste(fill.crop((0, fill.height - n, fill.width, fill.height)), (x0, y1 - n))
    else:
        n = fill.width // 2
        part.paste(fill.crop((0, 0, n, fill.height)), (x0, y0))
    if part.tobytes() != half.tobytes():
        problems.append(f"一半那条不是空的那条{'从下往上' if vertical else '从左往右'}铺上一半填充")
    if track is not None and render9(track, GAUGE_TRACK_NINE, *empty.size).tobytes() != empty.tobytes():
        problems.append(f"空的那条不是 progress-bar 按 {GAUGE_TRACK_NINE} 拉开的样子")
    if problems:
        raise SystemExit(f"[FAIL] {name}：" + "；".join(problems))
    return fill, empty


# 讨伐时的技能面板：作者画的一整张（ui-high-component/battle-scene-skll-and-resource）。上面一排四根小号资源条，从左到右是
# 生命、法力、行动力、经验，一根挨一根、相邻两根叠一列描边，接缝上一颗小钉，圆角外填着底；下面九格（slots3）一格挨一格，
# 九格的上边与条那一排的下边叠一行；九格右边一列上下两个翻页钮，往下翻那个不带上边，跟往上翻那个叠起来正好一格高。
# 那一张最下面一排是两个翻页钮各三态：往上翻的常态、指着、按下，再是往下翻的同样三态。
# 切两样：条那一排的底（四根的填充换成空的那条）与六张翻页钮。再照上面那几条拿这几件拼一遍，跟那一张逐像素比，
# 对不上就停：讨伐那一屏照同样几条排（代码仓 rules/UI/BattleScreenLayout.cs），这一步证明那几条拼得出作者那一张。
SKILL_PANEL = "battle-scene-skll-and-resource"
SKILL_PANEL_BARS = ("hp", "mp", "ap", "xp")
PAGE_STATES = ("normal", "focus", "pressed")


def opaque_boxes(im: Image.Image, top: int) -> list[tuple[int, int, int, int]]:
    """从第 top 行往下，一块一块连着的不透明像素（八连通）各占的方框 (x0, y0, x1, y1)，右下不含，从左往右排。"""
    px = im.load()
    w, h = im.size
    seen: set[Pt] = set()
    boxes = []
    for y in range(top, h):
        for x in range(w):
            if (x, y) in seen or px[x, y][3] == 0:
                continue
            queue, xs, ys = deque([(x, y)]), [], []
            seen.add((x, y))
            while queue:
                cx, cy = queue.popleft()
                xs.append(cx)
                ys.append(cy)
                for nx in (cx - 1, cx, cx + 1):
                    for ny in (cy - 1, cy, cy + 1):
                        if top <= ny < h and 0 <= nx < w and (nx, ny) not in seen and px[nx, ny][3]:
                            seen.add((nx, ny))
                            queue.append((nx, ny))
            boxes.append((min(xs), min(ys), max(xs) + 1, max(ys) + 1))
    return sorted(boxes)


def mean_luma(im: Image.Image) -> float:
    shown = [p[:3] for p in im.getdata() if p[3]]
    return sum(luma(p) for p in shown) / len(shown)


def build_skill_panel(track: Image.Image, fills: dict[str, Image.Image], slot: Image.Image) -> None:
    sheet = author_piece(SKILL_PANEL)
    pitch = track.width - 1                                   # 相邻两根叠一列描边
    row_w, row_h = pitch * len(SKILL_PANEL_BARS) + 1, track.height
    slot_y = row_h - 1                                        # 九格的上边与条那一排的下边叠一行
    slots = rules_const("BattleScreenLayout", "SkillsPerPage")
    panel_h = slot_y + slot.height
    x0, y0, _, _ = channel_of(track, "bar_track")

    base = sheet.crop((0, 0, row_w, row_h))
    for i in range(len(SKILL_PANEL_BARS)):
        base.alpha_composite(track, (pitch * i, 0))

    boxes = opaque_boxes(sheet, panel_h)
    side = ui_metric("IconSmall")
    if len(boxes) != 2 * len(PAGE_STATES) or any((b[2] - b[0], b[3] - b[1]) != (side, side) for b in boxes):
        raise SystemExit(f"[FAIL] {SKILL_PANEL} 面板下面认出 {len(boxes)} 块：应当是 {2 * len(PAGE_STATES)} 张 {side}×{side} 的翻页钮，"
                         f"从左往右往上翻、往下翻各{'、'.join(PAGE_STATES)}")
    pages = [sheet.crop(b) for b in boxes]
    trios = {"up": pages[:len(PAGE_STATES)], "down": pages[len(PAGE_STATES):]}
    for direction, (normal, focus, pressed) in trios.items():
        if not mean_luma(focus) > mean_luma(normal) > mean_luma(pressed):
            raise SystemExit(f"[FAIL] {SKILL_PANEL} 下面那一排 {direction} 那三张认不出常态、指着、按下："
                             "照指着的最亮、按下的最暗认，三张的明暗排不出这个先后")

    up, down = trios["up"][0], trios["down"][0]
    width = slots * slot.width + up.width
    canvas = blank(width, panel_h)
    canvas.alpha_composite(base, (0, 0))
    for i, key in enumerate(SKILL_PANEL_BARS):
        canvas.alpha_composite(fills[key], (pitch * i + x0, y0))
    for i in range(slots):
        canvas.alpha_composite(slot, (slot.width * i, slot_y))
    canvas.alpha_composite(up, (slots * slot.width, slot_y))
    canvas.alpha_composite(down, (slots * slot.width, slot_y + up.height))
    drawn = sheet.crop((0, 0, width, panel_h))
    if canvas.tobytes() != drawn.tobytes():
        wrong = [(x, y) for y in range(panel_h) for x in range(width) if canvas.getpixel((x, y)) != drawn.getpixel((x, y))]
        raise SystemExit(f"[FAIL] {SKILL_PANEL}：拿条那一排的底、四根填充、九格与两张常态翻页钮照那几条拼出来，"
                         f"跟那一张有 {len(wrong)} 处不一样，头几处 {wrong[:6]}")

    add("hud", "skill_bars", base,
        "讨伐时技能栏上面那一排四根条的底：生命、法力、行动力、经验四根小号槽一根挨一根、叠一列描边，接缝上的小钉与圆角外的底"
        "照作者那一张；每根放填充的那一片是 rust 2，从那一根的 (4,3) 起；下边与九格的上边叠一行",
        "作者件切出", size=(row_w, row_h))
    for direction, what in (("up", "往上翻"), ("down", "往下翻")):
        for state, piece in zip(PAGE_STATES, trios[direction]):
            use = {"normal": "常态", "focus": "指着", "pressed": "按下"}[state]
            add("hud", f"page_{direction}_{state}", piece,
                f"讨伐时技能栏翻页钮，{what}：{use}；挂在第 9 格右边，往上翻那个在上、往下翻那个叠在它下面；"
                "技能超过一页才画，现在还不画", "作者件切出", size=(side, side))


def build_hud_gauges() -> None:
    # 槽里放填充的那一片都从 (4,3) 起：代码仓 rules/UI/HudLayout.cs 的 GaugeChannelInsetX/Y，有测试拿这几张槽对它。
    track = author_piece("progress-bar")
    add("hud", "gauge_track", track,
        "16 高那几条资源条与基地精力条的槽：放填充的那一片是 rust 2，从 (4,3) 起；横条横着拉、精力条竖着拉",
        "作者件", nine=GAUGE_TRACK_NINE, size=(24, 24))
    for key, name, what in (("hp", "resource-bar1", "生命"), ("mp", "resource-bar2", "法力"),
                            ("ap", "resource-bar3", "行动力"), ("xp", "resource-bar4", "经验")):
        fill, _ = gauge_fill(name, vertical=False, track=track)
        use = {"xp": "属性页的经验条用它"}.get(key, "还没有地方用")
        add("hud", f"gauge_fill_{key}", fill,
            f"16 高那条{what}条的填充：每一列一样，按数值从左往右露出；槽是 gauge_track 横着拉开；{use}",
            "作者件切出", size=(56, 10))
    liquid, _ = gauge_fill("resource-bar5", vertical=True, track=track)
    add("hud", "vigor_tube_fill", liquid,
        "基地精力条的液面：每一行一样，按数值从下往上露出；槽是 gauge_track 竖着拉高", "作者件切出", size=(8, 58))

    small = []
    fills: dict[str, Image.Image] = {}
    for key, name, what in (("hp", "small-resource-bar1", "生命"), ("mp", "small-resource-bar2", "法力"),
                            ("ap", "small-resource-bar3", "行动力"), ("xp", "small-resource-bar4", "经验")):
        fill, empty = gauge_fill(name, vertical=False)
        small.append((name, empty))
        use = f"小号{what}条的填充：每一列一样，按数值从左往右露出；" + {
            "hp": "头顶的血条与讨伐时技能栏上面那一排的生命条用它",
            "mp": "头顶的蓝条与讨伐时技能栏上面那一排的法力条用它",
            "ap": "讨伐时技能栏上面那一排的行动力条用它",
            "xp": "讨伐时技能栏上面那一排的经验条用它"}[key]
        fills[key] = add("hud", f"bar_fill_{key}", fill, use, "作者件切出", size=(56, 4))
    (first, bar_track), *rest = small
    odd = [n for n, im in rest if im.tobytes() != bar_track.tobytes()]
    if odd:
        raise SystemExit(f"[FAIL] {'、'.join(odd)} 空的那条跟 {first} 不一样：小号那四条横条共用一张槽")
    add("hud", "bar_track", bar_track,
        "小号横条的槽（头顶的血条与蓝条，两根上下叠一行描边）：放填充的那一片是 rust 2，从 (4,3) 起；左右各 4，只横着拉，高定在 10",
        "作者件切出", nine=(4, 0, 4, 0), size=(64, 10))
    build_skill_panel(bar_track, fills, author_piece("slots3"))
    vfill, vtrack = gauge_fill("small-resource-bar5", vertical=True)
    add("hud", "vbar_track", vtrack,
        "小号竖条的槽：放填充的那一片是 rust 2，从 (4,3) 起；上下各 3，只竖着拉，宽定在 12；还没有地方用",
        "作者件切出", nine=(0, 3, 0, 3), size=(12, 64))
    add("hud", "vbar_fill", vfill, "小号竖条的填充：每一行一样，按数值从下往上露出；还没有地方用", "作者件切出",
        size=(4, 58))


def build_hud() -> None:
    # 屏幕上的随身栏与讨伐那一屏的技能栏那一格：作者画的 slots，32×32，中间 16×16 透明、露出底下的画面，图标放在 (8,8)。
    # 一排就是这一格挨着排、不垫底，不拉（作者那张 ui-high-component/inventory-slot 是 slots3 排成八格，逐像素一样）。
    for state, source, use in (
            ("normal", "slots3", "随身栏与技能栏的一格：常态；中间 16×16 透明，图标放在 (8,8)；一排就是这一格挨着排、不垫底"),
            ("focus", "slots2", "随身栏与技能栏的一格：鼠标指着"),
            ("selected", "slots1", "随身栏与技能栏的一格：选中（手上那一格、正在瞄准的技能）；指着它时照旧是这一张"),
            ("disabled", "slots4", "随身栏与技能栏的一格：不可用（这一回合放不了的技能）")):
        add("hud", f"slot_{state}", author_piece(source), use, "作者件", size=(32, 32))

    # 讨伐那一屏左下角那个开关：显示或藏起每个人头顶的血条与蓝条。作者画了三态，编号照带字按钮那一套：3 常态、2 悬停与焦点、
    # 1 按下（面一直伸到底下，没有那截厚边）；藏起来的时候一直是按下去那一张。它不会点不了，不画不可用那一态。
    for state, source, use in (
            ("normal", "bar-resource-show3", "讨伐那一屏左下角的开关：常态；点一下藏起或显示每个人头顶的血条与蓝条"),
            ("focus", "bar-resource-show2", "那个开关：悬停与焦点同一张"),
            ("pressed", "bar-resource-show1", "那个开关：按下；头顶的条藏起来的时候一直是这一张")):
        add("hud", f"bars_toggle_{state}", author_piece(source), use, "作者件", size=(24, 24))

    # 那个开关右边的倍速按钮：作者画了一倍、二倍、三倍三档，三角越多越快，每档三张，编号照带字按钮那一套。
    # 按钮一直画现在那一档，点一下换下一档；它不会点不了，不画不可用那一态。
    for level, source in ((1, "one-speed"), (2, "double-speed"), (3, "triple-speed")):
        for state, number, use in (
                ("normal", 3, f"讨伐那一屏左下角的倍速按钮：{level} 倍速时的常态；点一下换下一档"),
                ("focus", 2, f"倍速按钮：{level} 倍速时悬停与焦点同一张"),
                ("pressed", 1, f"倍速按钮：{level} 倍速时按下")):
            add("hud", f"speed{level}_{state}", author_piece(f"{source}{number}"), use, "作者件", size=(24, 24))
    build_hud_gauges()

    for key, rows in sp.GAUGE_ICON.items():
        add("hud", f"gauge_icon_{key}", from_grid(rows), "资源条前面的标签", "手画", size=(8, 8))
    add("hud", "objective", from_grid(sp.OBJECTIVE), "任务目标那一行打头", "手画", size=(16, 16))
    add("hud", "down_mark", from_grid(sp.DOWN_MARK), "倒地：盖在小头像上", "手画", size=(16, 16))

    # 作者画的 avatar-frame：原尺寸是出手顺序那一排的头像框，拉到 80×80 是角色面板的立绘框（那一页还没有）
    add("hud", "portrait_frame", author_piece("avatar-frame"),
        "头像框：出手顺序那一排原尺寸用，小头像 16×16 放在 (8,8)，盖在框中间那一块上；拉到 80×80 是角色面板的立绘框，放 64×64 立绘",
        "作者件", nine=(9, 9, 9, 9), size=(32, 32))

    # 右上角那一块：作者画的一整张（ui-high-component/interface-basic-info-panel），原样用、不拉。
    # 季节格、天气格与上下两条字条在哪在 rules/UI/DayPanelLayout.cs；钱袋与金、银、铜三枚币画在图上。
    add("hud", "day_panel", author_piece("interface-basic-info-panel"),
        "右上角那一块：季节、天气、第几天与时刻、钱；原样用、不拉，各格在哪在 rules/UI/DayPanelLayout.cs",
        "作者件", size=(151, 52))

    # 讨伐那一屏左上角那一块：作者画的两张（ui-high-component/battle-basic-info-panel1、battle-basic-info-panel2），原样用、不拉。
    # 第一张前面三个空格放天气、白天黑夜与委托特性的图标；第二张第三个空格填上了，特性不画（平常、讨伐那一间屋）时用它。
    # 后面那一块羊皮纸写第几轮；各格在哪在 rules/UI/BattleInfoPanelLayout.cs。
    add("hud", "battle_info_panel", author_piece("battle-basic-info-panel1"),
        "讨伐那一屏左上角那一块：天气、白天黑夜、委托特性与第几轮；原样用、不拉，各格在哪在 rules/UI/BattleInfoPanelLayout.cs",
        "作者件", size=(131, 32))
    add("hud", "battle_info_panel_no_trait", author_piece("battle-basic-info-panel2"),
        "讨伐那一屏左上角那一块，不画委托特性时那一张：第三个空格填上了；别的与 battle_info_panel 一样",
        "作者件", size=(131, 32))


# ── world/ ───────────────────────────────────────────────────────────────────

def build_world() -> None:
    bar = tpl("box3.png")
    ring_empty, ring_full = crop(bar, 129, 96, 14, 16), crop(bar, 49, 96, 14, 16)
    add("world", "ring_cast", ring_empty, "读条底环：打断就没了的那一种", "切", size=(14, 16))
    add("world", "ring_cast_fill", diff_layer(ring_full, ring_empty),
        "读条那一圈：叠在底环上，代码按角度露出", "切", size=(14, 16))
    # 四个角的记号都在 4 像素以内、中间透明：背包页上拿着一堆放不下时，那一块四角画的是够不到那一张，按那一块的大小拉开
    cursor_nine = (4, 4, 4, 4)
    add("world", "cell_usable", crop(bar, 15, 95, 18, 18),
        "当前操作格：够得到；比一格地大一圈，左上角对齐格子往外 1 像素",
        "切", nine=cursor_nine, size=(18, 18))
    add("world", "cell_blocked", from_grid(sp.CELL_BLOCKED), "当前操作格：够不到；背包页上也画放不下的那一块",
        "手画", nine=cursor_nine, size=(18, 18))

    # 头顶的气泡：作者画的 chat-box 与 chat-box-tail。框是一圈 1 像素的描边，字离描边各 4（rules/UI/WorldUILayout.cs）；
    # 尾巴最上面一行压在框最下面那一行上，尖对着说话的人。
    add("world", "bubble", author_piece("chat-box"), "气泡框：浅底深字、方角，一圈 1 像素的描边",
        "作者件", nine=(1, 1, 1, 1), size=(32, 26), text=True)
    add("world", "bubble_tail", author_piece("chat-box-tail"),
        "气泡尾巴：最上面一行压在框最下面那一行上，尖对着说话的人，左右挪、不压到框的两个角", "作者件", size=(7, 6))

    add("world", "hint_frame", author_piece("hint-frame"), "引导提示框：浅底深字、圆角、没尾巴，与气泡分得开",
        "作者件", nine=(4, 4, 4, 4), size=(16, 16), text=True)
    add("world", "hint_icon", from_grid(sp.HINT_ICON), "引导提示左边那个记号", "手画", size=(16, 16))
    add("world", "immune", from_grid(sp.IMMUNE), "这个技能对它没反应", "手画", size=(16, 16))


def build_world_markers() -> None:
    badge = from_grid(sp.DEVICE_BADGE)
    uses = {"nofuel": "缺料", "working": "在产", "done": "产完了"}
    for key, rows in sp.DEVICE_MARK.items():
        add("world", f"device_{key}", compose(badge, from_grid(rows)), f"设备头上的状态：{uses[key]}",
            "手画", size=(16, 16))

    border = edge({(x, y) for x in range(16) for y in range(16)})
    marks = {
        "ok": ("cropgreen 3", {p for p in border if min(p[0], 15 - p[0]) < 3 and min(p[1], 15 - p[1]) < 3},
               "cropgreen 4", "可摆"),
        "blocked": ("gemred 2", {(i, i) for i in range(16)} | {(i, 15 - i) for i in range(16)},
                    "gemred 2", "被拒"),
        "door": ("ember 5", grid_points(sp.PLACE_DOOR_ARROW), "ember 5", "门前那一格"),
        "occupied": ("ash 5", {(x, y) for x in range(1, 15) for y in range(1, 15) if (x + y) % 4 == 0},
                     "ash 5", "施工中已被占"),
    }
    for key, (line, extra, extra_color, use) in marks.items():
        im = paint(blank(16, 16), border, line)
        add("world", f"place_{key}", paint(im, extra, extra_color),
            f"建造预览，一格一张：{use}；中间透明", "手画", size=(16, 16))


# ── panel/、tab/ ─────────────────────────────────────────────────────────────

# interface-person2 那张属性页上的图标：左上角坐标（16×16 一格）
ATTR_ICONS = {
    "level": (112, 96), "str": (112, 128), "int": (112, 144), "agi": (113, 160), "con": (112, 176),
    "point": (176, 207),
}
ATTR_USE = {"level": "等级", "str": "力量", "int": "智力", "agi": "敏捷", "con": "体质", "point": "属性点"}
# 顶层页签的图标，按模板里页签那一排从左到右的槽位取。名字就是页签的标识，有哪几个页签的家在
# rules/UI/GameMenu.cs，两边要对得上。
TAB_IDS = ["character", "students", "backpack", "quests", "map", "relations", "codex", "business"]
TAB_USE = dict(zip(TAB_IDS, ["角色面板", "学生列表", "背包", "任务列表", "地图", "关系列表", "图鉴", "经营"]))


def outline_color(im: Image.Image) -> tuple[int, int, int, int] | None:
    """图标那一圈描边的颜色：挨着透明的不透明像素里最多的那一色（只看窗口里面，不算窗口边）。"""
    px = im.load()
    w, h = im.size
    counts: dict[tuple[int, int, int, int], int] = {}
    for y in range(h):
        for x in range(w):
            if px[x, y][3] and any(0 <= x + dx < w and 0 <= y + dy < h and not px[x + dx, y + dy][3]
                                   for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                counts[px[x, y]] = counts.get(px[x, y], 0) + 1
    return max(counts, key=counts.get) if counts else None


def cut_icon(sheet: Image.Image, x: int, y: int, bg: set[str], label: str, size: int = 16,
             slack: int = 2) -> Image.Image:
    """从模板切一个 size×size 的图标，默认窗口左上角在 (x, y)；切到了图标就把窗口挪到刚好不切。

    模板里同一排的图标不一定对齐（背包那个页签图标比同排的低一像素），按固定坐标切会切掉一行。
    「切到了」的判法：窗口边上有一个不是描边色的图标像素，而它朝外那一格还是图标（不是底色）——
    描边没在窗口边上合上，图标还往外走。只认非描边色，是因为图标的描边常常贴着页签或面板的框线，
    那不算切到。往切到的那边挪一格再判，挪出 slack 格还切、或两头都切到，就停下报是哪一件。
    """
    under = {rgba(n) for n in bg} | {CLEAR}
    wx, wy = x, y
    while True:
        win = flood_clear(crop(sheet, wx, wy, size, size), bg)
        line = outline_color(win)
        sides = {
            "上": [((i, 0), (wx + i, wy - 1)) for i in range(size)],
            "下": [((i, size - 1), (wx + i, wy + size)) for i in range(size)],
            "左": [((0, j), (wx - 1, wy + j)) for j in range(size)],
            "右": [((size - 1, j), (wx + size, wy + j)) for j in range(size)],
        }
        cut = {side for side, cells in sides.items()
               if any(win.getpixel(p)[3] and win.getpixel(p) != line and sheet.getpixel(q) not in under
                      for p, q in cells)}
        if not cut:
            return win
        dx = ("右" in cut) - ("左" in cut)
        dy = ("下" in cut) - ("上" in cut)
        if {"上", "下"} <= cut or {"左", "右"} <= cut or abs(wx + dx - x) > slack or abs(wy + dy - y) > slack:
            raise SystemExit(f"[FAIL] {label}：{size}×{size} 的切图窗口装不下这个图标（{'、'.join(sorted(cut))}边被切到）")
        wx, wy = wx + dx, wy + dy


# 模板里顶层页签那一排：每个页签 20×20、一个挨一个隔 TAB_STEP，第一个的左上角在 (TAB_ROW_X, TAB_ROW_Y)。
# 页签的底换成了作者画的件，这一排只拿来切页签图标。
TAB_ROW_X, TAB_ROW_Y, TAB_STEP = 35, 29, 22


def tab_fill(person: Image.Image, slot: int) -> str:
    """模板里第 slot 个顶层页签（从 0 数）的底色：读描边里面紧挨着的那一列，图标碰不到那里。"""
    x = TAB_ROW_X + TAB_STEP * slot + 1
    names = Counter(next((n for n in PAL if rgba(n) == person.getpixel((x, y))), str(person.getpixel((x, y))))
                    for y in range(TAB_ROW_Y + 2, TAB_ROW_Y + 18))
    name, count = names.most_common(1)[0]
    if count < 14:
        raise SystemExit(f"[FAIL] 模板里第 {slot + 1} 个顶层页签读不出一种底色（x={x} 那一列：{dict(names)}）"
                         " —— 页签挪过位置的话，改 TAB_ROW_X 与 TAB_STEP")
    return name


def build_panel() -> None:
    person = tpl("interface-person1.png")
    stats = tpl("interface-person2.png")
    for key, (x, y) in ATTR_ICONS.items():
        add("panel", f"attr_{key}", cut_icon(stats, x, y, {"ember 3"}, f"panel/attr_{key}"),
            f"属性页：{ATTR_USE[key]}", "切", size=(16, 16))
    for k, tab_id in enumerate(TAB_IDS):
        # 模板里每个页签画成的那一态底色各不相同，切图标时去掉的是它自己那一种（tab_fill）。
        x0 = TAB_ROW_X + TAB_STEP * k
        icon = cut_icon(person, x0 + 2, TAB_ROW_Y + 2, {tab_fill(person, k)}, f"tab/{tab_id}")
        add("tab", tab_id, icon, f"顶层页签图标：{TAB_USE[tab_id]}", "切", size=(16, 16))
        add("tab", f"{tab_id}_disabled", to_gray(icon), f"顶层页签图标：{TAB_USE[tab_id]}（不可用）",
            "派生", size=(16, 16))

    add("panel", "map_here", from_grid(sp.MAP_HERE), "地图页：当前在这张图", "手画", size=(8, 8))
    add("panel", "map_blocked", from_grid(sp.MAP_BLOCKED), "地图页：进不去的图", "手画", size=(8, 8))
    for key, rows, use in (("success", sp.RESULT_SUCCESS, "成功"), ("retreat", sp.RESULT_RETREAT, "撤退"),
                           ("fail", sp.RESULT_FAIL, "失败")):
        add("panel", f"result_{key}", from_grid(rows), f"出征结束那一屏：{use}", "手画", size=(32, 32))
    add("panel", "node_quest", from_grid(sp.NODE_QUEST), "主线页：这个节点派出一条任务", "手画",
        size=(16, 16))
    add("panel", "node_cutscene", from_grid(sp.NODE_CUTSCENE), "主线页：这个节点是一段演出", "手画",
        size=(16, 16))
    add("panel", "codex_unknown", from_grid(sp.CODEX_UNKNOWN), "图鉴里还没收录的那一条", "手画",
        size=(16, 16))
    add("panel", "coin", from_grid(sp.COIN), "钱（背包里那一栏）", "手画", size=(16, 16))


# ── menu/、glyph/ ────────────────────────────────────────────────────────────

def build_menu() -> None:
    sheet = tpl("box2.png")
    frame = crop(sheet, 83, 1, 78, 130)
    shape = {(x, y) for y in range(frame.height) for x in range(frame.width)
             if frame.getpixel((x, y))[3]}
    clean = paint(blank(*frame.size), shape, "ember 2")
    paint(clean, edge(shape), "ember 1")
    add("menu", "menu_frame", shrink9(clean, 11, 11, 11, 11),
        "主菜单那一列的外框；里面每一项左右各让 4、上下各让 2，项与项之间空 3 行", "切（按模板重画）",
        nine=(11, 11, 11, 11), size=(26, 26))

    # 取中间那一项：它的顶是「一道亮线、下面紧跟描边」，底是「描边、下面紧跟一道亮线」。
    # 第一项的顶和外框挨着、第三项的底边中段凹进去一截，所以不取它们。
    column = [frame.getpixel((37, y)) for y in range(frame.height)]
    lit, line = rgba("ember 4"), rgba("ember 1")
    top = next(y for y in range(41, frame.height - 1) if column[y] == lit and column[y + 1] == line)
    bottom = next(y for y in range(top + 2, frame.height) if column[y] == lit and column[y - 1] == line)
    item = flood_clear(crop(frame, 4, top, 70, bottom - top + 1), {"ember 2"})
    states = {
        "normal": {},
        "focus": {"ember 4": "ember 6", "wet 3": "wet 4"},
        "pressed": {"ember 4": "ember 3", "wet 3": "wet 2"},
        "disabled": {"ember 4": "wood 4", "wet 3": "wood 2"},
    }
    for state, mapping in states.items():
        add("menu", f"menu_item_{state}", shrink9(recolor(item, mapping), 6, 6, 6, 6),
            "主菜单的一项：载入游戏、新的游戏、设置；字由字体画", "切" if not mapping else "派生",
            nine=(6, 6, 6, 6), size=(16, 16), text=True)


def build_glyph() -> None:
    add("glyph", "keycap", from_grid(sp.KEYCAP), "键盘上任何一个键：框是这张，键名由字体写在里面",
        "手画", nine=(4, 0, 4, 0), size=(12, 16))
    for key, cells in sp.MOUSE_LIT.items():
        mouse = from_grid(sp.MOUSE_BODY)
        paint(mouse, {(x, y) for y, x in cells}, "ember 5")
        add("glyph", f"mouse_{key}", mouse, "鼠标键", "手画", size=(16, 16))
    digits = tpl("button2.png")
    for n in range(10):
        add("glyph", f"key_digit_{n}", crop(digits, (n % 4) * 32, (n // 4) * 32, 16, 16),
            "数字键（随身栏换格那一排）", "切", size=(16, 16))


# ── 校验、写盘、总览 ─────────────────────────────────────────────────────────

ALLOWED = set(PAL.values())
# 主菜单底图四周比一屏多画的那一圈出血：逻辑宽度会随窗口宽高比撑开一点，不留出血就露底
MENU_BG_BLEED = 16


def viewport() -> Pt:
    """逻辑分辨率，读 project.godot，不另存一份。"""
    text = (ROOT / "project.godot").read_text(encoding="utf-8")
    w = re.search(r"^window/size/viewport_width=(\d+)", text, re.MULTILINE)
    h = re.search(r"^window/size/viewport_height=(\d+)", text, re.MULTILINE)
    if not (w and h):
        raise SystemExit("[FAIL] project.godot 里找不到 viewport_width／viewport_height")
    return int(w.group(1)), int(h.group(1))


def author_owned() -> dict[str, Pt | None]:
    """放在同一批目录里、由作者直接画的那几张：生成器不碰，也不报成多余。值是画布尺寸，None 是不限。"""
    vw, vh = viewport()
    return {"menu/logo.png": None,
            "menu/menu_bg.png": (vw + 2 * MENU_BG_BLEED, vh + 2 * MENU_BG_BLEED)}


AUTHOR_OWNED = set(author_owned())


def validate(piece: Piece) -> list[str]:
    problems = []
    for r, g, b, a in piece.image.getdata():
        if a and (r, g, b) not in ALLOWED:
            problems.append(f"有色板外的颜色 #{r:02X}{g:02X}{b:02X}")
            break
    if piece.image.getbbox() is None:
        problems.append("整张透明")
    if piece.nine:
        l, t, r, b = piece.nine
        w, h = piece.image.size
        if (l + r and l + r >= w) or (t + b and t + b >= h):
            problems.append(f"九宫格边距 {piece.nine} 占满了画布，中间没有能拉的那一格")
        else:
            problems += stretch_problems(piece.image, piece.nine, piece.tile)
    return problems


def stretch_problems(im: Image.Image, nine: tuple[int, int, int, int], tile: str) -> list[str]:
    """沿拉伸方向必须一样：横着拉的那几列每一行一色，竖着拉的那几行每一列一色。

    拉的时候 Godot 只把那一段原样拉长，那一段里有花纹的话拉出来是一道道糊开的条。作者画的件原样拷进来，
    所以拷之前在这里拦；交图核对（check_art.py）判交上来的图，也用这一条。清单里声明了中段平铺（`tile`，
    h 横、v 竖）的那个方向不核：平铺的是一段花纹，本来就不是同一色。
    """
    l, t, r, b = nine
    w, h = im.size
    px = im.load()
    out = []
    if l + r and "h" not in tile:
        rows = [y for y in range(h) if len({px[x, y] for x in range(l, w - r)}) > 1]
        if rows:
            out.append(f"九宫格横着拉的那几列（x {l}–{w - r - 1}）在第 {short(rows)} 行不是同一色")
    if t + b and "v" not in tile:
        cols = [x for x in range(w) if len({px[x, y] for y in range(t, h - b)}) > 1]
        if cols:
            out.append(f"九宫格竖着拉的那几行（y {t}–{h - b - 1}）在第 {short(cols)} 列不是同一色")
    return out


def short(nums: list[int], n: int = 4) -> str:
    text = "、".join(str(v) for v in nums[:n])
    return text + (f" 等 {len(nums)} 处" if len(nums) > n else "")


# 生成器在自己写出的每张 PNG 里记的那条文字块。按像素算、不按文件字节算：画图软件另存时丢不丢这条
# 文字块、压缩率变没变，都不影响「像素是不是生成器写的那一版」这个判断。
FINGERPRINT_KEY = "ui_art"


def fingerprint(im: Image.Image) -> str:
    rgba_im = im.convert("RGBA")
    return hashlib.sha256(f"{rgba_im.width}x{rgba_im.height}:".encode() + rgba_im.tobytes()).hexdigest()[:16]


def save_owned(im: Image.Image, path: Path) -> None:
    info = PngInfo()
    info.add_text(FINGERPRINT_KEY, fingerprint(im))
    im.save(path, pnginfo=info)


def write(dry: bool = False) -> None:
    """一张一张定：像素与这次生成的一样就不动（没记指纹的补记上，叫认领）；像素不同时，记的指纹对得上
    就是生成器上回写的、换成新的，没有指纹或对不上就是作者手改过、跳过。dry 时只报会怎么定，不写。"""
    written, adopted, same, skipped = [], 0, 0, []
    produced = set()
    for p in PIECES:
        path = OUT / p.group / f"{p.name}.png"
        produced.add(path)
        new = fingerprint(p.image)
        if path.exists():
            with Image.open(path) as old:
                recorded = getattr(old, "text", {}).get(FINGERPRINT_KEY)
                actual = fingerprint(old)
            if actual == new:
                if recorded == new:
                    same += 1
                else:
                    if not dry:
                        save_owned(p.image, path)
                    adopted += 1
                continue
            if recorded != actual:
                skipped.append(path.relative_to(ROOT).as_posix())
                continue
        if not dry:
            path.parent.mkdir(parents=True, exist_ok=True)
            save_owned(p.image, path)
        written.append(path.relative_to(ROOT).as_posix())
    stale = sorted(f.relative_to(ROOT).as_posix() for f in OUT.rglob("*.png")
                   if f not in produced and f.relative_to(OUT).as_posix() not in AUTHOR_OWNED)
    head = "（预演，没写盘）要写" if dry else "写入"
    print(f"{head} {len(written)} 张，认领 {adopted} 张（像素没变、补记指纹），未变 {same} 张，"
          f"共 {len(PIECES)} 张。")
    for s in written:
        print(f"    {s}")
    if skipped:
        print(f"[跳过] {len(skipped)} 张作者手改过（没有指纹，或像素与记下的指纹对不上），生成器不碰；"
              "要换回生成器那一版，删掉那张再跑：")
        for s in skipped:
            print(f"    {s}")
    if stale:
        print(f"[多余] {len(stale)} 张不在清单里（改过名或删掉的件），要不要删由人决定：")
        for s in stale:
            print(f"    {s}")


def grid_of(path: Path) -> list[str]:
    """磁盘上一张图 → 字符格。作者改完一批、生成器跟上时用：誊出来贴进 ui_art_sprites.py。

    图例里没有字母的颜色、半透明像素都当场停 —— 前者先在 LEGEND 里加一个字母；
    字符格一个字母只记一种不透明的颜色，半透明的像素写不进去，那一张就留作者件，不誊。
    """
    letter = {rgba(name): ch for ch, name in sp.LEGEND.items()}
    names = {rgb: name for name, rgb in PAL.items()}
    im = Image.open(path).convert("RGBA")
    rows, missing = [], set()
    for y in range(im.height):
        row = ""
        for x in range(im.width):
            px = im.getpixel((x, y))
            if px[3] not in (0, 255):
                raise SystemExit(f"[FAIL] {path.name} 在 ({x},{y}) 有半透明像素（alpha {px[3]}）：字符格写不下，这一张留作者件、不誊")
            if px[3] == 0:
                row += "."
            elif px in letter:
                row += letter[px]
            else:
                missing.add(names.get(px[:3], f"色板外 #{px[0]:02X}{px[1]:02X}{px[2]:02X}"))
                row += "?"
        rows.append(row)
    if missing:
        raise SystemExit(f"[FAIL] {path.name} 里这几色在 LEGEND 里没有字母：{'、'.join(sorted(missing))}")
    return rows


def render9(im: Image.Image, nine: tuple[int, int, int, int], w: int, h: int,
            tile: bool = False) -> Image.Image:
    """照 Godot 的 NinePatchRect 把一张九宫格件撑到 w×h：角不动、边与中间拉伸（tile 时中间横向平铺）。

    给总览图用，让人看得到件被撑开之后的样子；也拿来核对上层件是不是基础件撑开的样子（gauge_fill）。
    游戏里怎么撑由引擎做。
    """
    l, t, r, b = nine
    sw, sh = im.size
    src = [(0, l), (l, sw - r), (sw - r, sw)], [(0, t), (t, sh - b), (sh - b, sh)]
    dst = [(0, l), (l, w - r), (w - r, w)], [(0, t), (t, h - b), (h - b, h)]
    if l + r == 0:
        src, dst = ([(0, sw)], src[1]), ([(0, w)], dst[1])
    if t + b == 0:
        src, dst = (src[0], [(0, sh)]), (dst[0], [(0, h)])
    out = blank(w, h)
    for (sx0, sx1), (dx0, dx1) in zip(*[src[0], dst[0]]):
        for (sy0, sy1), (dy0, dy1) in zip(*[src[1], dst[1]]):
            if sx1 <= sx0 or sy1 <= sy0 or dx1 <= dx0 or dy1 <= dy0:
                continue
            part = im.crop((sx0, sy0, sx1, sy1))
            if tile and (sx0, sx1) == src[0][min(1, len(src[0]) - 1)] and len(src[0]) == 3:
                strip = blank(dx1 - dx0, part.height)
                for ox in range(0, dx1 - dx0, part.width):
                    strip.paste(part, (ox, 0))
                part = strip.resize((dx1 - dx0, dy1 - dy0), Image.NEAREST)
            else:
                part = part.resize((dx1 - dx0, dy1 - dy0), Image.NEAREST)
            out.paste(part, (dx0, dy0))
    return out


def preview(path: Path, scale: int = 3) -> None:
    """一张总览：每件放大 scale 倍，下面写名字，按组排；九宫格件另画一张撑开的样子。底色取 ash 2，只给人看。"""
    pad, label_h, max_w = 6, 12, 1600
    tiles = []
    for p in PIECES:
        shown = p.image
        if p.nine:
            l, t, r, b = p.nine
            w = max(p.image.width, l + r + 40) if l + r else p.image.width
            h = max(p.image.height, t + b + 20) if t + b else p.image.height
            shown = render9(p.image, p.nine, w, h, tile="h" in p.tile)
        tiles.append((p, shown.resize((shown.width * scale, shown.height * scale), Image.NEAREST)))
    x = y = pad
    row_h = 0
    spots = []
    group = None
    for p, im in tiles:
        cell_w = max(im.width, 6 * len(p.name)) + pad
        if p.group != group or x + cell_w > max_w:
            x = pad
            y += row_h + (label_h * 2 if p.group != group else 0)
            row_h = 0
            if p.group != group:
                spots.append(("group", p.group, pad, y - label_h * 2 + 2))
            group = p.group
        spots.append(("tile", (p, im), x, y))
        x += cell_w
        row_h = max(row_h, im.height + label_h + pad)
    sheet = Image.new("RGBA", (max_w, y + row_h + pad), rgba("ash 2"))
    draw = ImageDraw.Draw(sheet)
    for kind, item, sx, sy in spots:
        if kind == "group":
            draw.text((sx, sy), f"[{item}]", fill=rgba("ember 5"))
            continue
        p, im = item
        sheet.alpha_composite(im, (sx, sy))
        draw.text((sx, sy + im.height + 1), p.name, fill=rgba("ash 7"))
    path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(path)
    print(f"总览图写到 {path}")


def listing() -> None:
    line = ui_metric("LineHeight")
    for p in PIECES:
        nine = "" if p.nine is None else f"  九宫格 左{p.nine[0]} 上{p.nine[1]} 右{p.nine[2]} 下{p.nine[3]}"
        if p.tile:
            nine += "  中段" + "、".join({"h": "横着", "v": "竖着"}[a] for a in p.tile) + "平铺"
        if p.scatter:
            nine += "  四个角原样、边上的装饰随机撒"
        elif p.text:
            nine += f"  放一行字至少高 {p.nine[1] + line + p.nine[3]}"
        print(f"{p.group}/{p.name}.png  {p.image.width}×{p.image.height}  [{p.source}]{nine}  {p.use}")
    for rel, size in author_owned().items():
        shown = "尺寸不限" if size is None else f"{size[0]}×{size[1]}"
        print(f"{rel}  {shown}  [作者画]  生成器不碰")


BUILDS = (build_kit_frames, build_kit_buttons, build_kit_slots, build_kit_tabs, build_kit_sliders,
          build_kit_glyphs, build_hud, build_world, build_world_markers, build_panel, build_menu,
          build_glyph)


def build_all() -> list[Piece]:
    """把清单建一遍（只在内存里，不写盘）。交图核对也从这里拿每一件该多大、九宫格边距多少。"""
    if not PIECES:
        for build in BUILDS:
            build()
    return PIECES


def main() -> int:
    ap = argparse.ArgumentParser(description="界面素材生成器")
    ap.add_argument("--dry-run", action="store_true", help="只生成与校验、报会怎么写，不写盘")
    ap.add_argument("--list", action="store_true", help="列出清单")
    ap.add_argument("--preview", type=Path, help="另写一张总览图到这个路径")
    ap.add_argument("--grid", nargs="+", metavar="组/名",
                    help="把磁盘上那几张誊成字符格打出来，例如 kit/cursor_arrow；作者改过的图跟进生成器时用")
    args = ap.parse_args()

    if args.grid:
        for rel in args.grid:
            path = OUT / f"{rel}.png"
            if not path.exists():
                raise SystemExit(f"[FAIL] 没有 {path.relative_to(ROOT).as_posix()}")
            rows = grid_of(path)
            print(f"# {rel}  {len(rows[0])}×{len(rows)}")
            for row in rows:
                print(f'    "{row}",')
        return 0

    build_all()
    failed = [(p, msg) for p in PIECES for msg in validate(p)]
    for p, msg in failed:
        print(f"[FAIL] {p.group}/{p.name}：{msg}")
    if failed:
        print(f"[FAIL] {len(failed)} 处不合格，一张都没写。")
        return 1
    if args.list:
        listing()
    if args.preview:
        preview(args.preview)
    # --list、--preview 是拿来看的，看的时候不写盘；要写就不带它们再跑一次
    write(dry=args.dry_run or args.list or args.preview is not None)
    print(f"[OK] {len(PIECES)} 张全部过了三项校验（色板内、尺寸、九宫格沿拉伸方向一色）。")
    return 0


if __name__ == "__main__":
    sys.exit(main())
