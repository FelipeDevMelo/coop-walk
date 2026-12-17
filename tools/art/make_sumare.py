"""Builds Sumare, the orchid fairy, for cel shading.

  blender --background --python tools/art/make_sumare.py -- <out.glb>
She is a moth orchid (Phalaenopsis) more than a girl wearing one: a small face sits where the
flower's column would be, framed by broad round petals veined in purple, with the magenta lip and its
yellow callus and two little tendrils under her chin. Her dress is layers of the same veined petals,
her legs are long thin flower stalks, broad fleshy leaves trail behind, and her wings are translucent
and veined. A bracelet of jequiriti seeds for the animal friend. Faces +Y (the game's -Z), about
1.8 tall.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector, noise

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from toon_kit import UP, Part, Surface, apply_modifier, fuse, lin, paint, paint_vertices, smoothstep  # noqa: E402

random.seed(5)
bpy.ops.wm.read_factory_settings(use_empty=True)

# ---------------------------------------------------------------- body: small and slim, mostly hidden by petals
FACE_C = Vector((0, 0.03, 1.24))
TORSO = [(0.48, 0.0), (0.5, 0.06), (0.64, 0.078), (0.84, 0.072), (1.0, 0.065), (1.1, 0.06), (1.15, 0.0)]
# legs are flower stalks: a soft S curve that tapers to a point, standing almost on tiptoe;
# the left one is a little bent and crossed in front, so she does not stand like a post
LEG_R = [Vector(p) for p in ((0.05, 0.0, 0.52), (0.058, 0.008, 0.38), (0.063, 0.015, 0.22), (0.066, 0.028, 0.08),
                              (0.072, 0.06, 0.0))]
LEG_L = [Vector(p) for p in ((-0.05, 0.0, 0.52), (-0.056, 0.025, 0.38), (-0.06, 0.04, 0.22), (-0.062, 0.055, 0.08),
                              (-0.068, 0.088, 0.0))]
LEG_RADII = [0.031, 0.027, 0.021, 0.012, 0.004]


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
ARM = [Vector(p) for p in ((0.06, 0.0, 1.1), (0.12, 0.03, 0.97), (0.2, 0.08, 0.84))]   # shoulders right under the chin

skin = paint("SumareBody")
body = Part("Body")
body.lathe(TORSO, skin, sides=32)
body.blob(FACE_C, (0.112, 0.088, 0.102), skin, sides=48, rings=28)   # round and a little wide, set in the flower
for s in (1, -1):
    m = Vector((s, 1, 1))
    leg = LEG_R if s > 0 else LEG_L
    body.tube(*curve(leg, LEG_RADII), skin, sides=16)
    arm = [p * m for p in ARM]
    body.tube(arm, [0.023, 0.019, 0.017], skin, sides=12)
    body.blob(arm[-1] + Vector((s * 0.008, 0.012, -0.04)), (0.022, 0.034, 0.046), skin)       # leaf hand
obj = body.build()
fuse(obj, voxel=0.005, smooth=6, factor=0.5)

FACE_SKIN, FACE_EDGE = lin("FBF1F8"), lin("DDB3E6")
STALK, STALK_RED, HAND = lin("74A04C"), lin("6E2A4E"), lin("86B064")


def body_color(p, n):
    if p.z > 1.13:                                                   # face: pale, turning lilac at the edges
        c = FACE_SKIN.lerp(FACE_EDGE, smoothstep(0.65, 0.1, n.y))
        for s in (1, -1):
            d_ = (p - (FACE_C + Vector((s * 0.066, 0.08, -0.042)))).length
            c = c.lerp(lin("F4A6BE"), 0.55 * (1 - smoothstep(0.008, 0.032, d_)))
            if d_ < 0.026 and noise.noise(p * 180.0) > 0.55:          # a few orchid freckles
                c = c.lerp(lin("B0479A"), 0.45)
        return c
    if p.z < 0.52:                                                   # stalk legs, plum toward the tips
        c = STALK_RED.lerp(STALK, smoothstep(0.03, 0.4, p.z))
        node = 1 - smoothstep(0.004, 0.014, abs(p.z - 0.25))
        return c.lerp(STALK_RED, node * 0.6) * (1 + noise.noise(p * 20) * 0.05)
    if abs(p.x) > 0.1:
        return HAND
    return STALK


paint_vertices(obj, body_color)
apply_modifier(obj, 'DECIMATE', decimate_type='COLLAPSE', ratio=0.35)   # light game asset; colors survive
for poly in obj.data.polygons:
    poly.use_smooth = True   # shared vertices: smooth bands and a small file
surf = Surface(obj)
d = Part("Details")

# ---------------------------------------------------------------- face: calm, with violet eyes
EYE, IRIS, PUPIL = paint("Eye", "2A1630"), paint("Iris", "6A3496"), paint("Pupil", "1A0F20")
SHINE, LASH, MOUTH, BROW = paint("Shine", "FFFFFF"), paint("Lash", "2A1630"), paint("Mouth", "8A3A62"), paint("Brow", "8A5A9A")
for s in (1, -1):
    p, n = surf.hit((s * 0.047, 0.6, FACE_C.z - 0.012), (s * 0.03, 0, FACE_C.z - 0.012))
    up = (UP - n * n.dot(UP)).normalized()
    right = n.cross(up)                                  # world +X on the face plane
    frame = Matrix((right, up, n)).transposed()          # local (x right, y up, z out)
    tilt = frame @ Matrix.Rotation(-s * 0.06, 3, 'Z')
    d.blob(p + n * 0.004, (0.027, 0.036, 0.011), EYE, turn=tilt, sides=24, rings=12)
    d.blob(p + n * 0.011 + up * -0.002, (0.025, 0.033, 0.008), IRIS, turn=tilt, sides=24, rings=10)
    d.blob(p + n * 0.015 + up * -0.004, (0.014, 0.019, 0.005), PUPIL, turn=tilt, sides=16, rings=8)
    d.blob(p + n * 0.019 + right * (-0.008) + up * 0.012, (0.006, 0.007, 0.002), SHINE, turn=frame, sides=10, rings=6)
    lash = []
    for i in range(9):                                   # upper lash line, from the inner corner out
        th = math.radians(150 - 125 * i / 8)
        x = math.cos(th) * 0.03 * s
        lash.append(p + n * 0.016 + right * x + up * (math.sin(th) * 0.038))
    lash.append(lash[-1] + right * (s * 0.01) + up * 0.006)
    d.tube(lash, [0.0015, 0.0025, 0.0035, 0.004, 0.004, 0.004, 0.0035, 0.003, 0.0025, 0.0012], LASH, sides=6)
    brow = []
    for i in range(6):                                   # a thin arch above the eye
        t = i / 5
        brow.append(p + n * 0.01 + right * (s * (-0.02 + 0.045 * t)) + up * (0.056 + 0.008 * math.sin(math.pi * t) - 0.004 * t))
    d.tube(brow, [0.0015, 0.003, 0.0035, 0.0035, 0.003, 0.0015], BROW, sides=6)
mouth = []
for i in range(7):
    t = i / 6
    x = -0.016 + 0.032 * t
    q, m = surf.hit((x, 0.6, FACE_C.z - 0.058 + 0.004 * (2 * t - 1) ** 2), (x * 0.5, 0, FACE_C.z - 0.058))
    mouth.append(q + m * 0.002)
d.tube(mouth, [0.0015, 0.0025, 0.003, 0.003, 0.003, 0.0025, 0.0015], MOUTH, sides=6)

# ---------------------------------------------------------------- the moth orchid around her face
PETAL, LIP, SEPAL = paint("OrchidPetal"), paint("OrchidLip"), paint("OrchidSepal")
PALE, LILAC, VEIN, DEEP = lin("F7ECF8"), lin("E0B6EA"), lin("8C3A9E"), lin("B05AC2")
MAGENTA, CALLUS, CALLUS_DOT = lin("9C1F7C"), lin("F2B33D"), lin("C0392B")
DENSE = [i / 11 - 1 for i in range(23)]          # many columns, so veins can be painted


def veined(strength=1.0, deep=0.0, dark_tip=0.0):
    """Lilac petal with purple veins fanning from the base. deep: darker violet heart (so a pale
    face pops in front of it); dark_tip: darker tips (so a hem reads against the legs)."""
    def tint(t, k):
        c = DEEP.lerp(LILAC, smoothstep(0.0, 0.35, t)).lerp(PALE, smoothstep(0.35, 0.95, t))
        c = c.lerp(lin("6E2C8C"), deep * (1 - smoothstep(0.05, 0.5, t)))
        fan = k * (0.25 + t)                                   # veins fan out from the base
        vein = abs(math.sin(fan * 9.0)) ** 14
        c = c.lerp(VEIN, vein * strength * (0.85 - 0.6 * t))
        if t < 0.3 and abs(math.sin(k * 17 + t * 41) * math.sin(t * 37 + k * 5)) > 0.82:
            c = c.lerp(VEIN, 0.6)                              # speckles at the base
        return c.lerp(lin("8A3C9C"), dark_tip * smoothstep(0.72, 1.0, t))
    return tint


def lip_tint(t, k):
    c = CALLUS.lerp(MAGENTA, smoothstep(0.15, 0.45, t))
    if t < 0.35 and abs(math.sin(k * 13 + t * 29)) > 0.9:
        c = c.lerp(CALLUS_DOT, 0.7)
    return c.lerp(lin("6E1058"), smoothstep(0.85, 1.0, max(abs(k), t)) * 0.5)


def round_petal(base, direction, length, width, mat, face, curl=-0.05, ruffle=0.006, tint=None, steps=15):
    d.petal(base, direction, length, width, mat, curl=curl, face=face, thick=0.01, steps=steps,
            ruffle=ruffle, waves=4, tint=tint, cols=DENSE)


C = FACE_C + Vector((0, -0.07, 0.0))
FRONT = Vector((0, 1, 0.1))
round_petal(C + Vector((0, 0, 0.07)), (0, -0.1, 1), 0.33, 0.2, SEPAL, FRONT, tint=veined(0.7, deep=0.6))         # dorsal sepal
for s in (1, -1):
    round_petal(C + Vector((s * 0.03, 0, -0.05)), (s * 0.55, -0.1, -0.83), 0.33, 0.19, SEPAL, FRONT, tint=veined(0.7, deep=0.6))
    round_petal(C + Vector((s * 0.05, 0.01, 0.03)), (s * 0.88, -0.08, 0.38), 0.4, 0.42, PETAL, FRONT,
                curl=-0.03, ruffle=0.008, tint=veined(1.0, deep=0.75), steps=17)                                # broad petals
# a clean fringe: one petal over the forehead, two framing the top, two locks down past her cheeks
for x, length, lean in ((-0.035, 0.1, -0.35), (0.0, 0.115, 0.05), (0.04, 0.095, 0.4)):   # side-swept bangs
    d.petal(FACE_C + Vector((x, 0.0, 0.098)), (lean, 0.85, -0.45), length, 0.075, PETAL, curl=-0.55,
            face=(lean * 0.5, 0.25, 1), thick=0.007, steps=10, ruffle=0.004, tint=veined(0.5), cols=DENSE)
for s_ in (1, -1):                                   # two locks down past her cheeks
    d.petal(FACE_C + Vector((s_ * 0.09, -0.01, 0.06)), (s_ * 0.25, 0.3, -1), 0.17, 0.07, PETAL, curl=0.35,
            face=(s_, 0.35, 0), thick=0.007, steps=10, ruffle=0.004, tint=veined(0.6), cols=DENSE)
# the lip under her chin: side lobes curling up, the middle lobe hanging, two tendrils
L = FACE_C + Vector((0, 0.025, -0.13))
for s in (1, -1):
    d.petal(L + Vector((s * 0.02, 0, 0)), (s * 0.8, 0.35, 0.35), 0.07, 0.055, LIP, curl=0.35, face=(0, 1, 0), thick=0.008,
            steps=9, tint=lip_tint, cols=DENSE)
d.petal(L, (0, 0.22, -0.97), 0.14, 0.1, LIP, curl=0.25, face=(0, 1, 0.2), thick=0.01, steps=11, ruffle=0.01, waves=3,
        tint=lip_tint, cols=DENSE)

# ---------------------------------------------------------------- dress: layers of veined petals
for ring, (count, z, length, width, lift, strength) in enumerate(((7, 0.98, 0.72, 0.27, -1.4, 0.8), (6, 0.95, 0.54, 0.25, -1.28, 0.6),
                                                                  (5, 0.92, 0.32, 0.21, -1.0, 0.5))):  # a narrow inverted tulip, hem at the knees
    for i in range(count):
        a = math.tau * (i + 0.5 * ring) / count + 0.15
        out = Vector((math.cos(a), math.sin(a), 0))
        direction = out * math.cos(lift) + UP * math.sin(lift)
        vary = 1 + 0.1 * math.sin(i * 2.3 + ring)                # uneven lengths, like a real bloom
        round_petal(out * 0.06 + UP * z, direction, length * vary, width, PETAL, out, curl=0.14, ruffle=0.022,
                    tint=veined(strength, dark_tip=0.6 if ring == 0 else 0.3))

# broad fleshy leaves trailing behind, and a few silver aerial roots
LEAF = paint("OrchidLeaf")
LEAF_SHEATH = paint("LeafSheath")
SHEATH_C, SHEATH_EDGE = lin("6FA34E"), lin("6E2A4E")
LEAF_C, LEAF_EDGE = lin("5E8F43"), lin("3E6A33")
for s in (1, -1):
    d.petal(Vector((s * 0.05, -0.06, 0.9)), (s * 0.45, -0.75, -0.6), 0.55, 0.2, LEAF, curl=0.15, face=(0, -0.3, 1),
            thick=0.02, steps=12, tint=lambda t, k: LEAF_C.lerp(LEAF_EDGE, abs(k) ** 3 * 0.8), cols=DENSE)
ROOT_SILVER, ROOT_TIP = lin("CFDCCB"), lin("7FAF66")
for x, phase in ((-0.05, 0.0), (0.04, 1.7), (0.0, 3.1)):
    pts = [Vector((x + 0.02 * math.sin(t * 8 + phase), -0.08 - 0.06 * t, 0.86 - 0.32 * t)) for t in [i / 9 for i in range(10)]]
    d.tube(pts, [0.012 - 0.006 * i / 9 for i in range(10)], paint("AerialRoot"), sides=8,
           colors=[ROOT_SILVER.lerp(ROOT_TIP, smoothstep(0.7, 1.0, i / 9)) for i in range(10)])

# ---------------------------------------------------------------- leaf sleeves: a petal cap at the shoulder, a leaf cuff at the wrist
for s_ in (1, -1):
    arm = [p * Vector((s_, 1, 1)) for p in ARM]
    for k in range(3):
        a = -0.6 + k * 0.6
        out = Vector((s_ * math.cos(a), math.sin(a), 0.25)).normalized()
        d.petal(arm[0] + out * 0.02, out * 0.5 - UP * 0.85, 0.12, 0.08, PETAL, curl=-0.4, face=out, thick=0.007, steps=8,
                ruffle=0.006, tint=veined(0.6), cols=DENSE)
    for k in range(4):
        a = math.tau * k / 4
        out = Vector((math.cos(a), math.sin(a), 0))
        d.petal(arm[2] + out * 0.018 + UP * 0.015, out * 0.4 - UP, 0.06, 0.04, LEAF_SHEATH, curl=-0.4, face=out,
                thick=0.006, steps=6, tint=lambda t, kk: SHEATH_C.lerp(SHEATH_EDGE, smoothstep(0.6, 1.0, t) * 0.6))

# ---------------------------------------------------------------- jequiriti bracelet
SEED, SEED_EYE = paint("Jequiriti", "C8202A"), paint("JequiritiEye", "141414")
wrist = ARM[-1] + Vector((0, 0, 0.025))
for i in range(8):
    a = math.tau * i / 8
    c = wrist + Vector((math.cos(a) * 0.026, math.sin(a) * 0.026, 0))
    d.blob(c, (0.0085, 0.0085, 0.0075), SEED, sides=8, rings=6)
    d.blob(c + Vector((math.cos(a) * 0.006, math.sin(a) * 0.006, 0.003)), (0.004, 0.004, 0.0035), SEED_EYE, sides=6, rings=4)

# ---------------------------------------------------------------- translucent veined wings
WING = paint("WingPetal")


def wing_tint(t, k):
    """A moth orchid's wing: pale lilac, veins, a plum eyespot and a darker fringed edge."""
    c = lin("F4E2F8").lerp(lin("D9B8EC"), t)
    c = c.lerp(lin("9C6BB8"), abs(math.sin(k * (3 + 4 * t) * 2.2)) ** 16 * 0.8)
    spot = math.hypot((t - 0.6) * 1.7, k * 0.9 - 0.05)
    if spot < 0.26:
        c = lin("6E2A6E") if spot > 0.17 else lin("F8E8FA")
        if spot < 0.07:
            c = lin("B5307F")
    return c.lerp(lin("7A3A86"), smoothstep(0.86, 1.0, max(t, abs(k))) * 0.85)


for s in (1, -1):
    root = Vector((s * 0.04, -0.17, 0.99))
    d.petal(root, (s * 0.8, -0.45, 0.4), 0.46, 0.32, WING, curl=0.04, face=(0, -1, 0.2), thick=0.004, steps=15,
            ruffle=0.006, waves=8, tint=wing_tint, cols=DENSE)
    d.petal(root + Vector((0, 0, -0.03)), (s * 0.8, -0.45, -0.35), 0.3, 0.22, WING, curl=0.04, face=(0, -1, 0.2),
            thick=0.004, steps=12, ruffle=0.006, waves=6, tint=wing_tint, cols=DENSE)

# ---------------------------------------------------------------- moth antennae (the lip's tendrils), feathery at the tips
ANT = paint("Antenna")
for s in (1, -1):
    base = FACE_C + Vector((s * 0.03, -0.015, 0.095))
    pts = [base, base + Vector((s * 0.02, 0.015, 0.07)), base + Vector((s * 0.06, 0.03, 0.13)), base + Vector((s * 0.11, 0.035, 0.16))]
    d.tube(pts, [0.006, 0.005, 0.004, 0.003], ANT, sides=8, colors=[lin("7A2A6E"), lin("9C1F7C"), lin("B5307F"), lin("B5307F")])
    d.petal(pts[-1], (s * 0.9, 0.1, 0.45), 0.06, 0.04, ANT, curl=0.2, face=(0, 1, 0.2), thick=0.005, steps=7,
            ruffle=0.004, waves=6, tint=lambda t, k: lin("B5307F").lerp(lin("F2B33D"), smoothstep(0.7, 1.0, t)), cols=DENSE)

# ---------------------------------------------------------------- 4. a magenta bow at the back, so she reads from behind
BOW = paint("Bow")
bow_c = Vector((0, -0.12, 0.97))
for s in (1, -1):
    d.petal(bow_c, (s * 0.85, -0.25, 0.45), 0.16, 0.12, BOW, curl=0.5, face=(0, -1, 0.1), thick=0.008, steps=9,
            tint=lip_tint, cols=DENSE)                                                      # loops
    d.petal(bow_c, (s * 0.35, -0.25, -1), 0.26, 0.07, BOW, curl=-0.15, face=(0, -1, 0), thick=0.006, steps=10,
            ruffle=0.004, tint=lip_tint, cols=DENSE)                                       # tails
d.blob(bow_c + Vector((0, -0.012, 0)), (0.032, 0.022, 0.03), BOW, color=lin("9C1F7C"))

dobj = d.build()

# ---------------------------------------------------------------- rig
# Weights are decided in the build coordinates (before the squash below); bones are placed after it.
CHIN, SQUASH = 1.12, 0.64


def squash(v):
    v = Vector(v)
    return Vector((v.x, v.y, v.z * SQUASH if v.z < CHIN else v.z - CHIN * (1 - SQUASH)))


def side_of(x):
    return "R" if x > 0 else "L"


def arm_weights(p):
    """Upper arm, forearm or hand for a point near an arm, else None."""
    s = 1 if p.x > 0 else -1
    arm = [q * Vector((s, 1, 1)) for q in ARM]
    best = (1e9, 0.0)
    total = sum((arm[i + 1] - arm[i]).length for i in range(2))
    run = 0.0
    for i in range(2):
        ab = arm[i + 1] - arm[i]
        t = max(0.0, min(1.0, (p - arm[i]).dot(ab) / ab.length_squared))
        dist = (p - (arm[i] + ab * t)).length
        if dist < best[0]:
            best = (dist, (run + ab.length * t) / total)
        run += ab.length
    hand = arm[2] + Vector((s * 0.008, 0.012, -0.04))
    sd = side_of(p.x)
    if (p - hand).length < 0.06 and p.z < arm[2].z + 0.01:
        return {f"Hand_{sd}": 1.0}
    if best[0] > 0.04 or abs(p.x) < 0.05:
        return None
    u = best[1]
    fore = smoothstep(0.4, 0.6, u)
    body = 1 - smoothstep(0.0, 0.25, u)
    w = {f"UpperArm_{sd}": (1 - fore) * (1 - body), f"ForeArm_{sd}": fore * (1 - body), "Body": body}
    return {k: v for k, v in w.items() if v > 0.01}


def body_weights(p):
    if p.z > 1.1:
        h = smoothstep(1.1, 1.16, p.z)
        return {"Head": h, "Body": 1 - h} if h < 1 else {"Head": 1.0}
    a = arm_weights(p)
    if a:
        return a
    if p.z < 0.52 and abs(p.x) > 0.01:
        sd = side_of(p.x)
        shin = 1 - smoothstep(0.18, 0.26, p.z)
        body = smoothstep(0.44, 0.52, p.z)
        w = {f"Shin_{sd}": shin * (1 - body), f"Leg_{sd}": (1 - shin) * (1 - body), "Body": body}
        return {k: v for k, v in w.items() if v > 0.01}
    return {"Body": 1.0}


def skirt_weights(c):
    a = math.atan2(c.y, c.x)
    w = {"Skirt_F": max(0.0, math.sin(a)), "Skirt_B": max(0.0, -math.sin(a)),
         "Skirt_R": max(0.0, math.cos(a)), "Skirt_L": max(0.0, -math.cos(a))}
    total = sum(w.values())
    return {k: v / total for k, v in w.items() if v / total > 0.01}


HEAD_MATS = {"Eye", "Iris", "Pupil", "Shine", "Lash", "Brow", "Mouth", "OrchidLip"}
BODY_MATS = {"Bow", "OrchidLeaf", "AerialRoot"}


def piece_weights(c, m):
    """Weights for one connected piece of the details mesh, from its centre and material."""
    if m in HEAD_MATS:
        return {"Head": 1.0}
    if m == "Antenna":
        return {f"Antenna_{side_of(c.x)}": 1.0}
    if m == "WingPetal":
        return {f"Wing_{side_of(c.x)}": 1.0}
    if m in BODY_MATS:
        return {"Body": 1.0}
    if m in ("Jequiriti", "JequiritiEye", "LeafSheath"):
        return {f"ForeArm_{side_of(c.x)}": 1.0}
    if m in ("OrchidPetal", "OrchidSepal"):
        for s_ in (1, -1):
            if (c - ARM[0] * Vector((s_, 1, 1))).length < 0.09:
                return {f"UpperArm_{side_of(c.x)}": 1.0}          # sleeve caps
        if c.z > 1.12:
            if abs(c.x) > 0.15 and c.z > 1.22 and m == "OrchidPetal":
                return {f"Petal_{side_of(c.x)}": 1.0}             # the broad petals: her "ears"
            return {"Head": 1.0}
        return skirt_weights(c)
    return {"Body": 1.0}


def assign_weights(o, per_vertex):
    names = ["Body", "Head", "Petal_L", "Petal_R", "Antenna_L", "Antenna_R", "Wing_L", "Wing_R",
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
        ws = per_vertex(v.co) if per_vertex else piece_weights(centre[find(v.index)], vmat.get(v.index, ""))
        for n, w in ws.items():
            groups[n].add([v.index], w, 'REPLACE')


assign_weights(obj, body_weights)
assign_weights(dobj, None)

# Small and compact: everything under her chin is squashed down, the face and flower keep their size
for o in (obj, dobj):
    for v in o.data.vertices:
        v.co = squash(v.co)
    o.data.update()

BONES = {"Root": ((0, 0, 0), (0, 0.1, 0), None),
         "Body": ((0, 0, 0.52), (0, 0, 1.15), "Root"),
         "Head": ((0, 0, 1.15), (0, 0, 1.5), "Body")}
for s_, sd in ((1, "R"), (-1, "L")):
    m = Vector((s_, 1, 1))
    BONES[f"Petal_{sd}"] = ((s_ * 0.05, -0.04, 1.27), (s_ * 0.4, -0.07, 1.42), "Head")
    BONES[f"Antenna_{sd}"] = ((s_ * 0.03, 0.015, 1.335), (s_ * 0.14, 0.065, 1.4), "Head")
    BONES[f"UpperArm_{sd}"] = (ARM[0] * m, ARM[1] * m, "Body")
    BONES[f"ForeArm_{sd}"] = (ARM[1] * m, ARM[2] * m, f"UpperArm_{sd}")
    BONES[f"Hand_{sd}"] = (ARM[2] * m, ARM[2] * m + Vector((s_ * 0.01, 0.01, -0.08)), f"ForeArm_{sd}")
    leg = LEG_R if s_ > 0 else LEG_L
    BONES[f"Leg_{sd}"] = (leg[0], leg[2], "Body")
    BONES[f"Shin_{sd}"] = (leg[2], leg[4], f"Leg_{sd}")
    BONES[f"Wing_{sd}"] = ((s_ * 0.04, -0.17, 0.99), (s_ * 0.4, -0.37, 1.17), "Body")
for name, direction in (("Skirt_F", (0, 1, 0)), ("Skirt_B", (0, -1, 0)), ("Skirt_R", (1, 0, 0)), ("Skirt_L", (-1, 0, 0))):
    out = Vector(direction)
    BONES[name] = (Vector((0, 0, 0.98)) + out * 0.06, Vector((0, 0, 0.5)) + out * 0.3, "Body")

arm_data = bpy.data.armatures.new("SumareRig")
rig = bpy.data.objects.new("SumareRig", arm_data)
bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
for o in bpy.context.view_layer.objects:
    o.select_set(o == rig)
bpy.ops.object.mode_set(mode='EDIT')
for name, (head, tail, parent_) in BONES.items():
    b = arm_data.edit_bones.new(name)
    b.head, b.tail = squash(head), squash(tail)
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
    out = args[0] if args else os.path.join(os.getcwd(), "Assets", "Models", "sumare.glb")
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_vertex_color='ACTIVE', export_apply=True)
    print("built", out, len(obj.data.vertices))
