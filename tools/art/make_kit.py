"""Builds the forest kit in the cel-shaded style, one asset at a time (they replace the first low-poly pass).

  blender --background --python tools/art/make_kit.py -- [asset ...]     (default: all of them)
Each asset keeps the size, origin and material names of the one it replaces, so levels place it the same
way and ForestKit still tints it with the area's palette (dying / restored): the material gives the hue,
the painted vertex colors give the light and dark inside it (they multiply). Surfaces are smooth, for the
toon shader's bands and the outline. Assets are about 1 unit big; the game scales them up.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector, noise

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from toon_kit import UP, Part, apply_modifier, fuse, paint, paint_vertices, smoothstep  # noqa: E402

OUT = os.path.join(os.getcwd(), "Assets", "Models")


def grey(v):
    """A neutral vertex color: how light this spot is, leaving the hue to the material."""
    return Vector((v, v, v))


def warm(v, t=0.0):
    """A vertex color a little warmer (t > 0) or cooler (t < 0) than neutral."""
    return Vector((v * (1 + 0.06 * t), v, v * (1 - 0.08 * t)))


def cap_height(profile, r):
    """Height of a lathed cap's upper surface at radius r (profile goes outward over the top first)."""
    top = [p for p in profile[:7]]
    for (r0, z0), (r1, z1) in zip(top, top[1:]):
        if r0 <= r <= r1:
            return z0 + (z1 - z0) * (r - r0) / (r1 - r0)
    return top[-1][1]


# ---------------------------------------------------------------- mushroom
def mushroom():
    """A fat toadstool to climb: a soft dome cap with a rolled lip, raised warts, gills under it, a
    bulbous stalk with a torn ring, and two babies at its foot. About 1 tall; cap about 1.1 wide."""
    random.seed(21)
    cap_mat, stem_mat, gills_mat = paint("Cap"), paint("Stem"), paint("Gills")

    # The stalk: a bulb at the foot, a slight lean, thinner under the cap
    stalk = Part("Stalk")
    rows = []
    for i in range(14):
        t = i / 13
        z = 0.7 * t
        r = 0.1 + 0.07 * (1 - t) ** 3 - 0.015 * t + 0.01 * math.sin(t * 9)
        c = Vector((0.03 * math.sin(t * 2.2), 0.015 * t, z))
        rows.append((c, r))
    stalk.tube([c for c, _ in rows], [r for _, r in rows], stem_mat, sides=20)
    stalk.blob(Vector((0, 0, 0.06)), (0.2, 0.19, 0.1), stem_mat, sides=24, rings=12)       # the bulb, rooted in the soil
    babies = []
    for k in range(2):                                                                     # two babies at the foot
        a = 2.1 + k * 1.7
        at = Vector((math.cos(a) * 0.24, math.sin(a) * 0.24, 0))
        h = 0.16 - 0.05 * k
        stalk.tube([at, at + Vector((0.01, 0, h * 0.6)), at + Vector((0.02, 0.01, h))], [0.04, 0.03, 0.026], stem_mat, sides=12)
        babies.append((at + Vector((0.02, 0.01, h)), 1 - 0.22 * k))
    s_obj = stalk.build()
    fuse(s_obj, voxel=0.008, smooth=8, factor=0.6)

    def stalk_color(p, n):
        fibre = 0.04 * noise.noise(Vector((math.atan2(p.y, p.x) * 3, 0, p.z * 2)) * 4)
        base = smoothstep(0.12, 0.0, p.z)                                   # dirt at the foot
        under = smoothstep(0.55, 0.69, p.z)                                 # shaded under the cap
        v = 1.0 + fibre - 0.25 * base - 0.18 * under
        return warm(v, 0.3 - base)
    paint_vertices(s_obj, stalk_color)
    apply_modifier(s_obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.12)   # light: it is also its collision
    for poly in s_obj.data.polygons:
        poly.use_smooth = True

    # The cap: a dome with a rolled lip, painted lighter at the crown and darker toward the rim
    cap = Part("CapPart")
    profile = [(0.0, 1.0), (0.12, 0.995), (0.26, 0.97), (0.38, 0.92), (0.47, 0.85), (0.53, 0.77), (0.56, 0.7),
               (0.555, 0.665), (0.53, 0.65), (0.48, 0.655)]                # over the top, round the lip, tucked under
    rows, cols = [], []
    sides = 36
    for r, z in profile:
        row, col = [], []
        for s in range(sides):
            a = math.tau * s / sides
            wob = 1 + 0.025 * math.sin(a * 5 + 1) + 0.015 * math.sin(a * 11)
            row.append(Vector((math.cos(a) * r * wob, math.sin(a) * r * wob, z + 0.012 * math.sin(a * 3) * r)))
            light = 1.08 - 0.32 * smoothstep(0.15, 0.56, r) - (0.15 if z < 0.68 else 0)
            col.append(grey(light))
        rows.append(row)
        cols.append(col)
    cap.grid(rows, cap_mat, cap=True, colors=cols)
    # The gills: a shallow cone of fine radial ridges under the cap
    g_rows, g_cols = [], []
    for j, (r, z) in enumerate([(0.48, 0.652), (0.36, 0.66), (0.22, 0.675), (0.11, 0.69)]):
        row, col = [], []
        for s in range(72):
            a = math.tau * s / 72
            ridge = 0.006 * (s % 2)
            row.append(Vector((math.cos(a) * r, math.sin(a) * r, z - ridge)))
            col.append(grey(0.85 - 0.25 * (s % 2) - 0.1 * j))
        g_rows.append(row)
        g_cols.append(col)
    cap.grid(g_rows, gills_mat, cap=True, colors=g_cols)
    # Raised warts on the cap, larger near the crown
    placed = []
    for i in range(60):
        a = random.uniform(0, math.tau)
        r = math.sqrt(random.uniform(0.0, 1.0)) * 0.5
        if any(math.hypot(r * math.cos(a) - q[0], r * math.sin(a) - q[1]) < 0.11 for q in placed):
            continue
        placed.append((r * math.cos(a), r * math.sin(a)))
        z = cap_height(profile, r)
        k = 1 - 0.4 * r
        normal = Vector((math.cos(a) * r * 1.6, math.sin(a) * r * 1.6, 1)).normalized()
        frame = normal.to_track_quat('Z', 'Y').to_matrix()
        cap.blob(Vector((math.cos(a) * r, math.sin(a) * r, z - 0.005)) + normal * 0.006,
                 (0.045 * k, 0.04 * k, 0.018 * k), stem_mat, turn=frame, sides=14, rings=8, color=grey(1.05))
        if len(placed) > 16:
            break
    # Each baby has a little cap of its own, the same red
    for at, k in babies:
        cap.lathe([(0.0, 0.07 * k), (0.03 * k, 0.065 * k), (0.05 * k, 0.04 * k), (0.058 * k, 0.012 * k), (0.05 * k, 0.0)][::-1],
                  cap_mat, center=at, sides=20, color=grey(0.95))
    # A torn ring (annulus) hanging from the stalk under the cap
    ring = []
    for j, (r, z) in enumerate([(0.085, 0.6), (0.13, 0.575), (0.15, 0.53)]):
        row = []
        for s in range(32):
            a = math.tau * s / 32
            tear = 0.018 * math.sin(a * 7 + 1.3) * j
            row.append(Vector((0.03 * math.sin(0.6 * 2.2) + math.cos(a) * r, 0.013 + math.sin(a) * r, z + tear)))
        ring.append(row)
    cap.grid(ring, stem_mat, cap=False, colors=[[grey(0.95 - 0.12 * j)] * 32 for j in range(3)])
    c_obj = cap.build()
    return [s_obj, c_obj]


# ---------------------------------------------------------------- grass
def blade(part, mat, base, lean, height, width, steps=6, fold=0.2, dark=0.55, light=1.1, twist=0.0):
    """One grass blade: rises, bends over toward lean, tapers to a point, folded along its midrib.
    Painted dark at the foot (in the shade of the others) and light toward the tip."""
    base, lean = Vector(base), Vector(lean)
    side = Vector((-lean.y, lean.x, 0)).normalized() if lean.length > 1e-4 else Vector((1, 0, 0))
    rows, cols = [], []
    for i in range(steps + 1):
        t = i / steps
        mid = base + lean * (t * t) + Vector((0, 0, height * (t - 0.2 * t ** 3)))
        s_ = (Matrix.Rotation(twist * t, 3, UP) @ side)
        half = s_ * (width * (1 - t ** 1.6) * 0.5 + 0.001)
        crease = (lean.normalized() if lean.length > 1e-4 else Vector((0, 1, 0))) * width * fold * (1 - t)
        rows.append([mid - half, mid - crease, mid + half])
        v = dark + (light - dark) * smoothstep(0.0, 0.9, t)
        cols.append([grey(v * 0.96), grey(v * 0.86), grey(v)])        # the crease a little darker
    part.grid(rows, mat, cap=False, colors=cols)


def grass_tuft():
    """A small tuft of young grass for the open ground: soft blades curling out from one root."""
    random.seed(31)
    mat = paint("Foliage")
    p = Part("Blades")
    for i in range(13):
        a = math.tau * i / 13 + random.uniform(-0.3, 0.3)
        out = Vector((math.cos(a), math.sin(a), 0))
        h = random.uniform(0.28, 0.62)
        blade(p, mat, out * random.uniform(0.0, 0.08), out * random.uniform(0.12, 0.32), h, random.uniform(0.11, 0.16),
              steps=5, twist=random.uniform(-0.6, 0.6))
    return [p.build()]


def blade_clump():
    """Giant grass at the edge of the clearing: long arching blades, one bearing a seed head."""
    random.seed(32)
    mat = paint("Foliage")
    p = Part("Blades")
    for i in range(14):
        a = math.tau * i / 14 + random.uniform(-0.35, 0.35)
        out = Vector((math.cos(a), math.sin(a), 0))
        h = random.uniform(0.45, 1.0) * (1.0 if i % 3 else 0.7)
        blade(p, mat, out * random.uniform(0.01, 0.07), out * random.uniform(0.15, 0.5), h, random.uniform(0.1, 0.15),
              steps=9, fold=0.25, dark=0.45, twist=random.uniform(-0.5, 0.5))
    # a seed head on a stiff stalk, the clump's tallest point
    stalk = [Vector((0.02, 0.0, 0)), Vector((0.05, 0.01, 0.55)), Vector((0.1, 0.02, 1.05)), Vector((0.16, 0.03, 1.25))]
    p.tube(stalk, [0.012, 0.01, 0.008, 0.006], mat, sides=6, cap=False, colors=[grey(0.6), grey(0.8), grey(0.95), grey(1.0)])
    head = paint("Seedhead")
    for k in range(9):
        t = k / 8
        c = stalk[2].lerp(stalk[3], t) + Vector((0, 0, 0.02 * t))
        for sgn in (1, -1):
            p.blob(c + Vector((sgn * 0.018, 0, 0)), (0.016, 0.012, 0.03), head, sides=8, rings=6,
                   turn=Matrix.Rotation(sgn * 0.5, 3, 'Y'), color=grey(1.0 - 0.15 * t))
    return [p.build()]


# ---------------------------------------------------------------- the hub's floor
def ground_square():
    """The hub's 41 x 41 m floor: a lawn (Ground) with a worn earth trail (Path) from the arrival point
    to the root gate, ringing the Mother Tree. Uneven by a few centimetres, finer than before so the
    trail's edge and the lawn's light and dark patches read. Game +Z is -Y here; the floor's centre
    is the game's (0, 31)."""
    random.seed(33)
    grass, earth = paint("Ground"), paint("Path")
    cells, size = 72, 41.0
    tree = Vector((0, -1, 0))              # game (0, 32)
    # the trail, in floor coordinates: arrival (game z 45) -> south of the tree -> round it -> gate (game z 11.5)
    trail = [Vector(p) for p in ((0.5, -20.5, 0), (0.8, -14, 0), (-0.6, -10.5, 0))]
    gate = [Vector(p) for p in ((0, 5.8, 0), (-0.8, 10, 0), (0.6, 14, 0), (0, 20.5, 0))]

    def to_line(p, pts):
        best = 1e9
        for a, b in zip(pts, pts[1:]):
            ab = b - a
            t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
            best = min(best, (p - (a + ab * t)).length)
        return best

    def trail_at(p):
        """Distance to the trail's middle, with a wavy edge."""
        ring = abs((p - tree).length - 6.6)
        d = min(to_line(p, trail), to_line(p, gate), ring)
        return d - 0.35 * noise.noise(p * 0.45)

    verts, faces, mats, cols = [], [], [], []
    for j in range(cells + 1):
        for i in range(cells + 1):
            inner = 0 < i < cells and 0 < j < cells
            p = Vector((size * (i / cells - 0.5), size * (j / cells - 0.5), 0))
            if inner:
                p += Vector((random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15), 0))
                p.z = 0.05 * noise.noise(p * 0.3) + 0.02 * random.uniform(-1, 1)
            on_trail = trail_at(p) < 1.3
            if on_trail:
                p.z -= 0.03                                            # worn a little lower
            verts.append(p)
            patch = noise.noise(p * 0.12) * 0.5 + noise.noise(p * 0.5) * 0.2
            edge = smoothstep(1.3, 2.2, trail_at(p))                    # grass thins out at the trail's edge
            cols.append(grey(1.0 + 0.14 * patch - 0.12 * (1 - edge)) if not on_trail else
                        grey(0.95 + 0.12 * noise.noise(p * 0.8)))
    p_ = Part("Soil")
    p_.verts = verts
    p_.cols = cols
    for j in range(cells):
        for i in range(cells):
            a = j * (cells + 1) + i
            quad = (a, a + 1, a + cells + 2, a + cells + 1)
            centre = sum((verts[k] for k in quad), Vector()) / 4
            m = p_._slot(earth if trail_at(centre) < 1.3 else grass)
            p_.faces += [(a, a + 1, a + cells + 2), (a, a + cells + 2, a + cells + 1)]
            p_.mats += [m, m]
    return [p_.build()]


# ---------------------------------------------------------------- flower
def flower():
    """A wildflower: six round, cupped petals with fine veins, a domed heart of stamens, a short stem
    and two leaves. Tiny in the hub's gathering ring, a blossom over the fairies' heads when scaled up.
    About 0.27 tall and 0.62 wide, like the one it replaces."""
    random.seed(41)
    petal_mat, heart_mat, leaf_mat = paint("Blossom"), paint("Heart"), paint("Moss")
    p = Part("Flower")
    centre = Vector((0, 0, 0.2))

    def petal_tint(t, k):
        vein = abs(math.sin(k * 9.0)) ** 30 * (1 - t) * 0.25
        return grey(0.78 + 0.32 * smoothstep(0.0, 0.7, t) - vein)

    for ring, (count, length, width, lift, offset) in enumerate(((6, 0.3, 0.2, 0.18, 0.0), (6, 0.22, 0.15, 0.42, 0.5))):
        for i in range(count):
            a = math.tau * (i + offset) / count + random.uniform(-0.08, 0.08)
            out = Vector((math.cos(a), math.sin(a), 0))
            direction = out * math.cos(lift) + UP * math.sin(lift)
            p.petal(centre + out * 0.03, direction, length * random.uniform(0.94, 1.06), width, petal_mat, curl=0.35,
                    face=UP, thick=0.012, steps=10, ruffle=0.006, waves=3, tint=petal_tint,
                    cols=[i_ / 7 - 1 for i_ in range(15)])
    # the heart: a soft dome studded with stamen knobs
    p.blob(centre + Vector((0, 0, 0.02)), (0.07, 0.07, 0.045), heart_mat, sides=24, rings=12, color=grey(0.85))
    for k in range(18):
        a = k * 2.4
        r = 0.022 + 0.045 * math.sqrt((k + 0.5) / 18)
        q = centre + Vector((math.cos(a) * r, math.sin(a) * r, 0.05 - r * 0.35))
        p.blob(q, (0.011, 0.011, 0.011), heart_mat, sides=8, rings=6, color=grey(1.1))
    # a short stem and two leaves
    p.tube([Vector((0, 0, 0)), Vector((0.01, 0, 0.1)), Vector((0, 0, 0.19))], [0.022, 0.018, 0.02], leaf_mat, sides=10,
           colors=[grey(0.7), grey(0.85), grey(0.95)])
    for side in (1, -1):
        p.petal(Vector((0, 0, 0.03)), (side * 0.9, side * 0.3, 0.35), 0.18, 0.08, leaf_mat, curl=0.3, face=UP, thick=0.01,
                steps=8, tint=lambda t, k: grey(0.75 + 0.3 * t - 0.15 * (abs(k) < 0.15)))
    return [p.build()]


# ---------------------------------------------------------------- small things on the ground
def fallen_leaf():
    """A dry leaf lying on the ground, 1 unit long: a serrated edge, a midrib and side veins, the edges
    curling up, a short stalk. Fallen leaves are dry even in the green hub."""
    random.seed(51)
    leaf, rib = paint("Leaf"), paint("Bark")
    p = Part("Leaf")
    rows, cols, k_cols = [], [], [i / 6 - 1 for i in range(13)]
    for i in range(17):
        t = i / 16
        half = math.sin(math.pi * min(0.985, t * 0.92 + 0.04)) ** 0.9 * 0.3
        row, col = [], []
        for k in k_cols:
            tooth = 0.018 * (1 if (i % 2) else -0.4) * abs(k) ** 4                 # serrated edge
            x = k * (half + tooth)
            z = 0.012 + (k * k) * 0.1 * (0.6 + 0.4 * math.sin(t * math.pi)) + math.sin(t * math.pi) * 0.03
            row.append(Vector((x, t - 0.5, z)))
            vein = abs(math.sin((abs(k) * 1.4 - t * 1.2) * 7.0)) ** 18 * (1 - abs(k)) * 0.25
            col.append(grey(0.95 - 0.25 * abs(k) ** 3 - vein + 0.08 * noise.noise(Vector((x * 9, t * 9, 0))) - 0.15 * (abs(k) < 0.1)))
        rows.append(row)
        cols.append(col)
    p.grid(rows, leaf, cap=False, colors=cols)
    p.tube([Vector((0, -0.66, 0.01)), Vector((0, -0.5, 0.025)), Vector((0, -0.2, 0.05)), Vector((0, 0.42, 0.03))],
           [0.016, 0.014, 0.01, 0.003], rib, sides=6, colors=[grey(0.8)] * 4)
    return [p.build()]


def moss():
    """A soft cushion of moss: fused mounds, light on top and dark in the folds, with a few spore stalks."""
    random.seed(52)
    mat = paint("Moss")
    p = Part("Cushion")
    p.blob(Vector((0, 0, 0)), (0.42, 0.38, 0.12), mat, sides=24, rings=12)           # the cushion
    for i in range(26):                                                               # soft mounds on it
        a, r = random.uniform(0, math.tau), math.sqrt(random.uniform(0, 1)) * 0.36
        h = 0.07 + random.uniform(0, 0.08) * (1 - r)
        p.blob(Vector((math.cos(a) * r, math.sin(a) * r, 0.06 * (1 - r))), (0.13, 0.13, h), mat, sides=16, rings=10)
    obj = p.build()
    fuse(obj, voxel=0.012, smooth=6, factor=0.6)
    paint_vertices(obj, lambda q, n: grey(0.6 + 0.5 * smoothstep(-0.3, 0.9, n.z) + 0.08 * noise.noise(q * 25)))
    apply_modifier(obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.12)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    stalks = Part("Spores")
    for i in range(7):
        a, r = random.uniform(0, math.tau), random.uniform(0.05, 0.3)
        base = Vector((math.cos(a) * r, math.sin(a) * r, 0.12))
        tip = base + Vector((random.uniform(-0.04, 0.04), random.uniform(-0.04, 0.04), random.uniform(0.12, 0.2)))
        stalks.tube([base, base.lerp(tip, 0.5) + Vector((0.01, 0, 0)), tip], [0.006, 0.005, 0.004], mat, sides=5,
                    colors=[grey(1.0), grey(1.15), grey(1.25)])
        stalks.blob(tip + Vector((0, 0, 0.012)), (0.012, 0.012, 0.022), paint("Heart"), sides=8, rings=6, color=grey(0.8))
    return [obj, stalks.build()]


def dewdrop():
    """A drop of dew, flattened where it sits, about 1 wide and 0.85 tall."""
    p = Part("Drop")
    profile = [(0.0, 0.0), (0.3, 0.005), (0.45, 0.06), (0.5, 0.25), (0.46, 0.48), (0.36, 0.68), (0.2, 0.81), (0.0, 0.85)]
    p.lathe(profile[1:-1], paint("Dew"), sides=32)
    return [p.build()]


def rock():
    """A rounded boulder with a pebble beside it: chunky planes softened at the edges, lighter on top,
    darker at the foot, a few cracks. About 2 x 1.7 x 1 like the one it replaces."""
    random.seed(53)
    mat = paint("Rock")
    p = Part("Boulder")
    p.superblob(Vector((0, 0, 0.36)), (1.0, 0.85, 0.66), mat, e=0.55, sides=40, rings=24)
    p.superblob(Vector((0.95, 0.3, 0.1)), (0.34, 0.3, 0.22), mat, e=0.6, sides=20, rings=12)
    obj = p.build()
    for v in obj.data.vertices:                                              # big, flat-ish facets
        q = v.co
        v.co = q + q.normalized() * 0.08 * noise.noise(q * 1.6) + Vector((0, 0, 0.03 * noise.noise(q * 4)))
    obj.data.update()
    fuse(obj, voxel=0.03, smooth=3, factor=0.5)

    def color(q, n):
        crack = abs(noise.noise(q * 2.2 + Vector((5, 1, 2)))) < 0.03
        return grey(0.62 + 0.42 * smoothstep(-0.4, 0.9, n.z) - 0.18 * smoothstep(0.25, 0.0, q.z) - 0.3 * crack
                    + 0.06 * noise.noise(q * 6))
    paint_vertices(obj, color)
    apply_modifier(obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.15)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return [obj]


# ---------------------------------------------------------------- trees
def curve(points, n):
    """Catmull-Rom through the points."""
    pts = [points[0]] + list(points) + [points[-1]]
    out = []
    for i in range(n):
        u = i / (n - 1) * (len(points) - 1)
        k = min(int(u), len(points) - 2)
        t = u - k
        p0, p1, p2, p3 = pts[k], pts[k + 1], pts[k + 2], pts[k + 3]
        out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return out


def wander(start, end, steps, amount):
    """A path from start to end that bends a little at each point."""
    pts = []
    for i in range(steps + 1):
        t = i / steps
        p = start.lerp(end, t)
        if 0 < i < steps:
            p += Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-0.3, 0.3))) * amount
        pts.append(p)
    return pts


def tree(trunk, radii, roots, limbs, canopy, voxel, bark_scale, leaves=True, twigs=0, budget=9000):
    """A cartoon tree: a trunk, buttress roots and forking limbs fused into one bark surface, painted
    with fissures that follow the wood; canopies are clusters of soft puffs. trunk: points; radii: per
    point; roots: (path, radii) list; limbs: (path, radii) list; canopy: (centre, size) list."""
    bark = paint("Bark")
    p = Part("Wood")
    path = curve(trunk, 4 * len(trunk))
    rad = []
    for i in range(len(path)):                                          # radii eased along the smoothed path
        u = i / (len(path) - 1) * (len(radii) - 1)
        k = min(int(u), len(radii) - 2)
        rad.append(radii[k] + (radii[k + 1] - radii[k]) * (u - k))
    p.tube(path, rad, bark, sides=24)
    for rp, rr in roots + limbs:
        c = curve(rp, 3 * len(rp))
        rc = []
        for i in range(len(c)):
            u = i / (len(c) - 1) * (len(rr) - 1)
            k = min(int(u), len(rr) - 2)
            rc.append(rr[k] + (rr[k + 1] - rr[k]) * (u - k))
        p.tube(c, rc, bark, sides=16)
    for k in range(twigs):                                              # little twigs at the limbs' ends
        lp, lr = limbs[k % len(limbs)]
        end = lp[-1]
        tip = end + Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(0.2, 1))) * lr[-1] * 8
        p.tube([end, end.lerp(tip, 0.5), tip], [lr[-1] * 0.8, lr[-1] * 0.5, lr[-1] * 0.2], bark, sides=8)
    wood = p.build()
    fuse(wood, voxel=voxel, smooth=6, factor=0.6)

    def bark_color(q, n):
        a = math.atan2(q.y, q.x)
        groove = noise.noise(Vector((math.cos(a) * 2.5, math.sin(a) * 2.5, q.z * 0.35 / bark_scale)))
        fissure = smoothstep(0.12, 0.0, abs(groove))
        top = smoothstep(-0.2, 0.9, n.z) * 0.15
        foot = smoothstep(0.6 * bark_scale, 0.0, q.z) * 0.12
        return warm(0.92 - 0.38 * fissure + top - foot + 0.06 * noise.noise(q / bark_scale * 3), 0.2)
    paint_vertices(wood, bark_color)
    target = budget
    if len(wood.data.vertices) > target:
        apply_modifier(wood, 'DECIMATE', decimate_type='COLLAPSE', ratio=target / len(wood.data.vertices))
    for poly in wood.data.polygons:
        poly.use_smooth = True
    objs = [wood]
    if leaves and canopy:
        foliage = paint("Foliage")
        f = Part("Leaves")
        for c, size in canopy:
            c = Vector(c)
            for k in range(7):
                a = math.tau * k / 7 + random.uniform(-0.3, 0.3)
                off = Vector((math.cos(a) * size * 0.55, math.sin(a) * size * 0.55, random.uniform(-0.15, 0.2) * size))
                r = size * random.uniform(0.45, 0.62)
                f.blob(c + off, (r, r, r * 0.75), foliage, sides=18, rings=10)
            f.blob(c + Vector((0, 0, size * 0.25)), (size * 0.6, size * 0.6, size * 0.45), foliage, sides=18, rings=10)
        leaves_obj = f.build()
        fuse(leaves_obj, voxel=voxel * 2.5, smooth=6, factor=0.6)
        paint_vertices(leaves_obj, lambda q, n: grey(0.62 + 0.5 * smoothstep(-0.5, 0.9, n.z) + 0.06 * noise.noise(q * 0.7)))
        if len(leaves_obj.data.vertices) > budget // 2:
            apply_modifier(leaves_obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=(budget // 2) / len(leaves_obj.data.vertices))
        for poly in leaves_obj.data.polygons:
            poly.use_smooth = True
        objs.append(leaves_obj)
    return objs


def dead_tree():
    """A gnarled forest tree, about 6 tall: a twisting trunk, forking limbs and small puffy canopies
    (left off where the land is dead, so only the bare branches show)."""
    random.seed(61)
    trunk = wander(Vector((0, 0, -0.2)), Vector((0.4, -0.3, 5.2)), 5, 0.35)
    limbs, canopy = [], []
    for i in range(5):
        start = trunk[2 + i % 3]
        a = i * 2.3 + random.uniform(-0.3, 0.3)
        end = start + Vector((math.cos(a) * 1.9, math.sin(a) * 1.9, random.uniform(0.9, 2.1)))
        limbs.append((wander(start, end, 3, 0.3), [0.2, 0.13, 0.08, 0.04]))
        canopy.append((end + Vector((0, 0, 0.3)), random.uniform(0.75, 1.0)))
    roots = []
    for i in range(4):
        a = math.tau * i / 4 + random.uniform(-0.3, 0.3)
        out = Vector((math.cos(a), math.sin(a), 0))
        roots.append(([Vector((0, 0, 0.6)) + out * 0.2, out * 0.6 + Vector((0, 0, 0.15)), out * 1.0 + Vector((0, 0, -0.1))], [0.22, 0.12, 0.05]))
    return tree(trunk, [0.5, 0.42, 0.34, 0.27, 0.2, 0.12], roots, limbs, canopy, voxel=0.045, bark_scale=0.5, twigs=6, budget=2500)


def colossus():
    """The Mother Tree at insect scale, in game metres: only her foot is in view, a trunk wider than a
    house with buttress roots and old bark, limbs far overhead carrying great puffs of leaves. Roots stay
    low and leave the south side (-Y here) free for the planting bed."""
    random.seed(62)
    trunk = [Vector((0, 0, -0.3)), Vector((0, 0, 2)), Vector((0.3, 0.2, 8)), Vector((-0.4, 0.5, 18)),
             Vector((0.5, 0, 30)), Vector((0, -0.3, 44))]
    roots = []
    for degrees in (-20, 20, 62, 105, 150, 198):
        a = math.radians(degrees)
        out = Vector((math.cos(a), math.sin(a), 0))
        roots.append(([out * 3.0 + Vector((0, 0, 4.5)), out * 5.0 + Vector((0, 0, 1.3)), out * 6.8 + Vector((0, 0, 0.4)),
                       out * 8.6 + Vector((0, 0, -0.3))], [1.8, 1.15, 0.7, 0.3]))
    limbs, canopy = [], []
    for i in range(6):
        a = math.tau * i / 6 + 0.4
        start = Vector((0, 0, 26 + 3 * (i % 3)))
        end = start + Vector((math.cos(a) * 15, math.sin(a) * 15, 11))
        limbs.append(([start, start.lerp(end, 0.5) + Vector((0, 0, 2.5)), end], [1.6, 0.9, 0.35]))
        canopy.append((end + Vector((0, 0, 1.0)), 7.5))
    return tree(trunk, [5.2, 4.4, 3.8, 3.4, 3.0, 2.6], roots, limbs, canopy, voxel=0.3, bark_scale=4.0, twigs=0)


def mother_tree():
    """The style lab's Mother Tree, about 20 tall: a broad trunk on crawling roots and a crown of puffs."""
    random.seed(63)
    trunk = wander(Vector((0, 0, 0)), Vector((0.6, 0.3, 13)), 6, 0.6)
    roots = []
    for i in range(8):
        a = math.tau * i / 8 + random.uniform(-0.2, 0.2)
        out = Vector((math.cos(a), math.sin(a), 0))
        length = random.uniform(5, 7.5)
        roots.append(([Vector((0, 0, 3.2)) + out * 1.6, out * 3.4 + Vector((0, 0, 0.9)), out * (length * 0.8) + Vector((0, 0, 0.35)),
                       out * length + Vector((0, 0, -0.3))], [0.9, 0.65, 0.4, 0.15]))
    limbs, canopy = [], []
    for i in range(7):
        a = math.tau * i / 7 + random.uniform(-0.3, 0.3)
        start = trunk[random.randint(4, 6)]
        end = start + Vector((math.cos(a) * random.uniform(4, 7), math.sin(a) * random.uniform(4, 7), random.uniform(2.5, 6)))
        limbs.append((wander(start, end, 3, 0.8), [0.8, 0.5, 0.3, 0.15]))
        canopy.append((end, 2.6))
    canopy.append((trunk[-1] + Vector((0, 0, 3.2)), 3.6))
    return tree(trunk, [3.3, 2.5, 2.1, 1.9, 1.75, 1.6, 1.3], roots, limbs, canopy, voxel=0.12, bark_scale=1.5, twigs=0)


# ---------------------------------------------------------------- cactus, cliff, ground
def mandacaru():
    """A small candelabra mandacaru, about 3.4 tall: ribbed columns with areoles and pale spines, two
    arms bending up from the stem, and a white flower bud on top."""
    random.seed(64)
    green, spine, bloom = paint("Cactus"), paint("Spine"), paint("Petal")
    p = Part("Cactus")
    RIBS = 7

    def column(path, radius, top_round=True):
        pts = curve(path, 16)
        rows, cols = [], []
        frame_side = None
        for i, c in enumerate(pts):
            t = i / (len(pts) - 1)
            ahead = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            frame_side = ahead.orthogonal().normalized() if frame_side is None else (frame_side - ahead * frame_side.dot(ahead)).normalized()
            other = ahead.cross(frame_side)
            r = radius * (1.0 if t < 0.85 or not top_round else math.sqrt(max(0.0, 1 - ((t - 0.85) / 0.17) ** 2)) * 0.9 + 0.1)
            row, col = [], []
            for s in range(RIBS * 4):
                a = math.tau * s / (RIBS * 4)
                rib = 1 - 0.18 * (0.5 - 0.5 * math.cos(a * RIBS))
                row.append(c + (frame_side * math.cos(a) + other * math.sin(a)) * r * rib)
                col.append(grey(0.75 + 0.35 * (0.5 + 0.5 * math.cos(a * RIBS)) - 0.12 * (1 - t)))
            rows.append(row)
            cols.append(col)
        p.grid(rows, green, cap=True, colors=cols)
        # areoles along the ribs' crests, each with a few spines
        for i in range(2, len(pts) - 2, 2):
            c = pts[i]
            ahead = (pts[i + 1] - pts[i - 1]).normalized()
            side = ahead.orthogonal().normalized()
            for k in range(RIBS):
                a = math.tau * k / RIBS + (i % 4) * 0.2
                out = (Matrix.Rotation(a, 3, ahead) @ side)
                at = c + out * radius * 1.0
                p.blob(at, (0.025, 0.025, 0.025), spine, sides=6, rings=4, color=grey(1.0))
                for sp in (-0.5, 0.5):
                    tipv = at + (out + ahead * sp * 0.6).normalized() * 0.1
                    p.tube([at, tipv], [0.006, 0.001], spine, sides=4, cap=False, colors=[grey(1.0), grey(1.1)])
    column([Vector((0, 0, -0.1)), Vector((0, 0, 1.4)), Vector((0.05, 0, 3.2))], 0.28)
    for side, height in ((1, 1.2), (-1, 1.8)):
        elbow = Vector((side * 0.72, 0, height + 0.22))
        column([Vector((side * 0.1, 0, height)), Vector((side * 0.45, 0, height + 0.02)), elbow, elbow + Vector((side * 0.05, 0, 1.0))], 0.18)
    # a closed white flower bud on top
    p.lathe([(3.25, 0.06), (3.32, 0.13), (3.42, 0.12), (3.5, 0.05)], bloom, center=Vector((0.05, 0, 0)), sides=16, color=grey(1.0))
    return [p.build()]


def cliff():
    """A rock face 18 wide and 12 high laid over a flat wall, facing -Y here (+Z in the game): rounded
    layers of rock stacked like old sediment, lighter on their tops, the top edge broken. It bulges
    less than half a metre, so the wall's collision still fits."""
    random.seed(65)
    columns, rows = 72, 48
    p = Part("Face")
    verts, cols = [], []
    for j in range(rows + 1):
        for i in range(columns + 1):
            x = 18 * (i / columns - 0.5)
            z = 12 * j / rows
            if j == rows:
                z += 0.5 + 0.5 * noise.noise(Vector((x * 0.3, 0, 0)))
            layer = z / 1.4 + 0.4 * noise.noise(Vector((x * 0.15, 0, z * 0.1)))
            f = layer - math.floor(layer)                                  # 0 at a layer's foot, 1 at its top
            bulge = 0.22 * math.sin(math.pi * min(1.0, f * 1.15)) + 0.12 * noise.noise(Vector((x * 0.4, 0, z * 0.4)))
            edge = smoothstep(0.0, 0.6, min(i, columns - i) / columns * 18)
            verts.append(Vector((x, -max(0.02, min(0.45, bulge + 0.1)) * edge, z)))
            band = 0.82 + 0.25 * smoothstep(0.55, 0.95, f) - 0.2 * smoothstep(0.12, 0.0, f) + 0.08 * math.sin(math.floor(layer) * 2.7)
            cols.append(grey(band + 0.05 * noise.noise(Vector((x * 2, 0, z * 2)))))
    p.verts, p.cols = verts, cols
    m = p._slot(paint("Rock"))
    for j in range(rows):
        for i in range(columns):
            a = j * (columns + 1) + i
            p.faces += [(a, a + 1, a + columns + 2), (a, a + columns + 2, a + columns + 1)]
            p.mats += [m, m]
    return [p.build()]


def ground():
    """The style lab's floor: a gently uneven lawn disc, 52 wide, painted in light and dark patches."""
    random.seed(66)
    rings, sides = 40, 96
    p = Part("Soil")
    verts, cols = [Vector((0, 0, 0))], [grey(1.0)]
    for r in range(1, rings + 1):
        for s in range(sides):
            a = math.tau * (s + (r % 2) * 0.5) / sides
            q = Vector((math.cos(a), math.sin(a), 0)) * 26 * r / rings
            q.z = 0.05 * noise.noise(q * 0.3) if r < rings else 0
            verts.append(q)
            cols.append(grey(1.0 + 0.14 * noise.noise(q * 0.12) + 0.06 * noise.noise(q * 0.5)))
    p.verts, p.cols = verts, cols
    m = p._slot(paint("Ground"))
    for s in range(sides):
        p.faces.append((0, 1 + s, 1 + (s + 1) % sides))
        p.mats.append(m)
    for r in range(rings - 1):
        for s in range(sides):
            a, b = 1 + r * sides + s, 1 + r * sides + (s + 1) % sides
            p.faces += [(a, a + sides, b + sides, b)]
            p.mats.append(m)
    return [p.build()]


# ---------------------------------------------------------------- game objects (Props.Place keeps their own colors)
def stone():
    """A stone to lift and throw, 1 x 1 x 1 around its centre (the game scales it): a chunky rounded
    block, lighter on top, with a cap of moss."""
    random.seed(71)
    p = Part("Stone")
    p.superblob(Vector((0, 0, 0)), (0.5, 0.5, 0.5), paint("Stone", "8A857C"), e=0.45, sides=32, rings=20)
    obj = p.build()
    for v in obj.data.vertices:
        v.co += v.co.normalized() * 0.03 * noise.noise(v.co * 3)
    obj.data.update()
    paint_vertices(obj, lambda q, n: grey(0.7 + 0.38 * smoothstep(-0.5, 0.9, n.z) - 0.25 * (abs(noise.noise(q * 4 + Vector((3, 1, 0)))) < 0.03)))
    moss_part = Part("Moss")
    for i in range(5):
        a, r = random.uniform(0, math.tau), random.uniform(0, 0.25)
        moss_part.blob(Vector((math.cos(a) * r, math.sin(a) * r, 0.47)), (0.18, 0.16, 0.06), paint("Moss", "5F7F45"),
                       sides=14, rings=8, color=grey(1.0 + 0.1 * random.uniform(-1, 1)))
    m = moss_part.build()
    fuse(m, voxel=0.02, smooth=4, factor=0.5)
    paint_vertices(m, lambda q, n: grey(0.75 + 0.35 * smoothstep(0.0, 1.0, n.z)))
    return [obj, m]


def jar():
    """A ripe seed pod standing on end, 1 m tall: it bursts when something is thrown at it. A fat pod
    with raised seams, a darker foot and a curled stalk on top."""
    clay, dark = paint("Clay", "B58A45"), paint("ClayDark", "6E4A22")
    p = Part("Pod")
    profile = [(0.0, 0.2), (0.09, 0.27), (0.32, 0.43), (0.55, 0.43), (0.75, 0.31), (0.9, 0.15), (1.0, 0.03)]
    rows, cols = [], []
    for z, r in profile:
        row, col = [], []
        for k in range(60):
            a = math.tau * k / 60
            seam = 1 - 0.07 * abs(math.sin(a * 2.5)) ** 0.5                 # five lobes between the seams
            row.append(Vector((math.cos(a) * r * seam, math.sin(a) * r * seam, z)))
            col.append(grey(0.78 + 0.32 * smoothstep(0.1, 0.95, z) - 0.15 * (abs(math.sin(a * 2.5)) < 0.15)))
        rows.append(row)
        cols.append(col)
    p.grid(rows, clay, cap=True, colors=cols)
    p.lathe([(0.0, 0.2), (0.02, 0.24), (0.09, 0.27)], dark, sides=30, color=grey(0.9))           # the foot
    for k in range(5):                                                                            # seams
        a = math.tau * k / 5
        seam = [Vector((math.cos(a) * r * 1.0, math.sin(a) * r * 1.0, z)) for z, r in profile[1:]]
        p.tube(seam, [0.022, 0.028, 0.028, 0.024, 0.018, 0.01], dark, sides=6, colors=[grey(0.95)] * 6)
    p.tube([Vector((0, 0, 1.0)), Vector((0.02, 0, 1.07)), Vector((0.07, 0.01, 1.1)), Vector((0.1, 0.0, 1.06))],
           [0.03, 0.025, 0.018, 0.01], dark, sides=8, colors=[grey(0.9)] * 4)                    # the stalk
    return [p.build()]


def rope():
    """Two strands twisted around each other, 1 m long and centred: the game stretches it in height."""
    p = Part("Rope")
    for strand in range(2):
        pts = [Vector((math.cos(math.tau * 2 * i / 48 + math.pi * strand) * 0.035,
                       math.sin(math.tau * 2 * i / 48 + math.pi * strand) * 0.035, i / 48 - 0.5)) for i in range(49)]
        p.tube(pts, [0.04] * 49, paint("Fiber", "6F8F3A"), sides=10, colors=[grey(0.85 + 0.2 * (i % 4 < 2)) for i in range(49)])
    return [p.build()]


def handle():
    """A wooden ring with a knot of fibre, hanging from the rope."""
    p = Part("Handle")
    ring = [Vector((math.cos(a) * 0.24, 0, math.sin(a) * 0.24)) for a in [math.tau * i / 40 for i in range(41)]]
    p.tube(ring, [0.055] * 41, paint("Wood", "6B4A2F"), sides=12, cap=False,
           colors=[grey(0.85 + 0.2 * abs(math.sin(i * 0.7))) for i in range(41)])
    p.blob(Vector((0, 0, 0.27)), (0.09, 0.09, 0.1), paint("Fiber", "6F8F3A"), sides=14, rings=10, color=grey(0.9))
    for side in (1, -1):
        p.tube([Vector((side * 0.03, 0, 0.3)), Vector((side * 0.07, 0.01, 0.2)), Vector((side * 0.06, 0.02, 0.12))],
               [0.025, 0.02, 0.012], paint("Fiber", "6F8F3A"), sides=6, colors=[grey(0.95)] * 3)
    return [p.build()]


def slab():
    """A pressure plate: a carved round stone 1 m wide and 1 m high (the game flattens it), with a
    raised rim and a flower carved in the middle."""
    p = Part("Slab")
    stone_mat = paint("Stone", "8A857C")
    prof = [(0.5, 0.0), (0.5, 0.75), (0.48, 0.86), (0.43, 0.9), (0.38, 0.86), (0.33, 0.82), (0.0, 0.82)]
    rows, cols = [], []
    for j, (r, z) in enumerate(prof):
        rows.append([Vector((math.cos(math.tau * k / 48) * r, math.sin(math.tau * k / 48) * r, z)) for k in range(48)])
        cols.append([grey(0.75 if j < 2 else 1.0 if j < 4 else 0.85)] * 48)
    p.grid(rows, stone_mat, cap=True, colors=cols)
    for k in range(6):                                                    # a carved flower in the middle
        a = math.tau * k / 6
        out = Vector((math.cos(a), math.sin(a), 0))
        p.petal(Vector((0, 0, 0.83)) + out * 0.04, out, 0.2, 0.12, stone_mat, curl=0.0, face=UP, thick=0.03, steps=6,
                tint=lambda t, kk: grey(0.7 + 0.15 * t))
    p.blob(Vector((0, 0, 0.85)), (0.06, 0.06, 0.03), stone_mat, color=grey(0.7))
    return [p.build()]


ASSETS = {"mushroom": mushroom, "flower": flower, "stone": stone, "jar": jar, "rope": rope, "handle": handle, "slab": slab, "fallen_leaf": fallen_leaf, "moss": moss, "dewdrop": dewdrop, "rock": rock,
          "dead_tree": dead_tree, "colossus": colossus, "mother_tree": mother_tree, "mandacaru": mandacaru, "cliff": cliff,
          "ground": ground, "grass_tuft": grass_tuft, "blade_clump": blade_clump, "ground_square": ground_square}


def export(name, build):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    objs = build()
    for o in objs:                      # parts built after an operator can be missing from the view layer
        if o.name not in bpy.context.scene.collection.all_objects:
            bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs)
    path = os.path.join(OUT, name + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_vertex_color='ACTIVE', use_selection=True)
    print("built", path, sum(len(o.data.vertices) for o in objs))


if __name__ == "__main__":
    wanted = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")] if "--" in sys.argv else []
    for name in wanted or list(ASSETS):
        export(name, ASSETS[name])
