#!/usr/bin/env python3
"""Generate the muscle map: a flat front and back body chart whose muscles
are coloured by how much a lift works them, on three levels.

Design tool, NOT application code. It writes:

- ../assets/body-map.svg: the reference markup: the gradient <defs>, then
  the map with every muscle at data-intensity="0". Each muscle is a <g>
  with a semantic id ("vastus-lateralis-left") and its data group
  (data-muscle="quads"). The application writes the <defs> once per page
  and one map per lift with the intensities of the lift; chalker.css
  colours everything from the tokens, in both themes.
- ../assets/lifts.json: for each catalogue lift, its family and its muscles
  by level, in French as displayed, and by id for the map.

    uv run --python 3.12 docs/ui-design/design-system/tools/body_map.py

Standard library only. The muscle levels and their sources are documented
in ../components/muscle-map.md. Change a level here and there together.
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.normpath(os.path.join(HERE, "..", "assets"))

# --------------------------------------------------------------------------
# The drawing. Units: a body 200 tall, centre line at x = 0, y down. Every
# shape is a closed smooth curve through the given points; shapes marked
# for both sides are given for the side x > 0 and mirrored.
#
# Each figure is a continuous silhouette (hands with fingers, feet, a neck
# that fades into the shoulders) filled with --body-fill and outlined with
# --body-stroke, and inside it the muscle bellies, separated by gaps.

# Right half of the silhouette, from the top of the head round to the
# crotch; mirrored for the left half. The same contour serves front and back.
OUTLINE_TOP = [
    (0, 1.6), (5, 2.6), (8.4, 7.2), (9, 13), (8, 18.6), (6, 22.2), (5, 25.4),
    (5.6, 29), (11, 31.8), (18, 33.8), (23.4, 35), (27.4, 37.4), (29.8, 42.4),
    (30.6, 50.5), (31.2, 60), (32.2, 68), (33.8, 72.4), (36.2, 82), (37.4, 93.5),
]
# The hand hangs relaxed beside the thigh, fingers together, the thumb
# forward of the index (on the inner side in both views).
HAND = [
    (37.2, 101.6), (38.2, 105.6), (38.7, 110.4), (38.4, 115.4), (37.4, 119.4),
    (35.6, 121.9), (33.6, 121.6), (32.2, 118.8), (31.7, 115.2), (31.3, 112.6),
    (30.2, 113.6), (29.2, 112.4), (29, 109), (29.4, 105.4), (29.4, 101.8),
]
OUTLINE_MID = [
    (28.4, 97.6), (26.4, 88.2), (24.6, 79.4), (24, 74.4),
    (23.4, 70), (22.6, 62), (21.6, 55.4), (20.2, 50.6),                     # inner arm to the armpit
    (19.6, 56.4), (17.6, 68.4), (16.6, 80), (17.8, 90.4), (20.2, 100.2), (21.2, 110.4),
    (21.2, 122.4), (19.6, 138.4), (17.2, 150), (17.6, 156.2), (16.8, 161.6),
    (18.6, 168.4), (18.2, 178),
]
# Front: the foot faces the viewer, toes down, a little turned out.
FOOT_FRONT = [
    (15.6, 186.2), (15.2, 189.4), (16.3, 191.6), (17.2, 195), (17.5, 198.4), (16.5, 200.9),
    (13.6, 202), (10.2, 202.4), (7.6, 201.8), (6.6, 199.4), (7, 195.6), (7.2, 192.2), (7.9, 188.6),
]
# Back: the heel, narrower, under the Achilles tendon.
FOOT_BACK = [
    (15.6, 186.2), (14.6, 190), (15.2, 194.2), (15.1, 198.2), (13.6, 200.9),
    (11, 201.8), (8.6, 201), (7.4, 198), (7.8, 193.8), (7.6, 189.4),
]
OUTLINE_END = [
    (7.6, 182), (7, 170), (7.6, 160), (6.6, 152),
    (5, 140), (3, 125), (1.6, 112.4), (0, 109.4),
]

# Fine lines inside the silhouette: the parting of the fingers, and of the
# toes in the front view. Right side, mirrored.
FINGER_LINES = [[(33.6, 116), (33.9, 120.6)], [(35.4, 115.6), (35.6, 120.8)], [(37, 114.8), (36.8, 119.2)]]
TOE_LINES = [[(13.6, 199.2), (13.6, 201.4)], [(11, 199.4), (10.8, 201.8)]]

# Muscles: (anatomical id, data group or None, [shapes]). Data groups are
# the ids of the levels (LIST_ORDER); a part without a group is never
# coloured (intensity 0).
FRONT = [
    ("trapezius-upper", "traps", [[(6.3, 28.6), (10.5, 31.1), (16.5, 33.7), (9, 33.9), (6.4, 31.6)]]),
    ("deltoid-anterior", "delts", [[(19.5, 35.3), (24.5, 35.7), (28.2, 40.6), (28.6, 47), (26.5, 52), (24, 48), (21.2, 41.6)]]),
    ("pectoralis", "pecs", [[(1.6, 37.6), (10, 35.9), (17.5, 36.3), (21, 41.6), (20.6, 47.6), (16, 53), (8.5, 55.5), (2.6, 54.5), (1.4, 46)]]),
    ("biceps", "biceps", [[(22.6, 52.6), (26.6, 54.1), (29.2, 59.6), (29.4, 66), (27, 70.5), (24.2, 66.5), (22.6, 59)]]),
    ("forearm", "forearms", [[(27.8, 74.4), (31, 74.6), (34.6, 83), (36, 94), (34.8, 100.6), (33, 92.4), (29.8, 83.2)],
                             [(25.2, 76.2), (27.2, 79.6), (30.6, 90), (32, 100.4), (30.6, 101), (28, 92.6), (25, 83.2)]]),
    ("rectus-abdominis", "abs", [
        [(1.2, 58.2), (6.4, 57.8), (6.9, 61.6), (6.8, 65.4), (1.2, 65.6)],
        [(1.2, 67.4), (6.8, 67.2), (7, 71), (6.9, 74.6), (1.2, 74.8)],
        [(1.2, 76.6), (6.9, 76.4), (6.9, 80), (6.6, 83.6), (1.2, 83.8)],
        [(1.2, 85.6), (6.4, 85.4), (6, 91), (4.4, 96.6), (1.2, 99.8)]]),
    ("obliques", "abs", [[(8.8, 59.6), (14.8, 57.7), (16.4, 66), (16.2, 78), (15, 88), (11.8, 94), (9, 86.5), (8.4, 72)]]),
    ("rectus-femoris", "quads", [[(7.2, 108.6), (10.8, 104.8), (14, 108.4), (14.6, 122), (13.2, 135.4), (11.2, 142.6), (9.4, 136), (8, 122.4)]]),
    ("vastus-lateralis", "quads", [[(15.4, 104.8), (18.8, 110.4), (19.6, 124), (18, 138), (15.6, 147), (14, 142.2), (15.8, 128), (15.8, 112.4)]]),
    ("vastus-medialis", "quads", [[(7.6, 131.6), (10.2, 140.6), (12, 148.8), (8.8, 150.4), (6.6, 143)]]),
    ("adductors", None, [[(1.4, 110.4), (4.6, 109.2), (6.6, 120), (6.8, 130.6), (4.8, 134.6), (2.4, 124)]]),
    ("tibialis-anterior", None, [[(9.8, 162.2), (12.8, 160.6), (13.6, 168), (12.6, 180), (11.2, 186.2), (10.2, 178), (9.6, 168)]]),
    ("gastrocnemius-front", "calves", [[(14.6, 161.4), (17.4, 166.4), (17, 176), (15, 182), (14.6, 170)],
                                       [(7.8, 159.8), (9, 163.4), (8.8, 172), (7.9, 176.4), (7.4, 168)]]),
]

BACK = [
    ("trapezius", "traps", [[(0.8, 27.2), (5.6, 27.6), (11, 31.2), (18, 34.3), (13.5, 37.9), (8, 43), (4, 50), (0.8, 56)]]),
    ("deltoid-posterior", "delts", [[(19.6, 35.5), (24.6, 35.7), (28.4, 40.8), (28.4, 47.5), (25.6, 51), (22.6, 45.5), (20.4, 40)]]),
    ("triceps", "triceps", [[(22.6, 52.6), (26.8, 53.7), (29.6, 60), (29.4, 68), (27.4, 71.2), (24.4, 67), (22.8, 59)]]),
    ("forearm-back", "forearms", [[(27.8, 74.4), (31, 74.6), (34.6, 83), (36, 94), (34.8, 100.6), (33, 92.4), (29.8, 83.2)],
                                  [(25.2, 76.2), (27.2, 79.6), (30.6, 90), (32, 100.4), (30.6, 101), (28, 92.6), (25, 83.2)]]),
    ("latissimus", "lats", [[(6.2, 52.4), (12.6, 41.6), (19.4, 46), (20.4, 54), (18.6, 66), (15.4, 77), (11.4, 83.6), (8.8, 74), (7.2, 62)]]),
    ("erector-spinae", "erectors", [[(1.2, 60.2), (4.6, 57.2), (6.4, 70), (8.4, 82), (8.2, 91.8), (4, 93.6), (1.2, 93)]]),
    ("gluteus-medius", "glutes", [[(11.6, 90.4), (17.2, 88.8), (19.8, 95.6), (15.6, 94.4)]]),
    ("gluteus-maximus", "glutes", [[(1.4, 96.4), (8, 95), (14.6, 96), (19, 101), (19.6, 108.2), (16.4, 114.4), (9, 116.6), (1.4, 114)]]),
    ("biceps-femoris", "hamstrings", [[(11.6, 119), (17.4, 117.6), (18.8, 128), (17.4, 141), (14.8, 148.4), (12.8, 141), (12, 130)]]),
    ("semitendinosus", "hamstrings", [[(3.4, 119.6), (9.8, 119.2), (10.6, 130), (11.2, 142), (9.6, 149), (6.6, 143), (4.6, 131)]]),
    ("gastrocnemius", "calves", [[(7.4, 157.6), (11, 156.6), (11.6, 166), (10.8, 176), (9.2, 180), (7.8, 172), (7, 164)],
                                 [(12.4, 156.6), (16, 157.6), (17.6, 164), (16.6, 173), (14, 178), (12.6, 168)]]),
]

VIEW_W, VIEW_H = 168, 210
CENTRES = (42, 126)   # x of the front and of the back figure
TOP = 3.5

# Theme values, for previews only: the product reads them from tokens.css.
PREVIEW = {
    "light": {"body-fill": "#f1f5f9", "body-stroke": "#94a3b8", "off": "#e2e8f0",
              1: ("#f0872b", "#d87a27"), 2: ("#cf4f0a", "#ba4709"), 3: ("#8a2108", "#7c1e07")},
    "dark": {"body-fill": "#cbd2da", "body-stroke": "#7d8a9b", "off": "#bac3ce",
             1: ("#f0872b", "#d87a27"), 2: ("#cf4f0a", "#ba4709"), 3: ("#8a2108", "#7c1e07")},
}


def smooth(points):
    """Closed Catmull-Rom curve through the points, as SVG cubic segments."""
    n = len(points)
    d = f"M{points[0][0]:.1f} {points[0][1]:.1f}"
    for i in range(n):
        p0, p1, p2, p3 = points[i - 1], points[i], points[(i + 1) % n], points[(i + 2) % n]
        c1 = (p1[0] + (p2[0] - p0[0]) / 6, p1[1] + (p2[1] - p0[1]) / 6)
        c2 = (p2[0] - (p3[0] - p1[0]) / 6, p2[1] - (p3[1] - p1[1]) / 6)
        d += f"C{c1[0]:.1f} {c1[1]:.1f} {c2[0]:.1f} {c2[1]:.1f} {p2[0]:.1f} {p2[1]:.1f}"
    return d + "Z"


def place(points, cx, side):
    return [(cx + side * x, TOP + y) for x, y in points]


def outline(cx, foot):
    right = place(OUTLINE_TOP + HAND + OUTLINE_MID + foot + OUTLINE_END, cx, 1)
    left = [(2 * cx - x, y) for x, y in reversed(right[1:-1])]
    return smooth(right + left)


def details(cx, front):
    lines = FINGER_LINES + (TOE_LINES if front else [])
    d = ""
    for side in (1, -1):
        for line in lines:
            pts = place(line, cx, side)
            d += f"M{pts[0][0]:.1f} {pts[0][1]:.1f}L{pts[1][0]:.1f} {pts[1][1]:.1f}"
    return d


NECK = [(-4.6, 22.4), (4.6, 22.4), (5.2, 30.2), (-5.2, 30.2)]


PALETTES = ("volume", "priority")


def defs():
    """The gradients, once per page (they are shared by every map on it)."""
    g = ['<svg class="bm-defs" aria-hidden="true" focusable="false"><defs>']
    for k in (1, 2, 3):
        g.append(f'<radialGradient id="bm-grad-{k}" cx="50%" cy="45%" r="62%">'
                 f'<stop offset="0" class="bm-stop-{k}-core"/><stop offset="1" class="bm-stop-{k}-edge"/></radialGradient>')
    # The palettes of the muscle review (ADR 0039) share the defs: one more set of gradients each.
    for palette in PALETTES:
        for k in (1, 2, 3):
            g.append(f'<radialGradient id="bm-{palette}-{k}" cx="50%" cy="45%" r="62%">'
                     f'<stop offset="0" class="bm-stop-{palette}-{k}-core"/><stop offset="1" class="bm-stop-{palette}-{k}-edge"/></radialGradient>')
    g.append('<linearGradient id="bm-neck-fade" x1="0" y1="0" x2="0" y2="1">'
             '<stop offset="0" class="bm-stop-neck-top"/><stop offset="1" class="bm-stop-neck-bottom"/></linearGradient>')
    g.append("</defs></svg>")
    return "".join(g)


def render(levels=None, prefix="", cls="bodymap", data=True):
    """The map as inline SVG. levels: {data group: 1..3}. prefix keeps ids
    unique when several maps share a page. Each muscle is a <g> with a
    semantic id ("quads" parts are rectus-femoris, vastus-lateralis and
    vastus-medialis), its data group and its intensity."""
    levels = levels or {}
    out = [f'<svg class="{cls}" viewBox="0 0 {VIEW_W} {VIEW_H}" aria-hidden="true" focusable="false">']
    for view, cx, name in ((FRONT, CENTRES[0], "front"), (BACK, CENTRES[1], "back")):
        out.append(f'<g id="{prefix}{name}">')
        out.append(f'<path class="bm-body" d="{outline(cx, FOOT_FRONT if name == "front" else FOOT_BACK)}"/>')
        out.append(f'<path class="bm-detail" d="{details(cx, name == "front")}"/>')
        out.append(f'<path class="bm-neck" d="{smooth([(cx + x, TOP + y) for x, y in NECK])}"/>')
        for side, side_name in ((1, "right"), (-1, "left")):
            for anat, group, shapes in view:
                lvl = levels.get(group, 0) if group else 0
                attrs = f' data-muscle="{group}"' if (data and group) else ""
                out.append(f'<g id="{prefix}{anat}-{side_name}"{attrs} data-intensity="{lvl}">'
                           + "".join(f'<path d="{smooth(place(s, cx, side))}"/>' for s in shapes) + "</g>")
        out.append("</g>")
    out.append("</svg>")
    return "".join(out)


def preview(levels, theme):
    """A standalone SVG with the colours of a theme written in, for looking
    at the drawing outside a browser. Never used by the product."""
    t = PREVIEW[theme]
    svg = render(levels, data=False)
    grads = "".join(
        f'<radialGradient id="p{k}" cx="50%" cy="45%" r="62%"><stop offset="0" stop-color="{t[k][0]}"/><stop offset="1" stop-color="{t[k][1]}"/></radialGradient>'
        for k in (1, 2, 3))
    svg = svg.replace('aria-hidden="true" focusable="false">', f'xmlns="http://www.w3.org/2000/svg"><defs>{grads}</defs>', 1)
    svg = svg.replace('class="bm-body"', f'fill="{t["body-fill"]}" stroke="{t["body-stroke"]}" stroke-width="0.9"')
    svg = svg.replace('class="bm-detail"', f'fill="none" stroke="{t["body-stroke"]}" stroke-width="0.4" stroke-linecap="round" stroke-opacity="0.7"')
    svg = svg.replace('class="bm-neck"', f'fill="{t["off"]}" fill-opacity="0.5"')
    svg = svg.replace('data-intensity="0"', f'fill="{t["off"]}"')
    for k in (1, 2, 3):
        svg = svg.replace(f'data-intensity="{k}"', f'fill="url(#p{k})"')
    return svg


# --------------------------------------------------------------------------
# The catalogue. Levels: 3 principal, 2 secondary, 1 support. Sources and
# reasoning: ../components/muscle-map.md.

MUSCLE_FR = {
    "quads": "Quadriceps", "glutes": "Fessiers", "hamstrings": "Ischio-jambiers",
    "calves": "Mollets", "erectors": "Lombaires", "abs": "Abdominaux",
    "lats": "Grand dorsal", "traps": "Trapèzes", "pecs": "Pectoraux",
    "delts": "Épaules", "biceps": "Biceps", "triceps": "Triceps", "forearms": "Avant-bras",
}
LIST_ORDER = ["quads", "glutes", "hamstrings", "calves", "erectors", "abs", "lats",
              "traps", "pecs", "delts", "biceps", "triceps", "forearms"]

FAMILIES = ["Squat", "Deadlift", "Press", "Clean", "Snatch"]

LIFTS = [
    ("Back squat", "Squat", {"quads": 3, "glutes": 3, "hamstrings": 2, "erectors": 2, "abs": 1, "calves": 1}),
    ("Front squat", "Squat", {"quads": 3, "glutes": 3, "erectors": 2, "abs": 2, "traps": 1, "hamstrings": 1, "calves": 1}),
    ("Overhead squat", "Squat", {"quads": 3, "glutes": 3, "abs": 2, "erectors": 2, "delts": 2, "traps": 2, "triceps": 1, "hamstrings": 1}),
    ("Thruster", "Squat", {"quads": 3, "glutes": 3, "delts": 3, "triceps": 2, "erectors": 2, "abs": 2, "traps": 1}),
    ("Deadlift", "Deadlift", {"glutes": 3, "hamstrings": 3, "erectors": 3, "quads": 2, "traps": 2, "lats": 2, "forearms": 2, "calves": 1, "abs": 1}),
    ("Sumo deadlift", "Deadlift", {"quads": 3, "glutes": 3, "erectors": 3, "hamstrings": 2, "traps": 2, "lats": 2, "forearms": 2, "abs": 1}),
    ("Romanian deadlift", "Deadlift", {"hamstrings": 3, "glutes": 3, "erectors": 3, "lats": 2, "forearms": 2, "traps": 1, "abs": 1}),
    ("Hip thrust", "Deadlift", {"glutes": 3, "hamstrings": 2, "quads": 2, "erectors": 1, "abs": 1}),
    ("Bench press", "Press", {"pecs": 3, "triceps": 3, "delts": 2, "lats": 1, "forearms": 1}),
    ("Strict press", "Press", {"delts": 3, "triceps": 2, "abs": 2, "glutes": 1, "erectors": 1, "traps": 1, "pecs": 1}),
    ("Push press", "Press", {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Push jerk", "Press", {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Split jerk", "Press", {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Clean", "Clean", {"glutes": 3, "quads": 2, "hamstrings": 2, "erectors": 2, "traps": 2, "delts": 2, "calves": 1, "abs": 1, "forearms": 1}),
    ("Squat clean", "Clean", {"glutes": 3, "quads": 2, "hamstrings": 2, "erectors": 2, "traps": 2, "delts": 2, "calves": 1, "abs": 1, "forearms": 1}),
    ("Power clean", "Clean", {"glutes": 3, "quads": 2, "hamstrings": 2, "erectors": 2, "traps": 2, "delts": 2, "calves": 1, "abs": 1, "forearms": 1}),
    ("Hang power clean", "Clean", {"glutes": 3, "quads": 2, "hamstrings": 2, "erectors": 2, "traps": 2, "delts": 2, "calves": 1, "abs": 1, "forearms": 1}),
    ("Hang clean", "Clean", {"glutes": 3, "quads": 2, "hamstrings": 2, "erectors": 2, "traps": 2, "delts": 2, "calves": 1, "abs": 1, "forearms": 1}),
    ("Muscle clean", "Clean", {"delts": 3, "traps": 3, "glutes": 2, "hamstrings": 2, "erectors": 2, "abs": 1, "forearms": 1}),
    ("Clean and jerk", "Clean", {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "delts": 2, "triceps": 2, "hamstrings": 2, "calves": 2, "abs": 2}),
    ("Snatch", "Snatch", {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "delts": 2, "triceps": 2, "hamstrings": 2, "abs": 2, "calves": 2}),
    ("Power snatch", "Snatch", {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "delts": 2, "triceps": 2, "abs": 2, "calves": 2}),
    ("Hang power snatch", "Snatch", {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "delts": 2, "triceps": 2, "abs": 2, "calves": 1}),
    ("Sots press", "Snatch", {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 2}),
]


# Movements that are not lifts (#60): listed on AMRAP, For Time and EMOM
# parts, no family, no rep-max. Same levels and sources as the lifts.
MOVEMENTS = [
    ("Run", {"quads": 3, "glutes": 3, "calves": 3, "hamstrings": 2, "abs": 1, "erectors": 1}),
    ("Ski erg", {"lats": 3, "triceps": 3, "abs": 3, "delts": 2, "pecs": 2, "glutes": 2, "quads": 1, "erectors": 1, "forearms": 1}),
    ("Bike erg", {"quads": 3, "glutes": 3, "calves": 2, "hamstrings": 2, "abs": 1, "erectors": 1}),
    ("Row erg", {"quads": 3, "glutes": 3, "lats": 3, "hamstrings": 2, "erectors": 2, "biceps": 2, "traps": 2, "abs": 1, "delts": 1, "forearms": 1, "calves": 1}),
    ("Echo bike", {"quads": 3, "glutes": 3, "hamstrings": 2, "triceps": 2, "delts": 2, "lats": 2, "biceps": 2, "calves": 1, "pecs": 1, "abs": 1, "forearms": 1}),
    ("Pull-up", {"lats": 3, "biceps": 3, "traps": 2, "pecs": 2, "forearms": 2, "delts": 1, "abs": 1, "erectors": 1}),
    ("Chest-to-bar pull-up", {"lats": 3, "biceps": 3, "traps": 2, "pecs": 2, "forearms": 2, "delts": 2, "abs": 2}),
    ("Muscle-up", {"lats": 3, "triceps": 3, "biceps": 2, "pecs": 2, "delts": 2, "traps": 2, "forearms": 2, "abs": 1}),
    ("Box muscle-up", {"lats": 3, "triceps": 3, "biceps": 2, "pecs": 2, "delts": 2, "traps": 2, "forearms": 2, "abs": 1, "quads": 1}),
    ("Kipping muscle-up", {"lats": 3, "triceps": 3, "biceps": 2, "pecs": 2, "delts": 2, "traps": 2, "forearms": 2, "abs": 2, "glutes": 1}),
    ("Ring muscle-up", {"lats": 3, "triceps": 3, "biceps": 3, "pecs": 2, "delts": 2, "traps": 2, "forearms": 2, "abs": 1}),
    ("Ring row", {"lats": 3, "biceps": 3, "traps": 3, "delts": 2, "erectors": 1, "abs": 1, "glutes": 1, "forearms": 1}),
    ("Burpee", {"quads": 3, "glutes": 3, "pecs": 2, "triceps": 2, "delts": 2, "abs": 2, "calves": 2, "hamstrings": 1, "erectors": 1}),
    ("Burpee broad jump", {"glutes": 3, "quads": 3, "calves": 3, "hamstrings": 2, "pecs": 2, "triceps": 2, "delts": 2, "abs": 2, "erectors": 1}),
    ("Burpee over the bar", {"quads": 3, "glutes": 3, "pecs": 2, "triceps": 2, "delts": 2, "abs": 2, "calves": 2, "hamstrings": 1, "erectors": 1}),
    ("Handstand push-up", {"delts": 3, "triceps": 3, "traps": 2, "pecs": 1, "abs": 1, "erectors": 1, "forearms": 1}),
    ("Pike push-up", {"delts": 3, "triceps": 3, "traps": 2, "pecs": 1, "abs": 1, "erectors": 1, "forearms": 1}),
    ("Wall walk", {"delts": 3, "traps": 2, "triceps": 2, "abs": 2, "forearms": 1, "pecs": 1, "erectors": 1, "glutes": 1}),
    ("Air squat", {"quads": 3, "glutes": 2, "hamstrings": 1, "erectors": 1, "abs": 1, "calves": 1}),
    ("Push-up", {"pecs": 3, "triceps": 3, "delts": 2, "abs": 2, "erectors": 1, "glutes": 1, "quads": 1}),
    ("Knee push-up", {"pecs": 3, "triceps": 3, "delts": 2, "abs": 1}),
    ("Wall ball", {"quads": 3, "glutes": 3, "delts": 3, "triceps": 2, "abs": 2, "erectors": 2, "traps": 1, "calves": 1}),
    ("Single under", {"calves": 3, "quads": 2, "hamstrings": 1, "glutes": 1, "abs": 1, "delts": 1, "forearms": 1}),
    ("Double under", {"calves": 3, "quads": 2, "glutes": 2, "forearms": 2, "hamstrings": 1, "delts": 1, "abs": 1}),
    ("Bicep curl", {"biceps": 3, "forearms": 2, "delts": 1}),
    ("Russian twist", {"abs": 3}),
    ("American kettlebell swing", {"glutes": 3, "hamstrings": 3, "erectors": 2, "abs": 2, "delts": 2, "forearms": 2, "traps": 1, "lats": 1, "quads": 1}),
    ("Russian kettlebell swing", {"glutes": 3, "hamstrings": 3, "erectors": 2, "forearms": 2, "delts": 1, "abs": 1, "quads": 1}),
    ("Farmer carry", {"forearms": 3, "traps": 3, "erectors": 2, "abs": 2, "glutes": 2, "quads": 1, "calves": 1}),
    ("Handstand walk", {"delts": 3, "traps": 3, "forearms": 3, "triceps": 2, "abs": 2, "erectors": 1, "pecs": 1}),
    ("Walking lunge", {"quads": 3, "glutes": 3, "hamstrings": 2, "erectors": 1, "abs": 1, "calves": 1}),
    ("Front lunge", {"quads": 3, "glutes": 3, "hamstrings": 2, "calves": 1, "abs": 1, "erectors": 1}),
    ("Back lunge", {"glutes": 3, "quads": 3, "hamstrings": 2, "calves": 1, "abs": 1, "erectors": 1}),
    ("Front rack lunge", {"quads": 3, "glutes": 3, "hamstrings": 2, "erectors": 2, "abs": 2, "calves": 1, "delts": 1, "traps": 1}),
    ("Overhead lunge", {"quads": 3, "glutes": 3, "delts": 2, "traps": 2, "abs": 2, "erectors": 2, "hamstrings": 2, "triceps": 1, "calves": 1}),
    ("Devil press", {"glutes": 3, "erectors": 3, "hamstrings": 2, "quads": 2, "delts": 2, "traps": 2, "triceps": 2, "pecs": 2, "abs": 2, "forearms": 1, "calves": 1}),
    ("Box step-up", {"quads": 3, "glutes": 3, "hamstrings": 2, "calves": 1, "abs": 1, "erectors": 1}),
    ("Box jump over", {"quads": 3, "glutes": 3, "calves": 3, "hamstrings": 2, "abs": 1, "erectors": 1, "delts": 1}),
    ("Toes-to-bar", {"abs": 3, "lats": 2, "forearms": 2, "quads": 1, "delts": 1}),
    ("Box jump", {"quads": 3, "glutes": 3, "calves": 3, "hamstrings": 2, "erectors": 1, "abs": 1}),
    ("Box chest-to-bar pull-up", {"lats": 3, "biceps": 3, "abs": 2, "traps": 2, "pecs": 2, "delts": 2, "forearms": 2}),
    ("Single-leg box pull-up", {"lats": 3, "biceps": 3, "traps": 2, "pecs": 2, "forearms": 2, "erectors": 1, "abs": 1, "delts": 1}),
    ("Single-leg box chest-to-bar pull-up", {"lats": 3, "biceps": 3, "abs": 2, "traps": 2, "pecs": 2, "delts": 2, "forearms": 2}),
    ("Single-leg box muscle-up", {"lats": 3, "triceps": 3, "traps": 2, "pecs": 2, "delts": 2, "biceps": 2, "forearms": 2, "quads": 1, "abs": 1}),
    ("Box knee raise", {"abs": 3, "forearms": 2, "quads": 1, "lats": 1}),
    ("Plank", {"abs": 3, "delts": 1, "quads": 1}),
    ("Side plank", {"abs": 3, "erectors": 2, "glutes": 1, "delts": 1}),
    ("Hollow hold", {"abs": 3, "quads": 1}),
    ("Arch hold", {"erectors": 3, "glutes": 2, "hamstrings": 1, "delts": 1, "traps": 1}),
    ("L-sit", {"abs": 3, "quads": 3, "triceps": 2, "delts": 1, "lats": 1, "forearms": 1}),
    ("Handstand hold", {"delts": 3, "traps": 3, "triceps": 2, "forearms": 2, "erectors": 1, "abs": 1}),
    ("Wall sit", {"quads": 3, "glutes": 2, "hamstrings": 1, "calves": 1}),
    ("Dead hang", {"forearms": 3, "lats": 1, "traps": 1, "delts": 1}),
    ("Chin-over-bar hold", {"lats": 3, "biceps": 3, "traps": 2, "forearms": 2, "abs": 1, "pecs": 1}),
    ("Ring support hold", {"triceps": 3, "pecs": 2, "delts": 2, "abs": 1, "traps": 1, "forearms": 1}),
    ("Front rack hold", {"abs": 3, "erectors": 3, "traps": 2, "delts": 2, "quads": 1, "glutes": 1}),
    ("Overhead hold", {"delts": 3, "traps": 3, "triceps": 2, "abs": 2, "erectors": 2, "glutes": 1, "forearms": 1}),
    # Data requests from athletes (chalker-feedbacks#8, #9).
    ("Plate row", {"lats": 3, "traps": 3, "biceps": 2, "forearms": 2, "erectors": 2, "delts": 1, "hamstrings": 1, "abs": 1}),
    ("Offset push-up", {"pecs": 3, "triceps": 3, "delts": 2, "abs": 2, "erectors": 1, "glutes": 1, "quads": 1}),
    # The benchmarks' movements that were missing (#615, ADR 0047).
    ("Sit-up", {"abs": 3}),
    ("Jumping pull-up", {"lats": 3, "biceps": 3, "traps": 2, "forearms": 2, "quads": 2, "glutes": 1, "calves": 1, "abs": 1}),
    # Data request from an athlete (chalker-feedbacks#16).
    ("Snatch Grip Bent over Row", {"lats": 3, "traps": 3, "biceps": 2, "erectors": 2, "forearms": 2, "delts": 2, "hamstrings": 1, "abs": 1}),
    # Data request from an athlete (chalker-feedbacks#20, #793).
    ("Half wall walk", {"delts": 3, "traps": 2, "triceps": 2, "abs": 2, "forearms": 1, "pecs": 1, "erectors": 1, "glutes": 1}),
    # Data request from an athlete (chalker-feedbacks#25).
    ("DB Snatch", {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "abs": 2, "delts": 2, "triceps": 2, "calves": 1, "forearms": 1}),
    # Added in the app by the owner, whose request did not leave the phone (2027-01-01).
    ("DB Front squat", {"quads": 3, "glutes": 3, "erectors": 2, "abs": 2, "hamstrings": 1, "calves": 1, "traps": 1, "delts": 1}),
    # Added in the app by the owner, without a load (#1413).
    ("DB Power clean", {"glutes": 3, "quads": 2, "hamstrings": 2, "erectors": 2, "traps": 2, "delts": 2, "calves": 1, "abs": 1, "forearms": 1}),
    ("DB Hang power clean", {"glutes": 3, "quads": 2, "hamstrings": 2, "erectors": 2, "traps": 2, "delts": 2, "calves": 1, "abs": 1, "forearms": 1}),
]


# Groups of the movement picker (#60), in display order, as the box sorts
# its exercises: Cardio, Gym, Haltéro. Every lift is in "weights" (Haltéro)
# too. French names are resources of the app.
MOVEMENT_GROUPS = {
    "cardio": ["Run", "Row erg", "Ski erg", "Bike erg", "Echo bike", "Single under", "Double under"],
    "gymnastics": ["Pull-up", "Chest-to-bar pull-up", "Muscle-up", "Box muscle-up", "Kipping muscle-up", "Ring muscle-up", "Ring row", "Handstand push-up", "Pike push-up", "Handstand walk", "Wall walk", "Half wall walk", "Air squat", "Push-up", "Knee push-up", "Burpee", "Burpee broad jump", "Burpee over the bar", "Walking lunge", "Front lunge", "Back lunge", "Box step-up", "Box jump over", "Russian twist", "Toes-to-bar", "Box jump", "Box chest-to-bar pull-up", "Single-leg box pull-up", "Single-leg box chest-to-bar pull-up", "Single-leg box muscle-up", "Box knee raise", "Plank", "Side plank", "Hollow hold", "Arch hold", "L-sit", "Handstand hold", "Wall sit", "Dead hang", "Chin-over-bar hold", "Ring support hold", "Offset push-up", "Sit-up", "Jumping pull-up"],
    "weights": ["Wall ball", "American kettlebell swing", "Russian kettlebell swing", "Farmer carry", "Devil press", "Bicep curl", "Front rack lunge", "Overhead lunge", "Front rack hold", "Overhead hold", "Plate row", "Snatch Grip Bent over Row", "DB Snatch", "DB Front squat", "DB Power clean", "DB Hang power clean"],
}
GROUP_OF = {name: group for group, names in MOVEMENT_GROUPS.items() for name in names}
assert sorted(GROUP_OF) == sorted(name for name, _ in MOVEMENTS), "every movement needs exactly one group"


def entry(head, muscles):
    levels = {k: [MUSCLE_FR[m] for m in LIST_ORDER if muscles.get(m) == k] for k in (3, 2, 1)}
    return {**head, "map": muscles,
            "principal": levels[3], "secondary": levels[2], "support": levels[1]}


def lift_data():
    return [entry({"lift": name, "family": family}, muscles) for name, family, muscles in LIFTS]


def movement_data():
    return [entry({"movement": name, "group": GROUP_OF[name]}, muscles) for name, muscles in MOVEMENTS]


def main():
    ref = ('<!-- Reference markup of the muscle map. The page carries the <defs> SVG\n'
           '     once, then one map per lift: every muscle <g> takes data-intensity\n'
           '     0 to 3 from the lift\'s levels; ids take a prefix when several maps\n'
           '     share a page. Colours come from tokens.css through chalker.css. -->\n')
    with open(os.path.join(ASSETS, "body-map.svg"), "w", encoding="utf-8") as f:
        f.write('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d">\n' % (VIEW_W, VIEW_H) + ref
                + defs().replace('<svg class="bm-defs" aria-hidden="true" focusable="false">', "").replace("</svg>", "")
                + "\n" + render() + "\n</svg>\n")
    with open(os.path.join(ASSETS, "lifts.json"), "w", encoding="utf-8") as f:
        json.dump({"families": FAMILIES, "groups": list(MOVEMENT_GROUPS), "lifts": lift_data(), "movements": movement_data()}, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(f"body-map.svg and lifts.json ({len(LIFTS)} lifts, {len(MOVEMENTS)} movements) written to {ASSETS}")


if __name__ == "__main__":
    main()
