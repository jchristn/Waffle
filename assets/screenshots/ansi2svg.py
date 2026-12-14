"""Convert ANSI captures of the Waffle TUI (written by the Tui/Screenshots test case) to SVG.

Usage: python3 ansi2svg.py <capture.ansi> [<capture.ansi> ...]
Writes <capture>.svg next to each input. Handles SGR reset, bold, dim, italic, underline, reverse and
16-color, 256-color and 24-bit foreground and background colors, which is what TUIKit emits in true-color mode.
"""

import html
import re
import sys

CELL_W = 8.4
CELL_H = 18
FONT = "ui-monospace, SFMono-Regular, Menlo, Consolas, monospace"
DEFAULT_FG = (204, 204, 204)
DEFAULT_BG = (24, 24, 27)
SGR = re.compile(r"\x1b\[([0-9;]*)m")
OTHER = re.compile(r"\x1b\][^\x07\x1b]*(\x07|\x1b\\)|\x1b\[[0-9;?]*[A-Za-z]")


BASE16 = [
    (0, 0, 0), (205, 49, 49), (13, 188, 121), (229, 229, 16), (36, 114, 200), (188, 63, 188), (17, 168, 205), (229, 229, 229),
    (102, 102, 102), (241, 76, 76), (35, 209, 139), (245, 245, 67), (59, 142, 234), (214, 112, 214), (41, 184, 219), (255, 255, 255),
]


def palette(n):
    if n < 16:
        return BASE16[n]
    if n < 232:
        n -= 16
        steps = [0, 95, 135, 175, 215, 255]
        return (steps[n // 36], steps[(n // 6) % 6], steps[n % 6])
    v = 8 + (n - 232) * 10
    return (v, v, v)


class Style:
    def __init__(self):
        self.fg = None
        self.bg = None
        self.bold = False
        self.dim = False
        self.italic = False
        self.underline = False
        self.reverse = False

    def copy(self):
        s = Style()
        s.__dict__.update(self.__dict__)
        return s

    def apply(self, params):
        codes = [int(p) if p else 0 for p in params.split(";")] if params else [0]
        i = 0
        while i < len(codes):
            c = codes[i]
            if c == 0:
                self.__init__()
            elif c == 1:
                self.bold = True
            elif c == 2:
                self.dim = True
            elif c == 3:
                self.italic = True
            elif c == 4:
                self.underline = True
            elif c == 7:
                self.reverse = True
            elif c == 22:
                self.bold = False
                self.dim = False
            elif c == 23:
                self.italic = False
            elif c == 24:
                self.underline = False
            elif c == 27:
                self.reverse = False
            elif c == 39:
                self.fg = None
            elif c == 49:
                self.bg = None
            elif 30 <= c <= 37 or 90 <= c <= 97:
                self.fg = palette(c - 30 if c < 90 else c - 90 + 8)
            elif 40 <= c <= 47 or 100 <= c <= 107:
                self.bg = palette(c - 40 if c < 100 else c - 100 + 8)
            elif c in (38, 48) and i + 2 < len(codes) and codes[i + 1] == 5:
                if c == 38:
                    self.fg = palette(codes[i + 2])
                else:
                    self.bg = palette(codes[i + 2])
                i += 2
            elif c in (38, 48) and i + 4 < len(codes) and codes[i + 1] == 2:
                rgb = (codes[i + 2], codes[i + 3], codes[i + 4])
                if c == 38:
                    self.fg = rgb
                else:
                    self.bg = rgb
                i += 4
            i += 1

    def colors(self):
        fg = self.fg or DEFAULT_FG
        bg = self.bg or DEFAULT_BG
        if self.reverse:
            fg, bg = bg, fg
        if self.dim:
            fg = tuple(int(v * 0.6 + b * 0.4) for v, b in zip(fg, bg))
        return fg, bg


def parse(line):
    cells = []
    style = Style()
    pos = 0
    line = OTHER.sub(lambda m: m.group(0) if m.group(0).endswith("m") else "", line)
    for m in SGR.finditer(line):
        for ch in line[pos:m.start()]:
            cells.append((ch, style.copy()))
        style.apply(m.group(1))
        pos = m.end()
    for ch in line[pos:]:
        cells.append((ch, style.copy()))
    return cells


def hexc(rgb):
    return "#%02x%02x%02x" % rgb


def convert(path):
    rows = [parse(l) for l in open(path, encoding="utf-8").read().rstrip("\n").split("\n")]
    width = max(len(r) for r in rows)
    out = []
    w = width * CELL_W + 24
    h = len(rows) * CELL_H + 24
    out.append('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d">' % (w, h, w, h))
    out.append('<rect width="100%%" height="100%%" rx="8" fill="%s"/>' % hexc(DEFAULT_BG))
    out.append('<g transform="translate(12,12)" font-family="%s" font-size="14">' % FONT)
    for y, row in enumerate(rows):
        x = 0
        while x < len(row):
            fg, bg = row[x][1].colors()
            start = x
            while x < len(row) and row[x][1].colors()[1] == bg:
                x += 1
            if bg != DEFAULT_BG:
                out.append('<rect x="%.1f" y="%d" width="%.1f" height="%d" fill="%s"/>' % (start * CELL_W, y * CELL_H, (x - start) * CELL_W, CELL_H, hexc(bg)))
        x = 0
        while x < len(row):
            st = row[x][1]
            key = (st.colors()[0], st.bold, st.italic, st.underline)
            start = x
            text = ""
            while x < len(row):
                s2 = row[x][1]
                if (s2.colors()[0], s2.bold, s2.italic, s2.underline) != key:
                    break
                text += row[x][0]
                x += 1
            if text.strip():
                attrs = 'fill="%s"' % hexc(key[0])
                if key[1]:
                    attrs += ' font-weight="bold"'
                if key[2]:
                    attrs += ' font-style="italic"'
                if key[3]:
                    attrs += ' text-decoration="underline"'
                out.append('<text x="%.1f" y="%d" textLength="%.1f" lengthAdjust="spacingAndGlyphs" xml:space="preserve" %s>%s</text>' % (start * CELL_W, y * CELL_H + 14, len(text) * CELL_W, attrs, html.escape(text)))
    out.append("</g></svg>")
    target = path[: -len(".ansi")] + ".svg" if path.endswith(".ansi") else path + ".svg"
    open(target, "w", encoding="utf-8").write("\n".join(out) + "\n")
    print("wrote", target)


if __name__ == "__main__":
    for p in sys.argv[1:]:
        convert(p)
