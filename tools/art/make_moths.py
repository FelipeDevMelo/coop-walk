"""Builds the two moths of the game for cel shading, in game metres.

  blender --background --python tools/art/make_moths.py -- <witch_moth.glb> <hawk_moth.glb>
witch_moth: the hazard that hunts Irupe's light, after the black witch (Ascalapha odorata), the "mariposa-bruxa"
that Brazilian folklore takes for a bad omen: broad scalloped wings in plum with pale zigzags and eyespots that
burn magenta, feathered antennae, a heavy ruff of fur.
hawk_moth: the one that pollinates the mandacaru, after the pink-spotted hawkmoth (Agrius cingulata), a real
visitor of cactus flowers: long swept wings the colour of sand, pink bars on its body, soft dark eyes and a
tongue as long as its body, curled up until it drinks.
Both face +Y (the game's -Z). Every moving piece is its own object with its origin at its joint;
Scripts/Levels/Art/MothModel.cs moves them.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from toon_kit import Part, lin, paint, smoothstep  # noqa: E402


def finish(part, pivot):
    """Builds the piece with its origin at its joint."""
    obj = part.build()
    obj.data.transform(Matrix.Translation(-Vector(pivot)))
    obj.location = pivot
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def through(points, x):
    """Smooth curve (Catmull-Rom) through (x, value) pairs with rising x."""
    x = max(points[0][0], min(points[-1][0], x))
    for i in range(len(points) - 1):
        (x0, b), (x1, c) = points[i], points[i + 1]
        if x <= x1:
            a = points[i - 1][1] if i else 2 * b - c
            d = points[i + 2][1] if i + 2 < len(points) else 2 * c - b
            t = (x - x0) / (x1 - x0)
            return 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
    return points[-1][1]


def wing(name, root, s, edge, veins, tint, bow=0.0, scallop=0.04, camber=0.08, steps=44, across=72):
    """A wing as a fan of veins from its joint. edge: (share across, angle in degrees, reach) from the leading
    edge to the trailing one, so bands of colour follow the outer margin and folds follow the veins.
    tint(t, k, p) -> colour; t from joint to margin, k across, p the spot in metres from the joint."""
    part, mat = Part(name), paint("MothWing")
    rows, colors = [], []
    for i in range(steps + 1):
        t = 0.05 + 0.95 * i / steps
        top, low, row = [], [], []
        for j in range(across + 1):
            k = j / across
            a = math.radians(through([(e[0], e[1]) for e in edge], k) + bow * (t - t * t) * 4 * (1 - k))
            fold = abs(math.sin(math.pi * veins * k))                    # 0 on a vein, 1 between two
            reach = through([(e[0], e[2]) for e in edge], k) * (1 - scallop * fold * smoothstep(0.5, 1, t))
            p = Vector((math.cos(a) * reach * t, math.sin(a) * reach * t, 0))
            lift = camber * math.sin(math.pi * min(1, t * 0.8)) - 0.014 * fold * math.sin(math.pi * t)
            thick = 0.014 * (1 - t) + 0.002
            at = Vector(root) + Vector((p.x * s, p.y, lift))
            top.append(at + Vector((0, 0, thick)))
            low.append(at - Vector((0, 0, thick)))
            row.append(tint(t, k, p, fold))
        rows.append(top + low[::-1])
        colors.append(row + row[::-1])
    part.grid(rows, mat, cap=False, colors=colors)
    return finish(part, root)


def lock(part, at, way, length, r, mat, color, tip, droop=0.0):
    """One pointed lock of fur growing out of the body."""
    at, way = Vector(at), Vector(way).normalized()
    pts = [at + way * length * t + Vector((0, 0, -droop * t * t)) for t in (-0.15, 0.15, 0.45, 0.75, 1)]
    part.tube(pts, [r * k for k in (0.8, 1.0, 0.85, 0.5, 0.05)], mat, sides=8,
              colors=[color, color, color.lerp(tip, 0.35), color.lerp(tip, 0.8), tip])


def ruff(part, center, size, rings, mat):
    """Rings of fur locks lying back over the thorax. rings: (y share, count, length, radius, sweep, colour, tip)."""
    c, r = Vector(center), Vector(size)
    for n, (y, count, length, thick, sweep, color, tip) in enumerate(rings):
        around = math.sqrt(1 - y * y)
        for i in range(count):
            a = math.tau * (i + 0.5 * (n % 2)) / count + random.uniform(-0.06, 0.06)
            out = Vector((math.cos(a) * around, y, math.sin(a) * around))
            at = c + Vector((out.x * r.x, out.y * r.y, out.z * r.z)) * 0.93
            lock(part, at, out + Vector((0, -sweep, 0)), length * random.uniform(0.85, 1.12), thick, mat, lin(color), lin(tip))


def abdomen(root, length, radius, rings, body, stripe):
    """A body of soft segments, each with a band (and, on the hawkmoth, bars at the sides)."""
    part, mat = Part("Abdomen"), paint("MothFur")
    rows, colors, sides = [], [], 28
    n = rings * 8
    for i in range(n + 1):
        t = i / n
        seg = (t * rings) % 1 if i < n else 1
        r = radius * through([(0, 0.8), (0.25, 1.0), (0.6, 0.78), (0.9, 0.36), (1, 0.12)], t) * (0.9 + 0.13 * math.sin(math.pi * seg))
        drop = -0.1 * length * t * t
        row, col = [], []
        for j in range(sides):
            a = math.tau * j / sides
            row.append(Vector(root) + Vector((math.cos(a) * r, -length * t, math.sin(a) * r + drop)))
            col.append(stripe(t, seg, a, body))
        rows.append(row)
        colors.append(col)
    part.grid(rows, mat, colors=colors)
    end = Vector(root) + Vector((0, -length * 0.95, -0.1 * length))
    for i in range(7):                                                   # the tuft at its end
        a = math.tau * i / 7
        lock(part, end, (math.cos(a) * 0.45, -1, math.sin(a) * 0.45), 0.16, 0.026, mat, body, stripe(0.99, 0.95, 0, body))
    return finish(part, root)


def legs(hips, color, foot):
    """Three jointed pairs, hanging folded under the thorax."""
    part, mat = Part("Legs"), paint("MothFur")
    for s in (1, -1):
        for y, out, back in hips:
            a = Vector((s * 0.07, y, -0.1))
            b = a + Vector((s * out, back * 0.5 + 0.03, -0.1))
            c = b + Vector((-s * out * 0.15, back, -0.19))
            d = c + Vector((s * 0.03, back * 0.35 - 0.02, -0.1))
            part.tube([a, a.lerp(b, 0.5), b], [0.034, 0.036, 0.024], mat, sides=10, colors=lin(color))
            part.tube([b, b.lerp(c, 0.4), c], [0.024, 0.024, 0.014], mat, sides=10, colors=lin(color))
            part.tube([c, c.lerp(d, 0.6), d], [0.015, 0.013, 0.008], mat, sides=8, colors=lin(foot))
    return finish(part, (0, 0, -0.08))


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    random.seed(7)


def export(path):
    bpy.ops.export_scene.gltf(filepath=os.path.abspath(path), export_format="GLB", export_vertex_color='ACTIVE', export_apply=True)
    print("built", path, sum(len(o.data.polygons) for o in bpy.data.objects if o.type == 'MESH'), "faces")


# ---------------------------------------------------------------- the witch

INK, PLUM, MAUVE, LILAC, EMBER = lin("1C0F24"), lin("43264F"), lin("6E4379"), lin("CFA6D6"), lin("FF3D86")


def spot(p, center, r, c):
    """An eyespot: a pale ring, a dark one, a burning iris and a slit pupil with a spark."""
    d = p - Vector((*center, 0))
    q = d.length / r
    if q > 1.12:
        return c
    if q > 0.92:
        return LILAC
    if q > 0.66:
        return INK
    if (d - Vector((-0.25, 0.3, 0)) * r).length < 0.13 * r:
        return lin("FFE3F0")
    if (d.x / 0.17) ** 2 + (d.y / 0.5) ** 2 < r * r:
        return INK
    return EMBER.lerp(lin("FF8A5C"), smoothstep(0.55, 0.1, q))


def zigzag(t, k, at, teeth, width, depth=0.035):
    wave = abs(((k * teeth) % 1) * 2 - 1)
    return abs(t - at - depth * (wave - 0.5)) < width


def witch_paint(spots, fore):
    def tint(t, k, p, fold):
        c = INK.lerp(PLUM, smoothstep(0.05, 0.4, t)).lerp(MAUVE, smoothstep(0.42, 0.62, t) * 0.75)
        c = c.lerp(PLUM, smoothstep(0.68, 0.76, t))
        if fold < 0.13 and t < 0.9:
            c = c.lerp(INK, 0.55)                                        # the veins
        if zigzag(t, k, 0.33, 5, 0.012) or zigzag(t, k, 0.66 if fore else 0.52, 8, 0.013):
            c = LILAC
        elif zigzag(t, k, 0.70 if fore else 0.56, 8, 0.02):
            c = INK
        if t > 0.86:
            c = INK
            if fold > 0.8 and 0.885 < t < 0.935:
                c = LILAC                                                # a pale dot between the veins
        if t > 0.975:
            c = MAUVE
        for center, r in spots:
            c = spot(p, center, r, c)
        return c
    return tint


def witch(path):
    clear()
    fur, eye = paint("MothFur"), paint("MothEye")
    for s, side in ((1, "R"), (-1, "L")):
        wing(f"Fore_{side}", (s * 0.12, 0.13, 0.09), s,
             [(0, 40, 1.2), (0.1, 36, 1.3), (0.28, 25, 1.16), (0.5, 9, 1.05), (0.72, -8, 0.96), (0.9, -21, 0.8), (1, -30, 0.55)],
             8, witch_paint([((0.56, 0.2), 0.135)], True), bow=9)
        wing(f"Hind_{side}", (s * 0.11, -0.04, 0.05), s,
             [(0, 8, 0.74), (0.2, -8, 0.86), (0.42, -26, 0.9), (0.62, -42, 0.95), (0.74, -52, 1.02), (0.86, -62, 0.86), (1, -78, 0.52)],
             8, witch_paint([((0.5, -0.36), 0.1)], False), scallop=0.06)

        # Feathered antennae: a curved shaft with barbs on both sides, longest in the middle
        base = Vector((s * 0.055, 0.42, 0.13))
        part = Part(f"Antenna_{side}")
        pts = [base + Vector((s * (0.02 + 0.36 * t ** 1.3), 0.34 * t - 0.12 * t * t, 0.3 * t - 0.1 * t * t)) for t in (i / 14 for i in range(15))]
        part.tube(pts, [0.017 - 0.011 * i / 14 for i in range(15)], fur, sides=8, colors=lin("B98FC2"))
        for i in range(2, 14):
            ahead = (pts[i + 1] - pts[i - 1]).normalized()
            across = ahead.cross(Vector((0, -0.5, 1))).normalized()
            long = 0.13 * math.sin(math.pi * (i - 0.5) / 14) ** 0.7
            for w in (1, -1):
                tip = pts[i] + (across * w + ahead * 0.55).normalized() * long
                part.tube([pts[i], pts[i].lerp(tip, 0.5), tip], [0.009, 0.009, 0.003], fur, sides=6, colors=lin("8E5F9A"))
        finish(part, base)

    body = Part("Body")
    body.blob((0, 0.04, 0.0), (0.19, 0.25, 0.185), fur, color=PLUM)
    ruff(body, (0, 0.04, 0.0), (0.19, 0.25, 0.185), [
        (-0.55, 13, 0.2, 0.05, 1.3, "35203F", "6E4379"), (-0.1, 15, 0.22, 0.054, 1.0, "43264F", "7E5089"),
        (0.35, 15, 0.22, 0.054, 0.75, "5A3566", "A878B4"), (0.72, 13, 0.19, 0.05, 0.35, "8A5E96", "E2C4E6")], fur)
    head = Vector((0, 0.37, 0.03))
    body.blob(head, (0.125, 0.12, 0.115), fur, color=lin("35203F"))
    for s in (1, -1):
        body.blob(head + Vector((s * 0.088, 0.045, 0.012)), (0.07, 0.078, 0.082), eye, color=EMBER)
        body.blob(head + Vector((s * 0.112, 0.1, 0.045)), (0.018, 0.016, 0.02), eye, sides=12, rings=8, color=lin("FFE3F0"))
        for i in range(4):                                               # brows of fur over the eyes: a scowl
            lock(body, head + Vector((s * (0.025 + 0.035 * i), 0.075 - 0.012 * i, 0.078 + 0.012 * i)), (s * 0.75, 0.25, 0.42), 0.12, 0.026, fur, lin("43264F"), lin("A878B4"))
        lock(body, head + Vector((s * 0.03, 0.09, -0.05)), (s * 0.1, 0.55, -0.6), 0.12, 0.03, fur, lin("5A3566"), LILAC)   # palps
    finish(body, (0, 0, 0))

    def stripe(t, seg, a, c):
        return LILAC if 0.8 < seg < 0.97 else (INK.lerp(PLUM, 0.6) if seg < 0.45 else PLUM)
    abdomen((0, -0.13, 0.0), 0.62, 0.155, 6, PLUM, stripe)
    legs(((0.17, 0.1, 0.05), (0.04, 0.13, -0.03), (-0.08, 0.12, -0.1)), "43264F", "CFA6D6")
    export(path)


# ---------------------------------------------------------------- the hawkmoth

SAND, CREAM, BARK, UMBER, ROSE = lin("D8BC8C"), lin("F6E9CB"), lin("8F6E48"), lin("4E3826"), lin("E8708F")


def hawk_fore(t, k, p, fold):
    c = SAND.lerp(CREAM, smoothstep(0.55, 0.05, t) * 0.8)
    if fold < 0.12 and t > 0.12:
        c = c.lerp(BARK, 0.5)
    if zigzag(t, k, 0.3, 3, 0.02) or zigzag(t, k, 0.56, 5, 0.012) or zigzag(t, k, 0.61, 5, 0.012):
        c = BARK
    if zigzag(t, k, 0.8, 6, 0.016):
        c = CREAM
    streak = abs(k - (0.42 - 0.34 * smoothstep(0.35, 1, t)))
    if t > 0.35 and streak < 0.035:
        c = UMBER                                                        # the dark dash that runs out to the tip
    if k < 0.05:
        c = BARK
    if t > 0.955:
        c = UMBER if fold > 0.45 else CREAM
    return c


def hawk_hind(t, k, p, fold):
    c = ROSE.lerp(lin("F6B3BE"), smoothstep(0.1, 0.5, t))
    if zigzag(t, k, 0.52, 4, 0.045, 0.02) or zigzag(t, k, 0.78, 4, 0.04, 0.02):
        c = UMBER
    elif t > 0.6:
        c = CREAM.lerp(SAND, smoothstep(0.8, 0.95, t))
    return BARK if t > 0.95 else c


def hawk(path):
    clear()
    fur, eye = paint("MothFur"), paint("MothSoftEye")
    for s, side in ((1, "R"), (-1, "L")):
        wing(f"Fore_{side}", (s * 0.12, 0.15, 0.08), s,
             [(0, 14, 1.2), (0.08, 11, 1.27), (0.25, 3, 1.05), (0.5, -9, 0.82), (0.75, -23, 0.64), (0.92, -38, 0.5), (1, -48, 0.36)],
             7, hawk_fore, bow=12, scallop=0.03, camber=0.06)
        wing(f"Hind_{side}", (s * 0.11, -0.01, 0.05), s,
             [(0, -8, 0.56), (0.25, -20, 0.62), (0.55, -38, 0.56), (0.8, -54, 0.5), (1, -70, 0.34)],
             6, hawk_hind, scallop=0.04, camber=0.05)
        # Antennae: thick wands that end in a little hook
        base = Vector((s * 0.05, 0.43, 0.12))
        part = Part(f"Antenna_{side}")
        pts = [base + Vector((s * (0.02 + 0.3 * t), 0.3 * t - 0.02 * t, 0.2 * t - 0.03 * t * t)) for t in (i / 10 for i in range(11))]
        pts += [pts[-1] + Vector((s * 0.035, 0.0, 0.0)), pts[-1] + Vector((s * 0.05, -0.03, -0.012))]
        part.tube(pts, [0.012 + 0.012 * math.sin(math.pi * min(1, i / 12) ** 1.6) for i in range(12)] + [0.004], fur, sides=8,
                  colors=[CREAM if i % 2 else SAND for i in range(13)])
        finish(part, base)

    body = Part("Body")
    body.blob((0, 0.04, 0.0), (0.18, 0.26, 0.175), fur, color=SAND)
    ruff(body, (0, 0.04, 0.0), (0.18, 0.26, 0.175), [
        (-0.55, 13, 0.17, 0.05, 1.5, "8F6E48", "D8BC8C"), (-0.1, 15, 0.18, 0.054, 1.3, "B8986A", "F6E9CB"),
        (0.35, 15, 0.18, 0.054, 1.0, "D8BC8C", "F6E9CB"), (0.72, 13, 0.15, 0.05, 0.6, "F0DDB8", "FFF8E8")], fur)
    head = Vector((0, 0.38, 0.03))
    body.blob(head, (0.12, 0.125, 0.11), fur, color=SAND)
    for s in (1, -1):
        body.blob(head + Vector((s * 0.082, 0.04, 0.012)), (0.068, 0.075, 0.08), eye, color=lin("33202E"))
        body.blob(head + Vector((s * 0.128, 0.088, 0.045)), (0.02, 0.018, 0.024), eye, sides=12, rings=8, color=lin("FFF8EC"))
        lock(body, head + Vector((s * 0.03, 0.085, -0.045)), (s * 0.12, 0.6, -0.35), 0.1, 0.034, fur, SAND, CREAM)
    for i in range(5):                                                   # a soft tuft between the antennae
        lock(body, head + Vector((0.025 * (i - 2), 0.02, 0.09)), (0.25 * (i - 2), 0.1, 0.8), 0.09, 0.024, fur, SAND, CREAM)
    finish(body, (0, 0, 0))

    def stripe(t, seg, a, c):
        if t < 0.88 and 0.2 < seg < 0.75 and abs(math.cos(a)) > 0.5 and math.sin(a) > -0.45:
            return ROSE
        if 0.8 < seg:
            return UMBER if t < 0.9 else BARK
        return SAND if abs(math.cos(a)) > 0.22 or math.sin(a) < 0 else BARK
    abdomen((0, -0.13, 0.0), 0.72, 0.15, 7, SAND, stripe)
    legs(((0.17, 0.08, 0.05), (0.04, 0.1, -0.04), (-0.08, 0.1, -0.1)), "B8986A", "8F6E48")

    # The tongue, twice: a coil under the chin, and out, reaching for the nectar. The game shows one or the other
    mouth = Vector((0, 0.47, -0.02))
    coil = Part("TongueCoiled")
    pts = []
    for i in range(41):
        a = math.tau * 2.3 * i / 40
        r = 0.085 - 0.066 * i / 40
        pts.append(mouth + Vector((0, 0.03 + math.sin(a) * r, -0.085 + math.cos(a) * r)))
    coil.tube(pts, [0.016 - 0.008 * i / 40 for i in range(41)], fur, sides=8, colors=UMBER)
    finish(coil, mouth)
    out = Part("TongueOut")
    pts = [mouth + Vector((0, 0.3 * math.sin(t * math.pi * 0.5), -0.72 * t * t - 0.03 * t)) for t in (i / 16 for i in range(17))]
    out.tube(pts, [0.017 - 0.009 * i / 16 for i in range(17)], fur, sides=8, colors=UMBER)
    finish(out, mouth)
    export(path)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    models = os.path.join(os.getcwd(), "Assets", "Models")
    witch(args[0] if args else os.path.join(models, "witch_moth.glb"))
    hawk(args[1] if len(args) > 1 else os.path.join(models, "hawk_moth.glb"))
