#!/usr/bin/env python3
"""Generate the lift figures: one side-view mannequin per catalogue lift,
with the muscles the lift works shaded on three levels.

Design tool, NOT application code. The application only ships the SVG files
this writes (../assets/lifts/*.svg) and the data file (lifts.json).

    uv run --python 3.12 docs/ui-design/design-system/tools/lift_figures.py

Standard library only. Units are centimetres of a 175 cm athlete, y up while
computing, flipped when writing. Every figure shares one viewBox and one
scale, so the athlete is the same size on every card.

The muscle levels and their sources are documented in
../components/lift-figures.md. Change a level here and there together.
"""
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "assets", "lifts"))

VIEW = 240          # square viewBox, in cm
GROUND = 232        # svg y of the floor
PLATE_R = 22.5      # a 45 cm bumper plate, seen end on

# Segment lengths (cm).
SHANK, THIGH, TORSO, NECK, HEAD_R = 43, 44, 50, 7, 10.5
UPPER_ARM, FOREARM = 30, 33          # forearm measured to the centre of the grip
FOOT, HEEL, ANKLE_H = 20, 6, 8

# Width profiles across the segment (side-view depth, cm), as (t, width).
W = {
    "thigh": [(-0.08, 19), (0.25, 18), (0.7, 13.5), (1.0, 11)],
    "shank": [(0.0, 11), (0.3, 11.5), (0.75, 8), (1.0, 7)],
    "torso": [(-0.05, 21), (0.3, 19.5), (0.62, 22.5), (0.85, 22), (1.0, 17)],
    "upper_arm": [(-0.05, 11), (0.3, 9.5), (1.0, 8)],
    "forearm": [(0.0, 8), (0.3, 8), (0.78, 6), (0.9, 6.5), (1.0, 6)],
}
# Which normal of the segment's direction is the anatomical front.
# Directions: thigh hip->knee, shank knee->ankle, torso hip->shoulder,
# upper arm shoulder->elbow, forearm elbow->grip. +1 = left normal.
FRONT = {"thigh": 1, "shank": 1, "torso": -1, "upper_arm": 1, "forearm": 1}

# Muscle zones: (segment, t0, t1, side, depth). side +1 front, -1 back,
# 0 = the whole width. depth = how far the zone reaches in from the outline,
# in half-widths (2 = across the whole limb).
ZONES = {
    "quads":      [("thigh", 0.08, 0.95, 1, 1.15)],
    "hamstrings": [("thigh", 0.28, 0.96, -1, 0.85)],
    "glutes":     [("thigh", -0.1, 0.36, -1, 1.25)],
    "calves":     [("shank", 0.06, 0.62, -1, 1.0)],
    "erectors":   [("torso", 0.04, 0.78, -1, 0.5)],
    "abs":        [("torso", 0.1, 0.6, 1, 0.55)],
    "lats":       [("torso", 0.42, 0.84, -1, 1.2)],
    "traps":      [("torso", 0.8, 1.04, -1, 0.9)],
    "pecs":       [("torso", 0.62, 0.95, 1, 0.75)],
    "delts":      [("upper_arm", -0.06, 0.42, 0, 2.0)],
    "triceps":    [("upper_arm", 0.36, 0.95, -1, 1.0)],
    "forearms":   [("forearm", 0.04, 0.62, 1, 1.3)],
}
# Drawing order inside a segment: wide zones first.
ZONE_ORDER = ["lats", "erectors", "abs", "traps", "pecs", "glutes", "quads",
              "hamstrings", "calves", "delts", "triceps", "forearms"]

# Order in which the muscles are listed in text: legs, trunk, upper body.
LIST_ORDER = ["quads", "glutes", "hamstrings", "calves", "erectors", "abs", "lats",
              "traps", "pecs", "delts", "triceps", "forearms"]

MUSCLE_FR = {
    "quads": "Quadriceps", "glutes": "Fessiers", "hamstrings": "Ischio-jambiers",
    "calves": "Mollets", "erectors": "Lombaires", "abs": "Abdominaux",
    "lats": "Grand dorsal", "traps": "Trapèzes", "pecs": "Pectoraux",
    "delts": "Épaules", "triceps": "Triceps", "forearms": "Avant-bras",
}

# --------------------------------------------------------------------------
# Geometry


def v(a, length=1.0):
    r = math.radians(a)
    return (math.cos(r) * length, math.sin(r) * length)


def add(p, q, k=1.0):
    return (p[0] + q[0] * k, p[1] + q[1] * k)


def dist(p, q):
    return math.hypot(q[0] - p[0], q[1] - p[1])


def ik(p0, target, l1, l2, bend):
    """Two-link chain from p0 towards target. bend +1 puts the middle joint
    on the left of the p0->target line, -1 on the right. Returns (mid, end);
    the chain straightens if the target is out of reach."""
    d = dist(p0, target)
    d = min(max(d, abs(l1 - l2) + 0.01), l1 + l2 - 0.01)
    base = math.atan2(target[1] - p0[1], target[0] - p0[0])
    a = math.acos((l1 * l1 + d * d - l2 * l2) / (2 * l1 * d))
    mid = add(p0, v(math.degrees(base + bend * a), l1))
    end = add(p0, v(math.degrees(base), d))
    return mid, end


def width_at(profile, t):
    if t <= profile[0][0]:
        return profile[0][1]
    for (t0, w0), (t1, w1) in zip(profile, profile[1:]):
        if t <= t1:
            return w0 + (w1 - w0) * (t - t0) / (t1 - t0)
    return profile[-1][1]


class Seg:
    def __init__(self, name, a, b):
        self.name, self.a, self.b = name, a, b
        self.len = dist(a, b)
        self.d = ((b[0] - a[0]) / self.len, (b[1] - a[1]) / self.len)
        self.n = (-self.d[1] * FRONT[name], self.d[0] * FRONT[name])   # front normal

    def at(self, t, s):
        """Point at fraction t along the bone, s half-widths to the front."""
        w = width_at(W[self.name], t) / 2
        p = add(self.a, self.d, t * self.len)
        return add(p, self.n, s * w)

    def outline(self):
        prof = W[self.name]
        t0, t1 = prof[0][0], prof[-1][0]
        ts = [t0 + (t1 - t0) * i / 16 for i in range(17)]
        front = [self.at(t, 1) for t in ts]
        back = [self.at(t, -1) for t in reversed(ts)]
        # round caps
        cap_end = self._cap(t1, +1)
        cap_start = self._cap(t0, -1)
        return front + cap_end + back + cap_start

    def _cap(self, t, direction):
        """Half circle beyond an end of the bone: at the far end from the
        front round to the back, at the near end from the back to the front."""
        w = width_at(W[self.name], t) / 2
        c = add(self.a, self.d, t * self.len)
        pts = []
        for i in range(1, 12):
            th = math.pi * i / 12
            p = add(c, self.n, direction * math.cos(th) * w)
            pts.append(add(p, self.d, direction * math.sin(th) * w))
        return pts

    def zone(self, t0, t1, side, depth):
        n = 14
        ts = [t0 + (t1 - t0) * i / n for i in range(n + 1)]
        if side == 0:
            return [self.at(t, 0.96) for t in ts] + [self.at(t, -0.96) for t in reversed(ts)]
        edge = [self.at(t, side * 0.96) for t in ts]
        inner = []
        for i, t in reversed(list(enumerate(ts))):
            u = i / n
            k = math.sin(math.pi * u) ** 0.7
            inner.append(self.at(t, side * (0.96 - depth * k)))
        return edge + inner


# --------------------------------------------------------------------------
# Poses. Each returns a dict of joints. Angles in degrees, y up, 0 = facing
# direction (+x). Legs are solved from the hip to the ankle, arms from the
# shoulder to the bar.

def body(hip, torso_a, ankle, foot_a=0.0, knee_bend=1, far_ankle=None,
         far_foot_a=0.0, far_knee_bend=1, neck_a=None):
    j = {"hip": hip, "ankle": ankle, "foot_a": foot_a}
    j["shoulder"] = add(hip, v(torso_a, TORSO))
    j["knee"], _ = ik(hip, ankle, THIGH, SHANK, knee_bend)
    if far_ankle is not None:
        j["far_ankle"], j["far_foot_a"] = far_ankle, far_foot_a
        j["far_knee"], _ = ik(hip, far_ankle, THIGH, SHANK, far_knee_bend)
    if neck_a is None:
        neck_a = torso_a + (90 - torso_a) * 0.55 if torso_a <= 120 else torso_a
    j["neck_a"] = neck_a
    j["head"] = add(j["shoulder"], v(neck_a, NECK + HEAD_R))
    j["torso_a"] = torso_a
    return j


def arms(j, bar, elbow_bend=1):
    j["bar"] = bar
    j["elbow"], j["grip"] = ik(j["shoulder"], bar, UPPER_ARM, FOREARM, elbow_bend)
    return j


def rack(j, bar, elbow_a):
    """Arms with the elbow placed by hand: front rack, back squat grip."""
    j["bar"] = bar
    j["elbow"] = add(j["shoulder"], v(elbow_a, UPPER_ARM))
    j["grip"] = bar
    return j


def standing_hip(knee_a=90.0, shank_a=90.0):
    ankle = (0, ANKLE_H)
    knee = add(ankle, v(shank_a, SHANK))
    return ankle, add(knee, v(knee_a, THIGH))


def squat(shank_a, thigh_a, torso_a):
    """thigh_a: direction knee -> hip."""
    ankle = (0, ANKLE_H)
    knee = add(ankle, v(shank_a, SHANK))
    hip = add(knee, v(thigh_a, THIGH))
    return body(hip, torso_a, ankle)


def pose_back_squat():
    j = squat(57, 172, 47)
    sh = j["shoulder"]
    return rack(j, add(sh, (-6, 5)), -150)


def pose_front_squat():
    j = squat(52, 176, 72)
    sh = j["shoulder"]
    return rack(j, add(sh, (8, 4)), 8)


def pose_overhead_squat():
    j = squat(53, 176, 70)
    return arms(j, (3, j["shoulder"][1] + 58), elbow_bend=-1)


def pose_thruster():
    j = squat(70, 128, 84)
    sh = j["shoulder"]
    return arms(j, add(sh, (13, 26)), elbow_bend=1)


def pose_power_front():           # power clean, hang power clean: the catch
    j = squat(68, 125, 82)
    sh = j["shoulder"]
    return rack(j, add(sh, (8, 4)), 12)


def pose_power_overhead():        # power snatch, push jerk: the catch
    j = squat(68, 125, 82)
    return arms(j, (4, j["shoulder"][1] + 57), elbow_bend=-1)


def pose_press():                 # strict press: lockout
    ankle, hip = standing_hip()
    j = body(hip, 90, ankle)
    return arms(j, (4, j["shoulder"][1] + 57), elbow_bend=-1)


def pose_push_press():            # end of the drive: on the toes
    ankle = (0, ANKLE_H + 7)
    knee = add(ankle, v(88, SHANK))
    hip = add(knee, v(92, THIGH))
    j = body(hip, 90, ankle, foot_a=-24)
    return arms(j, (5, j["shoulder"][1] + 57), elbow_bend=-1)


def pose_split():                 # split jerk, clean and jerk: the receive
    hip = (-4, 82)
    front = (40, ANKLE_H)
    back = (-62, ANKLE_H + 6)
    j = body(hip, 90, front, knee_bend=1, far_ankle=back, far_foot_a=-38, far_knee_bend=1)
    return arms(j, (0, j["shoulder"][1] + 57), elbow_bend=-1)


def pose_deadlift():              # conventional: off the floor
    j = squat(68, 150, 24)
    return arms(j, (11, PLATE_R), elbow_bend=-1)


def pose_sumo():
    j = squat(60, 162, 40)
    return arms(j, (10, PLATE_R), elbow_bend=-1)


def pose_rdl():                   # bottom of the hinge, bar under the knee
    j = squat(82, 128, 14)
    j = arms(j, (0, 0), elbow_bend=-1)
    # arms hang straight: put the bar where they reach
    grip = add(j["shoulder"], v(-92, UPPER_ARM + FOREARM - 0.5))
    return arms(j, grip, elbow_bend=-1)


BENCH = {"top": 44, "x0": -72, "x1": 40}


def pose_bench():
    # Lying on the bench, head to the left, feet on the floor. Lockout.
    top = BENCH["top"]
    hip = (10, top + 10)
    j = body(hip, 180, (52, ANKLE_H), neck_a=180)
    # Bar over the shoulders, arms straight up.
    j = arms(j, add(j["shoulder"], (4, 62)), elbow_bend=1)
    j["bench"] = BENCH
    return j


HT_BENCH = {"top": 42, "x0": -95, "x1": -42}


def pose_hip_thrust():
    # Upper back on the bench edge, hips at full extension, shins vertical.
    hip = (6, 60)
    j = body(hip, 188, (46, ANKLE_H), neck_a=150)
    j = arms(j, add(hip, (0, 13)), elbow_bend=-1)
    j["bar"] = add(hip, (2, 12 + PLATE_R - 8))
    j["bench"] = HT_BENCH
    return j


# --------------------------------------------------------------------------
# The catalogue. Levels: 3 principal, 2 secondary, 1 support. Sources and
# reasoning: ../components/lift-figures.md.

LIFTS = [
    ("Back squat", "back-squat", pose_back_squat,
     {"quads": 3, "glutes": 3, "hamstrings": 2, "erectors": 2, "abs": 1, "calves": 1}),
    ("Front squat", "front-squat", pose_front_squat,
     {"quads": 3, "glutes": 3, "erectors": 2, "abs": 2, "traps": 1, "hamstrings": 1, "calves": 1}),
    ("Overhead squat", "overhead-squat", pose_overhead_squat,
     {"quads": 3, "glutes": 3, "abs": 2, "erectors": 2, "delts": 2, "traps": 2, "triceps": 1, "hamstrings": 1}),
    ("Thruster", "thruster", pose_thruster,
     {"quads": 3, "glutes": 3, "delts": 3, "triceps": 2, "erectors": 2, "abs": 2, "traps": 1}),
    ("Deadlift", "deadlift", pose_deadlift,
     {"glutes": 3, "hamstrings": 3, "erectors": 3, "quads": 2, "traps": 2, "lats": 2, "forearms": 2, "calves": 1, "abs": 1}),
    ("Sumo deadlift", "sumo-deadlift", pose_sumo,
     {"quads": 3, "glutes": 3, "erectors": 3, "hamstrings": 2, "traps": 2, "lats": 2, "forearms": 2, "abs": 1}),
    ("Romanian deadlift", "romanian-deadlift", pose_rdl,
     {"hamstrings": 3, "glutes": 3, "erectors": 3, "lats": 2, "forearms": 2, "traps": 1, "abs": 1}),
    ("Hip thrust", "hip-thrust", pose_hip_thrust,
     {"glutes": 3, "hamstrings": 2, "quads": 2, "erectors": 1, "abs": 1}),
    ("Bench press", "bench-press", pose_bench,
     {"pecs": 3, "triceps": 3, "delts": 2, "lats": 1, "forearms": 1}),
    ("Strict press", "strict-press", pose_press,
     {"delts": 3, "triceps": 3, "traps": 2, "abs": 2, "pecs": 1, "erectors": 1, "glutes": 1}),
    ("Push press", "push-press", pose_push_press,
     {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Push jerk", "push-jerk", pose_power_overhead,
     {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Split jerk", "split-jerk", pose_split,
     {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Clean", "clean", pose_front_squat,
     {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "hamstrings": 2, "calves": 2, "forearms": 1, "abs": 1}),
    ("Squat clean", "squat-clean", pose_front_squat,
     {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "hamstrings": 2, "calves": 2, "forearms": 1, "abs": 1}),
    ("Power clean", "power-clean", pose_power_front,
     {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "calves": 2, "forearms": 1, "abs": 1}),
    ("Hang power clean", "hang-power-clean", pose_power_front,
     {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "calves": 2, "forearms": 1, "abs": 1}),
    ("Clean and jerk", "clean-and-jerk", pose_split,
     {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "delts": 2, "triceps": 2, "hamstrings": 2, "calves": 2, "abs": 2}),
    ("Snatch", "snatch", pose_overhead_squat,
     {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "delts": 2, "triceps": 2, "hamstrings": 2, "abs": 2, "calves": 2}),
    ("Power snatch", "power-snatch", pose_power_overhead,
     {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "delts": 2, "triceps": 2, "abs": 2, "calves": 2}),
    ("Hang power snatch", "hang-power-snatch", pose_power_overhead,
     {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "delts": 2, "triceps": 2, "abs": 2, "calves": 1}),
    ("Sots press", "sots-press", pose_overhead_squat,
     {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 2}),
]

# --------------------------------------------------------------------------
# SVG

# Two files per lift, one per theme, with the colours written as
# presentation attributes: no <style>, no class, nothing for a stylesheet or
# a Content-Security-Policy to get in the way of. The page picks the file
# with <picture> and a prefers-color-scheme <source>.
#
# Neutral colours are the design tokens of each theme (../css/tokens.css):
# --surface, --ink, --ink-2, --line, --line-soft, --pressed. The three heat
# colours are figure-only and the same in both themes; they are documented
# in ../components/lift-figures.md.
HEAT = {1: ("#ffe98a", "#8f7600"), 2: ("#ffb000", "#8f5a00"), 3: ("#e2470f", "#8a2a08")}
TOKENS = {
    "light": {"surface": "#fffdf8", "ink": "#15181a", "ink2": "#3d4449", "line": "#767d82",
              "line_soft": "#cfc8b8", "pressed": "#e4ddcf"},
    "dark": {"surface": "#1d2326", "ink": "#f2efe6", "ink2": "#ccd1cd", "line": "#7d8582",
             "line_soft": "#3a4246", "pressed": "#343d42"},
}


def theme(t):
    c = TOKENS[t]
    a = {
        "lf-ground": f'stroke="{c["line_soft"]}" stroke-width="1.5" stroke-linecap="round"',
        "lf-prop": f'fill="{c["pressed"]}" stroke="{c["line"]}" stroke-width="1.2"',
        "lf-body": f'fill="{c["surface"]}" stroke="{c["ink"]}" stroke-width="1.6" stroke-linejoin="round"',
        "lf-far": f'fill="{c["pressed"]}" stroke="{c["ink2"]}" stroke-width="1.4" stroke-linejoin="round"',
        "lf-joint": f'fill="none" stroke="{c["ink2"]}" stroke-width="1"',
        "lf-plate": f'fill="none" stroke="{c["ink2"]}" stroke-width="1.3"',
        "lf-hub": f'fill="{c["ink2"]}"',
    }
    for lvl, (fill, edge) in HEAT.items():
        a[f"lf-m{lvl}"] = f'fill="{fill}" stroke="{edge}" stroke-width="0.7"'
    return a


def flip(p):
    return (p[0], GROUND - p[1])


class Canvas:
    def __init__(self):
        self.items = []
        self.xs = []
        self.ys = []

    def poly(self, pts, cls):
        q = [flip(p) for p in pts]
        self.xs += [p[0] for p in q]
        self.ys += [p[1] for p in q]
        d = "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in q) + "Z"
        self.items.append(f'<path @@{cls}@@ d="{d}"/>')

    def circle(self, c, r, cls):
        x, y = flip(c)
        self.xs += [x - r, x + r]
        self.ys += [y - r, y + r]
        self.items.append(f'<circle @@{cls}@@ cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}"/>')

    def rect(self, x0, y0, x1, y1, cls, rx=2):
        (a, b), (c, d) = flip((x0, y1)), flip((x1, y0))
        self.xs += [a, c]
        self.ys += [b, d]
        self.items.append(f'<rect @@{cls}@@ x="{a:.1f}" y="{b:.1f}" width="{c - a:.1f}" height="{d - b:.1f}" rx="{rx}"/>')

    def line(self, p, q, cls):
        (a, b), (c, d) = flip(p), flip(q)
        self.items.append(f'<path @@{cls}@@ d="M{a:.1f} {b:.1f} L{c:.1f} {d:.1f}"/>')


def foot_poly(ankle, a):
    heel = add(ankle, v(a + 180, HEEL))
    toe = add(ankle, v(a, FOOT))
    down = v(a - 90, ANKLE_H)
    return [add(heel, (0, 0)), add(heel, down, 0.9), add(toe, down, 0.55),
            add(toe, v(a, 0), 1), add(ankle, v(a + 90, 3)), add(ankle, v(a + 150, 4))]


def draw_leg(cv, j, muscles, far=False):
    k = "far_" if far else ""
    hip, knee, ankle = j["hip"], j[k + "knee"], j[k + "ankle"]
    fa = j.get(k + "foot_a", 0)
    cls = "lf-far" if far else "lf-body"
    cv.poly(foot_poly(ankle, fa), cls)
    shank = Seg("shank", knee, ankle)
    thigh = Seg("thigh", hip, knee)
    for seg in (shank, thigh):
        cv.poly(seg.outline(), cls)
        zones(cv, seg, muscles)
    if not far:
        cv.circle(knee, 2.2, "lf-joint")


def zones(cv, seg, muscles):
    for m in ZONE_ORDER:
        lvl = muscles.get(m)
        if not lvl:
            continue
        for (s, t0, t1, side, depth) in ZONES[m]:
            if s == seg.name:
                cv.poly(seg.zone(t0, t1, side, depth), f"lf-m{lvl}")


def draw(j, muscles):
    cv = Canvas()
    if "bench" in j:
        b = j["bench"]
        cv.rect(b["x0"], b["top"] - 7, b["x1"], b["top"], "lf-prop")
        for x in (b["x0"] + 8, b["x1"] - 8):
            cv.rect(x - 2.5, 0, x + 2.5, b["top"] - 7, "lf-prop", rx=1)
    if "far_knee" in j:
        draw_leg(cv, j, muscles, far=True)
    torso = Seg("torso", j["hip"], j["shoulder"])
    cv.poly(torso.outline(), "lf-body")
    zones(cv, torso, muscles)
    # neck and head
    neck = add(j["shoulder"], v(j["neck_a"], NECK * 0.6))
    nk = Seg("forearm", j["shoulder"], add(j["shoulder"], v(j["neck_a"], NECK + 2)))
    cv.poly(nk.outline(), "lf-body")
    cv.circle(j["head"], HEAD_R, "lf-body")
    face = j["neck_a"] - 90 if j["torso_a"] <= 120 else j["neck_a"] + 90
    nose = add(j["head"], v(face, HEAD_R))
    cv.poly([add(nose, v(face + 90, 2.6)), add(nose, v(face, 2.2)), add(nose, v(face - 90, 2.6))], "lf-body")
    draw_leg(cv, j, muscles)
    ua = Seg("upper_arm", j["shoulder"], j["elbow"])
    fa = Seg("forearm", j["elbow"], j["grip"])
    for seg in (ua, fa):
        cv.poly(seg.outline(), "lf-body")
        zones(cv, seg, muscles)
    cv.circle(j["shoulder"], 2.2, "lf-joint")
    cv.circle(j["elbow"], 1.8, "lf-joint")
    cv.circle(j["grip"], 3.6, "lf-body")
    cv.circle(j["bar"], PLATE_R, "lf-plate")
    cv.circle(j["bar"], 2.6, "lf-hub")
    return cv


PAD = 6


def write(name, slug, cv):
    """A square viewBox fitted to the drawing: centred across, standing on
    the floor line at the bottom. Each figure fills its box, so the scale
    differs a little from lift to lift."""
    lo, hi = min(cv.xs), max(cv.xs)
    top = min(cv.ys)
    side = max(hi - lo, GROUND - top) + 2 * PAD
    x0 = (lo + hi) / 2 - side / 2
    y0 = GROUND + PAD - side
    ground = (f'<path @@lf-ground@@ '
              f'd="M{x0 + 2:.1f} {GROUND + 0.8:.1f} L{x0 + side - 2:.1f} {GROUND + 0.8:.1f}"/>')
    body = "\n".join([ground] + cv.items)
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" '
           f'viewBox="{x0:.1f} {y0:.1f} {side:.1f} {side:.1f}" width="160" height="160">\n'
           f'<title>{name}</title>\n{body}\n</svg>\n')
    for t, suffix in (("light", ""), ("dark", "-dark")):
        out = svg
        for cls, attrs in theme(t).items():
            out = out.replace(f"@@{cls}@@", attrs)
        with open(os.path.join(OUT, slug + suffix + ".svg"), "w", encoding="utf-8") as f:
            f.write(out)

def main():
    os.makedirs(OUT, exist_ok=True)
    data = []
    for name, slug, pose, muscles in LIFTS:
        write(name, slug, draw(pose(), muscles))
        levels = {str(k): [MUSCLE_FR[m] for m in LIST_ORDER if muscles.get(m) == k] for k in (3, 2, 1)}
        data.append({"lift": name, "figure": f"lifts/{slug}.svg", "figure_dark": f"lifts/{slug}-dark.svg",
                     "principal": levels["3"], "secondary": levels["2"], "support": levels["1"]})
    with open(os.path.join(OUT, "lifts.json"), "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(f"{len(data)} figures written to {OUT}")


if __name__ == "__main__":
    main()
