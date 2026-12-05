#!/usr/bin/env python3
"""Generate the lift figures: one 3D wireframe mannequin per catalogue lift,
seen at three-quarters from slightly above, drawn as see-through glass and
wire, with the muscles the lift works coloured on the mesh on three levels;
and one figure per family of lifts for the PR board, without muscles.

Design tool, NOT application code. The application only ships the SVG files
this writes (../assets/lifts/*.svg); lifts.json is data for whoever maps
lifts to figures.

    uv run --python 3.12 docs/ui-design/design-system/tools/lift_figures.py

Standard library only. Units are centimetres of a 175 cm athlete; x is the
direction the athlete faces, y up, z to the athlete's right. A pose is set
in the side plane (x, y) as in a side view, then given its width: both legs
and arms, the stance, the grip, the bar across.

The mesh is drawn far to near: the far side as faint wire seen through the
body, the near side as tinted glass with its wire, then the outline (the
faces seen edge-on) in bold, with a soft glow in the dark theme.

The muscle levels and their sources are documented in
../components/lift-figures.md. Change a level here and there together.
"""
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "assets", "lifts"))

PLATE_R = 22.5      # a 45 cm bumper plate

# Segment lengths (cm).
SHANK, THIGH, TORSO, NECK, HEAD_R = 43, 44, 50, 7, 10.5
UPPER_ARM, FOREARM = 30, 33          # forearm measured to the centre of the grip
FOOT, HEEL, ANKLE_H = 20, 6, 8

# Cross-section profiles along each segment, as (t, size in cm): DEPTH is
# front to back, WIDTH side to side.
DEPTH = {
    "thigh": [(-0.08, 19), (0.25, 18), (0.7, 13.5), (1.0, 11)],
    "shank": [(0.0, 11), (0.3, 11.5), (0.75, 8), (1.0, 7)],
    "torso": [(-0.05, 22), (0.35, 18.5), (0.68, 24), (0.9, 21), (1.0, 16)],
    "upper_arm": [(-0.05, 11), (0.3, 9.5), (1.0, 8)],
    "forearm": [(0.0, 8), (0.3, 8), (0.78, 6), (1.0, 6)],
    "neck": [(0.0, 11), (1.0, 10)],
    "foot": [(0.0, 8), (0.4, 7.5), (1.0, 4)],
}
WIDTH = {
    "thigh": [(-0.08, 18), (0.25, 17), (0.7, 13), (1.0, 10.5)],
    "shank": [(0.0, 11), (0.3, 11), (0.75, 7.5), (1.0, 7)],
    "torso": [(-0.05, 31), (0.35, 26), (0.7, 34), (0.9, 38), (1.0, 30)],
    "upper_arm": [(-0.05, 12), (0.3, 10), (1.0, 8)],
    "forearm": [(0.0, 8), (0.3, 8.5), (0.78, 6), (1.0, 6)],
    "neck": [(0.0, 11), (1.0, 10)],
    "foot": [(0.0, 7), (0.5, 9), (1.0, 8)],
}
# Which normal of the segment's direction (in the side plane) is the
# anatomical front. Directions: thigh hip->knee, shank knee->ankle, torso
# hip->shoulder, upper arm shoulder->elbow, forearm elbow->grip, neck
# shoulder->head, foot heel->toe. +1 = left normal.
FRONT = {"thigh": 1, "shank": 1, "torso": -1, "upper_arm": 1, "forearm": 1, "neck": -1, "foot": 1}

# Muscle zones on the mesh: (segment, t0, t1, angle, half-width). The angle
# is measured round the segment from its front (0) to its back (180), the
# same on both sides of the body; the half-width is in degrees.
ZONES = {
    "quads":      [("thigh", 0.08, 0.95, 0, 80)],
    "hamstrings": [("thigh", 0.3, 0.96, 180, 70)],
    "glutes":     [("thigh", -0.2, 0.3, 180, 85), ("torso", -0.2, 0.14, 180, 75)],
    "calves":     [("shank", 0.06, 0.62, 180, 75)],
    "erectors":   [("torso", 0.14, 0.8, 180, 32)],
    "abs":        [("torso", 0.12, 0.6, 0, 45)],
    "lats":       [("torso", 0.42, 0.84, 128, 26)],
    "traps":      [("torso", 0.8, 1.2, 180, 70), ("neck", -0.2, 1.0, 180, 80)],
    "pecs":       [("torso", 0.62, 0.95, 0, 70)],
    "delts":      [("upper_arm", -0.3, 0.42, 0, 180)],
    "triceps":    [("upper_arm", 0.4, 0.95, 180, 75)],
    "forearms":   [("forearm", 0.04, 0.62, 0, 95)],
}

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
# Side-plane geometry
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
# Width of each pose: z of hip, knee and ankle (each side), half-width of
# the grip on the bar.

SHOULDER_Z = 17
WIDTHS = {
    "pose_back_squat": ((9, 17, 14), 27),
    "pose_front_squat": ((9, 17, 14), 21),
    "pose_overhead_squat": ((9, 17, 14), 42),
    "pose_thruster": ((9, 13, 13), 21),
    "pose_power_front": ((9, 13, 13), 21),
    "pose_power_overhead": ((9, 13, 13), 38),
    "pose_press": ((9, 10, 11), 23),
    "pose_push_press": ((9, 10, 11), 23),
    "pose_split": ((9, 9, 9), 27),
    "pose_deadlift": ((9, 10, 11), 22),
    "pose_sumo": ((10, 28, 36), 17),
    "pose_rdl": ((9, 10, 11), 22),
    "pose_bench": ((9, 22, 30), 30),
    "pose_hip_thrust": ((9, 16, 16), 26),
}
BAR_HALF, PLATE_IN, PLATE_OUT = 100, 62, 70

# --------------------------------------------------------------------------
# 3D


def v3(x, y, z=0.0):
    return (float(x), float(y), float(z))


def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def plus(a, b, k=1.0):
    return (a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k)


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def unit(a):
    n = math.sqrt(dot(a, a)) or 1.0
    return (a[0] / n, a[1] / n, a[2] / n)


def at(p2, z):
    return v3(p2[0], p2[1], z)


class Face:
    __slots__ = ("pts", "normal", "kind")

    def __init__(self, pts, normal, kind):
        self.pts, self.normal, self.kind = pts, normal, kind


class Mesh:
    def __init__(self):
        self.faces = []

    def add(self, pts, outward, kind):
        """kind: "body", "m1".."m3", "prop", "plate", "bar"."""
        n = unit(cross(sub(pts[1], pts[0]), sub(pts[-1], pts[0])))
        if dot(n, outward) < 0:
            n = (-n[0], -n[1], -n[2])
        self.faces.append(Face(pts, n, kind))

    def tube(self, name, a, b, muscles, sectors=12, rings=8, caps=(True, True)):
        """An elliptical tube along a -> b, shaped by the DEPTH and WIDTH
        profiles of the segment, with rounded ends."""
        d = unit(sub(b, a))
        length = math.sqrt(dot(sub(b, a), sub(b, a)))
        # front normal: from the side-plane direction, then made square to d
        n2 = (-d[1] * FRONT[name], d[0] * FRONT[name], 0.0)
        n = unit(sub(n2, (d[0] * dot(n2, d), d[1] * dot(n2, d), d[2] * dot(n2, d))))
        lat = unit(cross(d, n))
        prof_d, prof_w = DEPTH[name], WIDTH[name]
        t0, t1 = prof_d[0][0], prof_d[-1][0]
        ts = [t0 + (t1 - t0) * i / rings for i in range(rings + 1)]
        ring_list = []   # (t, centre, depth radius, width radius)
        for t in ts:
            ring_list.append((t, plus(a, d, t * length), width_at(prof_d, t) / 2, width_at(prof_w, t) / 2))
        # rounded ends: rings shrinking beyond each end
        for end, sign, on in ((0, -1, caps[0]), (-1, 1, caps[1])):
            if not on:
                continue
            t, c, rd, rw = ring_list[end]
            r = min(rd, rw)
            extra = []
            for phi in (60, 35, 12):
                k = math.sin(math.radians(phi))
                off = r * math.cos(math.radians(phi)) * sign
                extra.append((t + off / length, plus(c, d, off), rd * k, rw * k))
            if end == 0:
                ring_list = list(reversed(extra)) + ring_list
            else:
                ring_list = ring_list + extra

        def point(ring, j):
            _, c, rd, rw = ring
            th = 2 * math.pi * j / sectors
            return plus(plus(c, n, math.cos(th) * rd), lat, math.sin(th) * rw)

        for i in range(len(ring_list) - 1):
            r0, r1 = ring_list[i], ring_list[i + 1]
            tm = (r0[0] + r1[0]) / 2
            axis = plus(r0[1], sub(r1[1], r0[1]), 0.5)
            for j in range(sectors):
                pts = [point(r0, j), point(r0, j + 1), point(r1, j + 1), point(r1, j)]
                centre = tuple(sum(p[k] for p in pts) / 4 for k in range(3))
                th = math.degrees(2 * math.pi * (j + 0.5) / sectors) % 360
                angle = th if th <= 180 else 360 - th   # 0 at the front, 180 at the back
                self.add(pts, sub(centre, axis), zone_kind(name, tm, angle, muscles))

    def sphere(self, c, r, kind="body", lats=7, lons=12):
        for i in range(lats):
            a0, a1 = math.pi * i / lats - math.pi / 2, math.pi * (i + 1) / lats - math.pi / 2
            for j in range(lons):
                b0, b1 = 2 * math.pi * j / lons, 2 * math.pi * (j + 1) / lons
                pts = []
                for a, b in ((a0, b0), (a0, b1), (a1, b1), (a1, b0)):
                    pts.append(plus(c, (math.cos(a) * math.cos(b), math.sin(a), math.cos(a) * math.sin(b)), r))
                centre = tuple(sum(p[k] for p in pts) / 4 for k in range(3))
                self.add(pts, sub(centre, c), kind)

    def cylinder_z(self, x, y, z0, z1, r, kind, sectors=16):
        ring0 = [v3(x + r * math.cos(2 * math.pi * j / sectors), y + r * math.sin(2 * math.pi * j / sectors), z0) for j in range(sectors)]
        ring1 = [(p[0], p[1], z1) for p in ring0]
        for j in range(sectors):
            k = (j + 1) % sectors
            pts = [ring0[j], ring0[k], ring1[k], ring1[j]]
            mid = ((ring0[j][0] + ring0[k][0]) / 2 - x, (ring0[j][1] + ring0[k][1]) / 2 - y, 0)
            self.add(pts, mid, kind)
        self.add(ring0, (0, 0, -1), kind)
        self.add(ring1, (0, 0, 1), kind)

    def box(self, x0, x1, y0, y1, z0, z1, kind):
        P = lambda x, y, z: v3(x, y, z)
        self.add([P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1)], (0, 1, 0), kind)
        self.add([P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1)], (0, -1, 0), kind)
        self.add([P(x0, y0, z0), P(x0, y1, z0), P(x0, y1, z1), P(x0, y0, z1)], (-1, 0, 0), kind)
        self.add([P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1)], (1, 0, 0), kind)
        self.add([P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0), P(x0, y1, z0)], (0, 0, -1), kind)
        self.add([P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1)], (0, 0, 1), kind)


def zone_kind(seg, t, angle, muscles):
    best = 0
    for m, lvl in muscles.items():
        for (s, t0, t1, a, hw) in ZONES[m]:
            if s == seg and t0 <= t <= t1 and abs(angle - a) <= hw:
                best = max(best, lvl)
    return f"m{best}" if best else "body"


def build(name, j, muscles):
    (hz, kz, az), grip = WIDTHS[name]
    m = Mesh()
    for side in (1, -1):
        far = side < 0 and "far_knee" in j
        knee = j["far_knee"] if far else j["knee"]
        ankle = j["far_ankle"] if far else j["ankle"]
        foot_a = j.get("far_foot_a", 0) if far else j.get("foot_a", 0)
        H, K, A = at(j["hip"], side * hz), at(knee, side * kz), at(ankle, side * az)
        m.tube("thigh", H, K, muscles, caps=(False, True))
        m.tube("shank", K, A, muscles, caps=(False, True))
        heel = add(ankle, v(foot_a + 180, HEEL))
        toe = add(ankle, v(foot_a, FOOT))
        drop = v(foot_a - 90, ANKLE_H * 0.5)
        m.tube("foot", at(add(heel, drop), side * az), at(add(toe, drop), side * (az + 2)), {}, sectors=8, rings=3)
        S = at(j["shoulder"], side * SHOULDER_Z)
        E = at(j["elbow"], side * (SHOULDER_Z + (grip - SHOULDER_Z) * 0.45))
        G = at(j["grip"], side * grip)
        m.tube("upper_arm", S, E, muscles, caps=(True, True))
        m.tube("forearm", E, G, muscles, caps=(False, False))
        m.sphere(G, 4.2, lats=5, lons=8)
    m.tube("torso", at(j["hip"], 0), at(j["shoulder"], 0), muscles, sectors=16, rings=10)
    neck_top = add(j["shoulder"], v(j["neck_a"], NECK + 3))
    m.tube("neck", at(j["shoulder"], 0), at(neck_top, 0), muscles, sectors=10, rings=2, caps=(False, False))
    m.sphere(at(j["head"], 0), HEAD_R)
    bx, by = j["bar"]
    m.cylinder_z(bx, by, -BAR_HALF, BAR_HALF, 1.4, "bar", sectors=6)
    for s in (1, -1):
        m.cylinder_z(bx, by, s * PLATE_IN, s * PLATE_OUT, PLATE_R, "plate", sectors=20)
    if "bench" in j:
        b = j["bench"]
        m.box(b["x0"], b["x1"], b["top"] - 7, b["top"], -16, 16, "prop")
        for x in (b["x0"] + 8, b["x1"] - 8):
            m.box(x - 2.5, x + 2.5, 0, b["top"] - 7, -12, 12, "prop")
    return m


# --------------------------------------------------------------------------
# Camera, glass and wire, SVG

YAW, PITCH = -38, 14        # degrees: three-quarters from the front, from above
LIGHT = unit((-0.45, 0.75, 0.6))

# Families on the PR board: (name, slug of the board figure, pose).
GROUPS = [
    ("Squat", "group-squat", "pose_back_squat"),
    ("Deadlift", "group-deadlift", "pose_deadlift"),
    ("Press", "group-press", "pose_split"),
    ("Clean", "group-clean", "pose_front_squat"),
    ("Snatch", "group-snatch", "pose_overhead_squat"),
]
GROUP_OF = {
    "Back squat": "Squat", "Front squat": "Squat", "Overhead squat": "Squat", "Thruster": "Squat",
    "Deadlift": "Deadlift", "Sumo deadlift": "Deadlift", "Romanian deadlift": "Deadlift", "Hip thrust": "Deadlift",
    "Bench press": "Press", "Strict press": "Press", "Push press": "Press", "Push jerk": "Press", "Split jerk": "Press",
    "Clean": "Clean", "Squat clean": "Clean", "Power clean": "Clean", "Hang power clean": "Clean", "Clean and jerk": "Clean",
    "Snatch": "Snatch", "Power snatch": "Snatch", "Hang power snatch": "Snatch", "Sots press": "Snatch",
}

HEAT = {1: "#ffe98a", 2: "#ffb000", 3: "#e2470f"}       # --heat-1..3
# Every colour is a design token of the theme (../css/tokens.css).
THEMES = {
    "light": {
        "glass": ("#fffdf8", "#cfc8b8"),     # --surface lit, --line-soft in shadow
        "glass_op": 0.62,
        "wire": "#3d4449", "wire_op": 0.5,   # --ink-2
        "back_op": 0.16,                      # the far side of the mesh, seen through
        "rim": "#15181a", "rim_op": 0.9,      # --ink: the outline
        "glow": None,
        "floor": "#cfc8b8",                   # --line-soft
        "metal": "#3d4449",                   # bar and plates: wire only
    },
    "dark": {
        "glass": ("#3a4246", "#131719"),     # --line-soft lit, --bg in shadow
        "glass_op": 0.55,
        "wire": "#ccd1cd", "wire_op": 0.45,  # --ink-2
        "back_op": 0.14,
        "rim": "#f2efe6", "rim_op": 0.95,     # --ink
        "glow": "#f2efe6",                    # a soft halo along the outline
        "floor": "#3a4246",                   # --line-soft
        "metal": "#ccd1cd",
    },
}


def view(p):
    a, b = math.radians(YAW), math.radians(PITCH)
    x = p[0] * math.cos(a) + p[2] * math.sin(a)
    z = -p[0] * math.sin(a) + p[2] * math.cos(a)
    y = p[1] * math.cos(b) - z * math.sin(b)
    z = p[1] * math.sin(b) + z * math.cos(b)
    return (x, y, z)


def hexmix(c1, c2, k):
    a = [int(c1[i:i + 2], 16) for i in (1, 3, 5)]
    b = [int(c2[i:i + 2], 16) for i in (1, 3, 5)]
    return "#" + "".join(f"{round(x + (y - x) * k):02x}" for x, y in zip(a, b))


S = 10   # coordinates are written in millimetres, as integers


def num(a, b):
    return f"{a}" + (f"{b}" if b < 0 else f" {b}")


def path(vp):
    """A closed outline in relative integer coordinates: much smaller files."""
    q = [(round(p[0] * S), round(-p[1] * S)) for p in vp]
    d = "M" + num(*q[0]) + "l"
    steps = []
    for (ax, ay), (bx, by) in zip(q, q[1:]):
        dx, dy = bx - ax, by - ay
        steps.append(num(dx, dy))
    out = d
    for st in steps:
        out += st if st.startswith("-") else (" " + st if out[-1] != "l" else st)
    return out + "z"


def render(mesh, theme, title, aspect=4 / 3):
    """See-through wireframe: the far side of the mesh as faint wire, the
    near side as tinted glass with its wire, the outline drawn bold (and
    glowing in the dark theme). Muscles tint the glass and the wire."""
    t = THEMES[theme]
    faces = []
    for f in mesh.faces:
        vp = [view(p) for p in f.pts]
        vn = view(f.normal)
        depth = sum(p[2] for p in vp) / len(vp)
        faces.append((depth, vp, vn, f.kind))
    faces.sort(key=lambda x: x[0])
    xs = [p[0] for _, vp, _, _ in faces for p in vp]
    ys = [-p[1] for _, vp, _, _ in faces for p in vp]
    lo_x, hi_x, top, bottom = min(xs), max(xs), min(ys), max(ys)
    w = max(hi_x - lo_x, (bottom - top) * aspect) + 4
    h = w / aspect
    x0 = (lo_x + hi_x) / 2 - w / 2
    y0 = (top + bottom) / 2 - h / 2

    back, metal_back, rim = [], [], []
    front = []
    for depth, vp, vn, kind in faces:
        facing = vn[2] > 0
        if kind in ("plate", "bar", "prop"):
            (metal_back if not facing else front).append((vp, vn, kind))
            continue
        if not facing:
            back.append(path(vp))
            continue
        front.append((vp, vn, kind))
        if vn[2] < 0.28:
            rim.append(path(vp))

    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{round(x0 * S)} {round(y0 * S)} {round(w * S)} {round(h * S)}" width="{round(w * 3)}" height="{round(h * 3)}">',
           f"<title>{title}</title>"]
    if t["glow"]:
        out.append('<defs><filter id="g" x="-20%" y="-20%" width="140%" height="140%">'
                   '<feGaussianBlur stdDeviation="16"/></filter></defs>')
    grid = []
    for k in range(-6, 7):
        for a, b in (((k * 20, 0, -120), (k * 20, 0, 120)), ((-120, 0, k * 20), (120, 0, k * 20))):
            pa, pb = view(a), view(b)
            grid.append(f"M{round(pa[0] * S)} {round(-pa[1] * S)}L{round(pb[0] * S)} {round(-pb[1] * S)}")
    out.append(f'<path fill="none" stroke="{t["floor"]}" stroke-width="3.5" d="{"".join(grid)}"/>')
    out.append(f'<path fill="none" stroke="{t["metal"]}" stroke-opacity="0.25" stroke-width="3" d="{"".join(path(vp) for vp, _, _ in metal_back)}"/>')
    out.append(f'<path fill="none" stroke="{t["wire"]}" stroke-opacity="{t["back_op"]}" stroke-width="3" d="{"".join(back)}"/>')
    if t["glow"] and rim:
        out.append(f'<path fill="none" stroke="{t["glow"]}" stroke-opacity="0.35" stroke-width="22" filter="url(#g)" d="{"".join(rim)}"/>')
    out.append(f'<g stroke="{t["wire"]}" stroke-opacity="{t["wire_op"]}" stroke-width="3" stroke-linejoin="round" fill-opacity="{t["glass_op"]}">')
    for vp, vn, kind in front:
        if kind in ("plate", "bar", "prop"):
            out.append(f'<path fill="none" stroke="{t["metal"]}" stroke-opacity="0.8" d="{path(vp)}"/>')
            continue
        lit = max(0.0, dot(unit(vn), LIGHT))
        if kind.startswith("m"):
            heat = HEAT[int(kind[1])]
            fill = hexmix(hexmix(heat, "#000000", 0.35), heat, 0.35 + 0.65 * lit)
            out.append(f'<path fill="{fill}" fill-opacity="0.82" stroke="{hexmix(heat, "#000000", 0.45) if theme == "light" else heat}" stroke-opacity="0.9" d="{path(vp)}"/>')
        else:
            lo, hi = t["glass"][1], t["glass"][0]
            out.append(f'<path fill="{hexmix(lo, hi, 0.25 + 0.75 * lit)}" d="{path(vp)}"/>')
    out.append("</g>")
    # the outline: the edges of the faces seen edge-on
    out.append(f'<path fill="none" stroke="{t["rim"]}" stroke-opacity="{t["rim_op"]}" stroke-width="5.5" stroke-linejoin="round" d="{"".join(rim)}"/>')
    out.append("</svg>\n")
    return "\n".join(out)


def write(slug, mesh, name, aspect):
    for theme, suffix in (("light", ""), ("dark", "-dark")):
        with open(os.path.join(OUT, slug + suffix + ".svg"), "w", encoding="utf-8") as f:
            f.write(render(mesh, theme, name, aspect))


def main():
    os.makedirs(OUT, exist_ok=True)
    poses = {p.__name__: p for _, _, p, _ in LIFTS}
    data = {"groups": [], "lifts": []}
    for name, slug, pose in GROUPS:
        write(slug, build(pose, poses[pose](), {}), name, 16 / 10)
        data["groups"].append({"group": name, "figure": f"lifts/{slug}.svg", "figure_dark": f"lifts/{slug}-dark.svg"})
    for name, slug, pose, muscles in LIFTS:
        write(slug, build(pose.__name__, pose(), muscles), name, 4 / 3)
        levels = {k: [MUSCLE_FR[m] for m in LIST_ORDER if muscles.get(m) == k] for k in (3, 2, 1)}
        data["lifts"].append({"lift": name, "group": GROUP_OF[name],
                              "figure": f"lifts/{slug}.svg", "figure_dark": f"lifts/{slug}-dark.svg",
                              "principal": levels[3], "secondary": levels[2], "support": levels[1]})
    with open(os.path.join(OUT, "lifts.json"), "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(f"{len(GROUPS)} groups and {len(LIFTS)} lifts written to {OUT}")


if __name__ == "__main__":
    main()
