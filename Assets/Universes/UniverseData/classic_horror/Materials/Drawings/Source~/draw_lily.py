"""Draws Lily's six crayon drawings (CH_StoryBooks.Lily) as textures for the Drawing item.

Each is what a seven-year-old would draw of the page's caption, in wax crayon on cheap paper: wobbly
strokes laid down in several passes, scribbled fills, and paper grain showing through. The last one is
drawn in lake mud. Deterministic (seeded), so a rebuild gives the same pictures.

Usage: python3 -I draw_lily.py <out_dir>     writes drawing_1.png .. drawing_6.png (512 x 384)
"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 512, 384
RED, BLUE, YELLOW, BLACK = (196, 48, 44), (48, 86, 176), (226, 182, 40), (40, 34, 36)
GREEN, BROWN, PINK, ORANGE = (62, 136, 64), (120, 78, 44), (222, 128, 150), (224, 120, 40)
MUD = (92, 72, 50)


class Sheet:
    def __init__(self, seed, muddy=False):
        self.rng = np.random.default_rng(seed)
        paper = np.full((H, W, 3), (232, 224, 204) if not muddy else (214, 204, 182), np.float32)
        paper += self.rng.normal(0, 4, (H, W, 1))
        # Damp: a tide mark rising from the bottom edge, and foxing.
        yy, xx = np.mgrid[0:H, 0:W]
        tide = H * (0.82 if not muddy else 0.55) + 10 * np.sin(xx / 37.0) + 6 * np.sin(xx / 13.0 + 1)
        wet = (yy > tide)
        paper[wet] *= 0.9
        edge = np.abs(yy - tide) < 2.2
        paper[edge] *= 0.8
        for _ in range(14):
            cx, cy, r = self.rng.uniform(0, W), self.rng.uniform(0, H), self.rng.uniform(3, 11)
            spot = ((xx - cx) ** 2 + (yy - cy) ** 2) < r * r
            paper[spot] *= 0.93
        self.paper = np.clip(paper, 0, 255)
        self.ink = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        self.draw = ImageDraw.Draw(self.ink)
        # Wax only catches the paper's high points: a grain mask breaks every stroke up.
        grain = self.rng.random((H, W))
        self.grain = Image.fromarray((np.clip(grain * 1.6 - 0.15, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))

    def wobble(self, points, amount=2.2):
        out = []
        for x, y in points:
            out.append((x + self.rng.normal(0, amount), y + self.rng.normal(0, amount)))
        return out

    def stroke(self, points, colour, width=5, passes=2):
        """A crayon line: a few passes over the same path, each a little off, never quite closing."""
        dense = []
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            n = max(2, int(math.hypot(x1 - x0, y1 - y0) / 6))
            for i in range(n):
                t = i / n
                dense.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
        dense.append(points[-1])
        for _ in range(passes):
            path = self.wobble(dense, 1.4)
            alpha = int(self.rng.uniform(170, 235))
            self.draw.line(path, fill=colour + (alpha,), width=int(width + self.rng.integers(-1, 2)), joint="curve")

    def scribble(self, box, colour, density=9, width=4):
        """A child's fill: zig-zag hatching across the shape, overshooting the edges a little."""
        x0, y0, x1, y1 = box
        y = y0
        points = []
        while y < y1:
            points.append((x0 + self.rng.uniform(-4, 6), y))
            points.append((x1 + self.rng.uniform(-6, 4), y + density * 0.5))
            y += density
        self.stroke(points, colour, width, passes=1)

    def circle(self, cx, cy, r, colour, width=5, filled=False):
        pts = [(cx + r * math.cos(a), cy + r * math.sin(a)) for a in np.linspace(0, 2 * math.pi * 1.08, 26)]
        if filled:
            for k in range(int(r // 4)):
                rr = r - k * 4
                self.stroke([(cx + rr * math.cos(a), cy + rr * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 18)], colour, 4, 1)
        self.stroke(pts, colour, width)

    def person(self, x, foot, height, colour, dress=None, hat=False, arms_up=False, hair=None):
        head = height * 0.2
        neck = foot - height + head * 2
        self.circle(x, foot - height + head, head, PINK if colour != MUD else MUD, 4)
        if hair:
            self.stroke([(x - head, foot - height + head * 0.6), (x - head * 1.2, foot - height + head * 2.4)], hair, 4)
            self.stroke([(x + head, foot - height + head * 0.6), (x + head * 1.2, foot - height + head * 2.4)], hair, 4)
        if hat:
            self.stroke([(x - head * 1.6, foot - height + head * 0.4), (x + head * 1.6, foot - height + head * 0.4)], colour, 6)
            self.scribble((x - head, foot - height - head * 0.9, x + head, foot - height + head * 0.3), colour, 5, 4)
        hip = foot - height * 0.42
        if dress:
            self.stroke([(x, neck), (x - height * 0.22, hip + height * 0.12), (x + height * 0.22, hip + height * 0.12), (x, neck)], dress, 5)
            self.scribble((x - height * 0.14, neck + height * 0.1, x + height * 0.14, hip + height * 0.1), dress, 7, 4)
        else:
            self.stroke([(x, neck), (x, hip)], colour, 5)
        self.stroke([(x, hip), (x - height * 0.13, foot)], colour, 5)
        self.stroke([(x, hip), (x + height * 0.13, foot)], colour, 5)
        arm = neck + height * 0.1
        lift = -height * 0.25 if arms_up else height * 0.12
        self.stroke([(x - height * 0.26, arm + lift), (x, arm), (x + height * 0.26, arm + lift)], colour, 5)

    def house(self, x, ground, w, h, wall=RED, roof=BROWN):
        self.stroke([(x, ground), (x, ground - h), (x + w, ground - h), (x + w, ground), (x, ground)], wall, 6)
        self.stroke([(x - 12, ground - h), (x + w / 2, ground - h - w * 0.55), (x + w + 12, ground - h)], roof, 6)
        self.scribble((x + w * 0.15, ground - h - w * 0.4, x + w * 0.85, ground - h - 6), roof, 10, 4)
        self.stroke([(x + w * 0.4, ground), (x + w * 0.4, ground - h * 0.45), (x + w * 0.6, ground - h * 0.45), (x + w * 0.6, ground)], BROWN, 5)
        self.stroke([(x + w * 0.12, ground - h * 0.75), (x + w * 0.3, ground - h * 0.75), (x + w * 0.3, ground - h * 0.55), (x + w * 0.12, ground - h * 0.55), (x + w * 0.12, ground - h * 0.75)], BLUE, 4)

    def chapel(self, x, ground, w, h, colour=BLACK, window=False):
        roof = min(w * 0.32, 60)
        self.stroke([(x, ground), (x, ground - h), (x + w, ground - h), (x + w, ground)], colour, 6)
        tower = x + w * 0.5
        self.stroke([(x - 8, ground - h), (tower, ground - h - roof), (x + w + 8, ground - h)], colour, 6)
        self.stroke([(tower, ground - h - roof), (tower, ground - h - roof - 38)], colour, 5)
        self.stroke([(tower - 12, ground - h - roof - 26), (tower + 12, ground - h - roof - 26)], colour, 5)
        self.stroke([(tower - 16, ground), (tower - 16, ground - h * 0.45), (tower, ground - h * 0.58), (tower + 16, ground - h * 0.45), (tower + 16, ground)], BROWN, 5)
        if window:
            self.stroke([(x + w - 30, ground - h * 0.62), (x + w - 8, ground - h * 0.62), (x + w - 8, ground - h * 0.4), (x + w - 30, ground - h * 0.4), (x + w - 30, ground - h * 0.62)], YELLOW, 5)

    def bell(self, cx, top, size, colour=YELLOW):
        self.stroke([(cx - size * 0.3, top + size * 0.2), (cx - size * 0.45, top + size), (cx + size * 0.45, top + size), (cx + size * 0.3, top + size * 0.2), (cx - size * 0.3, top + size * 0.2)], colour, 6)
        self.scribble((cx - size * 0.32, top + size * 0.3, cx + size * 0.32, top + size * 0.9), colour, 8, 5)
        self.circle(cx, top + size * 1.08, size * 0.1, BLACK, 4, filled=True)

    def water(self, top, colour=BLUE, rows=3):
        for r in range(rows):
            y = top + r * 18
            self.stroke([(x, y + 7 * math.sin(x / 22.0 + r)) for x in range(-10, W + 20, 16)], colour, 5, passes=1)

    def boat(self, x, line, w, colour=BROWN):
        self.stroke([(x, line - 20), (x + 16, line + 8), (x + w - 16, line + 8), (x + w, line - 20), (x, line - 20)], colour, 6)
        self.scribble((x + 14, line - 16, x + w - 14, line + 4), colour, 7, 4)

    def smear(self, x, drift):
        """A wet finger dragged down the sheet: a faint wide streak of mud."""
        path = self.wobble([(x, 20 + k * 34) for k in range(11)], 3)
        path = [(px + drift * i / 10, py) for i, (px, py) in enumerate(path)]
        self.draw.line(path, fill=MUD + (34,), width=18, joint="curve")

    def save(self, path):
        ink = np.array(self.ink).astype(np.float32)
        mask = np.array(self.grain).astype(np.float32)[..., None] / 255.0
        alpha = ink[..., 3:4] / 255.0 * (0.45 + 0.55 * mask)
        out = self.paper * (1 - alpha) + ink[..., :3] * alpha
        Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(path)


def drawing_1(s):  # Our house: me, Papa, Aunt Margaret and the big bell
    s.stroke([(0, 330), (W, 336)], GREEN, 7)
    s.house(40, 330, 150, 120)
    s.person(250, 330, 150, BLACK, hat=False)                 # Papa, tallest, all black
    s.stroke([(236, 214), (264, 214)], BLACK, 4)              # his white collar is a gap; give him the black coat
    s.person(320, 330, 128, BLACK, dress=BLUE, hair=BROWN)    # Aunt Margaret
    s.person(385, 330, 84, BLACK, dress=RED, hair=YELLOW)     # me
    s.bell(455, 150, 70)
    s.circle(470, 50, 28, YELLOW, 5)                          # the sun


def drawing_2(s):  # Mr Hale's boat, and me ringing his little bell
    s.water(300)
    s.boat(110, 300, 260)
    s.person(170, 290, 110, BLACK, hat=True)                  # Mr Hale
    s.person(300, 290, 76, BLACK, dress=RED, hair=YELLOW, arms_up=True)
    s.bell(330, 168, 34)
    for k in range(3):                                        # ding lines
        s.stroke([(362 + k * 10, 170 - k * 8), (378 + k * 12, 160 - k * 10)], ORANGE, 3, 1)
    s.person(450, 330, 140, BLACK)                            # Papa watching from the shore, cross
    s.stroke([(436, 205), (446, 210)], BLACK, 3)
    s.stroke([(454, 210), (464, 205)], BLACK, 3)
    s.circle(60, 50, 26, YELLOW, 5)


def drawing_3(s):  # The men in hats came about the water; Aunt Margaret hides the big key
    s.stroke([(0, 330), (W, 330)], GREEN, 7)
    s.person(80, 330, 140, BLACK, hat=True)
    s.person(160, 330, 146, BLACK, hat=True)
    s.stroke([(196, 240), (226, 236)], BLACK, 4)              # a paper in his hand
    s.scribble((222, 222, 256, 250), (238, 238, 232), 6, 3)
    s.person(300, 330, 150, BLACK, arms_up=True)              # Papa shouting
    for k in range(3):
        s.stroke([(318 + k * 8, 182 - k * 10), (336 + k * 10, 172 - k * 12)], RED, 3, 1)
    s.person(420, 330, 128, BLACK, dress=BLUE, hair=BROWN)    # Aunt Margaret, crying
    for k in range(2):
        s.stroke([(412 + k * 16, 222), (410 + k * 16, 236)], BLUE, 3, 1)
    s.stroke([(440, 280), (476, 280)], YELLOW, 6)             # the big key, going in her apron
    s.circle(484, 280, 9, YELLOW, 5)
    s.stroke([(446, 280), (446, 290)], YELLOW, 4)


def drawing_4(s):  # Choir practice: everyone sings, the water coming
    s.chapel(110, 296, 290, 150)
    for k, x in enumerate(range(150, 380, 38)):
        s.person(x, 280, 60, BLACK, dress=[RED, BLUE, GREEN, PINK, ORANGE, BROWN][k % 6])
    for k in range(4):                                        # notes
        nx, ny = 150 + k * 66, 112 - (k % 2) * 16
        s.circle(nx, ny, 7, BLACK, 4, filled=True)
        s.stroke([(nx + 6, ny), (nx + 6, ny - 26), (nx + 16, ny - 20)], BLACK, 3, 1)
    s.water(312, BLUE, 4)


def drawing_5(s):  # The little window: Miss Ruth shows me the way to the ferry
    s.chapel(30, 320, 200, 150, window=True)
    s.person(212, 226, 58, BLACK, dress=RED, hair=YELLOW)     # me, climbing out of the little window
    s.person(290, 320, 128, BLACK, dress=GREEN, hair=BROWN, arms_up=True)   # Miss Ruth outside, waving me on
    s.stroke([(320, 300), (360, 300), (396, 292)], RED, 5)    # arrow to the ferry
    s.stroke([(378, 282), (396, 292), (380, 304)], RED, 5)
    s.stroke([(400, 320), (500, 320)], BROWN, 7)              # jetty
    for px in range(406, 500, 24):
        s.stroke([(px, 320), (px, 350)], BROWN, 5)
    s.boat(410, 296, 90)
    s.circle(450, 60, 22, (240, 236, 220), 5)                 # the moon
    s.scribble((260, 0, W, 30), (60, 60, 110), 12, 4)         # night


def drawing_6(s):  # The steps, in mud: no boat, the water up, the music box left for Papa
    for k in range(5):
        y = 220 + k * 26
        s.stroke([(300 + k * 22, y), (W + 10, y)], MUD, 7)
        s.stroke([(300 + k * 22, y), (300 + k * 22, y + 26)], MUD, 6)
    s.person(330, 210, 70, MUD, dress=MUD)
    s.stroke([(270, 256), (316, 256), (316, 228), (270, 228), (270, 256)], MUD, 6)   # the music box on the step
    s.stroke([(274, 228), (286, 212), (320, 212), (316, 228)], MUD, 5)
    for r in range(5):
        y = 120 + r * 30
        s.stroke([(x, y + 8 * math.sin(x / 18.0 + r)) for x in range(-10, 290 - r * 10, 14)], MUD, 5, passes=1)
    s.bell(110, 40, 50, MUD)
    # Smears where a wet hand dragged across it.
    for _ in range(2):
        x = s.rng.uniform(40, 460)
        s.smear(x, s.rng.uniform(-30, 30))


DRAWINGS = [drawing_1, drawing_2, drawing_3, drawing_4, drawing_5, drawing_6]


def main():
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    for index, draw in enumerate(DRAWINGS):
        sheet = Sheet(seed=1962 + index, muddy=index == len(DRAWINGS) - 1)
        draw(sheet)
        sheet.save(out / f"drawing_{index + 1}.png")
        print(f"drawing_{index + 1}.png")


if __name__ == "__main__":
    main()
