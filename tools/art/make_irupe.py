"""Builds Irupe, the Victoria water lily fairy, for cel shading.

  blender --background --python tools/art/make_irupe.py -- <out.glb>
The Victoria water lily opens only at night, white on the first night and pink on the second, and Irupe
is that bloom by moonlight: tall, calm and a little otherworldly. She floats instead of walking, in a
long gown of the lily's petals (white outside, blushing pink inside) belted by its burgundy sepals.
Her hair is long white petals with pink tips, a glowing crescent moon sits on her brow, and behind her
head a lily pad with its upturned red rim is her halo. She carries her light as an orb of moonlight
between her hands, and her wings are a luna moth's, with long trailing tails. Faces +Y (the game's -Z),
about 1.9 tall with her halo.
Animated in the game by Scripts/Fairies/IrupeModel.cs.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector, noise

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from toon_kit import UP, Part, Surface, apply_modifier, fuse, lin, paint, paint_vertices, smoothstep  # noqa: E402

random.seed(11)
bpy.ops.wm.read_factory_settings(use_empty=True)


def frame_for(axis):
    """A rotation whose Z axis points along axis."""
    return Vector(axis).normalized().to_track_quat('Z', 'Y').to_matrix()


# ---------------------------------------------------------------- body: slender, long necked, arms cupped forward
HEAD_C, HEAD_R = Vector((0, 0.0, 1.6)), (0.16, 0.148, 0.17)
F = 1.55   # eyes and lids, a little large: she is a storybook fairy
NECK = 1.42
TORSO = [(0.8, 0.0), (0.82, 0.075), (0.92, 0.085), (1.02, 0.07), (1.12, 0.074), (1.22, 0.085), (1.3, 0.08),
         (1.36, 0.05), (1.42, 0.032), (1.48, 0.03), (1.5, 0.0)]
ARM = [Vector(p) for p in ((0.09, -0.005, 1.33), (0.17, 0.02, 1.13), (0.12, 0.16, 1.02))]   # hands cupped at the orb
ARM_RADII = [0.026, 0.021, 0.017]
HAND = ARM[2] + Vector((-0.02, 0.03, -0.005))
ORB = Vector((0, 0.2, 1.04))

skin = paint("IrupeSkin")
body = Part("Skin")   # not "Body": the glTF importer would rename the bone of that name
body.lathe(TORSO, skin, sides=32, squash=0.78)
body.blob(HEAD_C, HEAD_R, skin, sides=48, rings=28)
body.blob(HEAD_C + Vector((0, 0.06, -0.09)), (0.095, 0.08, 0.075), skin, sides=24, rings=14)          # a soft, narrow chin
for s in (1, -1):
    m = Vector((s, 1, 1))
    arm = [p * m for p in ARM]
    body.tube(arm, ARM_RADII, skin, sides=12)
    body.blob(HAND * m, (0.018, 0.035, 0.03), skin, sides=16, rings=10, turn=frame_for((-s * 0.6, 0.6, 0.3)))   # slender hand
obj = body.build()
fuse(obj, voxel=0.005, smooth=6, factor=0.5)

SKIN, SKIN_SHADE, BLUSH = lin("FAF0EE"), lin("DCC6E4"), lin("F2A2C4")
BODICE, BODICE_DEEP = lin("FBEAF2"), lin("E9A6C6")


def body_color(p, n):
    if p.z > NECK - 0.04:
        c = SKIN.lerp(SKIN_SHADE, smoothstep(0.5, -0.3, n.y) * 0.6)
        for s in (1, -1):
            d_ = (p - (HEAD_C + Vector((s * 0.09, 0.12, -0.065)))).length
            c = c.lerp(BLUSH, 0.5 * (1 - smoothstep(0.01, 0.045, d_)))
        return c
    if abs(p.x) > 0.08 and p.z > 0.95:
        return SKIN                                                   # arms
    return BODICE.lerp(BODICE_DEEP, smoothstep(1.3, 0.9, p.z))     # a bodice that blushes toward the waist


paint_vertices(obj, body_color)
apply_modifier(obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.35)
for poly in obj.data.polygons:
    poly.use_smooth = True
surf = Surface(obj)
d = Part("Details")

# ---------------------------------------------------------------- face: serene, half-closed eyes that glow faintly
EYE, IRIS, PUPIL = paint("Eye", "FBF8FF"), paint("MoonIris", "7FD3E6"), paint("Pupil", "1E2A48")
SHINE, LASH, MOUTH, BROW = paint("Shine", "FFFFFF"), paint("Lash", "3A2E5A"), paint("Mouth", "B5617E"), paint("Brow", "B9A6D8")
EYE_Z = HEAD_C.z - 0.016
for s in (1, -1):
    p, n = surf.hit((s * 0.065, 0.6, EYE_Z), (s * 0.045, 0, EYE_Z))
    up = (UP - n * n.dot(UP)).normalized()
    right = n.cross(up)
    frame = Matrix((right, up, n)).transposed()
    tilt = frame @ Matrix.Rotation(-s * 0.1, 3, 'Z')                   # outer corners down a little: calm
    d.blob(p + n * 0.005 - up * 0.004 * F, (0.029 * F, 0.023 * F, 0.01 * F), EYE, turn=tilt, sides=24, rings=12)       # almond, half closed
    d.blob(p + n * 0.013 - up * 0.005 * F, (0.022 * F, 0.022 * F, 0.007 * F), IRIS, turn=tilt, sides=20, rings=10)
    d.blob(p + n * 0.018 - up * 0.009 * F, (0.008 * F, 0.011 * F, 0.004 * F), PUPIL, turn=tilt, sides=12, rings=8)
    d.blob(p + n * 0.021 + right * (-0.008) + up * 0.0, (0.005 * F, 0.005 * F, 0.002), SHINE, turn=frame, sides=8, rings=4)
    lid = []                                                          # a heavy upper lid line, a long flick outward
    for i in range(8):
        t = i / 7
        lid.append(p + n * 0.012 + right * (s * (-0.03 + 0.06 * t) * F) + up * (0.012 + 0.008 * math.sin(math.pi * t) - 0.008 * t) * F)
    lid.append(lid[-1] + right * (s * 0.028) + up * 0.006)
    d.tube(lid, [0.002, 0.0045, 0.006, 0.0065, 0.0065, 0.006, 0.005, 0.004, 0.0012], LASH, sides=6)
    brow = []
    for i in range(6):                                                # fine, high, arched brows
        t = i / 5
        brow.append(p + n * 0.008 + right * (s * (-0.015 + 0.045 * t) * F) + up * (0.05 + 0.01 * math.sin(math.pi * t) - 0.006 * t) * F)
    d.tube(brow, [0.0012, 0.0025, 0.003, 0.003, 0.0025, 0.0012], BROW, sides=6)
mouth = []
for i in range(7):                                                    # a small, quiet smile
    t = i / 6
    x = -0.018 + 0.036 * t
    z = HEAD_C.z - 0.1 - 0.003 * math.sin(math.pi * t)
    q, m = surf.hit((x, 0.6, z), (x * 0.5, 0, z))
    mouth.append(q + m * 0.002)
d.tube(mouth, [0.001, 0.002, 0.0025, 0.0025, 0.0025, 0.002, 0.001], MOUTH, sides=6)

# a glowing crescent moon on her brow
GLOW = paint("MoonGlow", "FFF4C8")
cres = []
for i in range(11):
    a = math.radians(200 + 140 * i / 10)
    q, m = surf.hit((0.03 * math.cos(a), 0.6, HEAD_C.z + 0.105 + 0.03 * math.sin(a)), (0, 0, HEAD_C.z + 0.1))
    cres.append(q + m * 0.004)
d.tube(cres, [0.001, 0.003, 0.0045, 0.0055, 0.006, 0.006, 0.006, 0.0055, 0.0045, 0.003, 0.001], GLOW, sides=8)

# ---------------------------------------------------------------- petals
PETAL, INNER, SEPAL, HAIR = paint("LilyPetal"), paint("LilyInner"), paint("LilySepal"), paint("LilyHair")
WHITE, CREAM, PINK, ROSE = lin("FFFDF8"), lin("F4EEE6"), lin("F2A7C8"), lin("C24C86")
WINE, WINE_DARK = lin("7A1E3C"), lin("4A0E24")


def white_petal(t, k):
    """First-night petal: white, cream at the base, faint veins, a pink blush at the tip."""
    c = CREAM.lerp(WHITE, smoothstep(0.0, 0.3, t))
    c = c.lerp(lin("E2D2E6"), abs(math.sin(k * 6.0)) ** 30 * 0.6)
    return c.lerp(PINK, smoothstep(0.45, 1.0, t) * 0.75).lerp(lin("D7609A"), smoothstep(0.9, 1.0, t) * 0.4)


def pink_petal(t, k):
    """Second-night petal: deep rose at the heart, pink, pale at the tip."""
    return ROSE.lerp(PINK, smoothstep(0.0, 0.5, t)).lerp(lin("FBD9E8"), smoothstep(0.6, 1.0, t))


def hair_tint(t, k):
    c = lin("E8DDF4").lerp(lin("F6EEF8"), smoothstep(0.0, 0.35, t)).lerp(lin("E58AB6"), smoothstep(0.55, 1.0, t) * 0.85)
    return c.lerp(lin("B8A2D6"), abs(math.sin(k * 5.0)) ** 24 * 0.5)


def sepal_tint(t, k):
    return WINE.lerp(WINE_DARK, abs(k) ** 2 * 0.6).lerp(lin("A8406A"), smoothstep(0.7, 1.0, t) * 0.4)


DENSE = [i / 7 - 1 for i in range(15)]

# the gown: an inner layer of pink, then long white petals, flaring at the hem like an open bloom
WAIST = 0.95
for layer, (count, length, width, lean, mat, tint, inset) in enumerate((
        (11, 0.86, 0.22, 0.13, INNER, pink_petal, 0.06), (13, 0.9, 0.24, 0.2, PETAL, white_petal, 0.08))):
    for i in range(count):
        a = math.tau * (i + 0.5 * layer) / count + 0.1
        out = Vector((math.cos(a), math.sin(a) * 0.85, 0))
        vary = 1 + 0.05 * math.sin(i * 2.7 + layer)
        d.petal(out * inset + UP * WAIST, out * lean - UP, length * vary, width, mat, curl=0.22, face=out, thick=0.01,
                steps=14, ruffle=0.012, waves=3, tint=tint, cols=DENSE)
# the burgundy sepals at the waist, a peplum (the lily's spiny sepals)
for i in range(5):
    a = math.tau * i / 5 + 0.6
    out = Vector((math.cos(a), math.sin(a) * 0.85, 0))
    d.petal(out * 0.075 + UP * (WAIST + 0.04), out * 0.8 - UP * 0.6, 0.2, 0.12, SEPAL, curl=0.3, face=out, thick=0.012,
            steps=9, tint=sepal_tint)
# a collar of small white petals at the neckline
for i in range(9):
    a = math.tau * i / 9 + 0.2
    out = Vector((math.cos(a), math.sin(a) * 0.8, 0))
    d.petal(out * 0.06 + UP * 1.34, out * 0.8 + UP * 0.25, 0.09, 0.06, PETAL, curl=-0.35, face=out + UP, thick=0.006,
            steps=7, tint=white_petal)

# long petal sleeves hanging from her forearms
for s in (1, -1):
    m = Vector((s, 1, 1))
    elbow = ARM[1] * m
    for k in range(3):
        a = -0.6 + 0.6 * k
        out = Vector((s * math.cos(a), math.sin(a) * 0.6 - 0.3, 0)).normalized()
        d.petal(elbow + out * 0.02 + Vector((0, 0.04, -0.02)), out * 0.35 - UP + Vector((0, -0.15, 0)), 0.36, 0.11, PETAL,
                curl=0.2, face=out, thick=0.006, steps=11, ruffle=0.008, waves=3, tint=white_petal, cols=DENSE)

# ---------------------------------------------------------------- hair: long white petals with pink tips
CROWN = HEAD_C + Vector((0, -0.01, HEAD_R[2] * 0.95))
for ring, (count, lat, length, width) in enumerate(((13, 1.15, 0.3, 0.13), (13, 0.75, 0.4, 0.14), (11, 0.3, 0.55, 0.14))):
    for i in range(count):
        a = math.tau * (i + 0.5 * ring) / count + math.pi / 2
        out = Vector((math.cos(a), math.sin(a), 0))
        front = math.sin(a)
        if front > (0.55 if ring < 2 else 0.1):
            continue                                                 # leave her face open
        base = HEAD_C + Vector((out.x * HEAD_R[0] * math.cos(lat), out.y * HEAD_R[1] * math.cos(lat), HEAD_R[2] * math.sin(lat))) * 1.03
        tang = (out * math.sin(lat) - UP * math.cos(lat)).normalized()
        flow = length * (1.0 + 0.6 * smoothstep(0.2, -0.9, front))   # longest down her back
        d.petal(base, tang + out * 0.2 - UP * 0.4, flow, width, HAIR, curl=-0.2, face=out, thick=0.007, steps=12,
                ruffle=0.004, waves=3, tint=hair_tint, cols=DENSE)
# a center parting: two petals sweeping down each side of her face, and two long locks over her shoulders
for s in (1, -1):
    d.petal(HEAD_C + Vector((s * 0.02, 0.05, 0.16)), (s * 0.7, 0.55, -0.45), 0.18, 0.11, HAIR, curl=-0.55,
            face=(s * 0.3, 0.4, 1), thick=0.007, steps=10, tint=hair_tint, cols=DENSE)
    d.petal(HEAD_C + Vector((s * 0.14, 0.0, 0.02)), (s * 0.25, 0.25, -1), 0.46, 0.1, HAIR, curl=0.15,
            face=(s, 0.3, 0), thick=0.007, steps=12, ruffle=0.004, tint=hair_tint, cols=DENSE)

# ---------------------------------------------------------------- the lily pad halo behind her head
PAD, RIM = paint("MoonFace"), paint("PadRim")
HALO_C = HEAD_C + Vector((0, -0.17, 0.13))
halo_turn = frame_for((0, 1, 0.05))                                   # facing forward, a little up
MOON, MOON_SHADE = lin("FFF7DC"), lin("E2D8C4")


def pad_color(r, a):
    """A full moon set in the lily pad: pale silver, cooler toward the edge."""
    return MOON.lerp(MOON_SHADE, smoothstep(0.4, 1.0, r) * 0.7)


rows, cols = [], []
for j, r in enumerate([i / 10 for i in range(1, 11)]):
    r *= 0.23
    row, crow = [], []
    for k in range(48):
        a = math.tau * k / 48
        row.append(HALO_C + halo_turn @ Vector((math.cos(a) * r, math.sin(a) * r, 0)))
        crow.append(pad_color(r / 0.23, a))
    rows.append(row)
    cols.append(crow)
d.grid(rows, PAD, cap=True, colors=cols)
rim = []                                                              # the upturned rim, wine red outside
for j, (r, h) in enumerate([(0.228, -0.006), (0.245, 0.0), (0.25, 0.034), (0.24, 0.048)]):
    rim.append([HALO_C + halo_turn @ Vector((math.cos(math.tau * k / 48) * r, math.sin(math.tau * k / 48) * r, h)) for k in range(48)])
d.grid(rim, RIM, cap=False, colors=[[WINE.lerp(lin("B04A6A"), j / 3)] * 48 for j in range(4)])


# ---------------------------------------------------------------- the orb of moonlight between her hands
d.blob(ORB, (0.085, 0.085, 0.085), GLOW, sides=24, rings=14)
for k in range(3):                                                    # three tiny moons circling it
    a = math.tau * k / 3
    c = ORB + Vector((math.cos(a) * 0.1, math.sin(a) * 0.04, math.sin(a) * 0.08))
    d.blob(c, (0.012, 0.012, 0.012), GLOW, sides=10, rings=6)

# ---------------------------------------------------------------- luna moth wings with long tails
WING = paint("MoonWing")


def wing_tint(t, k):
    c = lin("EEF8F4").lerp(lin("CFEBEA"), t)
    c = c.lerp(lin("9FC9D6"), abs(math.sin(k * (2 + 3 * t) * 2.2)) ** 18 * 0.6)
    spot = math.hypot((t - 0.55) * 1.6, k * 0.9)
    if 0.12 < spot < 0.2 and k > -0.1:
        c = lin("F2C66A")                                             # a crescent eyespot
    return c.lerp(lin("B79AD6"), smoothstep(0.86, 1.0, max(t, abs(k))) * 0.8)


WING_ROOT = Vector((0.04, -0.09, 1.25))
for s in (1, -1):
    root = WING_ROOT * Vector((s, 1, 1))
    d.petal(root, (s * 0.85, -0.5, 0.5), 0.46, 0.3, WING, curl=0.06, face=(0, -1, 0.3), thick=0.004, steps=14,
            ruffle=0.004, waves=5, tint=wing_tint, cols=DENSE)
    d.petal(root + Vector((0, 0, -0.04)), (s * 0.55, -0.55, -0.6), 0.62, 0.14, WING, curl=0.12, face=(0, -1, 0.1),
            thick=0.004, steps=16, ruffle=0.003, waves=4, tint=lambda t, k: wing_tint(t * 0.7, k), cols=DENSE)   # the tail

dobj = d.build()

# ---------------------------------------------------------------- rig


def side_of(x):
    return "R" if x > 0 else "L"


def arm_weights(p):
    s = 1 if p.x > 0 else -1
    arm = [q * Vector((s, 1, 1)) for q in ARM]
    sd = side_of(p.x)
    if (p - HAND * Vector((s, 1, 1))).length < 0.045:
        return {f"Hand_{sd}": 1.0}
    best, u = 1e9, 0.0
    for i in range(2):
        ab = arm[i + 1] - arm[i]
        t = max(0.0, min(1.0, (p - arm[i]).dot(ab) / ab.length_squared))
        dist = (p - (arm[i] + ab * t)).length
        if dist < best:
            best, u = dist, i + t
    if best > 0.04 or (abs(p.x) < 0.075 and u < 0.3):
        return None
    fore = smoothstep(0.85, 1.15, u)
    body_w = 1 - smoothstep(0.0, 0.2, u)
    w = {f"UpperArm_{sd}": (1 - fore) * (1 - body_w), f"ForeArm_{sd}": fore * (1 - body_w), "Body": body_w}
    return {k: v for k, v in w.items() if v > 0.01}


def body_weights(p):
    if p.z > NECK:
        h = smoothstep(NECK, NECK + 0.05, p.z)
        return {"Head": h, "Body": 1 - h} if h < 1 else {"Head": 1.0}
    return arm_weights(p) or {"Body": 1.0}


def skirt_weights(c):
    a = math.atan2(c.y, c.x)
    w = {"Skirt_F": max(0.0, math.sin(a)), "Skirt_B": max(0.0, -math.sin(a)),
         "Skirt_R": max(0.0, math.cos(a)), "Skirt_L": max(0.0, -math.cos(a))}
    total = sum(w.values()) or 1
    return {k: v / total for k, v in w.items() if v / total > 0.01}


HEAD_MATS = {"Eye", "MoonIris", "Pupil", "Shine", "Lash", "Brow", "Mouth"}


def piece_weights(c, m):
    if m in HEAD_MATS:
        return {"Head": 1.0}
    if m in ("MoonFace", "PadRim"):
        return {"Halo": 1.0}
    if m == "MoonWing":
        return {f"Wing_{side_of(c.x)}": 1.0}
    if m == "MoonGlow":
        return {"Head": 1.0} if c.z > NECK else {"Orb": 1.0}
    if m == "LilyHair":
        if c.y < -0.06 and c.z < HEAD_C.z - 0.05:
            return {"Hair": 1.0}                                       # the long hair down her back
        return {"Head": 1.0}
    if m == "LilySepal":
        return skirt_weights(c)
    if m in ("LilyPetal", "LilyInner"):
        if c.z > 1.3:
            return {"Body": 1.0}                                       # the collar
        if abs(c.x) > 0.15 and c.z > 0.8:
            return {f"ForeArm_{side_of(c.x)}": 1.0}                    # sleeves
        return skirt_weights(c)
    return {"Body": 1.0}


def assign_weights(o, per_vertex, per_piece=None):
    names = ["Body", "Head", "Halo", "Hair", "Orb", "Wing_L", "Wing_R", "Skirt_F", "Skirt_B", "Skirt_L", "Skirt_R"]
    names += [f"{b}_{sd}" for b in ("UpperArm", "ForeArm", "Hand") for sd in ("L", "R")]
    groups = {n: o.vertex_groups.new(name=n) for n in names}
    mesh = o.data
    mats = [mm.name for mm in mesh.materials]
    parent = list(range(len(mesh.vertices)))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    vmat = {}
    for poly in mesh.polygons:
        vs = list(poly.vertices)
        for vi in vs:
            vmat[vi] = mats[poly.material_index]
            parent[find(vi)] = find(vs[0])
    pieces = {}
    for v in mesh.vertices:
        pieces.setdefault(find(v.index), []).append(v.co.copy())
    centre = {k: sum(vs, Vector()) / len(vs) for k, vs in pieces.items()}
    for v in mesh.vertices:
        ws = (per_piece(centre[find(v.index)], vmat.get(v.index, "")) if per_piece else None) or per_vertex(v.co)
        for n_, w in ws.items():
            groups[n_].add([v.index], w, 'REPLACE')


assign_weights(obj, body_weights)
assign_weights(dobj, body_weights, piece_weights)

BONES = {"Root": ((0, 0, 0), (0, 0.1, 0), None),
         "Body": ((0, 0, 0.9), (0, 0, NECK), "Root"),
         "Head": ((0, 0, NECK), (0, 0, 1.82), "Body"),
         "Halo": (HALO_C, HALO_C + Vector((0, -0.12, 0)), "Head"),
         "Hair": (HEAD_C + Vector((0, -0.1, 0.05)), HEAD_C + Vector((0, -0.16, -0.45)), "Head"),
         "Orb": (ORB, ORB + Vector((0, 0, 0.1)), "Body")}
for s_, sd in ((1, "R"), (-1, "L")):
    m = Vector((s_, 1, 1))
    BONES[f"UpperArm_{sd}"] = (ARM[0] * m, ARM[1] * m, "Body")
    BONES[f"ForeArm_{sd}"] = (ARM[1] * m, ARM[2] * m, f"UpperArm_{sd}")
    BONES[f"Hand_{sd}"] = (ARM[2] * m, HAND * m + Vector((-s_ * 0.01, 0.04, 0.0)), f"ForeArm_{sd}")
    BONES[f"Wing_{sd}"] = (WING_ROOT * m, WING_ROOT * m + Vector((s_ * 0.35, -0.2, 0.2)), "Body")
for name, direction in (("Skirt_F", (0, 1, 0)), ("Skirt_B", (0, -1, 0)), ("Skirt_R", (1, 0, 0)), ("Skirt_L", (-1, 0, 0))):
    out = Vector(direction)
    BONES[name] = (Vector((0, 0, WAIST)) + out * 0.08, Vector((0, 0, 0.3)) + out * 0.3, "Body")

arm_data = bpy.data.armatures.new("IrupeRig")
rig = bpy.data.objects.new("IrupeRig", arm_data)
bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
for o in bpy.context.view_layer.objects:
    o.select_set(o == rig)
bpy.ops.object.mode_set(mode='EDIT')
for name, (head, tail, parent_) in BONES.items():
    b = arm_data.edit_bones.new(name)
    b.head, b.tail = Vector(head), Vector(tail)
for name, (head, tail, parent_) in BONES.items():
    if parent_:
        arm_data.edit_bones[name].parent = arm_data.edit_bones[parent_]
bpy.ops.object.mode_set(mode='OBJECT')
for o in (obj, dobj):
    mod = o.modifiers.new("Armature", 'ARMATURE')
    mod.object = rig
    o.parent = rig

if __name__ == "__main__":
    args = [a for a in sys.argv[sys.argv.index("--") + 1:] if not a.startswith("--")] if "--" in sys.argv else []
    out = args[0] if args else os.path.join(os.getcwd(), "Assets", "Models", "irupe.glb")
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_vertex_color='ACTIVE', export_apply=True)
    print("built", out, len(obj.data.vertices), len(dobj.data.vertices))
