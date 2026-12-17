"""Builds Ipe, the golden trumpet tree fairy, for cel shading.

  blender --background --python tools/art/make_ipe.py -- <out.glb>
She is a little ipe-amarelo in full bloom more than a girl dressed as one, and the fastest fairy: her
crown of golden trumpet flowers is swept back into a teardrop like a comet, the flowers at the back
pointing backward like streamlines, and two long pointed quills of flowers trail behind it. Her grey
bark trunk is an inverted pear (full chest, narrow base) on springy root legs that stand on tiptoe,
her face is set in the bloom with a determined look, and her wings are long, pointed winged seeds,
swept back like a swift's. Faces +Y (the game's -Z), about 1.45 tall.
Animated in the game by Scripts/Fairies/IpeModel.cs.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector, noise

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from toon_kit import UP, Part, Surface, apply_modifier, fuse, lin, paint, paint_vertices, smoothstep  # noqa: E402

random.seed(7)
bpy.ops.wm.read_factory_settings(use_empty=True)


def frame_for(axis):
    """A rotation whose Z axis points along axis."""
    return Vector(axis).normalized().to_track_quat('Z', 'Y').to_matrix()


# ---------------------------------------------------------------- body: a chubby little trunk under a big crown
CROWN_C, CROWN_R = Vector((0, 0, 0.99)), 0.37
NECK = 0.67
TRUNK = [(0.14, 0.0), (0.16, 0.1), (0.22, 0.125), (0.32, 0.155), (0.44, 0.19), (0.54, 0.2), (0.62, 0.175), (0.69, 0.0)]
# springy root legs: hip, knee (forward), ankle; she stands on the balls of her feet
LEG = [Vector(p) for p in ((0.075, 0.0, 0.21), (0.09, 0.07, 0.12), (0.09, 0.01, 0.05))]
LEG_RADII = [0.048, 0.034, 0.03]
TOE = Vector((0.09, 0.1, 0.02))
TAIL = [(Vector((0, -0.24, 0.08)), (0.24, 0.26, 0.22)), (Vector((0, -0.44, 0.15)), (0.13, 0.16, 0.12)),
        (Vector((0, -0.6, 0.2)), (0.06, 0.09, 0.06))]             # the crown swept back into a teardrop
ARM = [Vector(p) for p in ((0.17, 0.0, 0.52), (0.3, 0.04, 0.43), (0.39, 0.1, 0.35))]
ARM_RADII = [0.068, 0.052, 0.044]
HAND = ARM[2] + Vector((0.015, 0.02, -0.04))

skin = paint("IpeSkin")
body = Part("Skin")   # not "Body": the glTF importer would rename the bone of that name
body.lathe(TRUNK, skin, sides=36, squash=0.9)
body.blob(CROWN_C, (CROWN_R, CROWN_R * 0.92, CROWN_R * 0.95), skin, sides=56, rings=32)
body.blob(CROWN_C + Vector((0, 0.17, -0.12)), (0.2, 0.17, 0.16), skin, sides=32, rings=18)        # round cheeks
for c, r in TAIL:
    body.blob(CROWN_C + c, r, skin, sides=40, rings=24)
for s in (1, -1):
    m = Vector((s, 1, 1))
    leg = [p * m for p in LEG]
    body.tube(leg, LEG_RADII, skin, sides=14)
    body.blob((leg[2] + TOE * m) / 2 + Vector((0, 0, -0.005)), (0.04, 0.07, 0.03), skin, sides=20, rings=12)  # pointed root foot
    for k in range(3):                                                                                 # root toes
        a = -0.45 + 0.45 * k
        base = TOE * m + Vector((math.sin(a) * 0.02, -0.02, 0.0))
        body.tube([base, base + Vector((math.sin(a) * 0.04, 0.05, -0.012))], [0.016, 0.006], skin, sides=8)
    arm = [p * m for p in ARM]
    body.tube(arm, ARM_RADII, skin, sides=14)
    body.blob(HAND * m, (0.062, 0.062, 0.066), skin, sides=20, rings=12)                                 # mitten hand
    body.blob(HAND * m + Vector((-s * 0.045, 0.035, 0.025)), (0.022, 0.022, 0.032), skin)                # thumb
obj = body.build()
fuse(obj, voxel=0.007, smooth=8, factor=0.6)

FACE_SKIN, FACE_SHADE, BLUSH = lin("FCE7C0"), lin("F2C98E"), lin("F58A52")
GOLD, GOLD_LIGHT, GOLD_DEEP = lin("F7BE12"), lin("FFE15C"), lin("D9800E")
HOLLOW = lin("9A4E0A")   # the crown under the flowers: gaps read as depth
BARK, BARK_DARK, BARK_LIGHT, MOSS = lin("8E847C"), lin("4C433D"), lin("BDB4A8"), lin("6E8B4A")
HANDS = lin("A89684")


def in_face(p):
    """The open front of the bloom where her face shows."""
    q = p - CROWN_C
    return q.y > 0.12 and q.z < 0.12 - 2.0 * q.x * q.x and q.z > -0.42


def bark(p):
    """Ipe bark: grey with deep vertical fissures, light flakes and moss at the foot."""
    a = math.atan2(p.y, p.x)
    n = noise.noise(Vector((math.cos(a) * 3, math.sin(a) * 3, p.z * 5)))
    c = BARK.lerp(BARK_DARK, smoothstep(0.1, 0.0, abs(n)) * 0.8)
    c = c.lerp(BARK_LIGHT, smoothstep(0.35, 0.6, noise.noise(p * 25)) * 0.5)
    return c.lerp(MOSS, smoothstep(0.2, 0.05, p.z) * 0.5 * smoothstep(-0.2, 0.3, noise.noise(p * 12)))


def body_color(p, n):
    if p.z > NECK - 0.02 and abs(p.x) < 0.45:
        if in_face(p):
            c = FACE_SKIN.lerp(FACE_SHADE, smoothstep(0.6, 0.1, n.y) * 0.7)
            for s in (1, -1):
                d_ = (p - (CROWN_C + Vector((s * 0.15, 0.32, -0.12)))).length
                c = c.lerp(BLUSH, 0.6 * (1 - smoothstep(0.015, 0.06, d_)))
            return c
        q = p - CROWN_C                                           # the bloom: deep gold in the hollows, lighter on top
        return HOLLOW.lerp(GOLD_DEEP, smoothstep(-0.2, 0.35, q.z))
    if p.z < 0.12:
        return BARK.lerp(MOSS, 0.35)                              # mossy root feet
    for s in (1, -1):
        if (p - HAND * Vector((s, 1, 1))).length < 0.09:
            return HANDS
    return bark(p)


paint_vertices(obj, body_color)
apply_modifier(obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.22)
for poly in obj.data.polygons:
    poly.use_smooth = True
surf = Surface(obj)
d = Part("Details")

# ---------------------------------------------------------------- face: big amber eyes, a cheeky grin
EYE, IRIS, PUPIL = paint("Eye", "2B1A10"), paint("Iris", "C9781A"), paint("Pupil", "2A140A")
SHINE, LASH, MOUTH, BROW = paint("Shine", "FFFFFF"), paint("Lash", "2B1A10"), paint("Mouth", "7A2E1A"), paint("Brow", "A8600E")
EYE_Z = CROWN_C.z - 0.05
for s in (1, -1):
    p, n = surf.hit((s * 0.12, 1.0, EYE_Z), (s * 0.09, 0, EYE_Z))
    up = (UP - n * n.dot(UP)).normalized()
    right = n.cross(up)
    frame = Matrix((right, up, n)).transposed()
    tilt = frame @ Matrix.Rotation(s * 0.08, 3, 'Z')
    d.blob(p + n * 0.006, (0.05, 0.058, 0.02), EYE, turn=tilt, sides=28, rings=14)
    d.blob(p + n * 0.018 + up * -0.006, (0.045, 0.05, 0.014), IRIS, turn=tilt, sides=28, rings=12)
    d.blob(p + n * 0.026 + up * -0.01, (0.024, 0.031, 0.008), PUPIL, turn=tilt, sides=20, rings=10)
    d.blob(p + n * 0.033 + right * (-0.015) + up * 0.02, (0.011, 0.013, 0.003), SHINE, turn=frame, sides=12, rings=6)
    d.blob(p + n * 0.032 + right * 0.014 + up * -0.026, (0.005, 0.005, 0.002), SHINE, turn=frame, sides=8, rings=4)
    lash = []
    for i in range(8):
        th = math.radians(160 - 125 * i / 7)
        lash.append(p + n * 0.025 + right * (math.cos(th) * 0.054 * s) + up * (math.sin(th) * 0.052 + 0.006))
    lash.append(lash[-1] + right * (s * 0.02) + up * 0.012)
    d.tube(lash, [0.002, 0.004, 0.006, 0.007, 0.007, 0.006, 0.005, 0.004, 0.0015], LASH, sides=6)
    brow = []
    for i in range(6):
        t = i / 5
        z = EYE_Z + 0.07 + 0.04 * t                                  # low at the inner end: determined
        q, m = surf.hit((s * (0.05 + 0.1 * t), 1.0, z), (s * (0.035 + 0.075 * t), 0, z))
        brow.append(q + m * 0.006)
    d.tube(brow, [0.004, 0.009, 0.01, 0.009, 0.007, 0.003], BROW, sides=6)
mouth = []
for i in range(9):                                                # a confident smirk, one corner up
    t = i / 8
    x = -0.045 + 0.09 * t
    z = CROWN_C.z - 0.17 - 0.016 * math.sin(math.pi * t) + 0.03 * t * t
    q, m = surf.hit((x, 1.0, z), (x * 0.5, 0, z))
    mouth.append(q + m * 0.003)
d.tube(mouth, [0.002, 0.004, 0.005, 0.0055, 0.0055, 0.0055, 0.005, 0.004, 0.002], MOUTH, sides=6)

# ---------------------------------------------------------------- golden trumpet flowers
THROAT, STREAK = lin("D9731A"), lin("B0400E")
TUBE, LOBE = paint("TrumpetTube"), paint("TrumpetLobe")
LOBE_COLS = [-1, -0.6, -0.2, 0.2, 0.6, 1]   # a light game asset: there are about two hundred flowers


def lobe_tint(t, k):
    """A trumpet lobe: orange throat with red streaks at the base, gold, lighter at the ruffled edge."""
    c = THROAT.lerp(GOLD, smoothstep(0.0, 0.35, t)).lerp(GOLD_LIGHT, smoothstep(0.6, 1.0, t) * 0.7)
    if t < 0.4 and abs(math.sin(k * 7.5)) > 0.93:
        c = c.lerp(STREAK, 0.7 * (1 - t / 0.4))
    return c


def trumpet(base, axis, length, mouth, roll=0.0):
    """One ipe flower: a golden tube opening into five ruffled lobes."""
    axis = Vector(axis).normalized()
    turn = frame_for(axis)
    d.lathe([(0.0, length * 0.12), (length * 0.4, length * 0.15), (length * 0.75, mouth * 0.45), (length, mouth * 0.62)],
            TUBE, center=base, turn=turn, sides=8, color=GOLD_DEEP.lerp(GOLD, 0.6))
    mouth_c = Vector(base) + axis * length
    side = turn @ Vector((1, 0, 0))
    for k in range(5):
        lobe = Matrix.Rotation(math.tau * k / 5 + roll, 3, axis) @ side
        d.petal(mouth_c + lobe * mouth * 0.35 - axis * 0.004, lobe * 0.85 + axis * 0.55, mouth * 0.95, mouth, LOBE,
                curl=-0.35, face=axis, thick=0.007, steps=6, ruffle=mouth * 0.06, waves=3, tint=lobe_tint, cols=LOBE_COLS)


# the crown: flowers all over the bloom except where her face is
spots = [(v.co.copy(), v.normal.copy()) for v in obj.data.vertices if v.co.z > NECK + 0.07]
random.shuffle(spots)
placed = []
for p, n in spots:
    q = p - CROWN_C
    if in_face(p) or in_face(p + n * 0.06) or (q.y > 0.2 and q.z < 0.0 and abs(q.x) < 0.3):
        continue                                                   # leave the face and cheeks open
    if q.z < -0.2 and q.y > -0.25:
        continue                                                   # nothing hangs over her neck
    if any((p - o).length < 0.078 for o in placed):
        continue
    placed.append(p)
    sweep = smoothstep(0.15, -0.4, n.y)                            # the back half points backward, like streamlines
    jitter = Vector((random.uniform(-0.2, 0.2), random.uniform(-0.2, 0.2), random.uniform(-0.05, 0.2)))
    axis = n + Vector((0, -1.3, 0.1)) * sweep + jitter
    size = random.uniform(0.85, 1.15) * (1 + 0.25 * sweep)
    trumpet(p - n * 0.03, axis, 0.11 * size, 0.075 * size, roll=random.uniform(0, math.tau))

# two long pointed quills of flowers trailing back from the crown, each a cone of trumpets on a twig
QUILL = {}
TWIG, TWIG_C = paint("Twig"), lin("6B5A4A")
BUD = paint("Bud")
for s, sd in ((1, "R"), (-1, "L")):
    pts = [CROWN_C + Vector(v) for v in ((s * 0.24, -0.18, 0.2), (s * 0.46, -0.52, 0.3), (s * 0.62, -0.95, 0.33))]
    QUILL[sd] = pts
    spine = [pts[0].lerp(pts[1], t / 4) for t in range(4)] + [pts[1].lerp(pts[2], t / 4) for t in range(5)]
    d.tube(spine, [0.03 - 0.025 * i / 8 for i in range(9)], TWIG, sides=8, colors=[TWIG_C] * 9)
    for u, count_, mouth in ((0.1, 7, 0.08), (0.28, 6, 0.075), (0.46, 5, 0.066), (0.62, 4, 0.056), (0.76, 3, 0.046)):
        c = spine[int(u * 8)]
        ahead = (pts[2] - pts[0]).normalized()
        side = ahead.cross(UP).normalized()
        for k in range(count_):
            a = math.tau * k / count_ + u * 5
            radial = Matrix.Rotation(a, 3, ahead) @ side
            trumpet(c + radial * 0.018, ahead + radial * (0.6 - 0.45 * u), 0.15 - 0.06 * u, mouth, roll=a)
    tip = spine[-1]                                                # a closed bud makes the point
    d.lathe([(0.0, 0.035), (0.06, 0.03), (0.13, 0.014), (0.18, 0.002)], BUD, center=tip - (pts[2] - pts[1]).normalized() * 0.04,
            turn=frame_for(pts[2] - pts[1]), sides=10, color=GOLD_DEEP)

# a fresh palm leaf sprouting from the top of the crown, like Jaru's flower
LEAF = paint("PalmLeaf")
LEAF_C, LEAF_EDGE = lin("6FA34E"), lin("3E6A33")
top = CROWN_C + Vector((0.04, -0.12, CROWN_R * 0.95 + 0.05))
d.tube([top - Vector((0, 0, 0.06)), top, top + Vector((0.02, 0, 0.04))], [0.014, 0.012, 0.01], paint("Twig"), sides=8,
       colors=[lin("6B5A4A")] * 3)
for k in range(5):
    a = -1.1 + 0.55 * k
    direction = Vector((math.sin(a) * 0.6, -0.9 + 0.2 * math.cos(a), 0.45)).normalized()   # swept back too
    d.petal(top + Vector((0.02, 0, 0.04)), direction, 0.13 + 0.03 * (2 - abs(k - 2)), 0.05, LEAF, curl=0.3, face=(0, 0, 1),
            thick=0.008, steps=8, tint=lambda t, kk: LEAF_C.lerp(LEAF_EDGE, abs(kk) ** 3 * 0.8 + (0.4 if abs(kk) < 0.1 else 0)))

# a trumpet tucked at each elbow
for s in (1, -1):
    cuff = ARM[1] * Vector((s, 1, 1))
    trumpet(cuff + Vector((0, 0.02, 0.03)), Vector((s * 0.3, 0.5, 0.8)), 0.08, 0.055)

# ---------------------------------------------------------------- wings: two winged ipe seeds
WING, SEED = paint("SeedWing"), paint("Seed")


def seed_tint(t, k):
    c = lin("FBF4E2").lerp(lin("EADBB8"), t)
    c = c.lerp(lin("C9A870"), abs(math.sin(k * (3 + 4 * t) * 2.0)) ** 18 * 0.6)
    return c.lerp(lin("A8865A"), smoothstep(0.85, 1.0, max(t, abs(k))) * 0.7)


WING_ROOT = Vector((0.08, -0.18, 0.55))
for s in (1, -1):
    root = WING_ROOT * Vector((s, 1, 1))
    d.blob(root + Vector((s * 0.03, -0.03, 0.0)), (0.05, 0.03, 0.035), SEED, color=lin("8A6A45"))        # the seed body
    d.petal(root, (s * 0.7, -0.68, 0.32), 0.66, 0.14, WING, curl=0.1, face=(0, -1, 0.3), thick=0.004, steps=15,
            ruffle=0.002, waves=6, tint=seed_tint)                                      # long and pointed, swept back
    d.petal(root + Vector((0, 0, -0.04)), (s * 0.65, -0.75, -0.08), 0.42, 0.1, WING, curl=0.1, face=(0, -1, 0.2),
            thick=0.004, steps=12, ruffle=0.002, waves=5, tint=seed_tint)

dobj = d.build()

# ---------------------------------------------------------------- rig


def side_of(x):
    return "R" if x > 0 else "L"


def arm_weights(p):
    s = 1 if p.x > 0 else -1
    arm = [q * Vector((s, 1, 1)) for q in ARM]
    sd = side_of(p.x)
    if (p - HAND * Vector((s, 1, 1))).length < 0.095:
        return {f"Hand_{sd}": 1.0}
    best, u = 1e9, 0.0
    for i in range(2):
        ab = arm[i + 1] - arm[i]
        t = max(0.0, min(1.0, (p - arm[i]).dot(ab) / ab.length_squared))
        dist = (p - (arm[i] + ab * t)).length
        if dist < best:
            best, u = dist, i + t
    if best > 0.085 or abs(p.x) < 0.19:
        return None
    fore = smoothstep(0.8, 1.2, u)
    w = {f"UpperArm_{sd}": 1 - fore, f"ForeArm_{sd}": fore}
    return {k: v for k, v in w.items() if v > 0.01}


def body_weights(p):
    if p.z > NECK - 0.06:
        h = smoothstep(NECK - 0.06, NECK + 0.02, p.z)
        return {"Head": h, "Body": 1 - h} if h < 1 else {"Head": 1.0}
    a = arm_weights(p)
    if a:
        return a
    if p.z < 0.2 and abs(p.x) > 0.03:
        sd = side_of(p.x)
        foot = 1 - smoothstep(0.1, 0.13, p.z)
        hip = smoothstep(0.16, 0.2, p.z)
        w = {f"Foot_{sd}": foot * (1 - hip), f"Leg_{sd}": (1 - foot) * (1 - hip), "Body": hip}
        return {k: v for k, v in w.items() if v > 0.01}
    return {"Body": 1.0}


def quill_weights(p):
    """Along a quill: Tuft (root half) blending into TuftTip (the point)."""
    sd = side_of(p.x)
    a, b, c = QUILL[sd]
    u = (p - a).dot(c - a) / (c - a).length_squared
    tip = smoothstep(0.4, 0.6, u)
    w = {f"Tuft_{sd}": 1 - tip, f"TuftTip_{sd}": tip}
    return {k: v for k, v in w.items() if v > 0.01}


HEAD_MATS = {"Eye", "Iris", "Pupil", "Shine", "Lash", "Brow", "Mouth", "PalmLeaf"}


def piece_weights(c, m):
    if m in HEAD_MATS:
        return {"Head": 1.0}
    if m in ("SeedWing", "Seed"):
        return {f"Wing_{side_of(c.x)}": 1.0}
    if m in ("Twig", "Bud"):
        return None if abs(c.x) > 0.15 else {"Head": 1.0}              # a quill: per vertex; else the leaf's stem
    if m in ("TrumpetTube", "TrumpetLobe"):
        if c.z < NECK - 0.05:
            return {f"UpperArm_{side_of(c.x)}": 1.0}                   # elbow flowers
        for sd, (a, b, e) in QUILL.items():
            ab = e - a
            t = max(0.0, min(1.0, (c - a).dot(ab) / ab.length_squared))
            if (c - (a + ab * t)).length < 0.14 and t > 0.05:
                u = t
                return {f"Tuft_{sd}": 1.0} if u < 0.5 else {f"TuftTip_{sd}": 1.0}
        return {"Head": 1.0}
    return {"Body": 1.0}


def assign_weights(o, per_vertex, per_piece=None):
    names = ["Body", "Head", "Tuft_L", "Tuft_R", "TuftTip_L", "TuftTip_R", "Wing_L", "Wing_R",
             "Leg_L", "Leg_R", "Foot_L", "Foot_R"]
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
assign_weights(dobj, quill_weights, piece_weights)

BONES = {"Root": ((0, 0, 0), (0, 0.1, 0), None),
         "Body": ((0, 0, 0.2), (0, 0, NECK), "Root"),
         "Head": ((0, 0, NECK), (0, 0, 1.4), "Body")}
for s_, sd in ((1, "R"), (-1, "L")):
    m = Vector((s_, 1, 1))
    BONES[f"Tuft_{sd}"] = (QUILL[sd][0], QUILL[sd][1], "Head")
    BONES[f"TuftTip_{sd}"] = (QUILL[sd][1], QUILL[sd][2], f"Tuft_{sd}")
    BONES[f"UpperArm_{sd}"] = (ARM[0] * m, ARM[1] * m, "Body")
    BONES[f"ForeArm_{sd}"] = (ARM[1] * m, ARM[2] * m, f"UpperArm_{sd}")
    BONES[f"Hand_{sd}"] = (ARM[2] * m, HAND * m + Vector((s_ * 0.01, 0.02, -0.05)), f"ForeArm_{sd}")
    BONES[f"Leg_{sd}"] = (LEG[0] * m, LEG[1] * m, "Body")
    BONES[f"Foot_{sd}"] = (LEG[1] * m, TOE * m, f"Leg_{sd}")
    BONES[f"Wing_{sd}"] = (WING_ROOT * m, WING_ROOT * m + Vector((s_ * 0.35, -0.2, 0.2)), "Body")

arm_data = bpy.data.armatures.new("IpeRig")
rig = bpy.data.objects.new("IpeRig", arm_data)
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
    out = args[0] if args else os.path.join(os.getcwd(), "Assets", "Models", "ipe.glb")
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_vertex_color='ACTIVE', export_apply=True)
    print("built", out, len(obj.data.vertices), len(dobj.data.vertices))
