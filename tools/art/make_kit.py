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


ASSETS = {"mushroom": mushroom}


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
