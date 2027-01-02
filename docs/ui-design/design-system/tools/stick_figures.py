#!/usr/bin/env python3
"""Draws the stick figures of the movements, skills and families (components/figure-pictogram.md).

One skeleton and one drawing of each piece of equipment, posed for every symbol. Writes the reference
sprite and the copy the app serves. A limb that cannot reach what it has to touch stops the run.

    python3 docs/ui-design/design-system/tools/stick_figures.py
"""

import json
import math
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
SPRITES = [
    ROOT / "docs/ui-design/design-system/assets/figure-pictograms.svg",
    ROOT / "src/Chalker.Web/FigurePictograms/figure-pictograms.svg",
]

# The skeleton, on the 48 by 48 grid. A limb seen at an angle may be shorter, never longer.
TORSO, UPPER_ARM, FOREARM, THIGH, SHIN = 10.5, 6.5, 6.5, 8.8, 8.8
NECK, HEAD = 4.8, 3.2
FLOOR = 44.0  # where a foot or a hand stands; the ground line is just under it

errors = []
current = ""


def fmt(v):
    return f"{round(v, 1):g}"


def pt(p):
    return f"{fmt(p[0])} {fmt(p[1])}"


def polar(p, angle, length):
    """The point at `length` from p; angles in degrees, 0 up, 90 forward (right)."""
    a = math.radians(angle)
    return (p[0] + length * math.sin(a), p[1] - length * math.cos(a))


def reach(root, target, first, second, bend):
    """The middle joint and the end of a two-bone limb. bend +1 turns the joint clockwise."""
    dx, dy = target[0] - root[0], target[1] - root[1]
    distance = math.hypot(dx, dy)
    if distance > first + second + 0.5:
        errors.append(f"{current}: cannot reach {pt(target)} from {pt(root)} ({distance:.1f})")
    d = max(min(distance, first + second), abs(first - second) + 0.01)
    base = math.degrees(math.atan2(dx, -dy))
    cos = (first * first + d * d - second * second) / (2 * first * d)
    joint = polar(root, base + bend * math.degrees(math.acos(max(-1, min(1, cos)))), first)
    end = polar(joint, math.degrees(math.atan2(target[0] - joint[0], -(target[1] - joint[1]))), second)
    return joint, end


class Figure:
    def __init__(self):
        self.back = []  # ground and equipment behind the athlete
        self.body = []
        self.front = []  # what the athlete holds, and the marks

    def svg(self):
        return "".join(self.back + self.body + self.front)

    # The skeleton

    def path(self, cls, d, part=None, layer=None):
        attr = f' data-part="{part}"' if part else ""
        (self.body if layer is None else layer).append(f'<path class="{cls}" d="{d}"{attr}/>')

    def limb(self, part, *points):
        lengths = {"neck": [NECK - HEAD + 0.4], "torso": [TORSO], "girdle": [TORSO],
                   "arm": [UPPER_ARM, FOREARM], "leg": [THIGH, SHIN]}[part]
        for a, b, longest in zip(points, points[1:], lengths):
            if math.dist(a, b) > longest + 0.05:
                errors.append(f"{current}: a {part} of {math.dist(a, b):.1f}, over {longest}")
        self.path("lp-limb", "M" + "L".join(pt(p) for p in points), part)

    def head(self, shoulder, angle):
        """The neck reaches the head, so that it never floats."""
        p = polar(shoulder, angle, NECK)
        self.limb("neck", shoulder, polar(shoulder, angle, NECK - HEAD + 0.4))
        self.body.append(f'<circle class="lp-solid" cx="{fmt(p[0])}" cy="{fmt(p[1])}" r="{HEAD}" data-part="head"/>')

    def tilt_head(self, shoulder, angle):
        """Moves the head out of the way of arms held overhead."""
        self.body = [e for e in self.body if 'data-part="head"' not in e and 'data-part="neck"' not in e]
        self.head(shoulder, angle)

    def trunk(self, hip, angle, head=None, shoulder=None):
        """Torso and head, from the hip and the torso's angle (or an explicit, foreshortened shoulder)."""
        s = shoulder or polar(hip, angle, TORSO)
        self.limb("torso", s, hip)
        self.head(s, angle if head is None else head)
        return s

    def arm(self, shoulder, hand, bend=1):
        elbow, end = reach(shoulder, hand, UPPER_ARM, FOREARM, bend)
        self.limb("arm", shoulder, elbow, end)
        return end

    def leg(self, hip, foot, bend=-1, toe=0):
        knee, end = reach(hip, foot, THIGH, SHIN, bend)
        self.limb("leg", hip, knee, end)
        if toe:
            self.path("lp-limb", f"M{pt(end)}h{fmt(toe)}")
        return end

    # Equipment: one drawing of each

    def ground(self):
        self.path("lp-ground", "M2 45.5H46", layer=self.back)

    def wall(self, x):
        self.path("lp-prop", f"M{fmt(x)} 2V45", layer=self.back)

    def box(self, x, top, width=14):
        self.path("lp-prop", f"M{fmt(x)} 45V{fmt(top)}H{fmt(x + width)}V45", layer=self.back)

    def pole(self, x, top, bottom=45):
        self.path("lp-prop", f"M{fmt(x)} {fmt(top)}V{fmt(bottom)}", layer=self.back)

    def circle(self, cls, p, r, layer=None):
        (self.front if layer is None else layer).append(
            f'<circle class="{cls}" cx="{fmt(p[0])}" cy="{fmt(p[1])}" r="{fmt(r)}"/>')

    def bar(self, p):
        """A pull-up or dip bar, seen from its end."""
        self.circle("lp-bar", p, 2.4, self.back)

    def ring(self, p, top=1):
        self.pole(p[0], top, p[1] - 3)
        self.circle("lp-bar", p, 3)

    def barbell(self, p, r=4.5):
        self.circle("lp-bar", p, r)
        self.circle("lp-solid", p, 1.3)

    def start(self, p):
        """Where the bar starts."""
        self.circle("lp-start", p, 4.2, self.back)
        self.circle("lp-start-hub", p, 1.1, self.back)

    def dumbbell(self, p, upright=False):
        x, y = p
        if upright:
            self.path("lp-bar", f"M{fmt(x)} {fmt(y - 2.6)}V{fmt(y + 2.6)}", layer=self.front)
            ends = [(x - 2.1, y - 4, 4.2, 1.8), (x - 2.1, y + 2.2, 4.2, 1.8)]
        else:
            self.path("lp-bar", f"M{fmt(x - 2.6)} {fmt(y)}H{fmt(x + 2.6)}", layer=self.front)
            ends = [(x - 4, y - 2.1, 1.8, 4.2), (x + 2.2, y - 2.1, 1.8, 4.2)]
        for ex, ey, w, h in ends:
            self.front.append(f'<rect class="lp-solid" x="{fmt(ex)}" y="{fmt(ey)}" width="{w}" height="{h}" rx="0.6"/>')

    def kettlebell(self, p, angle=180):
        """p is the hand on the handle; the bell hangs towards `angle`."""
        bell = polar(p, angle, 3.6)
        self.circle("lp-bar", polar(p, angle, 1.2), 1.7)
        self.circle("lp-solid", bell, 2.5)

    def load(self, kind, p, **options):
        {"db": self.dumbbell, "kb": self.kettlebell, "bb": self.barbell}[kind](p, **options)

    def plate(self, p):
        """A bumper plate held on its own, its hole showing."""
        self.circle("lp-bar", p, 4.5)
        self.circle("lp-bar", p, 1.1)

    def ball(self, p):
        self.circle("lp-bar", p, 3.6)

    # Marks

    def arrow(self, a, b):
        heading = math.degrees(math.atan2(b[0] - a[0], -(b[1] - a[1])))
        left, right = polar(b, heading + 137, 3.8), polar(b, heading - 137, 3.8)
        self.path("lp-arrow", f"M{pt(a)}L{pt(b)}M{pt(left)}L{pt(b)}L{pt(right)}", layer=self.front)

    def swing_arrow(self, y=41):
        self.path("lp-arrow", f"M29 {y}Q35 {y + 5} 42 {y}M38 {y}H42V{y + 4}", layer=self.front)

    def circle_arrow(self):
        self.path("lp-arrow", "M41 34a6 6 0 1 1-2-9M35.6 23.6L39.2 25L37.8 28.6", layer=self.front)

    def turns(self, n):
        for i in range(n):
            self.circle("lp-solid", (42, 8 + 5 * i), 1.5)


FIGURES = {}


def figure(*names):
    def register(draw):
        for name in names:
            add(name, draw)
        return draw
    return register


def add(name, draw, *args, **kwargs):
    global current
    current = name
    if name in FIGURES:
        errors.append(f"{name}: drawn twice")
    f = Figure()
    draw(f, *args, **kwargs)
    FIGURES[name] = f.svg()


# ---------------------------------------------------------------- shared poses

def stand(f, x=23, hands=((None, 1),), ground=True, feet=None, hip_y=FLOOR - THIGH - SHIN, angle=0):
    """Upright on both feet (drawn as one in side view). Returns the shoulder and the hands."""
    if ground:
        f.ground()
    hip = (x, hip_y)
    f.leg(hip, feet or (x, FLOOR), toe=3)
    s = f.trunk(hip, angle)
    ends = []
    for target, bend in hands:
        ends.append(f.arm(s, target or (s[0] + 0.5, s[1] + UPPER_ARM + FOREARM - 0.2), bend))
    return s, ends


def squat(f, hip=(17.5, 37.5), angle=30, foot=(23, FLOOR), head=None):
    f.ground()
    f.leg(hip, foot, toe=3.5)
    return f.trunk(hip, angle, head)


def dip_position(f, hip=(19, 34), angle=55, foot=(21, FLOOR)):
    """The quarter squat of a jerk, a push press or a power receive."""
    return squat(f, hip, angle, foot)


def hinge(f, hip=(15.5, 31.5), angle=68, foot=(22, FLOOR)):
    f.ground()
    f.leg(hip, foot, toe=3.5)
    return f.trunk(hip, angle)


# Front-rack and back positions, relative to the shoulder
def hanging(f, s, kind=None, forward=4.8):
    end = f.arm(s, (s[0] + forward, s[1] + 12.9 - abs(forward) * 0.3), 1)
    if kind:
        f.load(kind, end)


def rack(f, s, kind="bb"):
    p = (s[0] + 4, s[1] + 0.3)
    f.arm(s, p, 1) if kind != "bb" else f.limb("arm", s, (s[0] + 6, s[1] + 2.2), p)
    f.load(kind, p)


def overhead(f, s, kind="bb", dx=-2.0, arrow=False, head=48):
    f.tilt_head(s, head)
    p = (s[0] + dx, s[1] - UPPER_ARM - FOREARM + 0.3)
    end = f.arm(s, p, 1)
    f.load(kind, end, **({"angle": 150} if kind == "kb" else {}))
    if arrow:
        f.arrow((36, 22), (36, 6))
    return end


# ---------------------------------------------------------------- squats

@figure("back-squat")
def _(f):
    s = squat(f, angle=38)
    p = (s[0] - 2.6, s[1] + 1)
    f.limb("arm", s, (s[0] - 0.5, s[1] + 6), p)
    f.barbell(p)


@figure("front-squat")
def _(f):
    rack(f, squat(f, angle=22))


@figure("db-front-squat")
def _(f):
    """The front squat, with the dumbbells on the shoulders."""
    rack(f, squat(f, angle=22), "db")


@figure("overhead-squat")
def _(f):
    s = squat(f, angle=28, head=55)
    overhead(f, s)


@figure("thruster")
def _(f):
    rack(f, squat(f, angle=22))
    f.arrow((37, 30), (37, 8))


def air(f):
    s = squat(f, angle=35)
    f.arm(s, (s[0] + 12.8, s[1] + 0.5), 1)


add("air-squat", air)


# ---------------------------------------------------------------- hinges

def pull(f, s, at, kind="bb"):
    end = f.arm(s, at, 1)
    f.load(kind, end)
    return end


@figure("deadlift")
def _(f):
    s = hinge(f, angle=62, hip=(15, 31.5))
    pull(f, s, (s[0] + 0.5, s[1] + 12.8))


@figure("sumo-deadlift")
def _(f):
    """Seen from the front."""
    f.ground()
    hip, s = (24, 31), (24, 20.5)
    f.limb("leg", hip, (16.3, 35), (15.5, 43.5))
    f.limb("leg", hip, (31.7, 35), (32.5, 43.5))
    f.path("lp-limb", "M15.5 43.5h-4M32.5 43.5h4")
    f.trunk(hip, 0, shoulder=s)
    f.limb("girdle", (20, 21), (28, 21))
    f.path("lp-bar", "M3 39.5H45", layer=f.front)
    for x in (2.5, 41.9):
        f.front.append(f'<rect class="lp-solid" x="{x}" y="34" width="3.6" height="11" rx="1.2"/>')
    f.limb("arm", (20, 21), (20.5, 27.2), (21, 33.5))
    f.limb("arm", (28, 21), (27.5, 27.2), (27, 33.5))
    f.path("lp-limb", "M21 33.5V38.5M27 33.5V38.5")


@figure("romanian-deadlift")
def _(f):
    s = hinge(f, hip=(17, 27.6), angle=80, foot=(22, FLOOR))
    pull(f, s, (s[0] - 0.5, s[1] + 12.6))


@figure("hip-thrust")
def _(f):
    f.ground()
    f.box(4, 37, 10)
    hip, s = (24, 34.8), (13.5, 34.8)
    f.leg(hip, (34, FLOOR), -1, toe=3.5)
    f.trunk(hip, -90, head=-78, shoulder=s)
    f.arm(s, (24.5, 33), -1)
    f.barbell((24.5, 30.5))


@figure("glute-bridge")
def _(f):
    f.ground()
    s = (13, 42.5)
    hip = polar(s, 58, TORSO)
    f.leg(hip, (30, FLOOR), toe=3.5)
    f.trunk(hip, -122, head=-90, shoulder=s)
    f.arm(s, (25, 43.5), -1)


# ---------------------------------------------------------------- presses

def lying(f, bench=35, incline=False):
    """On a bench: returns the shoulder."""
    f.ground()
    if incline:
        hip = (25, 36)
        s = polar(hip, -55, TORSO)
        f.path("lp-prop", f"M{fmt(s[0] - 5)} {fmt(s[1] - 1)}L25 38.5H30M14 35V45M27 38.5V45", layer=f.back)
    else:
        hip, s = (26, 32), (15.5, 32)
        f.path("lp-prop", f"M6 {bench}H28M9 {bench}V45M24 {bench}V45", layer=f.back)
    f.leg(hip, (36, FLOOR), toe=3.5)
    f.trunk(hip, -55 if incline else -90, head=-55 if incline else -78, shoulder=s)
    return s


@figure("bench-press")
def _(f):
    s = lying(f)
    end = f.arm(s, (s[0] + 1, s[1] - 12.5), 1)
    f.barbell(end)
    f.arrow((33, 22), (33, 8))


@figure("db-bench-press")
def _(f):
    s = lying(f)
    end = f.arm(s, (s[0] + 1, s[1] - 12.5), 1)
    f.dumbbell(end)
    f.arrow((33, 22), (33, 8))


@figure("incline-bench-press")
def _(f):
    s = lying(f, incline=True)
    end = f.arm(s, (s[0] + 2, s[1] - 12.5), 1)
    f.barbell(end)


@figure("db-pullover")
def _(f):
    s = lying(f)
    end = f.arm(s, (s[0] - 11, s[1] - 5.5), 1)
    f.dumbbell(end, upright=True)
    f.arrow((9, 20), (17, 14))


def standing_press(kind, arrow):
    def draw(f):
        s, _ = stand(f, hands=())
        overhead(f, s, kind, arrow=arrow)
    return draw


def half_press(kind):
    """The load on its way up, at head height."""
    def draw(f):
        s, _ = stand(f, hands=())
        end = f.arm(s, (s[0] + 5, s[1] - 5), 1)
        f.load(kind, end, **({"angle": 0} if kind == "kb" else {}))
        f.arrow((36, 18), (36, 4))
    return draw


add("strict-press", standing_press("bb", True))
add("db-strict-press", standing_press("db", True))
add("kb-strict-press", standing_press("kb", True))
add("kb-bottom-up-press", half_press("kb"))


@figure("push-press")
def _(f):
    s = squat(f, hip=(20, 29), angle=4, foot=(22, FLOOR))
    rack(f, s)
    f.arrow((36, 24), (36, 7))


@figure("push-jerk")
def _(f):
    s = squat(f, hip=(19, 32), angle=15, foot=(22, FLOOR))
    overhead(f, s)


def split_jerk(f, mark=False, x=0):
    f.ground()
    hip = (22 + x, 30)
    f.leg(hip, (32 + x, FLOOR), -1, toe=3.5)
    f.leg(hip, (10 + x, FLOOR - 0.5), -1)
    f.path("lp-limb", f"M{fmt(10 + x)} 43.5l2.5 1.3")
    s = f.trunk(hip, 3)
    overhead(f, s)


add("split-jerk", split_jerk)


# ---------------------------------------------------------------- cleans and snatches

def extension(f, arrow=True):
    """Full extension, up on the toes, the bar at the hips on its way up: muscle clean."""
    f.ground()
    hip = (22, 25.5)
    f.leg(hip, (20, 42.5), toe=0)
    f.path("lp-limb", "M20 42.5l2.6 2")
    s = f.trunk(hip, -8)
    end = f.arm(s, (27, 20), 1)
    f.barbell(end)
    if arrow:
        f.arrow((38, 20), (38, 5))


def power(f, grip, kind="bb"):
    """Received high, in a quarter squat."""
    s = dip_position(f, hip=(17, 33), angle=32, foot=(22, FLOOR))
    if grip == "rack":
        rack(f, s, kind)
    else:
        overhead(f, s)


def marked(draw, start_y, *args):
    def drawn(f):
        draw(f, *args)
        f.start((41, start_y))
        f.arrow((41, start_y - 7), (41, start_y - 17))
    return drawn


def deep(f, grip):
    s = squat(f, hip=(14.5, 37.5), angle=25, foot=(20, FLOOR), head=50 if grip == "over" else None)
    if grip == "rack":
        rack(f, s)
    else:
        overhead(f, s)


@figure("clean")
def _(f):
    """The pull, the bar at the knees: every clean starts like this."""
    f.ground()
    hip = (15, 32)
    f.leg(hip, (21, FLOOR), toe=3.5)
    s = f.trunk(hip, 52)
    end = f.arm(s, (s[0] + 2, s[1] + 12.5), 1)
    f.barbell(end)
    f.arrow((37, 30), (37, 12))


@figure("muscle-clean")
def _(f):
    extension(f)


add("squat-clean", marked(deep, 39.5, "rack"))
add("power-clean", marked(power, 39.5, "rack"))
add("hang-power-clean", marked(power, 29, "rack"))
add("hang-clean", marked(deep, 29, "rack"))


@figure("db-power-clean")
def _(f):
    """The power clean, with the dumbbells on the shoulders."""
    power(f, "rack", "db")
    f.arrow((41, 34), (41, 16))


@figure("db-hang-power-clean")
def _(f):
    """The same from the hang: a shorter way up."""
    power(f, "rack", "db")
    f.arrow((41, 26), (41, 14))


@figure("clean-and-jerk")
def _(f):
    split_jerk(f, x=-3)
    f.start((41, 39.5))
    f.arrow((41, 32), (41, 16))


add("snatch", marked(deep, 39.5, "over"))
add("power-snatch", marked(power, 39.5, "over"))
add("hang-power-snatch", marked(power, 29, "over"))


@figure("sots-press")
def _(f):
    """A press from the bottom of the squat."""
    s = squat(f, hip=(17.5, 37.5), angle=15, foot=(23, FLOOR))
    end = f.arm(s, (s[0] + 2, s[1] - 9), 1)
    f.barbell(end)
    f.arrow((35, 22), (35, 6))


@figure("clean-pull")
def _(f):
    """The pull of the clean, the bar just above the knees, the hips coming forward."""
    f.ground()
    hip = (16, 30.5)
    f.leg(hip, (22, FLOOR), toe=3.5)
    s = f.trunk(hip, 42)
    end = f.arm(s, (s[0] + 1.5, s[1] + 12.6), 1)
    f.barbell(end)
    f.arrow((37, 30), (37, 10))


@figure("snatch-pull")
def _(f):
    """The same with the wide snatch grip: the hands out in front, the bar high on the thighs."""
    f.ground()
    hip = (16, 30.5)
    f.leg(hip, (22, FLOOR), toe=3.5)
    s = f.trunk(hip, 42)
    end = f.arm(s, (s[0] + 4, s[1] + 11.6), 1)
    f.barbell(end)
    f.arrow((37, 30), (37, 10))


@figure("snatch-balance")
def _(f):
    """Dropping under the bar into the overhead squat."""
    deep(f, "over")
    f.arrow((38, 8), (38, 26))


@figure("jerk-dip-squat")
def _(f):
    """The dip of the jerk, the bar on the shoulders, the trunk upright."""
    rack(f, dip_position(f, hip=(19, 34), angle=15, foot=(21, FLOOR)))
    f.arrow((37, 12), (37, 30))


@figure("close-grip-bench-press")
def _(f):
    s = lying(f)
    end = f.arm(s, (s[0] + 1, s[1] - 7.5), -1)
    f.barbell(end)
    f.arrow((33, 8), (33, 22))


@figure("pin-press")
def _(f):
    """The bar resting on the pins low in the press, then pushed up."""
    s = lying(f)
    end = f.arm(s, (s[0] + 1, s[1] - 7), 1)
    f.path("lp-prop", f"M{fmt(end[0] - 5)} {fmt(end[1] + 4.5)}H{fmt(end[0] + 5)}M{fmt(end[0] - 5)} {fmt(end[1] + 4.5)}V{fmt(end[1] + 9)}M{fmt(end[0] + 5)} {fmt(end[1] + 4.5)}V{fmt(end[1] + 9)}", layer=f.back)
    f.barbell(end)
    f.arrow((33, 22), (33, 8))


@figure("db-overhead-triceps-extension")
def _(f):
    """The elbows up, the dumbbell lowered behind the head."""
    s, _ = stand(f, hands=())
    f.tilt_head(s, 40)
    elbow = (s[0] + 0.5, s[1] - UPPER_ARM + 0.1)
    hand = (s[0] - 3.5, s[1] - 3)
    f.limb("arm", s, elbow, hand)
    f.dumbbell(hand, upright=True)
    f.arrow((36, 22), (36, 8))


@figure("nordic-hamstring-curl")
def _(f):
    """Kneeling, the feet held, the body falling forward in one line."""
    f.ground()
    knee, foot = (14, 44), (5.2, 44)
    hip = polar(knee, 70, THIGH)
    f.limb("leg", hip, knee, foot)
    f.path("lp-prop", "M3 41.5V45M3 41.5H8", layer=f.back)
    s = f.trunk(hip, 70, head=70)
    f.arm(s, (s[0] + 5, FLOOR), 1)
    f.arrow((22, 28), (36, 33))


# ---------------------------------------------------------------- rows, curls and accessories

def bent_row(kind, support=False):
    def draw(f):
        s = hinge(f, hip=(15, 29), angle=78, foot=(15, FLOOR))
        if support:
            f.box(30, 35, 11)
            f.arm(s, (32, 35), -1)
        end = f.arm(s, (s[0] - 2, s[1] + 8), 1)
        f.load(kind, end)
        f.arrow((8, 40), (8, 28))
    return draw


add("barbell-row", bent_row("bb"))
add("db-row", bent_row("db", support=True))
add("kb-row", bent_row("kb", support=True))


@figure("plate-row")
def _(f):
    """The bent-over row, a plate held by its rim in both hands."""
    s = hinge(f, hip=(15, 29), angle=78, foot=(15, FLOOR))
    end = f.arm(s, (s[0] - 2, s[1] + 8), 1)
    f.plate(end)
    f.arrow((8, 40), (8, 28))


@figure("pendlay-row")
def _(f):
    """The barbell row with the back flat, each rep from the floor."""
    s = hinge(f, hip=(14, 29.5), angle=88, foot=(15, FLOOR))
    f.start((s[0], 40.5))
    end = f.arm(s, (s[0] - 2, s[1] + 7), 1)
    f.barbell(end)
    f.arrow((8, 40), (8, 28))


@figure("snatch-grip-bent-over-row")
def _(f):
    """The barbell row with the wide snatch grip: the elbows out to the sides, the arm seen shorter, the bar to the chest."""
    s = hinge(f, hip=(15, 29), angle=78, foot=(15, FLOOR))
    end = (s[0] + 1.5, s[1] + 6.5)
    f.limb("arm", s, (s[0] - 3, s[1] + 2.8), end)
    f.barbell(end)
    f.arrow((8, 40), (8, 28))


@figure("db-snatch")
def _(f):
    """One dumbbell from the floor to overhead in one move: the pull, one arm down, the arrow all the way up."""
    s = hinge(f, hip=(15, 34), angle=48, foot=(20, FLOOR))
    end = f.arm(s, (s[0] + 5.8, 38.3), 1)
    f.dumbbell(end)
    f.arrow((37, 34), (37, 6))


@figure("bicep-curl")
def _(f):
    s, _ = stand(f, hands=())
    elbow = polar(s, 178, UPPER_ARM)
    hand = polar(elbow, 55, FOREARM)
    f.limb("arm", s, elbow, hand)
    f.dumbbell(hand)
    f.arrow((34, 26), (34, 14))


def wrist(up):
    def draw(f):
        """Seated, forearm resting on the thigh."""
        f.ground()
        hip = (15, 34)
        f.box(8, 36, 11)
        f.leg(hip, (25, FLOOR), toe=3.5)
        s = f.trunk(hip, 22)
        hand = f.arm(s, (27, 31.5), 1)
        f.dumbbell(hand, upright=False)
        if up:
            f.arrow((36, 33), (36, 22))
        else:
            f.arrow((36, 22), (36, 33))
    return draw


add("wrist-curl", wrist(True))
add("reverse-wrist-curl", wrist(False))


@figure("overhead-shrug")
def _(f):
    s, _ = stand(f, hands=())
    overhead(f, s)
    f.path("lp-arrow", "M13 18V11M10.8 13.4L13 11L15.2 13.4M33 18V11M30.8 13.4L33 11L35.2 13.4", layer=f.front)


@figure("db-prone-overhead-raise")
def _(f):
    """Lying face down, arms reaching past the head."""
    f.ground()
    hip = (21, 42)
    f.leg(hip, (4, 43), -1)
    s = f.trunk(hip, 82, head=68)
    end = f.arm(s, polar(s, 62, 12.8), 1)
    f.dumbbell(end, upright=True)
    f.arrow((41, 38), (41, 25))


@figure("standing-calf-raise")
def _(f):
    f.ground()
    hip = (23, 24)
    f.leg(hip, (22, 41.5))
    f.path("lp-limb", "M22 41.5l3.2 3.2")
    s = f.trunk(hip, 0)
    f.arm(s, (s[0] + 0.5, s[1] + 12.8), 1)
    f.arrow((34, 36), (34, 22))


def goblet(kind):
    def draw(f):
        s = squat(f, angle=18)
        p = (s[0] + 5.5, s[1] + 3)
        f.arm(s, p, 1)
        f.load(kind, p, **({"upright": True} if kind == "db" else {"angle": 180}))
    return draw


add("db-goblet-squat", goblet("db"))
add("kb-goblet-squat", goblet("kb"))


@figure("db-cyclist-goblet-squat")
def _(f):
    """The goblet squat with the heels raised: knees far forward, torso upright."""
    f.ground()
    f.path("lp-prop", "M17.5 45L24 41.5V45", layer=f.back)
    hip = (17.5, 36.5)
    foot = f.leg(hip, (23, 41))
    f.path("lp-limb", f"M{pt(foot)}l3.6 3")
    s = f.trunk(hip, 7)
    p = (s[0] + 5.5, s[1] + 3)
    f.arm(s, p, 1)
    f.load("db", p, upright=True)


def split_squat(f):
    """Back foot raised on the box."""
    f.ground()
    f.box(3, 36, 10)
    hip = (22, 34.5)
    f.leg(hip, (31, FLOOR), toe=3.5)
    f.leg(hip, (9, 35), -1)
    s = f.trunk(hip, 8)
    end = f.arm(s, (s[0] + 0.5, s[1] + 12.8), 1)
    f.dumbbell(end)


add("db-bulgarian-split-squat", split_squat)


@figure("db-single-leg-romanian-deadlift")
def _(f):
    f.ground()
    hip = (22, 28)
    f.leg(hip, (24, FLOOR), toe=3.5)
    f.leg(hip, (5, 25), -1)
    s = f.trunk(hip, 85, head=85)
    end = f.arm(s, (s[0], s[1] + 12.8), 1)
    f.dumbbell(end)


@figure("db-step-down")
def _(f):
    f.ground()
    f.box(8, 34, 16)
    hip = (18, 22.5)
    f.leg(hip, (21, 34), toe=3)
    f.leg(hip, (27, 37.5), toe=3)
    s = f.trunk(hip, 12)
    end = f.arm(s, (s[0] + 0.5, s[1] + 12.8), 1)
    f.dumbbell(end)
    f.arrow((37, 26), (37, 40))


# ---------------------------------------------------------------- cardio

@figure("run", "family-cardio")
def _(f):
    f.ground()
    hip = (21, 27)
    f.leg(hip, (31, 40), toe=3)
    f.leg(hip, (8, 36), -1)
    s = f.trunk(hip, 15)
    f.arm(s, (s[0] + 8, s[1] + 2), 1)
    f.arm(s, (s[0] - 8, s[1] + 5), 1)
    f.path("lp-arrow", "M36 16h8M38 21h7", layer=f.front)


@figure("ski-erg")
def _(f):
    s = squat(f, hip=(16, 31.5), angle=40, foot=(20, FLOOR))
    f.pole(40, 2)
    f.path("lp-prop", "M34 45H46M40 3H36", layer=f.back)
    end = f.arm(s, (s[0] + 5, s[1] + 9), 1)
    f.path("lp-prop", f"M36 3L{pt(end)}", layer=f.back)
    f.circle("lp-solid", end, 1.4)


@figure("bike-erg")
def _(f):
    f.ground()
    hip = (15.5, 25)
    f.circle("lp-prop", (34, 38), 5, f.back)
    f.path("lp-prop", "M15 25L20 45M15 25H12M22 38L34 38L31 19M20 45H34", layer=f.back)
    f.circle("lp-solid", (22, 36), 1.3)
    f.leg(hip, (23, 40), toe=2.5)
    f.leg(hip, (21, 32), toe=2.5)
    s = f.trunk(hip, 52)
    f.arm(s, (31, 19), 1)
    f.path("lp-bar", "M28.5 19H34", layer=f.front)


@figure("echo-bike")
def _(f):
    f.ground()
    hip = (15, 26.5)
    f.circle("lp-prop", (34, 36), 8, f.back)
    f.path("lp-prop", "M34 28V44M26 36H42M28.5 30.5L39.5 41.5M39.5 30.5L28.5 41.5", layer=f.back)
    f.path("lp-prop", "M15 27L19 45M15 27H12M19 45H34", layer=f.back)
    # the moving handle that serves as handlebar, with its grip
    f.path("lp-bar", "M34 36L28 17", layer=f.back)
    f.path("lp-bar", "M25.5 17H31", layer=f.front)
    f.leg(hip, (23, 42), toe=2.5)
    f.leg(hip, (21, 34), toe=2.5)
    s = f.trunk(hip, 25)
    f.arm(s, (28, 17), 1)


@figure("row-erg")
def _(f):
    f.ground()
    hip = (15, 34)
    f.path("lp-prop", "M3 38H43M6 38V45M43 45V32", layer=f.back)
    f.circle("lp-prop", (41, 30), 5, f.back)
    f.leg(hip, (32, 36), -1)
    s = f.trunk(hip, -18, head=0)
    end = f.arm(s, (s[0] + 6, s[1] + 6), 1)
    f.path("lp-prop", f"M{pt(end)}L37 30", layer=f.back)
    f.circle("lp-solid", end, 1.4)


def rope_jump(turns, label=True):
    def draw(f):
        f.ground()
        hip = (23, 24)
        f.leg(hip, (22, 40.5))
        f.path("lp-limb", "M22 40.5l2.6 1.8")
        s = f.trunk(hip, 0)
        end = f.arm(s, (s[0] + 5, s[1] + 9), 1)
        f.path("lp-prop", f"M{pt(end)}C46 34 34 46 22 44C8 42 3 24 8 14C12 5 20 1 27 3", layer=f.back)
        f.turns(turns)
    return draw


add("single-under", rope_jump(1))
add("double-under", rope_jump(2))
add("triple-under", rope_jump(3))
add("family-rope", rope_jump(0))
add("jump-without-rope", rope_jump(0))


# ---------------------------------------------------------------- hanging from a bar

def hang(f, bar=(26, 3.5), legs="down", box=False):
    """Arms straight under the bar."""
    f.bar(bar)
    s = (bar[0] - 1, bar[1] + 12.95)
    hip = (s[0] - 0.5, s[1] + TORSO)
    f.trunk(hip, 3, head=-22, shoulder=s)
    f.arm(s, bar, 1)
    if legs == "down":
        f.leg(hip, (hip[0] - 0.5, hip[1] + 17.4))
    return s, hip


def chin_over(f, bar, legs, chest=False):
    """Pulled up: chin over the bar, or the bar at the chest."""
    f.bar(bar)
    if chest:
        s = (bar[0] - 4.2, bar[1] - 2.5)
        angle, head, elbow_bend = -14, -8, 1
    else:
        s = (bar[0] - 4.4, bar[1] + 0.4)
        angle, head, elbow_bend = 4, 9, 1
    hip = polar(s, 180 + angle, TORSO)
    f.trunk(hip, angle, head=head, shoulder=s)
    f.arm(s, bar, elbow_bend)
    legs(f, hip)
    return hip


def straight_down(f, hip):
    f.leg(hip, (hip[0] - 1, min(hip[1] + 17.4, 45)))


def tucked(f, hip):
    f.leg(hip, (hip[0] - 4, hip[1] + 13.5))


def over_box(single):
    """At the top the legs are straight and the feet are off the box; single leg: the other one held out."""
    def legs(f, hip):
        foot = (hip[0] - 0.5, hip[1] + THIGH + SHIN - 0.05)
        f.ground()
        f.box(hip[0] - 8, foot[1] + 3.5, 16)
        f.leg(hip, foot)
        if single:
            f.leg(hip, polar(hip, 100, THIGH + SHIN))
    return legs


def arched(f, hip):
    f.leg(hip, (hip[0] - 14, hip[1] + 8), -1)


@figure("dead-hang")
def _(f):
    f.ground()
    hang(f)


def strict(f, marks=None):
    chin_over(f, (29, 13), straight_down)
    if marks:
        marks(f)


add("pull-up", strict)
add("strict-pull-up", strict)
add("false-grip-ring-pull-up", strict)


@figure("chin-over-bar-hold", "negative-pull-up")
def _(f):
    chin_over(f, (29, 13), tucked)
    f.path("lp-arrow", "M39 22v8M43 22v8", layer=f.front)


@figure("kipping-pull-up")
def _(f):
    chin_over(f, (29, 13), arched)
    f.swing_arrow()


@figure("butterfly-pull-up")
def _(f):
    chin_over(f, (29, 13), arched)
    f.circle_arrow()


@figure("chest-to-bar-pull-up")
def _(f):
    chin_over(f, (31, 16), straight_down, chest=True)


@figure("box-pull-up")
def _(f):
    chin_over(f, (28, 8), over_box(False))


@figure("single-leg-box-pull-up")
def _(f):
    chin_over(f, (26, 8), over_box(True))


@figure("jumping-pull-up")
def _(f):
    """A low bar, chin over it, feet still on the floor and knees bent from the jump."""
    f.ground()
    chin_over(f, (27, 23), lambda f, hip: f.leg(hip, (hip[0] - 1, FLOOR), -1))
    f.arrow((40, 40), (40, 27))


@figure("box-chest-to-bar-pull-up")
def _(f):
    chin_over(f, (30, 13), over_box(False), chest=True)


@figure("single-leg-box-chest-to-bar-pull-up")
def _(f):
    chin_over(f, (28, 13), over_box(True), chest=True)


@figure("scap-pull-up")
def _(f):
    f.ground()
    f.bar((26, 3.5))
    s = (24, 15.2)
    hip = (23.5, 25.7)
    f.trunk(hip, 3, head=-22, shoulder=s)
    f.arm(s, (26, 3.5), 1)
    f.leg(hip, (23, 43))
    f.arrow((35, 22), (35, 13))


def above_bar(f, bar, legs, hips_forward=0.0):
    """Support on a bar: arms straight, the bar at the hips."""
    f.bar(bar)
    s = (bar[0] + 1.5, bar[1] - 12.3)
    hip = (s[0] - 3 + hips_forward, s[1] + 10)
    f.trunk(hip, 16, head=10, shoulder=s)
    f.arm(s, bar, 1)
    legs(f, hip)


def bar_muscle(f, marks=None):
    above_bar(f, (27, 24), straight_down)
    if marks:
        marks(f)


add("muscle-up", bar_muscle)
add("bar-muscle-up", bar_muscle)


@figure("kipping-muscle-up")
def _(f):
    above_bar(f, (27, 24), arched)
    f.swing_arrow(42)


@figure("box-muscle-up")
def _(f):
    above_bar(f, (26, 22), over_box(False))


@figure("single-leg-box-muscle-up")
def _(f):
    above_bar(f, (24, 22), over_box(True))


def on_rings(f, legs, arrow):
    ring = (27, 27)
    f.ring(ring)
    s = (28.5, 14.7)
    hip = (25.5, 24.7)
    f.trunk(hip, 16, head=12, shoulder=s)
    f.arm(s, ring, 1)
    legs(f, hip)
    if arrow:
        f.arrow((42, 24), (42, 8))


@figure("ring-muscle-up", "toe-assisted-ring-muscle-up")
def _(f):
    on_rings(f, arched, True)


@figure("strict-ring-muscle-up")
def _(f):
    on_rings(f, straight_down, True)


@figure("ring-support-hold")
def _(f):
    f.ground()
    on_rings(f, straight_down, False)


def dip_bottom(f, grip):
    hip = (19, 29)
    s = polar(hip, 25, TORSO)
    f.trunk(hip, 25, head=20, shoulder=s)
    f.arm(s, grip, 1)
    f.leg(hip, (10, 40), -1)


@figure("bar-dip", "negative-bar-dip")
def _(f):
    f.ground()
    f.pole(27, 28)
    f.bar((27, 25))
    dip_bottom(f, (27, 25))


@figure("ring-dip", "negative-ring-dip")
def _(f):
    f.ground()
    f.ring((27, 25))
    dip_bottom(f, (27, 25))


@figure("box-dip")
def _(f):
    """Hands on the box behind, heels on the floor."""
    f.ground()
    f.box(6, 32, 12)
    hip = (21.5, 36)
    s = polar(hip, -3, TORSO)
    f.trunk(hip, -3, head=8, shoulder=s)
    f.arm(s, (17.5, 32), 1)
    f.leg(hip, (37, FLOOR), -1)


@figure("ring-row")
def _(f):
    f.ground()
    ring = (23.5, 22.5)
    f.ring(ring)
    foot = (42, FLOOR)
    hip = polar(foot, -66, 17.4)
    f.leg(hip, foot, -1)
    s = f.trunk(hip, -66, head=-55)
    f.arm(s, ring, -1)


def toes(f, marks=None):
    bar = (29, 6)
    f.bar(bar)
    s = polar(bar, 225, UPPER_ARM + FOREARM)
    hip = polar(s, 140, TORSO)
    f.trunk(hip, -40, shoulder=s)
    f.arm(s, bar, 1)
    to_bar = math.degrees(math.atan2(bar[0] - hip[0], hip[1] - bar[1]))
    f.leg(hip, polar(hip, to_bar, THIGH + SHIN), -1)
    if marks:
        marks(f)


add("toes-to-bar", toes)


def knee_up(f):
    s, hip = hang(f, legs=None)
    f.leg(hip, (hip[0] + 6, hip[1] + 7), -1)


@figure("hanging-knee-raise")
def _(f):
    f.ground()
    knee_up(f)
    f.arrow((39, 38), (39, 27))


@figure("box-knee-raise")
def _(f):
    """Seated on the edge of the box, hands on it, knees pulled in."""
    f.ground()
    f.box(5, 34, 15)
    hip = (19, 32.5)
    s = polar(hip, -22, TORSO)
    f.trunk(hip, -22, head=0, shoulder=s)
    f.arm(s, (11, 34), 1)
    f.leg(hip, (32, 32), -1)
    f.arrow((39, 34), (39, 22))


def rope(f, legs):
    f.path("lp-prop", "M30 1V47", layer=f.back)
    s = (22, 18)
    hip = (20, 28.3)
    f.trunk(hip, 11, head=-15, shoulder=s)
    f.arm(s, (30, 9), 1)
    f.arm(s, (30, 17), 1)
    legs(f, hip)


@figure("rope-climb")
def _(f):
    rope(f, lambda f, hip: f.leg(hip, (30, 39), -1))
    f.path("lp-limb", "M30 39l3 1.5")


@figure("legless-rope-climb")
def _(f):
    rope(f, lambda f, hip: f.leg(hip, (18, 45), -1))
    f.arrow((40, 24), (40, 8))


# ---------------------------------------------------------------- on the hands

def plank_on_hands(f, hand=(33, FLOOR), angle=68, knees=False):
    """Straight arms, body in one line. Returns the hip and the shoulder."""
    f.ground()
    s = (hand[0], hand[1] - 12.9)
    hip = polar(s, 180 + angle, TORSO)
    f.trunk(hip, angle, shoulder=s)
    f.arm(s, hand, 1)
    if knees:
        knee = (hip[0] - 6.8, FLOOR - 0.5)
        f.limb("leg", hip, knee, (knee[0] - 7, FLOOR - 5))
    else:
        f.leg(hip, polar(hip, 180 + angle, 17.5), -1)
    return hip, s


def push_up(f, knees=False):
    """The bottom, chest close to the floor."""
    f.ground()
    hand = (31, FLOOR)
    s = (31, 37.5)
    hip = polar(s, -96, TORSO)
    f.trunk(hip, 84, head=72, shoulder=s)
    f.arm(s, hand, 1)
    if knees:
        knee = (hip[0] - 7.2, FLOOR - 0.5)
        f.limb("leg", hip, knee, (knee[0] - 6, FLOOR - 6))
    else:
        f.leg(hip, (hip[0] - 17.3, FLOOR - 1), -1)


add("push-up", push_up)
add("knee-push-up", push_up, knees=True)


@figure("offset-push-up")
def _(f):
    """The bottom of the push-up, one hand raised on a plate."""
    push_up(f)
    f.path("lp-bar", "M33.5 43.6H41.5", layer=f.back)
    f.arm((31, 37.5), (37.5, 41.8), -1)


@figure("scap-push-up")
def _(f):
    plank_on_hands(f, angle=66)
    f.path("lp-arrow", "M42 22v10M39.8 24.4L42 22L44.2 24.4M39.8 29.6L42 32L44.2 29.6", layer=f.front)


@figure("plank")
def _(f):
    f.ground()
    s = (32, 36.5)
    hip = polar(s, -97, TORSO)
    f.trunk(hip, 83, shoulder=s)
    f.limb("arm", s, (32, 43), (38.4, 44))
    f.leg(hip, (hip[0] - 16.5, FLOOR - 0.5), -1)


@figure("side-plank")
def _(f):
    f.ground()
    s = (32, 33)
    hip = polar(s, -112, TORSO)
    f.trunk(hip, 68, shoulder=s)
    f.limb("arm", s, (32, 39.5), (32, 43.8))
    f.path("lp-limb", "M32 43.8h5")
    f.arm(s, (32, 20.2), 1)
    f.leg(hip, polar(hip, -114, 17.5), -1)


@figure("hollow-hold")
def _(f):
    f.ground()
    hip = (23, 42.5)
    s = polar(hip, -68, TORSO)
    f.trunk(hip, -68, head=-45, shoulder=s)
    f.arm(s, polar(s, -70, 12.9), 1)
    f.leg(hip, polar(hip, 72, 17.5), -1)


@figure("arch-hold")
def _(f):
    f.ground()
    hip = (23, 43)
    s = polar(hip, 70, TORSO)
    f.trunk(hip, 70, head=45, shoulder=s)
    f.arm(s, polar(s, 66, 12.9), 1)
    f.leg(hip, polar(hip, -72, 17.5), 1)


@figure("dead-bug")
def _(f):
    f.ground()
    hip, s = (26, 42), (15.5, 42)
    f.trunk(hip, -90, head=-80, shoulder=s)
    f.arm(s, (15.5, 29.2), 1)
    f.arm(s, (3, 39), 1)
    f.limb("leg", hip, (28, 33.45), (36.8, 33.45))
    f.leg(hip, (43, 38), -1)


@figure("l-sit", "family-core")
def _(f):
    f.ground()
    f.path("lp-prop", "M13 37H22M14.5 37V45M20.5 37V45", layer=f.back)
    s = (18, 24.2)
    hip = (18.5, 34.6)
    f.trunk(hip, -3, head=5, shoulder=s)
    f.arm(s, (17.5, 37), 1)
    f.leg(hip, (36, 34.6), -1)


def pike(f, hip_from_feet):
    """The bottom: head to the floor ahead of the hands, forearms upright, elbows back."""
    s = (31, 37.5)
    hip, foot = hip_from_feet(s)
    f.trunk(hip, math.degrees(math.atan2(s[0] - hip[0], hip[1] - s[1])), head=128, shoulder=s)
    f.arm(s, (28.5, FLOOR), 1)
    f.leg(hip, foot, -1)


@figure("pike-push-up")
def _(f):
    f.ground()
    pike(f, lambda s: (polar(s, -35, TORSO), (16, 43)))


@figure("box-pike-push-up", "box-pike-walk")
def _(f):
    f.ground()
    f.box(3, 30, 13)
    pike(f, lambda s: (polar(s, -20, TORSO), (10.5, 30)))


def inverted(f, hand=(31, FLOOR), shoulder=(30.5, 31.2), head=215, bend=-1):
    """Hands on the floor, shoulders over them. Returns the shoulder and the hip."""
    hip = (shoulder[0] + 0.3, shoulder[1] - TORSO)
    f.trunk(hip, 180, head=head, shoulder=shoulder)
    f.arm(shoulder, hand, bend)
    return hip


def up_the_wall(hip, wall):
    """Where the feet of straight legs meet the wall, above the hips."""
    reach_x = wall - hip[0]
    return (wall, hip[1] - math.sqrt(max((THIGH + SHIN) ** 2 - reach_x ** 2, 0)))


def against_wall(f, wall=42, x=31):
    f.wall(wall)
    f.ground()
    hip = inverted(f, hand=(x, FLOOR), shoulder=(x, 31.2), head=222)
    f.leg(hip, up_the_wall(hip, wall), 1)
    return hip


def handstand_hold(f):
    against_wall(f)


add("handstand-hold", handstand_hold)
add("handstand-shoulder-tap", handstand_hold)
add("wall-handstand-hold", handstand_hold)


def bottom_handstand(f, wall=39, x=30, hand_y=FLOOR, kip=False):
    """Head to the floor, elbows bent."""
    f.wall(wall)
    s = (x - 3, hand_y - 6)
    hip = (s[0] + 2, s[1] - 10.3)
    f.trunk(hip, 169, head=145, shoulder=s)
    f.arm(s, (x + 3, hand_y), 1)
    if kip:
        knee = polar(hip, 260, THIGH)  # tucked to the chest
        f.limb("leg", hip, knee, polar(knee, 50, SHIN))
    else:
        f.leg(hip, up_the_wall(hip, wall), 1)


def hspu(f):
    f.ground()
    bottom_handstand(f)


add("handstand-push-up", hspu)
add("strict-handstand-push-up", hspu)
add("negative-handstand-push-up", hspu)


@figure("kipping-handstand-push-up")
def _(f):
    f.ground()
    bottom_handstand(f, kip=True)
    f.arrow((11, 24), (11, 8))


@figure("deficit-handstand-push-up")
def _(f):
    """Hands on blocks, the head lower than them."""
    f.ground()
    f.wall(39)
    for x in (16, 33):
        f.front.append(f'<rect class="lp-solid" x="{x - 3}" y="39" width="6" height="6" rx="0.8"/>')
    s = (25, 36)
    hip = (27, 25.7)
    f.trunk(hip, 169, head=178, shoulder=s)
    f.arm(s, (33, 39), 1)
    f.leg(hip, up_the_wall(hip, 39), 1)


@figure("freestanding-handstand", "handstand-scissor-balance")
def _(f):
    f.ground()
    hip = inverted(f, hand=(24, FLOOR), shoulder=(24, 31.2), head=220)
    f.leg(hip, (24, 3.2), 1)


@figure("handstand-walk")
def _(f):
    """Looking where it goes: the other way round from the handstand holds."""
    f.ground()
    hip = inverted(f, hand=(25.5, FLOOR), shoulder=(23, 32), head=135, bend=1)
    f.arm((23, 32), (16.5, FLOOR - 2), 1)
    f.leg(hip, (29, 6), -1)
    f.leg(hip, (18, 6), -1)
    f.arrow((33, 36), (44, 36))


@figure("wall-walk")
def _(f):
    """Walking the feet up the wall, hands coming closer."""
    f.ground()
    f.wall(42)
    s = (23, 32)
    hip = polar(s, 48, TORSO)
    f.trunk(hip, -132, head=235, shoulder=s)
    f.arm(s, (21, FLOOR), -1)
    f.leg(hip, up_the_wall(hip, 42), -1)
    f.arrow((15, 24), (27, 10))


@figure("half-wall-walk")
def _(f):
    """The feet only part of the way up, the body still far from the wall."""
    f.ground()
    f.wall(42)
    s = (15, 32.5)
    hip = polar(s, 68, TORSO)
    f.trunk(hip, -112, head=250, shoulder=s)
    f.arm(s, (14, FLOOR), -1)
    f.leg(hip, (41, 21), -1)
    f.arrow((20, 17), (31, 9))


# ---------------------------------------------------------------- burpees and jumps

def burpee_bottom(f):
    f.ground()
    s = (33, 39)
    hip = polar(s, -92, TORSO)
    f.trunk(hip, 88, head=78, shoulder=s)
    f.arm(s, (32, FLOOR), 1)
    f.leg(hip, (hip[0] - 17.4, FLOOR - 0.5), -1)


@figure("burpee")
def _(f):
    burpee_bottom(f)
    f.arrow((24, 32), (24, 12))


@figure("burpee-broad-jump")
def _(f):
    burpee_bottom(f)
    f.path("lp-arrow", "M14 26Q28 6 42 24M36.5 22.5L42 24L43 18.5", layer=f.front)


@figure("burpee-over-the-bar")
def _(f):
    burpee_bottom(f)
    f.barbell((43, 39.5))
    f.path("lp-arrow", "M22 27Q34 8 43 28M38.5 25.5L43 28L45.5 23.5", layer=f.front)


@figure("box-jump")
def _(f):
    f.ground()
    f.box(27, 30, 17)
    hip = (20, 22)
    f.leg(hip, (31, 27), -1, toe=3)
    s = f.trunk(hip, 28)
    f.arm(s, (s[0] + 11, s[1] - 2), 1)
    f.arrow((6, 36), (12, 18))


@figure("box-jump-over")
def _(f):
    f.ground()
    f.box(15, 33, 18)
    hip = (22, 17.5)
    f.leg(hip, (27, 29), -1, toe=3)
    s = f.trunk(hip, 25)
    f.arm(s, (s[0] + 10, s[1] + 4), 1)
    f.path("lp-arrow", "M4 26Q24 -6 43 26M37.5 23L43 26L44.5 20", layer=f.front)


def step_up(kind=None):
    def draw(f):
        f.ground()
        f.box(25, 33, 18)
        hip = (20, 27)
        f.leg(hip, (29, 33), -1, toe=3)
        f.leg(hip, (15, FLOOR), -1, toe=3)
        s = f.trunk(hip, 14)
        hanging(f, s, kind, -7 if kind else 0.5)
        f.arrow((43, 26), (43, 10))
    return draw


add("box-step-up", step_up())
add("db-box-step-up", step_up("db"))
add("kb-box-step-up", step_up("kb"))


@figure("box-pistol-squat")
def _(f):
    f.ground()
    f.box(5, 37, 13)
    hip = (15, 35.5)
    f.leg(hip, (23, FLOOR), toe=3)
    f.leg(hip, (32, 32), -1)
    s = f.trunk(hip, 30)
    f.arm(s, (s[0] + 12.8, s[1]), 1)


@figure("pistol-squat", "family-legs", "assisted-pistol-squat")
def _(f):
    f.ground()
    hip = (17, 39)
    f.leg(hip, (21, FLOOR), toe=3)
    f.leg(hip, (34, 38), -1)
    s = f.trunk(hip, 35)
    f.arm(s, (s[0] + 12.8, s[1] - 1), 1)


@figure("cossack-squat")
def _(f):
    """Seen from the front: deep over one foot, the other leg straight out."""
    f.ground()
    hip = (18, 37)
    f.limb("leg", hip, (10, 35.5), (12, FLOOR))
    f.leg(hip, (34.5, FLOOR - 0.5), 1)
    s = (20, 27)
    f.trunk(hip, 10, shoulder=s)
    f.arm(s, (29, 31), 1)


@figure("wall-sit")
def _(f):
    f.ground()
    f.wall(10)
    hip = (13, 35.2)
    f.leg(hip, (21.8, FLOOR), toe=3.5)
    s = f.trunk(hip, 0)
    f.arm(s, (s[0] + 4, s[1] + 10), 1)


# ---------------------------------------------------------------- lunges

def lunge(kind=None, hold="hang", step=None):
    """Front knee over the foot, back knee close to the floor. step: arrow of a walking, front or back lunge."""
    def draw(f):
        f.ground()
        hip = (21, 33)
        f.leg(hip, (30, FLOOR), toe=3.5)
        f.limb("leg", hip, (16.5, 40.6), (8, 43))
        f.path("lp-limb", "M8 43l-1.5 2")
        s = f.trunk(hip, 3)
        if hold == "hang":
            hanging(f, s, kind, -5 if kind else 0.5)
        elif hold == "rack":
            rack(f, s, kind)
        else:
            overhead(f, s, kind)
        if step == "walk":
            f.arrow((34, 30), (45, 30))
        elif step == "front":
            f.arrow((34, 38), (44, 38))
        elif step == "back":
            f.arrow((14, 30), (3, 30))
    return draw


add("walking-lunge", lunge(step="walk"))
add("front-lunge", lunge(step="front"))
add("back-lunge", lunge(step="back"))
for prefix, kind in (("db", "db"), ("kb", "kb")):
    add(f"{prefix}-walking-lunge", lunge(kind, step="walk"))
    add(f"{prefix}-front-lunge", lunge(kind, step="front"))
    add(f"{prefix}-back-lunge", lunge(kind, step="back"))
add("front-rack-lunge", lunge("bb", "rack"))
add("db-front-rack-lunge", lunge("db", "rack"))
add("kb-front-rack-lunge", lunge("kb", "rack"))
add("overhead-lunge", lunge("bb", "overhead"))
add("db-overhead-lunge", lunge("db", "overhead"))
add("kb-overhead-lunge", lunge("kb", "overhead"))


# ---------------------------------------------------------------- carries, holds, swings

def carry(kind):
    def draw(f):
        f.ground()
        hip = (23, 28.2)
        f.leg(hip, (30, FLOOR), toe=3)
        f.leg(hip, (16, FLOOR - 1), -1, toe=3)
        s = f.trunk(hip, 0)
        hanging(f, s, kind, 6.5)
        f.arrow((34, 14), (45, 14))
    return draw


add("farmer-carry", carry("kb"))
add("kb-farmer-carry", carry("kb"))
add("db-farmer-carry", carry("db"))


@figure("front-rack-hold")
def _(f):
    s, _ = stand(f, hands=())
    rack(f, s)


@figure("overhead-hold")
def _(f):
    s, _ = stand(f, hands=())
    overhead(f, s)
    f.path("lp-arrow", "M36 20v10M40 20v10", layer=f.front)


@figure("russian-kettlebell-swing")
def _(f):
    s, _ = stand(f, x=19, hands=())
    end = f.arm(s, (s[0] + 12.8, s[1] + 0.5), 1)
    f.kettlebell(end, angle=90)
    f.swing_arrow(34)


@figure("american-kettlebell-swing")
def _(f):
    s, _ = stand(f, hands=())
    f.tilt_head(s, 48)
    end = f.arm(s, (s[0] - 1.5, s[1] - 12.7), 1)
    f.kettlebell(end, angle=0)
    f.path("lp-arrow", "M38 32Q45 20 37 8M36.5 12.5L37 8L41.5 9", layer=f.front)


@figure("devil-press")
def _(f):
    """The burpee on two dumbbells, before the swing overhead."""
    f.ground()
    s = (30, 34.5)
    hip = polar(s, -101, TORSO)
    f.trunk(hip, 79, head=68, shoulder=s)
    f.arm(s, (30, 41.5), 1)
    f.leg(hip, (hip[0] - 16, FLOOR - 0.5), -1)
    f.dumbbell((30, 42))
    f.path("lp-arrow", "M38 36Q45 22 34 8M33.5 12.8L34 8L38.8 8.6", layer=f.front)


@figure("wall-ball")
def _(f):
    s = squat(f, hip=(14.5, 37.5), angle=20, foot=(20, FLOOR))
    f.wall(43)
    f.path("lp-bar", "M40 6H46", layer=f.back)
    p = (s[0] + 7, s[1] - 1)
    f.arm(s, p, 1)
    f.ball((p[0] + 1.5, p[1] - 2))
    f.arrow((31, 16), (39, 8))


@figure("russian-twist")
def _(f):
    """Seated, leaning back, feet off the floor, hands from side to side."""
    f.ground()
    hip = (19, 42)
    s = polar(hip, -38, TORSO)
    f.trunk(hip, -38, head=-15, shoulder=s)
    f.arm(s, (23, 35), 1)
    f.leg(hip, (34, 38), -1)
    f.path("lp-arrow", "M22 27q6-4 12 0M31.5 23.5L34 27L30 28", layer=f.front)


@figure("inchworm")
def _(f):
    f.ground()
    hip = (18, 28)
    s = polar(hip, 135, TORSO)
    f.trunk(hip, 135, head=110, shoulder=s)
    f.arm(s, polar(s, 150, UPPER_ARM + FOREARM - 0.1), 1)
    f.leg(hip, (13, FLOOR), -1)
    f.arrow((34, 41), (45, 41))


@figure("band-pull-apart")
def _(f):
    """Seen from the front, arms out."""
    f.ground()
    hip = (24, 27)
    f.limb("leg", hip, (21.8, 35.4), (20, FLOOR))
    f.limb("leg", hip, (26.2, 35.4), (28, FLOOR))
    s = (24, 16.5)
    f.trunk(hip, 0, shoulder=s)
    f.limb("girdle", (20.5, 17), (27.5, 17))
    f.limb("arm", (20.5, 17), (14.5, 18.5), (8.5, 19.5))
    f.limb("arm", (27.5, 17), (33.5, 18.5), (39.5, 19.5))
    f.path("lp-prop", "M8.5 19.5Q24 24 39.5 19.5", layer=f.front)
    f.path("lp-arrow", "M11 27H3M5.5 24.6L3 27L5.5 29.4M37 27H45M42.5 24.6L45 27L42.5 29.4", layer=f.front)


@figure("pvc-pass-through")
def _(f):
    s, _ = stand(f, hands=())
    f.tilt_head(s, 48)
    end = f.arm(s, (s[0] - 1.5, s[1] - 12.7), 1)
    f.circle("lp-bar", end, 1.6)
    f.path("lp-arrow", "M36 22Q34 4 24 2M24 2Q12 4 11 20M8.6 16.6L11 20L13.8 17", layer=f.front)


@figure("wrist-circles")
def _(f):
    s, _ = stand(f, x=19, hands=())
    end = f.arm(s, (s[0] + 11, s[1] + 4), 1)
    f.path("lp-arrow", f"M{fmt(end[0] + 5)} {fmt(end[1])}a5 5 0 1 1-2.5-4.3M{fmt(end[0])} {fmt(end[1] - 6.5)}l2.7 2.1l-3 1.7", layer=f.front)


@figure("rest")
def _(f):
    """Sitting on the floor, leaning back on the hands."""
    f.ground()
    hip = (19, 42)
    s = polar(hip, -30, TORSO)
    f.trunk(hip, -30, head=-5, shoulder=s)
    f.arm(s, (8, FLOOR), 1)
    f.leg(hip, (34, FLOOR - 0.5), -1)
    f.path("lp-arrow", "M28 14h7l-7 8h7M38 6h5l-5 6h5", layer=f.front)


@figure("neutral")
def _(f):
    """A movement an athlete added."""
    stand(f, x=24)


# ---------------------------------------------------------------- families, seen from the front

def front(f, shoulders_y, hip_y, head=0):
    """Torso, head and shoulder line, facing the viewer. Returns the two shoulders."""
    s = (24, shoulders_y)
    f.trunk((24, hip_y), 0, head=head, shoulder=s)
    left, right = (20.5, shoulders_y + 0.5), (27.5, shoulders_y + 0.5)
    f.limb("girdle", left, right)
    return left, right


def hanging_legs(f, hip_y):
    for side in (-1, 1):
        f.limb("leg", (24, hip_y), (24 + side * 1.9, hip_y + 8.55), (24 + side * 2.5, hip_y + 17.2))


@figure("family-pulling")
def _(f):
    """Chin over the bar."""
    f.path("lp-bar", "M4 15H44", layer=f.back)
    left, right = front(f, 15.8, 26.3)
    f.arm(left, (14, 15), -1)
    f.arm(right, (34, 15), 1)
    hanging_legs(f, 26.3)


@figure("family-pushing")
def _(f):
    """Ring muscle-up: pushed up above the rings."""
    for x in (15.5, 32.5):
        f.ring((x, 25))
    left, right = front(f, 14.5, 25)
    f.arm(left, (15.5, 25), 1)
    f.arm(right, (32.5, 25), -1)
    hanging_legs(f, 25)
    f.arrow((43, 24), (43, 8))


@figure("family-inversion")
def _(f):
    """Handstand walk: one hand lifted."""
    f.ground()
    s, hip = (24, 32), (24, 21.5)
    f.trunk(hip, 0, head=180, shoulder=s)
    f.limb("girdle", (20.5, 31.5), (27.5, 31.5))
    f.arm((20.5, 31.5), (18, FLOOR), 1)
    f.arm((27.5, 31.5), (32, 40), -1)
    for side in (-1, 1):
        f.limb("leg", hip, (24 + side * 2.6, 13.1), (24 + side * 4.2, 4.6))


# ---------------------------------------------------------------- the rest of the Rx skills and their steps

@figure("strict-chest-to-bar-pull-up")
def _(f):
    chin_over(f, (31, 16), straight_down, chest=True)
    f.path("lp-arrow", "M41 24v8M45 24v8", layer=f.front)


@figure("chest-to-wall-handstand-push-up")
def _(f):
    """The wall in front of the athlete."""
    f.ground()
    f.wall(36)
    s = (30, 38)
    hip = (s[0] + 2.5, s[1] - 10.2)
    f.trunk(hip, 166, head=215, shoulder=s)
    f.arm(s, (27, FLOOR), -1)
    f.leg(hip, up_the_wall(hip, 36), 1)


@figure("freestanding-handstand-push-up")
def _(f):
    """No wall."""
    f.ground()
    s = (26, 38)
    hip = (s[0] - 1.5, s[1] - 10.4)
    f.trunk(hip, 172, head=145, shoulder=s)
    f.arm(s, (30, FLOOR), 1)
    f.leg(hip, (hip[0] - 1, hip[1] - THIGH - SHIN + 0.1), 1)
    f.arrow((40, 36), (40, 22))


@figure("ring-handstand-push-up")
def _(f):
    """The head lower than the rings."""
    ring = (30, 36)
    f.ring(ring)
    s = (27, 30)
    hip = (s[0] - 0.5, s[1] - TORSO + 0.1)
    f.trunk(hip, 177, head=145, shoulder=s)
    f.arm(s, ring, 1)
    f.leg(hip, (hip[0] - 0.5, hip[1] - THIGH - SHIN + 0.1), 1)


@figure("handstand-pirouette", "handstand-walk-pirouette")
def _(f):
    """A turn on the hands."""
    f.ground()
    hip = inverted(f, hand=(24, FLOOR), shoulder=(24, 31.2), head=220)
    f.leg(hip, (29, 6), -1)
    f.leg(hip, (19, 6), -1)
    f.path("lp-arrow", "M33 26Q45 31 34 37M38.5 37.5L34 37L35.5 33", layer=f.front)


@figure("hip-extension")
def _(f):
    """Over the pad, feet held, the trunk coming up."""
    f.ground()
    f.path("lp-prop", "M20 29H28M24 29V45M6 30V45", layer=f.back)
    hip = (24, 26)
    f.leg(hip, (7, 32), 1)
    s = f.trunk(hip, 75, head=65)
    f.arm(s, (s[0] - 5, s[1] + 3), 1)
    f.arrow((42, 34), (42, 18))


@figure("ghd-sit-up")
def _(f):
    """Seated past the pad, the trunk back."""
    f.ground()
    f.path("lp-prop", "M20 31H28M24 31V45M39 24V45", layer=f.back)
    hip = (23, 28)
    f.leg(hip, (39, 28), -1)
    s = f.trunk(hip, -72)
    f.arm(s, polar(s, -82, 12.9), 1)
    f.arrow((12, 42), (12, 30))


@figure("sit-up")
def _(f):
    """On the floor, knees bent and feet flat, the trunk rising towards the knees."""
    f.ground()
    hip = (18, 43)
    f.leg(hip, (31, FLOOR), -1)
    s = f.trunk(hip, -35)
    f.arm(s, polar(s, 80, 12.6), -1)
    f.path("lp-arrow", "M5 22Q8 13 16 11M11.6 9.6L16 11L13.4 14.8", layer=f.front)


@figure("v-up")
def _(f):
    f.ground()
    hip = (24, 42)
    s = f.trunk(hip, -38)
    foot = polar(hip, 42, THIGH + SHIN)
    f.arm(s, polar(s, 70, 12.9), 1)
    f.leg(hip, foot, -1)


@figure("kip-swing")
def _(f):
    """The arch of the swing under the bar."""
    f.ground()
    s, hip = hang(f, legs=None)
    f.leg(hip, (hip[0] - 11, hip[1] + 12), -1)
    f.swing_arrow(40)


@figure("knees-to-elbows")
def _(f):
    bar = (27, 5)
    f.bar(bar)
    s = polar(bar, 200, UPPER_ARM + FOREARM)
    hip = polar(s, 150, TORSO)
    f.trunk(hip, -30, shoulder=s)
    f.arm(s, bar, 1)
    elbow, _ = reach(s, bar, UPPER_ARM, FOREARM, 1)
    f.limb("leg", hip, elbow if math.dist(hip, elbow) <= THIGH else polar(hip, 30, THIGH),
           polar(polar(hip, 30, THIGH), 160, SHIN))


def crossed_rope(turns):
    """Seen from the front: the arms crossed, the rope with them."""
    def draw(f):
        f.ground()
        left, right = front(f, 16, 26.5)
        f.arm(left, (28, 25), -1)
        f.arm(right, (20, 25), 1)
        for side in (-1, 1):
            f.limb("leg", (24, 26.5), (24 + side * 2, 34), (24 + side * 2.5, 41))
        f.path("lp-prop", "M28 25C46 6 38 2 24 2C10 2 2 6 20 25", layer=f.back)
        f.turns(turns)
    return draw


add("crossover-single-under", crossed_rope(1))
add("double-under-crossover", crossed_rope(2))


@figure("rope-pull-to-stand", "lay-to-stand-rope-pull", "lying-to-standing-rope-climb")
def _(f):
    """Heels on the floor, pulling up the rope hand over hand."""
    f.ground()
    f.path("lp-prop", "M24 1V30", layer=f.back)
    foot = (41, FLOOR)
    hip = polar(foot, -62, 17.4)
    f.leg(hip, foot, -1)
    s = f.trunk(hip, -52, head=-40)
    f.arm(s, (24, 27), -1)
    f.arm(s, (24, 21), -1)
    f.arrow((34, 22), (34, 8))


@figure("rope-foot-lock")
def _(f):
    """Standing on the wrapped rope."""
    rope(f, lambda f, hip: f.leg(hip, (30, 40), -1))
    f.path("lp-prop", "M26.5 40.5Q30 45 34 40.5", layer=f.front)
    f.path("lp-limb", "M30 40l3 1.5")


@figure("pegboard")
def _(f):
    f.path("lp-prop", "M28 1V46", layer=f.back)
    for y in (6, 15, 24, 33, 42):
        f.circle("lp-solid", (33, y), 1.3, f.back)
    s = (21, 19)
    hip = (19.5, 29.3)
    f.trunk(hip, 8, head=-20, shoulder=s)
    f.arm(s, (28, 9), 1)
    f.arm(s, (28, 20), 1)
    f.leg(hip, (19, 45), -1)


@figure("burpee-box-jump-over")
def _(f):
    """Down beside the box, ready to clear it."""
    f.ground()
    f.box(34, 32, 12)
    s = (25, 39)
    hip = polar(s, -92, TORSO)
    f.trunk(hip, 88, head=78, shoulder=s)
    f.arm(s, (24, FLOOR), 1)
    f.leg(hip, (hip[0] - 13, FLOOR - 0.5), -1)
    f.path("lp-arrow", "M22 27Q34 8 43 27M38.5 24.5L43 27L45 22.5", layer=f.front)


# ---------------------------------------------------------------- the sprite

FAMILIES = ["pulling", "pushing", "inversion", "core", "legs", "rope", "cardio"]
HEADER = """<!-- Figure pictograms (components/figure-pictogram.md). One symbol per seeded movement and per skill, its id
     the name as a slug, one per skillset (family-<key>) and `neutral`. The server writes a symbol's content inline;
     colours come from the stylesheet. Written by tools/stick_figures.py: change the drawings there. -->
<svg xmlns="http://www.w3.org/2000/svg">
"""


def slug(name):
    return re.sub(r"[^a-z0-9]+", "-", name.lower()).strip("-")


def main():
    movements = [slug(m["name"]) for m in json.loads((ROOT / "seed/movements.json").read_text())["movements"]]
    skills = json.loads((ROOT / "seed/skills.json").read_text())["skillsets"]
    wanted = [f"family-{key}" for key in FAMILIES]
    wanted += [s["key"] for family in skills for s in family["skills"]]
    wanted += [m for m in movements if m not in wanted]
    wanted.append("neutral")

    errors.extend(f"{name}: not drawn" for name in wanted if name not in FIGURES)
    errors.extend(f"{name}: drawn but not in the seed" for name in FIGURES if name not in wanted)
    if errors:
        sys.exit("\n".join(errors))

    lines = [f'<symbol id="{name}" viewBox="0 0 48 48">{FIGURES[name]}</symbol>\n' for name in wanted]
    for sprite in SPRITES:
        sprite.parent.mkdir(parents=True, exist_ok=True)
        sprite.write_text(HEADER + "".join(lines) + "</svg>\n")
    print(f"{len(wanted)} symbols")


if __name__ == "__main__":
    main()
