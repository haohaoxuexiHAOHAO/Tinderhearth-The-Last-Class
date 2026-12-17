"""室外两张图块表的排法：读 rules/Foundation/Terrain/OutdoorSheetLayout.cs，给交图检查用。

为什么照字面解析 C#：排法只写在那一处，画显示层的代码在 C# 里读它，这里的交图检查也读它。
在这里另抄一份，挪一块就要改两处，而漏改不报错，表现只是检查与游戏对着两张不一样的表。
认不出写法就停、不猜：那几张表里每有一个 new(...) 都要解析出一项，少一项就报。

一格多少像素读 rules/UI/UIMetrics.cs 的 BaseUnit，也不另存。
"""
from __future__ import annotations

import re
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LAYOUT = ROOT / "rules" / "Foundation" / "Terrain" / "OutdoorSheetLayout.cs"
METRICS = ROOT / "rules" / "UI" / "UIMetrics.cs"

_RECT = r"new\(\s*Column:\s*(\d+),\s*Row:\s*(\d+),\s*Width:\s*(\d+),\s*Height:\s*(\d+)\s*\)"
_CELL = r"new\(\s*Column:\s*(\d+),\s*Row:\s*(\d+)\s*\)"


class SheetLayoutError(ValueError):
    """排法那一份读不出来：文件不在、少了一张表，或者有一项的写法认不出。"""


@dataclass(frozen=True)
class Rect:
    """图块表上的一块，以格计。"""
    column: int
    row: int
    width: int
    height: int

    @property
    def right(self) -> int:
        return self.column + self.width

    @property
    def bottom(self) -> int:
        return self.row + self.height

    def cells(self) -> list[tuple[int, int]]:
        """这一块里的每一格 (列, 行)，一行一行、从左到右。"""
        return [(c, r) for r in range(self.row, self.bottom) for c in range(self.column, self.right)]


@dataclass(frozen=True)
class Terrain:
    """一种地形在地面那张上的那一套与整块。name 是 C# 里 OutdoorTerrain 的名字（Dirt、Grass、Shallow、Deep）。"""
    name: str
    set: tuple[int, int] | None
    block: Rect


@dataclass(frozen=True)
class Piece:
    """岸边那张上的一格：四角编码（左上、右上、左下、右下四位，左上是最高位，陆地记 1）与它在表上哪一格。"""
    corners: int
    cell: tuple[int, int]

    def corner_bits(self) -> tuple[int, int, int, int]:
        """四个角各是不是陆地：左上、右上、左下、右下。"""
        return (self.corners >> 3) & 1, (self.corners >> 2) & 1, (self.corners >> 1) & 1, self.corners & 1

    @property
    def has_face(self) -> bool:
        """带崖面：左边或右边那一半上面是陆地、下面是水，陆地底下垂着崖面。"""
        tl, tr, bl, br = self.corner_bits()
        return bool((tl and not bl) or (tr and not br))


@dataclass(frozen=True)
class Layout:
    width: int                                  # 两张都是几格宽
    set_side: int                               # 一套几格见方
    code_to_set_cell: list[tuple[int, int]]     # 下标是四角编码，值是一套里的 (列, 行)
    terrains: list[Terrain]                     # 地面那张
    pieces: list[Piece]                         # 岸边那张

    @property
    def ground_rows(self) -> int:
        """地面那张用到第几行为止（不含）：至少要这么高。"""
        return max([t.block.bottom for t in self.terrains]
                   + [s[1] + self.set_side for t in self.terrains if (s := t.set)])

    @property
    def shore_rows(self) -> int:
        """岸边那张用到第几行为止（不含）。"""
        return max(p.cell[1] for p in self.pieces) + 1

    def set_rect(self, terrain: Terrain) -> Rect:
        assert terrain.set is not None
        return Rect(terrain.set[0], terrain.set[1], self.set_side, self.set_side)


def _source(path: Path) -> str:
    if not path.exists():
        raise SheetLayoutError(f"找不到 {path.relative_to(ROOT).as_posix()}")
    return path.read_text(encoding="utf-8")


def _const(text: str, name: str, where: Path) -> int:
    found = re.search(rf"public const int {name} = (\d+);", text)
    if found is None:
        raise SheetLayoutError(f"{where.relative_to(ROOT).as_posix()} 里找不到 {name}")
    return int(found.group(1))


def _table(text: str, name: str) -> str:
    found = re.search(rf"\b{name}\s*\{{\s*get;\s*\}}\s*=\s*\[(.*?)\n\s*\];", text, re.S)
    if found is None:
        raise SheetLayoutError(f"OutdoorSheetLayout.cs 里找不到 {name} 那张表")
    return found.group(1)


def _entries(body: str, name: str, pattern: str) -> list[tuple[str, ...]]:
    """一张表里每一项照 pattern 解析；有一个 new( 开头的项没解析出来就停。"""
    starts = len(re.findall(r"(?m)^\s*new\(", body))
    found = re.findall(pattern, body)
    if len(found) != starts or not found:
        raise SheetLayoutError(f"{name} 那张表有 {starts} 项，认得出写法的只有 {len(found)} 项")
    return found


def cell_px() -> int:
    """一格多少像素：界面的基础单位。"""
    return _const(_source(METRICS), "BaseUnit", METRICS)


def corner_grid(codes: list[tuple[int, int]], side: int) -> list[list[int]]:
    """四角编码表推出一套里每个格角算不算这一套的地形：(side+1)×(side+1)，[行][列]，1 算、0 不算。

    编码的四位是「左上、右上、左下、右下」，左上是最高位。相邻两格共用的格角必须是同一个值，
    这一套才能当一整张画；推不出一致的格角就报。
    """
    grid: list[list[int | None]] = [[None] * (side + 1) for _ in range(side + 1)]
    for code, (x, y) in enumerate(codes):
        bits = ((code >> 3) & 1, (code >> 2) & 1, (code >> 1) & 1, code & 1)
        for (cx, cy), v in zip(((x, y), (x + 1, y), (x, y + 1), (x + 1, y + 1)), bits):
            if grid[cy][cx] is None:
                grid[cy][cx] = v
            elif grid[cy][cx] != v:
                raise SheetLayoutError(f"四角编码表里格 ({x}, {y}) 的格角与邻格对不上，一套 {side}×{side} 不是一整张")
    return grid  # type: ignore[return-value]


def corners(grid: list[list[int]], x: int, y: int) -> tuple[int, int, int, int]:
    """一套里 (x, y) 那一格的四个角：左上、右上、左下、右下。"""
    return grid[y][x], grid[y][x + 1], grid[y + 1][x], grid[y + 1][x + 1]


def read_layout() -> Layout:
    text = _source(LAYOUT)
    codes = [(int(c), int(r)) for c, r in _entries(_table(text, "CodeToSetCell"), "CodeToSetCell", _CELL)]
    terrains = [
        Terrain(name, None if not sc else (int(sc), int(sr)), Rect(int(bc), int(br), int(bw), int(bh)))
        for name, sc, sr, bc, br, bw, bh in _entries(
            _table(text, "Terrains"), "Terrains",
            rf"new\(\s*OutdoorTerrain\.(\w+),\s*Set:\s*(?:null|{_CELL}),\s*Block:\s*{_RECT}\s*\)")
    ]
    pieces = [Piece(int(bits, 2), (int(c), int(r)))
              for bits, c, r in _entries(_table(text, "ShorePieces"), "ShorePieces",
                                         rf"new\(\s*Corners:\s*0b([01]{{4}}),\s*Cell:\s*{_CELL}\s*\)")]
    return Layout(width=_const(text, "WidthCells", LAYOUT), set_side=_const(text, "SetSide", LAYOUT),
                  code_to_set_cell=codes, terrains=terrains, pieces=pieces)
