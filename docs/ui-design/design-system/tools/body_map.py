#!/usr/bin/env python3
"""Generate the muscle map: a flat front and back body chart whose muscles
are coloured by how much a lift works them, on three levels.

Design tool, NOT application code. It writes:

- ../assets/body-map.svg: the reference drawing, every part neutral, each
  muscle part carrying data-muscle="<id>". The application renders this
  markup inline and adds bm-1, bm-2 or bm-3 to the parts of a lift's
  muscles; chalker.css colours them from the tokens (both themes).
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
# The drawing. Units: a body 200 tall, centre line at x = 0, y down. Each
# part is a closed smooth curve through the given points. Parts marked
# mirror are drawn on both sides (the points give the side x > 0). Parts
# never touch: the gaps between them are what draws the body.

FRONT = [
    # (muscle id or None, mirror, points)
    (None, False, [(0, 3), (7, 5), (9, 13), (7, 21), (0, 24), (-7, 21), (-9, 13), (-7, 5)]),          # head
    (None, False, [(-4.5, 25.5), (4.5, 25.5), (5, 30), (0, 31.5), (-5, 30)]),                          # neck
    ("traps", True, [(6.5, 28), (11, 31), (17, 33.5), (8, 33.5)]),
    ("delts", True, [(19, 34), (24.5, 35), (28.5, 41), (28, 49.5), (24.5, 52), (21.5, 45), (19.5, 39)]),
    ("pecs", True, [(1.5, 37), (16.5, 35.5), (20.5, 40.5), (20, 49), (13, 55.5), (3, 55), (1.2, 46)]),
    (None, True, [(22.5, 53), (26, 54.5), (28.8, 60), (28.8, 67.5), (26.5, 71.5), (23.6, 66), (22.4, 58)]),  # biceps
    ("forearms", True, [(26.5, 74), (30, 74.5), (33.8, 84), (35, 95.5), (33.5, 102), (30.5, 101), (28.6, 91.5), (25.8, 82)]),
    (None, True, [(30.5, 104.5), (34, 104.5), (36, 112.5), (33.5, 118.5), (30.5, 116), (29.6, 110)]),    # hand
    ("abs", True, [(1.3, 58), (7.2, 58), (7.4, 65.5), (1.3, 65.5)]),
    ("abs", True, [(1.3, 67.5), (7.4, 67.5), (7.4, 75), (1.3, 75)]),
    ("abs", True, [(1.3, 77), (7.4, 77), (7.2, 84.5), (1.3, 84.5)]),
    ("abs", True, [(1.3, 86.5), (7, 86.5), (5.5, 97), (1.3, 100)]),
    ("abs", True, [(9.2, 59), (15.5, 57.5), (17, 71), (16, 85), (12, 93), (9.2, 84), (8.8, 70)]),       # obliques
    ("quads", True, [(4.5, 108), (9.5, 103.5), (16, 102.5), (19, 111.5), (19, 128), (16.3, 144.5), (11.3, 149.5), (7.2, 145), (5.2, 130), (3.4, 118)]),
    (None, True, [(1, 107), (3, 107.5), (4.4, 126), (5.6, 139), (3, 133), (1, 119)]),                  # adductors
    (None, True, [(7.5, 151.5), (14.6, 149.5), (16.2, 156.5), (12.3, 160.8), (8.3, 158.8)]),            # knee
    (None, True, [(8.4, 162.5), (13.2, 161), (14.3, 171), (13.2, 185.5), (11, 189.5), (9.3, 182), (8.3, 171)]),  # shin
    ("calves", True, [(15.2, 161.5), (18, 166.5), (17.4, 177.5), (15.2, 184), (15.6, 171)]),
    (None, True, [(8.2, 192), (12.8, 191.2), (15, 196.5), (13, 200.5), (7.5, 200.5), (7, 196)]),       # foot
]

BACK = [
    (None, False, [(0, 3), (7, 5), (9, 13), (7, 21), (0, 24), (-7, 21), (-9, 13), (-7, 5)]),          # head
    (None, False, [(-4.5, 25.5), (4.5, 25.5), (4.5, 27.5), (-4.5, 27.5)]),                              # neck
    ("traps", True, [(0.8, 28.5), (6, 28.8), (17.5, 34), (12, 38.5), (6, 46.5), (0.8, 53)]),
    ("delts", True, [(19.2, 35), (24.6, 35.2), (28.6, 41), (28, 49.5), (24.2, 52), (21.4, 44.5)]),
    ("lats", True, [(7, 48.5), (13, 40.5), (19.8, 45), (20.6, 55), (18, 68), (12.5, 80), (8.6, 73.5), (7.2, 60)]),
    ("erectors", True, [(1, 62), (5.6, 58.5), (7.4, 73.5), (9.8, 86.5), (6, 92), (1, 92)]),
    ("triceps", True, [(22.4, 52.5), (27, 53.8), (29.6, 60.5), (29, 69.8), (26.2, 72), (23.2, 64)]),
    ("forearms", True, [(26.5, 74), (30, 74.5), (33.8, 84), (35, 95.5), (33.5, 102), (30.5, 101), (28.6, 91.5), (25.8, 82)]),
    (None, True, [(30.5, 104.5), (34, 104.5), (36, 112.5), (33.5, 118.5), (30.5, 116), (29.6, 110)]),    # hand
    (None, True, [(11, 84), (17, 82), (19.2, 92), (12, 92.5)]),                                         # obliques, from behind
    ("glutes", True, [(1.5, 95.5), (9, 94.5), (17.2, 95), (20, 104), (17, 113.5), (9, 116), (1.5, 112.5)]),
    ("hamstrings", True, [(3.8, 118.5), (10, 118), (17.4, 116.5), (18.4, 128), (16.2, 145), (11.2, 149.5), (7, 146), (5, 132)]),
    (None, True, [(7.5, 151.5), (14.6, 151), (15.6, 156), (11.5, 157), (8, 156)]),                      # back of the knee
    ("calves", True, [(7.6, 158.5), (14.6, 158), (17.4, 165), (16.2, 175.5), (13, 183), (10, 180), (8.2, 169)]),
    (None, True, [(10.2, 184), (13.4, 184.5), (13, 190.5), (10.6, 190.5)]),                             # achilles
    (None, True, [(8.5, 192.5), (13, 192), (14.6, 197.5), (12.5, 200.5), (8.5, 200.5)]),               # heel
]

VIEW_W, VIEW_H = 150, 210
CENTRES = (37, 113)   # x of the front and of the back figure
TOP = 4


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


def parts(view, cx):
    for muscle, mirror, pts in view:
        sides = (1, -1) if mirror else (1,)
        for s in sides:
            yield muscle, smooth([(cx + s * x, TOP + y) for x, y in pts])


def render(levels=None, cls="bodymap", data=False):
    """The map as inline SVG. levels: {muscle id: 1..3}. With data=True,
    each muscle part carries data-muscle (the reference drawing)."""
    levels = levels or {}
    out = [f'<svg class="{cls}" viewBox="0 0 {VIEW_W} {VIEW_H}" aria-hidden="true" focusable="false">']
    for view, cx, name in ((FRONT, CENTRES[0], "front"), (BACK, CENTRES[1], "back")):
        out.append("<g>")
        for muscle, d in parts(view, cx):
            lvl = levels.get(muscle) if muscle else None
            c = "bm-part" + (f" bm-{lvl}" if lvl else "")
            attr = f' data-muscle="{muscle}"' if (data and muscle) else ""
            out.append(f'<path class="{c}"{attr} d="{d}"/>')
        out.append("</g>")
    out.append("</svg>")
    return "".join(out) if not data else "\n".join(out) + "\n"


# --------------------------------------------------------------------------
# The catalogue. Levels: 3 principal, 2 secondary, 1 support. Sources and
# reasoning: ../components/muscle-map.md.

MUSCLE_FR = {
    "quads": "Quadriceps", "glutes": "Fessiers", "hamstrings": "Ischio-jambiers",
    "calves": "Mollets", "erectors": "Lombaires", "abs": "Abdominaux",
    "lats": "Grand dorsal", "traps": "Trapèzes", "pecs": "Pectoraux",
    "delts": "Épaules", "triceps": "Triceps", "forearms": "Avant-bras",
}
LIST_ORDER = ["quads", "glutes", "hamstrings", "calves", "erectors", "abs", "lats",
              "traps", "pecs", "delts", "triceps", "forearms"]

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
    ("Strict press", "Press", {"delts": 3, "triceps": 3, "traps": 2, "abs": 2, "pecs": 1, "erectors": 1, "glutes": 1}),
    ("Push press", "Press", {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Push jerk", "Press", {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Split jerk", "Press", {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 1, "calves": 1}),
    ("Clean", "Clean", {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "hamstrings": 2, "calves": 2, "forearms": 1, "abs": 1}),
    ("Squat clean", "Clean", {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "hamstrings": 2, "calves": 2, "forearms": 1, "abs": 1}),
    ("Power clean", "Clean", {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "calves": 2, "forearms": 1, "abs": 1}),
    ("Hang power clean", "Clean", {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "calves": 2, "forearms": 1, "abs": 1}),
    ("Clean and jerk", "Clean", {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "delts": 2, "triceps": 2, "hamstrings": 2, "calves": 2, "abs": 2}),
    ("Snatch", "Snatch", {"quads": 3, "glutes": 3, "erectors": 3, "traps": 3, "delts": 2, "triceps": 2, "hamstrings": 2, "abs": 2, "calves": 2}),
    ("Power snatch", "Snatch", {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "delts": 2, "triceps": 2, "abs": 2, "calves": 2}),
    ("Hang power snatch", "Snatch", {"glutes": 3, "erectors": 3, "traps": 3, "quads": 2, "hamstrings": 2, "delts": 2, "triceps": 2, "abs": 2, "calves": 1}),
    ("Sots press", "Snatch", {"delts": 3, "triceps": 3, "quads": 2, "glutes": 2, "traps": 2, "abs": 2, "erectors": 2}),
]


def lift_data():
    out = []
    for name, family, muscles in LIFTS:
        levels = {k: [MUSCLE_FR[m] for m in LIST_ORDER if muscles.get(m) == k] for k in (3, 2, 1)}
        out.append({"lift": name, "family": family, "map": muscles,
                    "principal": levels[3], "secondary": levels[2], "support": levels[1]})
    return out


def main():
    with open(os.path.join(ASSETS, "body-map.svg"), "w", encoding="utf-8") as f:
        f.write(render(data=True).replace('<svg class="bodymap"', '<svg xmlns="http://www.w3.org/2000/svg" class="bodymap"', 1))
    with open(os.path.join(ASSETS, "lifts.json"), "w", encoding="utf-8") as f:
        json.dump({"families": FAMILIES, "lifts": lift_data()}, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(f"body-map.svg and lifts.json ({len(LIFTS)} lifts) written to {ASSETS}")


if __name__ == "__main__":
    main()
