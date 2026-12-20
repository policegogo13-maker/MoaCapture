"""모아캡처 아이콘 생성기: 256px 로 그려서 64px 로 줄임 (부드러운 가장자리)."""
import math, os, sys
from PIL import Image, ImageDraw, ImageFont

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "icons"
S = 256
K = S / 64          # 64 기준 좌표 → 256
OUT = (61, 72, 92)  # 윤곽선 (부드러운 남색)
MINT = (52, 211, 176); SKY = (86, 172, 255); CORAL = (255, 118, 108)
YELLOW = (255, 206, 84); LAV = (160, 132, 255); PINK = (255, 150, 190)
PEACH = (255, 190, 140); WHITE = (255, 255, 255); CREAM = (255, 248, 235)
LMINT = (205, 245, 233); LSKY = (215, 235, 255); LCORAL = (255, 220, 214)
FONT = "/usr/share/fonts/truetype/nanum/NanumSquareRoundB.ttf"
W = 4.2  # 기본 선 두께 (64 기준)

def P(*v): return tuple(x * K for x in v)

def new():
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)

def rr(d, box, r, fill=None, outline=OUT, w=W):
    d.rounded_rectangle(P(*box), radius=r * K, fill=fill, outline=outline, width=int(w * K) if outline else 0)

def ell(d, box, fill=None, outline=OUT, w=W):
    d.ellipse(P(*box), fill=fill, outline=outline, width=int(w * K) if outline else 0)

def line(d, pts, col=OUT, w=W):
    pts = [P(*p) for p in pts]
    d.line(pts, fill=col, width=int(w * K), joint="curve")
    r = w * K / 2
    for x, y in (pts[0], pts[-1]):
        d.ellipse((x - r, y - r, x + r, y + r), fill=col)

def poly(d, pts, fill, outline=OUT, w=W):
    pp = [P(*p) for p in pts]
    d.polygon(pp, fill=fill)
    if outline:
        line(d, pts + [pts[0]], outline, w)

def arrowhead(d, tip, ang, size, col):
    a1, a2 = ang + math.radians(150), ang - math.radians(150)
    pts = [tip, (tip[0] + size * math.cos(a1), tip[1] + size * math.sin(a1)),
           (tip[0] + size * math.cos(a2), tip[1] + size * math.sin(a2))]
    poly(d, pts, col, col, 2.5)

def text(d, xy, s, size, col=WHITE):
    f = ImageFont.truetype(FONT, int(size * K))
    d.text(P(*xy), s, font=f, fill=col, anchor="mm")

def sparkle(d, c, r, col=YELLOW):
    x, y = c
    poly(d, [(x, y - r), (x + r * .3, y - r * .3), (x + r, y), (x + r * .3, y + r * .3),
             (x, y + r), (x - r * .3, y + r * .3), (x - r, y), (x - r * .3, y - r * .3)], col, None)

def arc_arrow(d, c, r, start, end, col, w=W + 1, head=11):
    box = P(c[0] - r, c[1] - r, c[0] + r, c[1] + r)
    d.arc(box, start, end, fill=col, width=int(w * K))
    a = math.radians(end)
    tip = (c[0] + r * math.cos(a), c[1] + r * math.sin(a))
    arrowhead(d, tip, a + math.pi / 2, head, col)

ICONS = {}
def icon(fn): ICONS[fn.__name__] = fn; return fn

@icon
def region(d):
    rr(d, (10, 12, 54, 52), 9, LSKY, None)
    for (x, y, sx, sy) in [(8, 10, 1, 1), (56, 10, -1, 1), (8, 54, 1, -1), (56, 54, -1, -1)]:
        line(d, [(x, y + sy * 13), (x, y), (x + sx * 13, y)], SKY, 6)
    sparkle(d, (32, 32), 11, YELLOW)

@icon
def window(d):
    rr(d, (6, 10, 58, 54), 9, WHITE)
    d.rounded_rectangle(P(8, 12, 56, 24), radius=7 * K, fill=SKY)
    for i, c in enumerate([CORAL, YELLOW, MINT]):
        ell(d, (13 + i * 8, 15, 19 + i * 8, 21), c, None)
    rr(d, (6, 10, 58, 54), 9, None)
    line(d, [(15, 34), (40, 34)], LSKY, 4); line(d, [(15, 43), (32, 43)], LSKY, 4)

@icon
def full(d):
    rr(d, (5, 8, 59, 46), 8, SKY)
    d.rounded_rectangle(P(10, 13, 54, 41), radius=4 * K, fill=LSKY)
    ell(d, (38, 16, 48, 26), YELLOW, None)
    poly(d, [(10, 41), (22, 27), (32, 37), (40, 30), (54, 41)], MINT, None)
    rr(d, (5, 8, 59, 46), 8, None)
    line(d, [(32, 47), (32, 54)], OUT, 4.5); line(d, [(21, 56), (43, 56)], OUT, 4.5)

@icon
def delay(d):
    ell(d, (6, 4, 20, 18), CORAL); ell(d, (44, 4, 58, 18), CORAL)
    ell(d, (9, 9, 55, 55), WHITE)
    ell(d, (9, 9, 55, 55), None, CORAL, 5)
    line(d, [(32, 32), (32, 19)], OUT, 4.5); line(d, [(32, 32), (41, 37)], CORAL, 4.5)
    ell(d, (29, 29, 35, 35), OUT, None)
    line(d, [(16, 56), (20, 52)], OUT, 4); line(d, [(48, 56), (44, 52)], OUT, 4)

@icon
def repeat(d):
    rr(d, (6, 6, 38, 32), 7, LSKY, SKY, 4)
    arc_arrow(d, (38, 38), 17, 160, 430, MINT, 6, 12)

@icon
def scroll(d):
    rr(d, (8, 4, 42, 60), 8, WHITE)
    for y in (15, 24, 33, 42, 51): line(d, [(16, y), (34, y)], LSKY, 4)
    ell(d, (34, 32, 60, 58), MINT)
    line(d, [(47, 38), (47, 51)], WHITE, 4.5)
    line(d, [(41, 46), (47, 52), (53, 46)], WHITE, 4.5)

@icon
def merge(d):
    for (x, y, c) in [(6, 6, SKY), (34, 6, MINT), (6, 34, YELLOW), (34, 34, CORAL)]:
        rr(d, (x, y, x + 24, y + 24), 7, c)
    sparkle(d, (32, 32), 7, WHITE)

@icon
def paste(d):
    rr(d, (9, 9, 55, 60), 9, PEACH)
    rr(d, (15, 16, 49, 54), 5, WHITE, None)
    rr(d, (21, 4, 43, 16), 5, LAV)
    line(d, [(21, 29), (43, 29)], LSKY, 4); line(d, [(21, 38), (43, 38)], LSKY, 4); line(d, [(21, 47), (34, 47)], LSKY, 4)

@icon
def open(d):
    rr(d, (5, 9, 59, 55), 9, LSKY)
    poly(d, [(9, 51), (25, 31), (35, 43), (43, 35), (55, 51)], MINT, None)
    ell(d, (39, 15, 50, 26), YELLOW, None)
    rr(d, (5, 9, 59, 55), 9, None)

@icon
def settings(d):
    c = (32, 32)
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        x, y = c[0] + 22 * math.cos(a), c[1] + 22 * math.sin(a)
        ell(d, (x - 7.5, y - 7.5, x + 7.5, y + 7.5), LAV, None)
    ell(d, (10, 10, 54, 54), LAV, None)
    ell(d, (22, 22, 42, 42), WHITE, None)
    ell(d, (27, 27, 37, 37), YELLOW, None)

@icon
def update(d):
    ell(d, (6, 6, 58, 58), MINT)
    line(d, [(32, 17), (32, 42)], WHITE, 6)
    line(d, [(21, 32), (32, 43), (43, 32)], WHITE, 6)
    sparkle(d, (51, 12), 8, YELLOW)

@icon
def move(d):
    ell(d, (6, 6, 58, 58), LSKY, None)
    line(d, [(32, 12), (32, 52)], SKY, 5); line(d, [(12, 32), (52, 32)], SKY, 5)
    for ang, tip in [(-90, (32, 8)), (90, (32, 56)), (180, (8, 32)), (0, (56, 32))]:
        arrowhead(d, tip, math.radians(ang), 12, SKY)

@icon
def pen(d):
    # 기울어진 연필
    def rot(pts, ang=-45, c=(32, 32)):
        a = math.radians(ang); out = []
        for x, y in pts:
            x, y = x - c[0], y - c[1]
            out.append((c[0] + x * math.cos(a) - y * math.sin(a), c[1] + x * math.sin(a) + y * math.cos(a)))
        return out
    poly(d, rot([(8, 25), (14, 25), (14, 39), (8, 39)]), PINK)
    poly(d, rot([(14, 25), (44, 25), (44, 39), (14, 39)]), YELLOW)
    poly(d, rot([(44, 25), (58, 32), (44, 39)]), CREAM)
    poly(d, rot([(53, 29.5), (58, 32), (53, 34.5)]), OUT, None)

@icon
def highlighter(d):
    d.rounded_rectangle(P(6, 44, 58, 56), radius=4 * K, fill=(255, 228, 110))
    def rot(pts, ang=-40, c=(32, 28)):
        a = math.radians(ang); o = []
        for x, y in pts:
            x, y = x - c[0], y - c[1]
            o.append((c[0] + x * math.cos(a) - y * math.sin(a), c[1] + x * math.sin(a) + y * math.cos(a)))
        return o
    poly(d, rot([(12, 20), (42, 20), (42, 36), (12, 36)]), MINT)
    poly(d, rot([(42, 22), (52, 24), (52, 32), (42, 34)]), YELLOW)

@icon
def rect(d):
    rr(d, (8, 12, 56, 52), 9, LCORAL, CORAL, 6)

@icon
def ellipse(d):
    ell(d, (6, 12, 58, 52), LSKY, SKY, 6)

@icon
def arrow(d):
    line(d, [(12, 52), (46, 18)], CORAL, 7)
    arrowhead(d, (52, 12), math.radians(-45), 20, CORAL)

@icon
def line_(d):
    line(d, [(12, 52), (52, 12)], LAV, 7)
    ell(d, (6, 46, 18, 58), WHITE, LAV, 4); ell(d, (46, 6, 58, 18), WHITE, LAV, 4)
ICONS["line"] = ICONS.pop("line_")

@icon
def text_(d):
    rr(d, (7, 7, 57, 57), 12, LSKY, None)
    text(d, (32, 34), "T", 40, SKY)
ICONS["text"] = ICONS.pop("text_")

@icon
def callout(d):
    poly(d, [(16, 44), (12, 58), (28, 46)], WHITE)
    rr(d, (5, 8, 59, 48), 14, MINT)
    poly(d, [(16, 46), (13, 55), (25, 46)], MINT, None)
    for x in (20, 32, 44): ell(d, (x - 4, 24, x + 4, 32), WHITE, None)

@icon
def number(d):
    ell(d, (6, 6, 58, 58), CORAL)
    text(d, (32, 34), "1", 32, WHITE)

@icon
def mosaic(d):
    cols = [[LSKY, SKY, LMINT], [MINT, LAV, PINK], [YELLOW, LCORAL, SKY]]
    for r in range(3):
        for c in range(3):
            x, y = 7 + c * 17, 7 + r * 17
            d.rounded_rectangle(P(x, y, x + 15, y + 15), radius=4 * K, fill=cols[r][c])

@icon
def crop(d):
    line(d, [(18, 6), (18, 46), (58, 46)], CORAL, 6.5)
    line(d, [(6, 18), (46, 18), (46, 58)], SKY, 6.5)

@icon
def eyedropper(d):
    def rot(pts, ang=45, c=(32, 32)):
        a = math.radians(ang); o = []
        for x, y in pts:
            x, y = x - c[0], y - c[1]
            o.append((c[0] + x * math.cos(a) - y * math.sin(a), c[1] + x * math.sin(a) + y * math.cos(a)))
        return o
    poly(d, rot([(28, 10), (36, 10), (36, 40), (32, 50), (28, 40)]), LSKY)
    poly(d, rot([(24, 4), (40, 4), (40, 14), (24, 14)]), LAV)
    # 떨어지는 물방울
    poly(d, [(14, 44), (19, 52), (14, 58), (9, 52)], PINK, None)
    ell(d, (8.5, 47, 19.5, 58), PINK, None)

@icon
def calibrate(d):
    rr(d, (4, 20, 60, 44), 5, YELLOW)
    for i, x in enumerate(range(12, 58, 7)):
        line(d, [(x, 20), (x, 28 if i % 2 else 33)], OUT, 3)
    sparkle(d, (52, 11), 8, SKY)

@icon
def dimension(d):
    line(d, [(8, 14), (8, 50)], SKY, 4); line(d, [(56, 14), (56, 50)], SKY, 4)
    line(d, [(15, 40), (49, 40)], SKY, 4.5)
    arrowhead(d, (11, 40), math.pi, 11, SKY); arrowhead(d, (53, 40), 0, 11, SKY)
    text(d, (32, 24), "m", 22, SKY)

@icon
def scalebar(d):
    xs = [6, 19, 32, 45, 58]
    for i in range(4):
        d.rectangle(P(xs[i], 34, xs[i + 1], 46), fill=MINT if i % 2 == 0 else WHITE)
    rr(d, (6, 34, 58, 46), 3, None, OUT, 3.5)
    text(d, (8, 22), "0", 14, OUT); text(d, (52, 22), "10", 14, OUT)

def _undo(d):
    c, r = (34, 34), 17
    d.arc(P(c[0] - r, c[1] - r, c[0] + r, c[1] + r), -90, 90, fill=SKY, width=int(7 * K))
    line(d, [(c[0], c[1] + r), (14, c[1] + r)], SKY, 7)
    line(d, [(c[0], c[1] - r), (20, c[1] - r)], SKY, 7)
    arrowhead(d, (8, c[1] - r), math.pi, 17, SKY)

@icon
def undo(d):
    _undo(d)

@icon
def redo(d):
    im = Image.new("RGBA", (S, S)); _undo(ImageDraw.Draw(im))
    return im.transpose(Image.FLIP_LEFT_RIGHT)

@icon
def fit(d):
    rr(d, (8, 8, 56, 56), 10, LMINT, None)
    for (x, y, sx, sy) in [(10, 10, 1, 1), (54, 10, -1, 1), (10, 54, 1, -1), (54, 54, -1, -1)]:
        line(d, [(x, y + sy * 12), (x, y), (x + sx * 12, y)], MINT, 6)

@icon
def copy(d):
    rr(d, (6, 4, 40, 44), 8, LMINT)
    rr(d, (22, 18, 58, 60), 8, WHITE)
    line(d, [(30, 32), (50, 32)], MINT, 4); line(d, [(30, 41), (50, 41)], MINT, 4); line(d, [(30, 50), (42, 50)], MINT, 4)

@icon
def save(d):
    rr(d, (6, 6, 58, 58), 10, SKY)
    rr(d, (17, 6, 45, 22), 3, WHITE, None)
    d.rectangle(P(36, 9, 41, 19), fill=SKY)
    rr(d, (14, 33, 50, 58), 5, CREAM, None)
    rr(d, (6, 6, 58, 58), 10, None)

@icon
def saveas(d):
    rr(d, (4, 8, 46, 52), 9, SKY)
    rr(d, (13, 8, 36, 21), 3, WHITE, None)
    rr(d, (11, 30, 39, 52), 4, CREAM, None)
    rr(d, (4, 8, 46, 52), 9, None)
    line(d, [(36, 58), (58, 36)], YELLOW, 8); line(d, [(36, 58), (58, 36)], OUT, 1.5)

@icon
def folder(d):
    poly(d, [(6, 16), (24, 16), (30, 22), (58, 22), (58, 52), (6, 52)], (255, 196, 70))
    rr(d, (6, 26, 58, 54), 7, YELLOW)

@icon
def palette(d):
    ell(d, (5, 8, 59, 56), PEACH)
    ell(d, (34, 36, 46, 48), WHITE, OUT, 3)
    for (x, y, c) in [(18, 22, CORAL), (30, 16, YELLOW), (43, 20, MINT), (16, 36, SKY), (26, 44, LAV)]:
        ell(d, (x - 5, y - 5, x + 5, y + 5), c, None)

def render(name):
    im, d = new()
    r = ICONS[name](d)
    if isinstance(r, Image.Image): im = r
    return im.resize((128, 128), Image.LANCZOS)

if __name__ == "__main__":
    os.makedirs(OUT_DIR, exist_ok=True)
    for n in ICONS: render(n).save(os.path.join(OUT_DIR, n + ".png"))
    # 미리보기 시트
    names = list(ICONS)
    cols = 9; cell = 110
    sheet = Image.new("RGB", (cols * cell, ((len(names) + cols - 1) // cols) * cell), (250, 252, 255))
    sd = ImageDraw.Draw(sheet); f = ImageFont.truetype(FONT, 13)
    for i, n in enumerate(names):
        x, y = (i % cols) * cell, (i // cols) * cell
        ic = render(n).resize((64, 64), Image.LANCZOS); sheet.paste(ic, (x + 23, y + 12), ic)
        sd.text((x + cell // 2, y + 92), n, font=f, fill=(90, 100, 120), anchor="mm")
    sheet.save(os.path.join(OUT_DIR, "..", "icon_preview.png"))
    print(len(names), "icons")
