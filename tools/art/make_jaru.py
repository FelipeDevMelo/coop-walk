"""Builds Jaru, the mandacaru fairy, for cel shading: Assets/Models/jaru.glb, rigged.

  blender --background --python tools/art/make_jaru.py
  blender --background --python tools/art/make_jaru.py -- <out.glb> --showcase   (adds her lift stone, no rig)
Animated in the game by Scripts/Fairies/JaruModel.cs, shaded by Assets/Shaders/toon.gdshaderinc.
The body, arms, belly, cheeks, brows and feet are built as overlapping volumes and fused with a
voxel remesh, then smoothed (so limbs grow out of the body instead of being stuck on). Ribs are
carved afterwards around each limb's own axis, and color is painted into vertex colors (lighter
crests, dark grooves, mottling, lichen), which the toon shader multiplies with its bands.
Faces +Y (the game's -Z). About 1.65 tall without the flower and boulder.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree

random.seed(3)
UP = Vector((0, 0, 1))
bpy.ops.wm.read_factory_settings(use_empty=True)


def lin(h):
    def ch(i):
        c = int(h[i:i + 2], 16) / 255
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return Vector((ch(0), ch(2), ch(4)))


def paint(name, h="FFFFFF"):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*lin(h), 1.0)
    return mat


# ---------------------------------------------------------------- mesh builder
class Part:
    def __init__(self, name):
        self.name = name
        self.verts, self.faces, self.mats, self.slots = [], [], [], []

    def _slot(self, mat):
        if mat not in self.slots:
            self.slots.append(mat)
        return self.slots.index(mat)

    def grid(self, rows, mat, cap=True):
        m = self._slot(mat)
        start, n = len(self.verts), len(rows[0])
        for row in rows:
            self.verts += [Vector(v) for v in row]
        for i in range(len(rows) - 1):
            for s in range(n):
                a, b = start + i * n + s, start + i * n + (s + 1) % n
                self.faces.append((a, b, b + n, a + n))
                self.mats.append(m)
        if cap:
            for ring, flip in ((0, True), (len(rows) - 1, False)):
                c = sum((Vector(v) for v in rows[ring]), Vector()) / n
                ci = len(self.verts)
                self.verts.append(c)
                base = start + ring * n
                for s in range(n):
                    f = (base + s, base + (s + 1) % n, ci)
                    self.faces.append(f[::-1] if flip else f)
                    self.mats.append(m)

    def blob(self, c, r, mat, turn=None, sides=24, rings=14, shape=None):
        turn = turn or Matrix.Identity(3)
        rows = []
        for i in range(1, rings):
            lat = -math.pi / 2 + math.pi * i / rings
            row = []
            for s in range(sides):
                lon = math.tau * s / sides
                k = shape(lat, lon) if shape else 1.0
                p = Vector((math.cos(lon) * math.cos(lat) * r[0] * k, math.sin(lon) * math.cos(lat) * r[1] * k, math.sin(lat) * r[2]))
                row.append(Vector(c) + turn @ p)
            rows.append(row)
        self.grid(rows, mat)

    def tube(self, pts, radii, mat, sides=12, cap=True):
        pts = [Vector(p) for p in pts]
        rows, side = [], None
        for i, p in enumerate(pts):
            ahead = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            side = ahead.orthogonal() if side is None else side - ahead * side.dot(ahead)
            side.normalize()
            other = ahead.cross(side)
            rows.append([p + (side * math.cos(math.tau * s / sides) + other * math.sin(math.tau * s / sides)) * radii[i] for s in range(sides)])
        self.grid(rows, mat, cap)

    def lathe(self, profile, mat, center=(0, 0, 0), turn=None, sides=32, squash=1.0):
        """profile: (height, radius) pairs along the local Z axis."""
        turn = turn or Matrix.Identity(3)
        rows = []
        for z, r in profile:
            rows.append([Vector(center) + turn @ Vector((math.cos(math.tau * s / sides) * r, math.sin(math.tau * s / sides) * r * squash, z))
                         for s in range(sides)])
        self.grid(rows, mat)

    def petal(self, base, direction, length, width, mat, curl=0.2, face=None, thick=0.01, steps=9):
        base, ahead = Vector(base), Vector(direction).normalized()
        face = Vector(face) if face else (UP if abs(ahead.z) < 0.9 else Vector((0, 1, 0)))
        face = (face - ahead * face.dot(ahead)).normalized()
        side = ahead.cross(face)
        cols = [-1, -0.6, -0.2, 0.2, 0.6, 1]
        rows = []
        for i in range(steps):
            t = i / (steps - 1)
            spread = math.sin(math.pi * min(0.985, t * 0.9 + 0.06)) ** 0.8 * width / 2
            mid = base + ahead * length * t + face * curl * length * t * t
            body = thick * math.sin(math.pi * min(0.97, t * 0.9 + 0.05))
            top = [mid + side * spread * k + face * ((k * k) * spread * 0.35 + body / 2) for k in cols]
            bot = [mid + side * spread * k + face * ((k * k) * spread * 0.35 - body / 2) for k in cols]
            rows.append(top + bot[::-1])
        self.grid(rows, mat)

    def build(self, smooth=True):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        for mat in self.slots:
            mesh.materials.append(mat)
        for poly, slot in zip(mesh.polygons, self.mats):
            poly.material_index = slot
            poly.use_smooth = smooth
        mesh.validate()
        mesh.update()
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(obj)
        return obj


def apply_modifier(obj, kind, **props):
    mod = obj.modifiers.new("m", kind)
    for k, v in props.items():
        setattr(mod, k, v)
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.view_layer.objects:
        o.select_set(o == obj)
    bpy.ops.object.modifier_apply(modifier=mod.name)


def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def spline(points, z):
    """Piecewise smooth interpolation of (z, value) pairs."""
    for (z0, v0), (z1, v1) in zip(points, points[1:]):
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            t = t * t * (3 - 2 * t)
            return v0 + (v1 - v0) * t
    return points[-1][1] if z > points[-1][0] else points[0][1]


# ---------------------------------------------------------------- the skeleton: axes the ribs are carved around
PROFILE = [(0.17, 0.0), (0.19, 0.22), (0.27, 0.34), (0.45, 0.41), (0.66, 0.43), (0.86, 0.405), (1.04, 0.365),
           (1.18, 0.34), (1.3, 0.335), (1.42, 0.315), (1.52, 0.265), (1.59, 0.18), (1.625, 0.07), (1.632, 0.0)]
ARM_R = [Vector(p) for p in ((0.3, 0.0, 1.02), (0.46, 0.03, 0.9), (0.56, 0.08, 0.76), (0.6, 0.12, 0.63))]
ARM_R_RAD = [0.125, 0.118, 0.11, 0.102]   # an even taper from a round shoulder to the wrist
ARM_L = [Vector(p) for p in ((-0.3, 0.0, 1.02), (-0.46, 0.03, 0.9), (-0.56, 0.08, 0.76), (-0.6, 0.12, 0.63))]
ARM_L_RAD = [0.125, 0.118, 0.11, 0.102]

skin = paint("CactusBody")
body = Part("Body")
body.lathe([(z, r) for z, r in PROFILE], skin, sides=64, squash=0.93)
body.blob((0, 0.1, 0.72), (0.33, 0.3, 0.3), skin, sides=32, rings=18)            # pot belly
body.blob(ARM_R[0] + Vector((0.02, 0, 0)), (0.15, 0.15, 0.14), skin)   # shoulder
body.tube(ARM_R, ARM_R_RAD, skin, sides=24)
body.blob(ARM_R[-1], (0.098, 0.098, 0.09), skin)
body.blob(ARM_L[0] - Vector((0.02, 0, 0)), (0.15, 0.15, 0.14), skin)   # shoulder
body.tube(ARM_L, ARM_L_RAD, skin, sides=24)
body.blob(ARM_L[-1], (0.092, 0.092, 0.085), skin)
for s in (1, -1):                                                                  # soft raised brows
    body.blob((s * 0.105, 0.245, 1.475), (0.07, 0.045, 0.022), skin,
              turn=Matrix.Rotation(-s * 0.22, 3, 'Y') @ Matrix.Rotation(-0.4, 3, 'X'))
    body.blob((s * 0.15, 0.235, 1.3), (0.08, 0.06, 0.065), skin)                    # cheeks
body.blob((0, 0.29, 1.355), (0.05, 0.04, 0.04), skin)                              # a soft snout bump
# idle hands: huge, hanging low and relaxed, fingers curled toward the body (a strong, ape-like stance)
def hand(tip, s):
    palm = tip + Vector((s * 0.02, 0.02, -0.13))
    body.blob(palm, (0.095, 0.155, 0.15), skin, sides=24, rings=16)
    for yo, size, drop in ((-0.085, 0.95, 0.0), (0.0, 1.05, 0.02), (0.085, 1.0, 0.0)):
        p0 = palm + Vector((0, yo, -0.1))
        p1 = p0 + Vector((-s * 0.015, yo * 0.15, -0.1 - drop))
        p2 = p1 + Vector((-s * 0.065, 0.0, -0.045))
        body.tube([p0, p1, p2], [0.068 * size, 0.063 * size, 0.056 * size], skin, sides=16)
        body.blob(p2, (0.056 * size, 0.056 * size, 0.058 * size), skin, sides=16, rings=10)
        body.blob(p1 + Vector((s * 0.01, 0, 0.0)), (0.07 * size, 0.067 * size, 0.06 * size), skin, sides=16, rings=10)  # knuckle
    t0 = palm + Vector((-s * 0.03, 0.13, 0.01))
    t1 = t0 + Vector((-s * 0.04, 0.07, -0.07))
    body.tube([t0, t1], [0.062, 0.055], skin, sides=16)
    body.blob(t1, (0.055, 0.055, 0.058), skin, sides=16, rings=10)


hand(ARM_R[-1], 1)
hand(ARM_L[-1], -1)
for s in (1, -1):                                                                  # big round feet
    body.blob((s * 0.2, 0.13, 0.13), (0.21, 0.28, 0.13), skin)
obj = body.build()
apply_modifier(obj, 'REMESH', mode='VOXEL', voxel_size=0.0095, adaptivity=0.0)
apply_modifier(obj, 'SMOOTH', factor=0.8, iterations=14)


def nearest_on(poly, radii, p):
    best = (1e9, None, None, None)
    for i in range(len(poly) - 1):
        a, b = poly[i], poly[i + 1]
        ab = b - a
        t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
        q = a + ab * t
        d = (p - q).length - (radii[i] + (radii[i + 1] - radii[i]) * t)
        if d < best[0]:
            best = (d, q, ab.normalized(), t + i)
    return best


def frame_angle(p, q, d):
    e1 = Vector((0, 1, 0))
    e1 = (e1 - d * e1.dot(d)).normalized()
    e2 = d.cross(e1)
    v = p - q
    return math.atan2(v.dot(e2), v.dot(e1))


BODY_RIBS, ARM_RIBS = 8, 5


def groove(angle, n, phase):
    """0 on a crest, 1 in the bottom of a groove; grooves are narrow, crests broad."""
    return abs(math.sin(n * (angle - phase) / 2)) ** 2.6


def where(p):
    """(region, angle, groove depth 0..1, fade) for a point on the body surface."""
    body_r = spline(PROFILE, p.z)
    d_body = math.hypot(p.x, p.y / 0.93) - body_r
    candidates = [(d_body, "body")]
    nr = nearest_on(ARM_R, ARM_R_RAD, p)
    nl = nearest_on(ARM_L, ARM_L_RAD, p)
    candidates += [(nr[0] + 0.03, "armR"), (nl[0] + 0.03, "armL")]
    region = min(candidates)[1]
    if region == "body":
        ang = math.atan2(p.y, p.x)
        g = groove(ang, BODY_RIBS, math.pi / 2)               # a crest faces front
        front = math.cos(ang - math.pi / 2)
        fade = 1 - smoothstep(0.45, 0.8, front) * smoothstep(1.12, 1.24, p.z)   # smooth face
        fade *= smoothstep(0.22, 0.38, p.z) * (1 - smoothstep(1.56, 1.62, p.z))
        fade *= 1 - 0.6 * smoothstep(0.5, 0.95, front) * (1 - smoothstep(0.55, 0.95, p.z))  # softer on the belly
        return region, ang, g, fade, body_r
    n = nr if region == "armR" else nl
    ang = frame_angle(p, n[1], n[2])
    g = groove(ang, ARM_RIBS, 0.3)
    fade = smoothstep(0.6, 1.3, n[3])                          # no ribs where the arm joins
    return region, ang, g, fade, 0.11


mesh = obj.data
mesh.update()
SKIN_TOP, SKIN_MID, SKIN_LOW = lin("8DBF78"), lin("5E9C7A"), lin("2F5F55")
GROOVE_C, CREST_C = lin("1E4038"), lin("B4D9A2")
LICHEN_A, LICHEN_B, SCAR = lin("CFCFA4"), lin("D9A545"), lin("8A6A44")
info = []
for v in mesh.vertices:
    region, ang, g, fade, rad = where(v.co)
    depth = (0.045 if region == "body" else 0.026) * g * fade * (rad / 0.4 if region == "body" else 1)
    v.co -= v.normal * depth
    info.append((region, ang, g * fade, v.co.copy()))
mesh.update()
apply_modifier(obj, 'SMOOTH', factor=0.6, iterations=22)
mesh = obj.data

col = mesh.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT')
for v, (region, ang, g, p) in zip(mesh.vertices, info):
    p = v.co
    h = smoothstep(0.3, 1.55, p.z)
    base = SKIN_LOW.lerp(SKIN_MID, smoothstep(0.0, 0.5, h)).lerp(SKIN_TOP, smoothstep(0.55, 1.0, h))
    if region != "body":
        base = SKIN_MID.lerp(SKIN_TOP, smoothstep(0.85, 1.3, p.z) * 0.8)
    crest = 1 - min(1.0, g * 3)
    c = base.lerp(CREST_C, 0.22 * crest * smoothstep(0.4, 1.0, p.z + 0.2))
    c = c.lerp(GROOVE_C, smoothstep(0.55, 0.98, g) * 0.75)
    m = noise.noise(p * 3.5) * 0.6 + noise.noise(p * 8.0) * 0.25           # broad mottling, painted look
    c *= 1.0 + m * 0.16
    # lichen near the ground and on the shady side
    l = noise.noise(p * 11.0 + Vector((3, 1, 7)))
    if p.z < 0.5 and noise.noise(p * 22.0) > 0.55 and region == "body":
        c = c.lerp(LICHEN_B if noise.noise(p * 9.0) > 0.3 else LICHEN_A, 0.7)
    # old healed scar across her right side
    sc = Vector((0.33, 0.21, 0.98))
    q = p - sc
    if False:
        c = SCAR * (1.1 + m * 0.4)
    # soft blush on the cheeks
    for s in (1, -1):
        dd = (p - Vector((s * 0.165, 0.27, 1.31))).length
        c = c.lerp(lin("E8988A"), 0.35 * (1 - smoothstep(0.02, 0.055, dd)))
    col.data[v.index].color = (*c, 1.0)
mesh.color_attributes.active_color = col
# keep the game asset light: the painted colors survive the decimation
apply_modifier(obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.18)
mesh = obj.data
for poly in mesh.polygons:
    poly.use_smooth = True   # shared vertices: smooth bands, and a far smaller file

bvh = BVHTree.FromObject(obj, bpy.context.evaluated_depsgraph_get())


def surface(origin, toward):
    hit = bvh.ray_cast(origin, (toward - origin).normalized())
    return (hit[0], hit[1]) if hit[0] else (None, None)


# ---------------------------------------------------------------- details
SPINE, WOOL = paint("Spine", "EDE0B4"), paint("Areole", "E2DACA")
EYE, SHINE, MOUTH = paint("Eye", "141A18"), paint("Shine", "FFFFFF"), paint("Mouth", "2A1A1E")
TONGUE = paint("Tongue", "E8737A")
LEATHER, LEATHER_D = paint("Leather", "9C5E34"), paint("LeatherDark", "6A3C22")
BRASS = paint("Brass", "D9B25A")
CHITA, CHITA_Y, CHITA_B = paint("Chita", "C9323C"), paint("ChitaYellow", "F2C12E"), paint("ChitaBlue", "2E6FB5")
PETAL, SEPAL, TUBE = paint("NightPetal", "FBF8EF"), paint("Sepal", "D48AA3"), paint("FlowerTube", "86B27B")
STAMEN, STIGMA = paint("Stamen", "F4E7A8"), paint("Stigma", "EBCB55")
FRUIT, BUD = paint("Fruit", "D02F68"), paint("Bud", "7FAE7F")
ROCK, ROPE, GOURD, CORK = paint("Rock", "A08A72"), paint("Rope", "C4A46A"), paint("Gourd", "D6A64E"), paint("Cork", "8A6A3A")
ROOT, WING = paint("Root", "7A5A3C"), paint("WingDry", "EADFC0")

d = Part("Details")


def areole(p, n, size=1.0, count=4):
    side = n.orthogonal().normalized()
    d.blob(p + n * 0.006 * size, (0.024 * size, 0.024 * size, 0.016 * size), WOOL, turn=n.to_track_quat('Z', 'Y').to_matrix(), sides=10, rings=6)
    for k in range(count):
        if k == 0:
            direction = (n + Vector((0, 0, -0.25))).normalized()
            L = 0.11 * size
        else:
            rot = Matrix.Rotation(math.tau * k / max(1, count - 1) + random.uniform(-0.3, 0.3), 3, n)
            direction = (n + (rot @ side) * random.uniform(0.55, 0.9)).normalized()
            L = random.uniform(0.055, 0.085) * size
        d.tube([p, p + direction * L], [0.0065 * size, 0.0006], SPINE, sides=6)


# body crests
for k in range(BODY_RIBS):
    ang = math.pi / 2 + math.tau * k / BODY_RIBS
    front = math.cos(ang - math.pi / 2)
    for z in [0.47 + 0.095 * i + (0.045 if k % 2 else 0) for i in range(12)]:
        if z > 1.52 or (front > 0.6 and z > 1.0) or (front > 0.9 and z < 1.0 and (z * 100) % 2 < 1):
            continue
        if abs(math.cos(ang)) > 0.85 and 0.78 < z < 1.05:
            continue   # where the arms grow out
        r = spline(PROFILE, z) + 0.4
        o = Vector((math.cos(ang) * r, math.sin(ang) * r, z))
        p, n = surface(o, Vector((0, 0, z)))
        if p:
            areole(p, n, 0.95 if front < 0.6 else 0.75, 4 if front < 0.6 else 3)
# arm crests
for poly, rads in ((ARM_R, ARM_R_RAD), (ARM_L, ARM_L_RAD)):
    for i in range(len(poly) - 1):
        a, b = poly[i], poly[i + 1]
        steps = max(1, int((b - a).length / 0.085))
        for s in range(steps):
            t = (s + 0.5) / steps
            if i == 0 and t < 0.75:
                continue
            q = a.lerp(b, t)
            dirn = (b - a).normalized()
            e1 = (Vector((0, 1, 0)) - dirn * dirn.y).normalized()
            e2 = dirn.cross(e1)
            for k in range(ARM_RIBS):
                if (k + s + i) % 2:
                    continue
                ang = 0.3 + math.tau * k / ARM_RIBS
                o = q + (e1 * math.cos(ang) + e2 * math.sin(ang)) * 0.4
                p, n = surface(o, q)
                if p:
                    areole(p, n, 0.8, 3)
# a woolly crown around the flower
for k in range(9):
    ang = math.tau * k / 9 + 0.2
    o = Vector((math.cos(ang) * 0.5, math.sin(ang) * 0.5, 1.72))
    p, n = surface(o, Vector((0, 0, 1.5)))
    if p and p.z > 1.5:
        areole(p, n, 0.7, 3)

# face: big open eyes and a wide, open smile
for s in (1, -1):
    o = Vector((s * 0.1, 0.8, 1.39))
    p, n = surface(o, Vector((s * 0.06, 0, 1.39)))
    rot = n.to_track_quat('Z', 'Y').to_matrix()
    d.blob(p - n * 0.012, (0.044, 0.056, 0.026), EYE, turn=rot @ Matrix.Rotation(s * 0.08, 3, 'Z'), sides=24, rings=14)
    d.blob(p + n * 0.008 + rot @ Vector((-0.013, 0.02, 0)), (0.008, 0.009, 0.003), SHINE, turn=rot, sides=10, rings=6)


def decal(shape, mat, lift=0.003, thick=0.004, cols=7, rows=7):
    """A thin slab lying on the face; shape(u, v) gives (x, z) for u, v in 0..1."""
    grid = []
    for i in range(rows):
        top, bot = [], []
        for j in range(cols):
            x, z = shape(j / (cols - 1), i / (rows - 1))
            p, n = surface(Vector((x, 0.8, z)), Vector((x * 0.6, 0, z)))
            top.append(p + n * (lift + thick))
            bot.append(p + n * lift)
        grid.append(top + bot[::-1])
    d.grid(grid, mat)


def smile(u, v, w=0.065, depth=0.05, z0=1.305):
    x = (u * 2 - 1) * w
    k = 1 - (u * 2 - 1) ** 2
    top = z0 + 0.014 * (1 - k)                 # corners curl up
    bottom = z0 - depth * math.sqrt(max(0.0, k))
    return x * (1 - 0.15 * v), top + (bottom - top) * v


# idle mouth: closed, small, a hint of a curve (expressions come later as variants)
decal(lambda u, v: ((u * 2 - 1) * 0.032, 1.3 + 0.004 * (u * 2 - 1) ** 2 - 0.006 * v), MOUTH, cols=9, rows=3)

# crown: fruit, bud, and the night flower on a long scaly tube
fp, fn = surface(Vector((-0.4, 0.25, 1.75)), Vector((0, 0, 1.4)))
fruit_turn = (fn + UP * 0.6).normalized().to_track_quat('Z', 'Y').to_matrix()
d.blob(fp + (fn + UP * 0.6).normalized() * 0.075, (0.062, 0.062, 0.095), FRUIT, turn=fruit_turn, sides=24, rings=16,
       shape=lambda lat, lon: 1 + 0.04 * noise.noise(Vector((lat * 3, lon * 2, 0))))
bp, bn = surface(Vector((0.35, -0.3, 1.75)), Vector((0, 0, 1.4)))
bud_dir = (bn + UP).normalized()
d.lathe([(0, 0.0), (0.01, 0.035), (0.05, 0.045), (0.1, 0.038), (0.14, 0.02), (0.16, 0.0)], BUD, center=bp - bud_dir * 0.01,
        turn=bud_dir.to_track_quat('Z', 'Y').to_matrix(), sides=16)
for k in range(6):
    a = math.tau * k / 6
    tt = bud_dir.to_track_quat('Z', 'Y').to_matrix()
    q = bp + tt @ Vector((math.cos(a) * 0.04, math.sin(a) * 0.04, 0.04 + 0.03 * (k % 2)))
    d.petal(q, tt @ Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, 1)), 0.05, 0.03, SEPAL, -0.2, face=tt @ Vector((math.cos(a), math.sin(a), 0)), thick=0.006)

base = Vector((0.02, -0.03, 1.6))
axis = Vector((-0.1, 0.32, 1)).normalized()
turn = axis.to_track_quat('Z', 'Y').to_matrix()
T = lambda v: base + turn @ Vector(v)
R = lambda v: turn @ Vector(v)
d.lathe([(0, 0.0), (0.0, 0.05), (0.08, 0.042), (0.16, 0.046), (0.22, 0.06), (0.25, 0.075), (0.255, 0.0)], TUBE, center=base, turn=turn, sides=20)
for k in range(14):                       # scales on the tube
    a = k * 2.39996
    z = 0.03 + 0.2 * (k / 14)
    r = 0.045 + 0.02 * (k / 14)
    out = Vector((math.cos(a), math.sin(a), 0))
    d.petal(T(out * r + Vector((0, 0, z))), R(out * 0.4 + Vector((0, 0, 1))), 0.04, 0.026, SEPAL, -0.25, face=R(out), thick=0.006)
for count, lift, length, width, mat, curl, off, z in (
        (12, -0.25, 0.2, 0.05, SEPAL, -0.25, 0.0, 0.23),     # sepals swept back
        (13, 0.55, 0.24, 0.07, PETAL, -0.18, 0.5, 0.245),    # the funnel
        (11, 0.95, 0.2, 0.065, PETAL, -0.1, 0.0, 0.25)):
    for i in range(count):
        a = math.tau * (i + off) / count + random.uniform(-0.06, 0.06)
        out = Vector((math.cos(a), math.sin(a), 0))
        direction = out * math.cos(lift) + Vector((0, 0, math.sin(lift)))
        d.petal(T(out * 0.055 + Vector((0, 0, z))), R(direction), length * random.uniform(0.92, 1.08), width, mat, curl,
                face=R(Vector((0, 0, 1))), thick=0.008)
for i in range(46):                       # stamen brush
    a = i * 2.39996
    rr = 0.01 + 0.04 * math.sqrt(i / 46)
    tip = Vector((math.cos(a) * rr * 1.5, math.sin(a) * rr * 1.5, 0.37 - rr * 0.9))
    d.tube([T((math.cos(a) * rr * 0.4, math.sin(a) * rr * 0.4, 0.24)), T(tip)], [0.003, 0.0025], STAMEN, sides=5)
    d.blob(T(tip), (0.007, 0.007, 0.005), STAMEN, sides=6, rings=4)
d.tube([T((0, 0, 0.24)), T((0, 0, 0.42))], [0.006, 0.006], STIGMA, sides=6)
for i in range(10):
    a = math.tau * i / 10
    d.tube([T((0, 0, 0.42)), T((math.cos(a) * 0.03, math.sin(a) * 0.03, 0.435))], [0.006, 0.003], STIGMA, sides=5)

GAME = "--showcase" not in sys.argv
# the lift stone: an environment prop (what Jaru picks up), with her mandacaru emblem carved in
STONE = Vector((1.3, 0.3, 0.0))
rock = Part("LiftStone")
rc = STONE + Vector((0, 0, 0.3))
rock.blob(rc, (0.44, 0.37, 0.36), ROCK, sides=56, rings=34,
          shape=lambda lat, lon: 1 + 0.1 * noise.noise(Vector((math.cos(lon) * 1.4, math.sin(lon) * 1.4, lat * 1.4)))
          + 0.035 * noise.noise(Vector((lon * 3, lat * 3, 1.0))))
robj = rock.build()
for v in robj.data.vertices:                     # sits flat on the ground
    if v.co.z < STONE.z + 0.02:
        v.co.z = STONE.z + 0.02
apply_modifier(robj, 'REMESH', mode='VOXEL', voxel_size=0.01, adaptivity=0.0)
apply_modifier(robj, 'SMOOTH', factor=0.6, iterations=20)
stone_bvh = BVHTree.FromObject(robj, bpy.context.evaluated_depsgraph_get())
EMB = stone_bvh.ray_cast(rc + Vector((-0.25, 1.5, 0.05)), Vector((0.16, -1, 0)).normalized())[0]
EMB_N = (EMB - rc).normalized()
EMB_U = Vector((0, 0, 1)).cross(EMB_N).normalized()
EMB_V = EMB_N.cross(EMB_U)
LINES = [((0, -0.13), (0, 0.15)),                                       # trunk
         ((0, -0.02), (-0.09, -0.02)), ((-0.09, -0.02), (-0.09, 0.09)),  # left branch
         ((0, 0.03), (0.09, 0.03)), ((0.09, 0.03), (0.09, 0.12))]        # right branch


def seg_dist(p, a, b):
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    t = max(0.0, min(1.0, ((p[0] - ax) * dx + (p[1] - ay) * dy) / (dx * dx + dy * dy)))
    return math.hypot(p[0] - ax - dx * t, p[1] - ay - dy * t)


mesh_r = robj.data
mesh_r.update()
carve = {}
for v in mesh_r.vertices:
    q = v.co - EMB
    if q.dot(EMB_N) < -0.08:
        continue
    uv = (q.dot(EMB_U), q.dot(EMB_V))
    dist = min(seg_dist(uv, a, b) for a, b in LINES)
    ring = abs(math.hypot(*uv) - 0.2)
    k = max(1 - smoothstep(0.012, 0.024, dist), 1 - smoothstep(0.008, 0.018, ring))
    if k > 0:
        v.co -= v.normal * 0.014 * k
        carve[v.index] = k
mesh_r.update()
rcol = mesh_r.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT')
for v in mesh_r.vertices:
    p = v.co
    c = lin("C2AC90").lerp(lin("74604F"), smoothstep(0.15, -0.25, (p - rc).z))
    c *= 1 + noise.noise(p * 4) * 0.16 + noise.noise(p * 11) * 0.06
    if noise.noise(p * 9 + Vector((5, 5, 5))) > 0.45 and (p - rc).z > 0.05 and (p - EMB).length > 0.26:
        c = c.lerp(lin("D9A545"), 0.75)            # lichen
    if noise.noise(p * 6 + Vector((1, 9, 2))) > 0.4 and (p - rc).z < -0.1:
        c = c.lerp(lin("6E8B5A"), 0.6)             # moss at the foot
    k = carve.get(v.index, 0.0)
    if k:
        c = c.lerp(lin("F2C14E"), k)               # her emblem, painted gold in the groove
    rcol.data[v.index].color = (*c, 1.0)
mesh_r.color_attributes.active_color = rcol
mesh_r.materials.clear()
mesh_r.materials.append(paint("RockPainted"))
for k in range(0 if GAME else 7):                  # a few pebbles around it
    a = random.uniform(0, math.tau)
    r = random.uniform(0.5, 0.75)
    d.blob(STONE + Vector((math.cos(a) * r, math.sin(a) * r, 0.03)), (random.uniform(0.04, 0.08),) * 2 + (0.035,), ROCK, sides=12, rings=8)

# caroa rope belt: three twisted strands following the waist
belt_pts = []
for i in range(64):
    a = math.tau * i / 64
    z = 0.56 - 0.05 * math.sin(a) + 0.015 * math.cos(a)      # sags under the belly
    p, n = surface(Vector((math.cos(a) * 1.2, math.sin(a) * 1.2, z)), Vector((0, 0, z)))
    belt_pts.append(p + n * 0.012 if p and math.hypot(p.x, p.y / 0.93) < spline(PROFILE, p.z) + 0.07 else None)
belt_pts = [p for p in belt_pts if p]
for strand in range(3):
    pts = []
    for i in range(len(belt_pts) * 3):
        t = i / 3
        j = int(t) % len(belt_pts)
        p = belt_pts[j].lerp(belt_pts[(j + 1) % len(belt_pts)], t - int(t))
        a = t * 2.2 + strand * math.tau / 3
        pts.append(p + Vector((0, 0, math.cos(a) * 0.012)) + p.normalized() * math.sin(a) * 0.006)
    d.tube(pts, [0.011] * len(pts), ROPE, sides=8, cap=False)
# root toes, gripping the ground
for s in (1, -1):
    for k in range(4):
        a = -0.9 + k * 0.6
        start = Vector((s * 0.2 + math.sin(a) * 0.19, 0.13 + math.cos(a) * 0.26, 0.035))
        end = start + Vector((math.sin(a) * 0.09, math.cos(a) * 0.09, -0.04))
        d.tube([start + Vector((0, 0, 0.03)), start, end], [0.022, 0.018, 0.006], ROOT, sides=8)

# vaqueiro leather backpack, with a rolled chita blanket on top: Sumare's seat
def superblob(c, r, mat, e=0.35, sides=40, rings=24):
    def sp(x, k):
        return math.copysign(abs(x) ** k, x)
    rows = []
    for i in range(1, rings):
        lat = -math.pi / 2 + math.pi * i / rings
        row = []
        for j in range(sides):
            lon = math.tau * j / sides
            row.append(Vector(c) + Vector((r[0] * sp(math.cos(lat), e) * sp(math.cos(lon), e),
                                           r[1] * sp(math.cos(lat), e) * sp(math.sin(lon), e),
                                           r[2] * sp(math.sin(lat), e))))
        rows.append(row)
    d.grid(rows, mat)


PACK = Vector((0, -0.375, 0.98))
superblob(PACK, (0.19, 0.11, 0.2), LEATHER)
superblob(PACK + Vector((0, -0.105, -0.06)), (0.13, 0.03, 0.09), LEATHER_D, e=0.4)          # front pocket
superblob(PACK + Vector((0, -0.02, 0.12)), (0.2, 0.125, 0.09), LEATHER_D, e=0.45)          # flap
for x in (-0.09, 0.09):                                                                     # flap straps and buckles
    d.tube([PACK + Vector((x, -0.12, 0.17)), PACK + Vector((x, -0.15, 0.06)), PACK + Vector((x, -0.14, -0.04))],
           [0.016, 0.016, 0.016], LEATHER_D, sides=8)
    superblob(PACK + Vector((x, -0.152, 0.05)), (0.026, 0.01, 0.022), BRASS, e=0.5, sides=16, rings=10)
# stitching dots around the flap
for k in range(18):
    a = math.pi * (k / 17)
    d.blob(PACK + Vector((math.cos(a) * -0.17, -0.143, 0.05 + math.sin(a) * 0.08)), (0.006, 0.004, 0.006), CHITA_Y, sides=6, rings=4)
# bandolier, cangaceiro style: one strap from the pack, over her left side, across the chest
harness = []
for i in range(96):
    a = math.tau * i / 96
    z = 0.95 - 0.27 * math.cos(a)
    p, n = surface(Vector((math.cos(a) * 1.2, math.sin(a) * 1.2, z)), Vector((0, 0, z)))
    if p and not (p.y < -0.25 and abs(p.x) < 0.17) and math.hypot(p.x, p.y / 0.93) < spline(PROFILE, p.z) + 0.07:
        harness.append(p + n * 0.012)
for i in range(len(harness) - 1):
    if (harness[i] - harness[i + 1]).length < 0.1:
        d.tube([harness[i], harness[i + 1]], [0.024, 0.024], LEATHER, sides=8, cap=False)
bp_front, bn_front = surface(Vector((0, 0.9, 0.95)), Vector((0, 0, 0.95)))
superblob(bp_front + bn_front * 0.025, (0.04, 0.012, 0.032), BRASS, e=0.5, sides=16, rings=10)
# rolled chita blanket strapped on top
ROLL = PACK + Vector((0, -0.01, 0.27))
roll_axis = Matrix.Rotation(math.pi / 2, 3, 'Y')
d.lathe([(-0.2, 0.0), (-0.2, 0.065), (0.2, 0.065), (0.2, 0.0)], CHITA, center=ROLL, turn=roll_axis, sides=24)
for x, mat in ((-0.15, CHITA_Y), (-0.05, CHITA_B), (0.05, CHITA_Y), (0.15, CHITA_B)):
    d.lathe([(-0.012, 0.0), (-0.012, 0.067), (0.012, 0.067), (0.012, 0.0)], mat, center=ROLL + Vector((x, 0, 0)), turn=roll_axis, sides=24)
for k in range(10):                                                                         # little flowers of the chita print
    a = random.uniform(0, math.tau)
    x = random.uniform(-0.18, 0.18)
    d.blob(ROLL + Vector((x, math.cos(a) * 0.067, math.sin(a) * 0.067)), (0.012, 0.012, 0.012), CHITA_Y if k % 2 else paint("ChitaWhite", "F5EFE0"), sides=8, rings=5)
for x in (-0.11, 0.11):
    d.lathe([(-0.008, 0.0), (-0.008, 0.072), (0.008, 0.072), (0.008, 0.0)], LEATHER_D, center=ROLL + Vector((x, 0, 0)), turn=roll_axis, sides=24)

# small dry seed-wings, swept up and back, with darker veins
VEIN = paint("WingVein", "A88B5C")
for s in (1, -1):
    root = Vector((s * 0.12, -0.3, 1.33))
    for direction, length, width in (((s * 0.5, -0.6, 0.75), 0.44, 0.16), ((s * 0.7, -0.55, 0.05), 0.3, 0.11)):
        dirn = Vector(direction).normalized()
        d.petal(root, dirn, length, width, WING, 0.06, face=(0, -1, 0.2), thick=0.005, steps=12)
        side = dirn.cross(Vector((0, -1, 0.2))).normalized()
        for k in (-0.5, 0.0, 0.5):
            tip = root + dirn * length * (0.85 - abs(k) * 0.2) + side * width * 0.28 * k
            d.tube([root, root.lerp(tip, 0.5) + side * width * 0.06 * k, tip], [0.006, 0.004, 0.002], VEIN, sides=5)

dobj = d.build()
apply_modifier(dobj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.25)


# ---------------------------------------------------------------- rig
# Bones: Root > Body > Head; Body > UpperArm/ForeArm/Hand_L/R; Body > Wing_L/R; Root > Foot_L/R.
# Weights come from distances to each bone (a soft nearest-bone blend), with accessories pinned
# by material: the pack and belt to the body, eyes and crown to the head, wings to their bone.

def seg_closest(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return a + ab * t, t


BONES = {}


def bone_def(name, head, tail, parent=None):
    BONES[name] = (Vector(head), Vector(tail), parent)


bone_def("Root", (0, 0, 0), (0, 0.2, 0))
bone_def("Body", (0, 0, 0.25), (0, 0, 1.08), "Root")
bone_def("Head", (0, 0, 1.08), (0, 0, 1.7), "Body")
for side, s in (("L", -1), ("R", 1)):
    arm = ARM_L if s < 0 else ARM_R
    bone_def(f"UpperArm_{side}", arm[0], arm[1], "Body")
    bone_def(f"ForeArm_{side}", arm[1], arm[3] + Vector((0, 0, 0.04)), f"UpperArm_{side}")
    bone_def(f"Hand_{side}", arm[3] + Vector((0, 0, 0.04)), arm[3] + Vector((s * 0.0, 0.0, -0.36)), f"ForeArm_{side}")
    bone_def(f"Foot_{side}", (s * 0.2, 0.05, 0.26), (s * 0.2, 0.32, 0.06), "Root")
    bone_def(f"Wing_{side}", (s * 0.12, -0.3, 1.33), (s * 0.32, -0.52, 1.62), "Body")

ACCESSORY_BONE = {
    "Leather": "Body", "LeatherDark": "Body", "Brass": "Body", "Chita": "Body", "ChitaYellow": "Body",
    "ChitaBlue": "Body", "ChitaWhite": "Body", "Rope": "Body", "Gourd": "Body", "Cork": "Body",
    "Eye": "Head", "Shine": "Head", "Mouth": "Head", "NightPetal": "Head", "Sepal": "Head", "FlowerTube": "Head",
    "Stamen": "Head", "Stigma": "Head", "Fruit": "Head", "Bud": "Head",
}


def arm_param(p, arm):
    """(distance from the arm's axis, 0..1 position along it) for the closest point of the arm."""
    lengths = [(arm[i + 1] - arm[i]).length for i in range(len(arm) - 1)]
    total, run, best = sum(lengths), 0.0, (1e9, 0.0)
    for i in range(len(arm) - 1):
        q, t = seg_closest(p, arm[i], arm[i + 1])
        dist = (p - q).length
        if dist < best[0]:
            best = (dist, (run + lengths[i] * t) / total)
        run += lengths[i]
    return best


def weights_for(p):
    """Bone weights for a point on the body surface. Arms and hands are decided first, by their own
    axes, so the inside of an arm resting against the body is never left behind on the trunk."""
    for side, s, arm, rad in (("L", -1, ARM_L, ARM_L_RAD), ("R", 1, ARM_R, ARM_R_RAD)):
        wrist = arm[3]
        palm = wrist + Vector((s * 0.02, 0.02, -0.15))
        off_body = math.hypot(p.x, p.y / 0.93) - spline(PROFILE, p.z) > 0.02
        in_hand = ((p.x - palm.x) / 0.21) ** 2 + ((p.y - palm.y) / 0.27) ** 2 < 1
        if s * p.x > 0 and p.z < wrist.z + 0.03 and in_hand and off_body:
            k = smoothstep(wrist.z + 0.03, wrist.z - 0.07, p.z)
            return {f"Hand_{side}": k, f"ForeArm_{side}": 1 - k} if k < 1 else {f"Hand_{side}": 1.0}
        dist, u = arm_param(p, arm)
        if s * p.x > 0 and (dist < 0.16 or (p - arm[0]).length < 0.19):
            elbow = (arm[1] - arm[0]).length / sum((arm[i + 1] - arm[i]).length for i in range(3))
            fore = smoothstep(elbow - 0.08, elbow + 0.08, u)
            body = 1 - smoothstep(0.0, 0.28, u)          # the shoulder blends into the body
            if (p - arm[0]).length < 0.19 and s * (p.x - arm[0].x) < 0:
                body = max(body, 0.6)
            w = {f"UpperArm_{side}": (1 - fore) * (1 - body), f"ForeArm_{side}": fore * (1 - body), "Body": body}
            return {k: v for k, v in w.items() if v > 0.01}
    w = {}
    for side, s in (("L", -1), ("R", 1)):
        if p.z < 0.3 and s * p.x > 0:
            w[f"Foot_{side}"] = 1 - smoothstep(0.16, 0.3, p.z)
    trunk = 1 - sum(w.values())
    up = smoothstep(1.02, 1.2, p.z)
    w["Head"] = trunk * up
    w["Body"] = trunk * (1 - up)
    return {k: v for k, v in w.items() if v > 0.01}


def rig(objs):
    arm_data = bpy.data.armatures.new("JaruRig")
    arm_obj = bpy.data.objects.new("JaruRig", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    for o in bpy.context.view_layer.objects:
        o.select_set(o == arm_obj)
    bpy.ops.object.mode_set(mode='EDIT')
    for name, (head, tail, parent) in BONES.items():
        b = arm_data.edit_bones.new(name)
        b.head, b.tail = head, tail
    for name, (head, tail, parent) in BONES.items():
        if parent:
            arm_data.edit_bones[name].parent = arm_data.edit_bones[parent]
            arm_data.edit_bones[name].use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')

    for obj in objs:
        groups = {name: obj.vertex_groups.new(name=name) for name in BONES}
        mats = [m.name for m in obj.data.materials]
        vert_mat = {}
        parent = list(range(len(obj.data.vertices)))   # connected pieces (each spine, each areole)

        def find(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]
                i = parent[i]
            return i
        for poly in obj.data.polygons:
            vs = list(poly.vertices)
            for vi in vs:
                vert_mat[vi] = mats[poly.material_index] if mats else ""
                parent[find(vi)] = find(vs[0])
        pieces = {}
        for v in obj.data.vertices:
            pieces.setdefault(find(v.index), []).append(v.co)
        centre = {k: sum(vs, Vector()) / len(vs) for k, vs in pieces.items()}
        for v in obj.data.vertices:
            m = vert_mat.get(v.index, "")
            p = v.co
            if m in ("WingDry", "WingVein"):
                ws = {"Wing_L" if p.x < 0 else "Wing_R": 1.0}
            elif m == "Root":
                ws = {"Foot_L" if p.x < 0 else "Foot_R": 1.0}
            elif m in ACCESSORY_BONE:
                ws = {ACCESSORY_BONE[m]: 1.0}
                if m in ("Rope", "Gourd", "Cork") and p.z < 0.3:
                    ws = {"Body": 1.0}
            elif m in ("Spine", "Areole"):
                ws = weights_for(centre[find(v.index)])   # a spine moves as one piece
            else:
                ws = weights_for(p)
            for name, value in ws.items():
                groups[name].add([v.index], value, 'REPLACE')
        mod = obj.modifiers.new("Armature", 'ARMATURE')
        mod.object = arm_obj
        obj.parent = arm_obj
    return arm_obj


if __name__ == "__main__":
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")] if "--" in sys.argv else []
    out = args[0] if args else os.path.join(os.getcwd(), "Assets", "Models", "jaru.glb")
    if GAME:
        bpy.data.objects.remove(robj)
        rig([obj, dobj])
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_vertex_color='ACTIVE', export_apply=True)
    print("built", out, len(mesh.vertices))
