"""Builds Ipe, the golden trumpet tree fairy, for cel shading.

  blender --background --python tools/art/make_ipe.py -- <out.glb>
The ipe-amarelo flowers on bare grey branches at the end of the dry season, and Ipe is that burst
of gold on a lean runner's body. Her limbs are fissured bark, long and light; her face is warm
cream with amber eyes and a confident grin. Her hair is a bob of golden petals with a crown of
trumpet flowers, and a long ponytail of flower clusters streams behind her, so she reads as speed
even standing still. A short skirt of inverted trumpets, a palm leaf on one shoulder, winged ipe
seeds as hair clips, a glowing seed pendant for her growing magic, and long sickle wings like a
swift's. Faces +Y (the game's -Z), about 1.85 tall with her crown.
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


def curve(points, radii, n=28):
    """Catmull-Rom through the points, so a limb bends smoothly instead of in straight segments."""
    pts = [points[0]] + list(points) + [points[-1]]
    out, rad = [], []
    for i in range(n):
        u = i / (n - 1) * (len(points) - 1)
        k = min(int(u), len(points) - 2)
        t = u - k
        p0, p1, p2, p3 = pts[k], pts[k + 1], pts[k + 2], pts[k + 3]
        out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
        rad.append(radii[k] + (radii[k + 1] - radii[k]) * t)
    return out, rad


def frame_for(axis):
    """A rotation whose Z axis points along axis."""
    return Vector(axis).normalized().to_track_quat('Z', 'Y').to_matrix()


# ---------------------------------------------------------------- body: lean and long legged
HEAD_C = Vector((0, 0.0, 1.47))
HEAD_R = (0.15, 0.135, 0.145)
NECK = 1.3
TORSO = [(0.78, 0.0), (0.8, 0.09), (0.87, 0.105), (0.97, 0.07), (1.05, 0.072), (1.14, 0.09), (1.22, 0.092), (1.27, 0.07),
         (1.3, 0.034), (1.36, 0.031), (1.38, 0.0)]
# a runner's stance: the right leg straight, the left a little bent and forward, on the balls of the feet
LEG_R = [Vector(p) for p in ((0.06, 0.0, 0.84), (0.065, 0.01, 0.62), (0.068, 0.02, 0.42), (0.07, 0.0, 0.22), (0.072, -0.01, 0.07))]
LEG_L = [Vector(p) for p in ((-0.06, 0.0, 0.84), (-0.064, 0.03, 0.62), (-0.066, 0.06, 0.43), (-0.068, 0.03, 0.23), (-0.07, 0.02, 0.07))]
LEG_RADII = [0.062, 0.046, 0.031, 0.037, 0.022]
ARM = [Vector(p) for p in ((0.1, -0.005, 1.23), (0.16, 0.0, 1.06), (0.2, 0.03, 0.9))]
ARM_RADII = [0.033, 0.026, 0.022]
HAND_OFF = Vector((0.012, 0.012, -0.045))

skin = paint("IpeBody")
body = Part("Skin")   # not "Body": the glTF importer would rename the bone of that name
body.lathe(TORSO, skin, sides=32, squash=0.78)
body.blob(HEAD_C, HEAD_R, skin, sides=48, rings=28)
body.blob(HEAD_C + Vector((0, 0.05, -0.075)), (0.085, 0.07, 0.06), skin, sides=24, rings=14)          # cheeks and chin
for s in (1, -1):
    m = Vector((s, 1, 1))
    leg = LEG_R if s > 0 else LEG_L
    body.tube(*curve(leg, LEG_RADII), skin, sides=16)
    foot = leg[-1]
    body.blob(foot + Vector((s * 0.004, 0.045, -0.035)), (0.03, 0.075, 0.032), skin, sides=16, rings=10)  # pointed slipper
    arm = [p * m for p in ARM]
    body.tube(*curve(arm, ARM_RADII, n=16), skin, sides=12)
    body.blob(arm[-1] + HAND_OFF * m, (0.022, 0.03, 0.04), skin)                                       # hand
    body.blob(arm[-1] + HAND_OFF * m + Vector((-s * 0.018, 0.015, 0.01)), (0.009, 0.009, 0.02), skin)   # thumb
obj = body.build()
fuse(obj, voxel=0.005, smooth=6, factor=0.5)

FACE_SKIN, FACE_SHADE, BLUSH = lin("F7D2A2"), lin("E6AE78"), lin("F08A55")
HAIR_ROOT, HAIR_GOLD = lin("D98A10"), lin("F4B414")
BARK, BARK_DARK, BARK_LIGHT = lin("8A6A55"), lin("4A3426"), lin("B39A84")
HANDS, SLIPPER, SLIPPER_TIP = lin("D9B48C"), lin("5E8F3A"), lin("3E6A2A")


def bark(p, stretch=7.0):
    """Ipe bark: grey brown with deep vertical fissures and a few light flakes."""
    n = noise.noise(Vector((p.x * 38, p.y * 38, p.z * stretch)))
    c = BARK.lerp(BARK_DARK, smoothstep(0.12, 0.0, abs(n)) * 0.85)
    flake = noise.noise(p * 60)
    return c.lerp(BARK_LIGHT, smoothstep(0.35, 0.6, flake) * 0.5)


def body_color(p, n):
    q = p - HEAD_C
    if p.z > HEAD_C.z - 0.07 or (q.y < -0.02 and p.z > NECK + 0.04):  # hair painted on the skull, around the face
        face = q.y > 0.02 and q.z < 0.085 - 0.35 * abs(q.x) + 0.25 * q.y
        if not face:
            return HAIR_ROOT.lerp(HAIR_GOLD, smoothstep(-0.1, 0.12, q.z))
    if p.z > NECK:                                                 # face and neck: warm cream
        c = FACE_SKIN.lerp(FACE_SHADE, smoothstep(0.2, -0.5, n.y) * 0.6)
        for s in (1, -1):
            d_ = (p - (HEAD_C + Vector((s * 0.085, 0.1, -0.05)))).length
            c = c.lerp(BLUSH, 0.6 * (1 - smoothstep(0.01, 0.04, d_)))
        return c
    if p.z < 0.06:                                                 # leaf slippers
        return SLIPPER.lerp(SLIPPER_TIP, smoothstep(0.0, 0.08, p.y))
    for s in (1, -1):                                              # light wood hands
        if (p - (ARM[2] * Vector((s, 1, 1)) + HAND_OFF * Vector((s, 1, 1)))).length < 0.055 and p.z < ARM[2].z + 0.01:
            return HANDS
    return bark(p)


paint_vertices(obj, body_color)
apply_modifier(obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.35)
for poly in obj.data.polygons:
    poly.use_smooth = True
surf = Surface(obj)
d = Part("Details")

# ---------------------------------------------------------------- face: amber eyes, a confident look
EYE, IRIS, PUPIL = paint("Eye", "2B1A10"), paint("Iris", "C9781A"), paint("Pupil", "2A140A")
SHINE, LASH, MOUTH, BROW = paint("Shine", "FFFFFF"), paint("Lash", "2B1A10"), paint("Mouth", "8A3A22"), paint("Brow", "7A4A1E")
for s in (1, -1):
    p, n = surf.hit((s * 0.055, 0.6, HEAD_C.z - 0.015), (s * 0.04, 0, HEAD_C.z - 0.015))
    up = (UP - n * n.dot(UP)).normalized()
    right = n.cross(up)
    frame = Matrix((right, up, n)).transposed()
    tilt = frame @ Matrix.Rotation(s * 0.12, 3, 'Z')               # eyes tilt up at the outer corner: keen
    d.blob(p + n * 0.004, (0.028, 0.034, 0.011), EYE, turn=tilt, sides=24, rings=12)
    d.blob(p + n * 0.011 + up * -0.003, (0.025, 0.03, 0.008), IRIS, turn=tilt, sides=24, rings=10)
    d.blob(p + n * 0.015 + up * -0.005, (0.013, 0.017, 0.005), PUPIL, turn=tilt, sides=16, rings=8)
    d.blob(p + n * 0.019 + right * (-0.008) + up * 0.01, (0.006, 0.007, 0.002), SHINE, turn=frame, sides=10, rings=6)
    lash = []
    for i in range(8):                                             # a bold upper lash line, flicked out
        th = math.radians(155 - 120 * i / 7)
        lash.append(p + n * 0.016 + right * (math.cos(th) * 0.031 * s) + up * (math.sin(th) * 0.034 + 0.002))
    lash.append(lash[-1] + right * (s * 0.012) + up * 0.008)
    d.tube(lash, [0.0015, 0.003, 0.004, 0.0045, 0.0045, 0.004, 0.0035, 0.003, 0.0012], LASH, sides=6)
    brow = []
    for i in range(6):                                             # straight brows, lifted at the outer end
        t = i / 5
        brow.append(p + n * 0.012 + right * (s * (-0.022 + 0.048 * t)) + up * (0.05 + 0.012 * t))
    d.tube(brow, [0.002, 0.0045, 0.005, 0.0045, 0.0035, 0.0015], BROW, sides=6)
mouth = []
for i in range(7):                                                 # a lopsided grin
    t = i / 6
    x = -0.022 + 0.044 * t
    z = HEAD_C.z - 0.068 + 0.012 * (2 * t - 1) ** 2 + 0.004 * t
    q, m = surf.hit((x, 0.6, z), (x * 0.5, 0, z))
    mouth.append(q + m * 0.002)
d.tube(mouth, [0.0015, 0.003, 0.0035, 0.0035, 0.0035, 0.003, 0.0015], MOUTH, sides=6)

# ---------------------------------------------------------------- golden trumpet flowers
GOLD, GOLD_LIGHT, GOLD_DEEP = lin("F7BE12"), lin("FFE15C"), lin("E08A0E")
THROAT, STREAK = lin("D9731A"), lin("B0400E")
TUBE, LOBE = paint("TrumpetTube"), paint("TrumpetLobe")
STALK = paint("FlowerStalk")
STALK_C = lin("7A5A3A")


def lobe_tint(t, k):
    """A trumpet lobe: orange throat with red streaks at the base, gold, lighter at the ruffled edge."""
    c = THROAT.lerp(GOLD, smoothstep(0.0, 0.35, t)).lerp(GOLD_LIGHT, smoothstep(0.6, 1.0, t) * 0.7)
    if t < 0.4 and abs(math.sin(k * 7.5)) > 0.93:
        c = c.lerp(STREAK, 0.7 * (1 - t / 0.4))
    return c


def trumpet(base, axis, length, mouth, roll=0.0):
    """One ipe flower: a curved golden tube opening into five ruffled lobes. Returns the mouth centre."""
    axis = Vector(axis).normalized()
    turn = frame_for(axis)
    d.lathe([(0.0, length * 0.1), (length * 0.35, length * 0.13), (length * 0.7, mouth * 0.45), (length, mouth * 0.62)], TUBE, center=base, turn=turn, sides=14,
            color=GOLD_DEEP.lerp(GOLD, 0.6))
    mouth_c = Vector(base) + axis * length
    side = turn @ Vector((1, 0, 0))
    for k in range(5):
        lobe = Matrix.Rotation(math.tau * k / 5 + roll, 3, axis) @ side
        d.petal(mouth_c + lobe * mouth * 0.35 - axis * 0.004, lobe * 0.85 + axis * 0.55, mouth * 0.95, mouth * 1.0, LOBE,
                curl=-0.35, face=axis, thick=0.006, steps=8, ruffle=mouth * 0.06, waves=3, tint=lobe_tint)
    return mouth_c


# ---------------------------------------------------------------- hair: a bob of golden petals
HAIR = paint("HairPetal")
CROWN = HEAD_C + Vector((0, -0.01, HEAD_R[2] * 0.95))


def hair_tint(t, k):
    c = GOLD_DEEP.lerp(GOLD, smoothstep(0.0, 0.45, t)).lerp(GOLD_LIGHT, smoothstep(0.65, 1.0, t) * 0.6)
    return c.lerp(lin("C4600E"), abs(math.sin(k * 4.0)) ** 20 * 0.5 * (1 - t))   # a few strand lines


for ring, (count, lat, length, width) in enumerate(((13, 1.1, 0.2, 0.14), (12, 0.7, 0.21, 0.15), (11, 0.3, 0.17, 0.14))):
    for i in range(count):
        a = math.tau * (i + 0.5 * ring) / count + math.pi / 2       # starts at the back (-Y)
        out = Vector((math.cos(a), math.sin(a), 0))
        front = math.sin(a)                                          # +1 facing forward (over her face)
        if front > (0.45 if ring < 2 else 0.2):
            continue                                                 # leave the face open
        base = HEAD_C + Vector((out.x * HEAD_R[0] * math.cos(lat), out.y * HEAD_R[1] * math.cos(lat), HEAD_R[2] * math.sin(lat))) * 1.02
        tang = (out * math.sin(lat) - UP * math.cos(lat)).normalized()
        flick = 0.25 * smoothstep(0.0, 0.45, front + 0.3)             # side locks flick out toward the cheeks
        d.petal(base, tang + out * (0.35 + flick), length * (1.1 if ring else 1.0), width, HAIR, curl=-0.35,
                face=out, thick=0.008, steps=10, ruffle=0.004, waves=3, tint=hair_tint)
# side-swept bangs: three petals over the forehead, swept to her left
for x, length, lean in ((0.055, 0.12, -0.55), (0.0, 0.14, -0.4), (-0.06, 0.1, -0.25)):
    d.petal(HEAD_C + Vector((x, 0.03, 0.13)), (lean, 0.8, -0.5), length, 0.09, HAIR, curl=-0.6,
            face=(lean * 0.4, 0.3, 1), thick=0.007, steps=10, ruffle=0.004, tint=hair_tint)

# a crown of trumpets on top, mouths up and out like a burst of bloom
for i in range(6):
    a = math.tau * i / 6 + 0.3
    out = Vector((math.cos(a), math.sin(a) * 0.8, 0))
    tip = trumpet(CROWN + out * 0.05, out * 0.75 + UP * 0.9 - Vector((0, 0.25, 0)), 0.09, 0.05, roll=a)
d.blob(CROWN + Vector((0, 0, 0.005)), (0.045, 0.045, 0.025), STALK, color=STALK_C)

# the ponytail: a bark stalk streaming back, clusters of trumpets along it
HAIR_PTS = [Vector(p) for p in ((0, -0.1, 1.62), (0, -0.28, 1.62), (0, -0.45, 1.53), (0, -0.58, 1.38))]
stalk, srad = curve(HAIR_PTS, [0.02, 0.016, 0.012, 0.008], n=20)
d.tube(stalk, srad, STALK, sides=8, colors=[STALK_C] * len(stalk))
for j, (u, count, size) in enumerate(((0.1, 6, 1.25), (0.32, 6, 1.2), (0.55, 5, 1.1), (0.76, 5, 0.95), (0.93, 4, 0.8), (1.0, 3, 0.65))):
    i = min(int(u * (len(stalk) - 1)), len(stalk) - 2)
    c = stalk[i]
    ahead = (stalk[i + 1] - stalk[i]).normalized()
    side = ahead.cross(UP).normalized()
    for k in range(count):
        a = math.tau * k / count + j * 0.7
        out = (Matrix.Rotation(a, 3, ahead) @ side).normalized()
        trumpet(c + out * 0.012, out * 0.8 + ahead * 0.55, 0.085 * size, 0.048 * size, roll=a)

# ---------------------------------------------------------------- skirt: inverted trumpets, a runner's short flare
for ring, (count, z, length, mouth, lift) in enumerate(((9, 0.86, 0.17, 0.075, -1.15), (8, 0.92, 0.12, 0.06, -0.85))):
    for i in range(count):
        a = math.tau * (i + 0.5 * ring) / count + 0.2
        out = Vector((math.cos(a), math.sin(a) * 0.85, 0))
        direction = out * math.cos(lift) + UP * math.sin(lift)
        trumpet(out * 0.075 + UP * z, direction, length * (1 + 0.08 * math.sin(i * 2.1)), mouth, roll=a)
# a collar of golden petals over her shoulders
for i in range(10):
    a = math.tau * i / 10 + 0.3
    out = Vector((math.cos(a), math.sin(a) * 0.8, 0))
    d.petal(out * 0.04 + UP * 1.3, out * 0.85 - UP * 0.5, 0.11, 0.08, HAIR, curl=-0.3, face=out + UP * 0.6, thick=0.007,
            steps=8, ruffle=0.004, tint=hair_tint)
# a twisted bark belt at the waist with the glowing seed pendant
BELT = paint("BarkBelt")
belt = [Vector((math.cos(a) * 0.094, math.sin(a) * 0.076, 0.93 + 0.006 * math.sin(a * 3)))
        for a in [math.tau * i / 40 for i in range(41)]]
d.tube(belt, [0.012] * len(belt), BELT, sides=8, colors=[lin("6B4530")] * len(belt))
SEED_GLOW = paint("SeedGlow", "FFD36B")
d.blob(Vector((0.03, 0.085, 0.91)), (0.016, 0.012, 0.026), SEED_GLOW, sides=12, rings=8)

# ---------------------------------------------------------------- a palm leaf (five leaflets) on her left shoulder
LEAF = paint("PalmLeaf")
LEAF_C, LEAF_EDGE = lin("5E9440"), lin("3A6A2C")
shoulder = ARM[0] * Vector((-1, 1, 1)) + Vector((-0.01, 0, 0.03))
for k in range(5):
    a = -0.9 + 0.45 * k
    direction = Vector((-math.cos(a) * 0.9, math.sin(a), -0.35)).normalized()
    d.petal(shoulder, direction, 0.11 + 0.02 * (2 - abs(k - 2)), 0.045, LEAF, curl=-0.25, face=(-0.3, 0, 1),
            thick=0.006, steps=8, tint=lambda t, kk: LEAF_C.lerp(LEAF_EDGE, abs(kk) ** 3 * 0.8 + (0.4 if abs(kk) < 0.1 else 0)))
# a trumpet cuff at the right wrist, and leaf cuffs at the ankles
cuff = ARM[2] + Vector((0, 0, 0.03))
for k in range(3):
    a = math.tau * k / 3
    out = Vector((math.cos(a), math.sin(a), 0))
    trumpet(cuff + out * 0.02, out * 0.6 + UP * 0.6, 0.05, 0.032, roll=a)
for s in (1, -1):
    ankle = (LEG_R if s > 0 else LEG_L)[-1] + Vector((0, 0, 0.05))
    for k in range(4):
        a = math.tau * k / 4 + 0.4
        out = Vector((math.cos(a), math.sin(a), 0))
        d.petal(ankle + out * 0.022, out * 0.5 + UP * 0.8, 0.07, 0.04, LEAF, curl=-0.4, face=out, thick=0.006, steps=6,
                tint=lambda t, kk: LEAF_C.lerp(LEAF_EDGE, smoothstep(0.5, 1.0, t) * 0.6))

# ---------------------------------------------------------------- winged ipe seeds as hair clips
SEED_WING = paint("SeedWing")
for s, z in ((1, 1.52), (-1, 1.5)):
    c = HEAD_C + Vector((s * HEAD_R[0] * 0.95, -0.04, z - HEAD_C.z))
    d.blob(c, (0.012, 0.01, 0.018), BELT, color=lin("8A6A55"))
    for w in (1, -1):
        d.petal(c, (s * 0.3, -0.2 * w, w), 0.05, 0.045, SEED_WING, curl=0.1, face=(s, 0, 0), thick=0.004, steps=6,
                tint=lambda t, k: lin("F4EEDC").lerp(lin("C9B48C"), smoothstep(0.6, 1.0, t)))

# ---------------------------------------------------------------- long sickle wings, like a swift's
WING = paint("WingGold")


def wing_tint(t, k):
    c = lin("FFF6D0").lerp(lin("FFE08A"), t)
    c = c.lerp(lin("D99A1E"), abs(math.sin(k * (2.5 + 3 * t) * 2.0)) ** 18 * 0.75)
    return c.lerp(lin("C47A12"), smoothstep(0.88, 1.0, max(t, abs(k))) * 0.8)


WING_ROOT = Vector((0.04, -0.09, 1.17))
for s in (1, -1):
    root = WING_ROOT * Vector((s, 1, 1))
    d.petal(root, (s * 0.9, -0.55, 0.35), 0.62, 0.12, WING, curl=0.12, face=(0, -1, 0.3), thick=0.004, steps=15,
            ruffle=0.003, waves=6, tint=wing_tint)                                      # the long primary, swept back
    d.petal(root + Vector((0, 0, -0.03)), (s * 0.85, -0.6, -0.25), 0.34, 0.09, WING, curl=0.1, face=(0, -1, 0.2),
            thick=0.004, steps=12, ruffle=0.003, waves=5, tint=wing_tint)

dobj = d.build()

# ---------------------------------------------------------------- rig


def side_of(x):
    return "R" if x > 0 else "L"


def arm_weights(p):
    """Upper arm, forearm or hand for a point near an arm, else None."""
    s = 1 if p.x > 0 else -1
    arm = [q * Vector((s, 1, 1)) for q in ARM]
    best, run = (1e9, 0.0), 0.0
    total = sum((arm[i + 1] - arm[i]).length for i in range(2))
    for i in range(2):
        ab = arm[i + 1] - arm[i]
        t = max(0.0, min(1.0, (p - arm[i]).dot(ab) / ab.length_squared))
        dist = (p - (arm[i] + ab * t)).length
        if dist < best[0]:
            best = (dist, (run + ab.length * t) / total)
        run += ab.length
    sd = side_of(p.x)
    if (p - (arm[2] + HAND_OFF * Vector((s, 1, 1)))).length < 0.06 and p.z < arm[2].z + 0.005:
        return {f"Hand_{sd}": 1.0}
    if best[0] > 0.05 or abs(p.x) < 0.07:
        return None
    u = best[1]
    fore = smoothstep(0.4, 0.6, u)
    body_w = 1 - smoothstep(0.0, 0.22, u)
    w = {f"UpperArm_{sd}": (1 - fore) * (1 - body_w), f"ForeArm_{sd}": fore * (1 - body_w), "Body": body_w}
    return {k: v for k, v in w.items() if v > 0.01}


def body_weights(p):
    if p.z > NECK - 0.02:
        h = smoothstep(NECK - 0.02, NECK + 0.04, p.z)
        return {"Head": h, "Body": 1 - h} if h < 1 else {"Head": 1.0}
    a = arm_weights(p)
    if a:
        return a
    if p.z < 0.86 and abs(p.x) > 0.008:
        sd = side_of(p.x)
        shin = 1 - smoothstep(0.38, 0.47, p.z)
        hip = smoothstep(0.76, 0.86, p.z)
        w = {f"Shin_{sd}": shin * (1 - hip), f"Leg_{sd}": (1 - shin) * (1 - hip), "Body": hip}
        return {k: v for k, v in w.items() if v > 0.01}
    return {"Body": 1.0}


def hair_weights(p):
    """Along the ponytail: Hair_1..3 blend over the stalk's three segments."""
    best, u = 1e9, 0.0
    for i in range(3):
        ab = HAIR_PTS[i + 1] - HAIR_PTS[i]
        t = max(0.0, min(1.0, (p - HAIR_PTS[i]).dot(ab) / ab.length_squared))
        dist = (p - (HAIR_PTS[i] + ab * t)).length
        if dist < best:
            best, u = dist, i + t
    w = {}
    for i in range(3):
        w[f"Hair_{i + 1}"] = max(0.0, 1 - abs(u - (i + 0.5)) / 0.9)
    w["Head"] = max(0.0, 1 - u / 0.35)
    total = sum(w.values())
    return {k: v / total for k, v in w.items() if v / total > 0.01}


def skirt_weights(c):
    a = math.atan2(c.y, c.x)
    w = {"Skirt_F": max(0.0, math.sin(a)), "Skirt_B": max(0.0, -math.sin(a)),
         "Skirt_R": max(0.0, math.cos(a)), "Skirt_L": max(0.0, -math.cos(a))}
    total = sum(w.values())
    return {k: v / total for k, v in w.items() if v / total > 0.01}


HEAD_MATS = {"Eye", "Iris", "Pupil", "Shine", "Lash", "Brow", "Mouth", "HairPetal", "SeedWing"}


def piece_weights(c, m):
    """Weights for one connected piece of the details mesh, from its centre and material."""
    if m == "HairPetal" and c.z < NECK + 0.02:
        return {"Body": 1.0}                                          # the collar
    if m in HEAD_MATS:
        return {"Head": 1.0}
    if m == "WingGold":
        return {f"Wing_{side_of(c.x)}": 1.0}
    if m == "PalmLeaf":
        if c.z > 1.0:
            return {"UpperArm_L": 1.0}
        return {f"Shin_{side_of(c.x)}": 1.0}
    if m in ("TrumpetTube", "TrumpetLobe", "FlowerStalk", "BarkBelt"):
        if c.y < -0.1 and c.z > 1.25:
            return None                                               # the ponytail: per vertex
        if c.z > 1.45:
            return {"Head": 1.0}
        if c.z > 1.4 and c.y < -0.05:
            return {"Head": 1.0}                                      # a hair clip's seed
        if abs(c.x) > 0.15 and c.z > 0.85:
            return {f"ForeArm_{side_of(c.x)}": 1.0}                    # the wrist cuff
        if m == "BarkBelt":
            return {"Body": 1.0}
        return skirt_weights(c)
    return {"Body": 1.0}


def assign_weights(o, per_vertex, per_piece=None):
    names = ["Root", "Body", "Head", "Hair_1", "Hair_2", "Hair_3", "Wing_L", "Wing_R",
             "Skirt_F", "Skirt_B", "Skirt_L", "Skirt_R"]
    names += [f"{b}_{sd}" for b in ("UpperArm", "ForeArm", "Hand", "Leg", "Shin") for sd in ("L", "R")]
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
        if per_piece:
            ws = per_piece(centre[find(v.index)], vmat.get(v.index, "")) or per_vertex(v.co)
        else:
            ws = per_vertex(v.co)
        for n_, w in ws.items():
            groups[n_].add([v.index], w, 'REPLACE')


assign_weights(obj, body_weights)
assign_weights(dobj, hair_weights, piece_weights)

BONES = {"Root": ((0, 0, 0), (0, 0.1, 0), None),
         "Body": ((0, 0, 0.84), (0, 0, NECK), "Root"),
         "Head": ((0, 0, NECK), (0, 0, 1.68), "Body"),
         "Hair_1": (HAIR_PTS[0], HAIR_PTS[1], "Head"),
         "Hair_2": (HAIR_PTS[1], HAIR_PTS[2], "Hair_1"),
         "Hair_3": (HAIR_PTS[2], HAIR_PTS[3], "Hair_2")}
for s_, sd in ((1, "R"), (-1, "L")):
    m = Vector((s_, 1, 1))
    BONES[f"UpperArm_{sd}"] = (ARM[0] * m, ARM[1] * m, "Body")
    BONES[f"ForeArm_{sd}"] = (ARM[1] * m, ARM[2] * m, f"UpperArm_{sd}")
    BONES[f"Hand_{sd}"] = (ARM[2] * m, ARM[2] * m + Vector((s_ * 0.012, 0.012, -0.08)), f"ForeArm_{sd}")
    leg = LEG_R if s_ > 0 else LEG_L
    BONES[f"Leg_{sd}"] = (leg[0], leg[2], "Body")
    BONES[f"Shin_{sd}"] = (leg[2], leg[4], f"Leg_{sd}")
    BONES[f"Wing_{sd}"] = (WING_ROOT * m, WING_ROOT * m + Vector((s_ * 0.4, -0.25, 0.13)), "Body")
for name, direction in (("Skirt_F", (0, 1, 0)), ("Skirt_B", (0, -1, 0)), ("Skirt_R", (1, 0, 0)), ("Skirt_L", (-1, 0, 0))):
    out = Vector(direction)
    BONES[name] = (Vector((0, 0, 0.93)) + out * 0.07, Vector((0, 0, 0.72)) + out * 0.2, "Body")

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
