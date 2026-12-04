"""Builds the pieces that sell the insect scale: grass taller than a house, mushrooms, fallen
leaves, moss and dew.

  blender --background --python tools/art/make_giants.py
Each is about 1 unit big; the game scales them up. Material names are recolored by ForestKit.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.append(os.path.join(os.getcwd(), "tools", "art"))
from make_models import COLORS, blob, export, mesh_object, tube  # noqa: E402

COLORS.update({"Cap": "9C4A32", "Stem": "D8C9A8", "Moss": "6E6B3A", "Dew": "BFE9FF"})


def blade(name, base, lean, height, width):
    """A long blade that rises and bends over, folded along its midrib."""
    side = Vector((-lean.y, lean.x, 0)).normalized()
    verts, faces = [], []
    steps = 8
    for i in range(steps + 1):
        t = i / steps
        mid = base + lean * (t * t) + Vector((0, 0, height * (t - 0.22 * t ** 3)))
        half = side * width * (1 - t ** 2) * 0.5 + side * 0.002
        fold = lean.normalized() * width * 0.18 * (1 - t)
        verts += [mid - half, mid - fold, mid + half]
    for i in range(steps):
        a = i * 3
        faces += [(a, a + 1, a + 4, a + 3), (a + 1, a + 2, a + 5, a + 4)]
    mesh_object(name, verts, faces, "Foliage")


def colossus():
    """The Mother Tree at insect scale, in game metres: only her foot is in view. Roots stay low and
    leave the south side (-Y here) free for the planting bed."""
    trunk = [Vector((0, 0, -0.3)), Vector((0, 0, 2)), Vector((0.3, 0.2, 8)), Vector((-0.4, 0.5, 18)),
             Vector((0.5, 0, 30)), Vector((0, -0.3, 44))]
    tube("Trunk", trunk, [5.2, 4.4, 3.8, 3.4, 3.0, 2.6], 14, "Bark", 0.1)
    for i, degrees in enumerate((-20, 20, 62, 105, 150, 198)):
        a = math.radians(degrees)
        out = Vector((math.cos(a), math.sin(a), 0))
        path = [out * 3.2 + Vector((0, 0, 3.8)), out * 5.0 + Vector((0, 0, 1.1)), out * 6.8 + Vector((0, 0, 0.4)),
                out * 8.4 + Vector((0, 0, -0.3))]
        tube(f"Root{i}", path, [1.5, 1.0, 0.65, 0.3], 8, "Bark", 0.16)
    for i in range(14):  # ridges of old bark
        a = math.tau * i / 14
        out = Vector((math.cos(a), math.sin(a), 0))
        tube(f"Ridge{i}", [out * 4.6, out * 4.1 + Vector((0, 0, 3)), out * 3.5 + Vector((0, 0, 11)), out * 3.0 + Vector((0, 0, 20))],
             [0.5, 0.42, 0.3, 0.05], 5, "Bark", 0.25)
    for i in range(6):
        a = math.tau * i / 6 + 0.4
        start = Vector((0, 0, 26 + 3 * (i % 3)))
        end = start + Vector((math.cos(a) * 15, math.sin(a) * 15, 11))
        tube(f"Limb{i}", [start, start.lerp(end, 0.5) + Vector((0, 0, 2.5)), end], [1.6, 0.9, 0.3], 7, "Bark", 0.15)
        blob(f"Leaves{i}", end, (8, 8, 3.5), "Foliage", 0.3)


def blade_clump():
    for i in range(7):
        a = math.tau * i / 7 + random.uniform(-0.4, 0.4)
        out = Vector((math.cos(a), math.sin(a), 0))
        blade(f"Blade{i}", out * random.uniform(0.01, 0.07), out * random.uniform(0.1, 0.45),
              random.uniform(0.55, 1.0), random.uniform(0.05, 0.085))


def mushroom():
    tube("Stalk", [Vector((0, 0, 0)), Vector((0.03, 0, 0.35)), Vector((0.0, 0.02, 0.7))], [0.13, 0.09, 0.08], 9, "Stem", 0.06)
    sides = 14
    profile = [(0.08, 0.66), (0.5, 0.64), (0.55, 0.7), (0.46, 0.84), (0.28, 0.95), (0.02, 1.0)]
    verts = [Vector((math.cos(math.tau * s / sides) * r, math.sin(math.tau * s / sides) * r, z))
             for r, z in profile for s in range(sides)]
    faces = [(i * sides + s, i * sides + (s + 1) % sides, (i + 1) * sides + (s + 1) % sides, (i + 1) * sides + s)
             for i in range(len(profile) - 1) for s in range(sides)]
    mesh_object("Cap", verts, faces, "Cap")
    for i in range(7):
        a = i * 2.4
        r = 0.15 + 0.05 * (i % 4)
        blob(f"Spot{i}", (math.cos(a) * r, math.sin(a) * r, 0.985 - r * r * 0.9), (0.055, 0.055, 0.015), "Stem", 0.2, 1)


def fallen_leaf():
    """A dry leaf lying on the ground, 1 unit long, its edges curled up."""
    rows, verts, faces = 10, [], []
    for i in range(rows + 1):
        t = i / rows
        half = math.sin(math.pi * min(0.98, t * 0.9 + 0.05)) * 0.3
        for k in (-1, -0.5, 0, 0.5, 1):
            verts.append(Vector((k * half * random.uniform(0.92, 1.05), t - 0.5,
                                 0.012 + k * k * 0.09 + math.sin(t * math.pi) * 0.03)))
    for i in range(rows):
        for k in range(4):
            a = i * 5 + k
            faces.append((a, a + 1, a + 6, a + 5))
    mesh_object("Blade", verts, faces, "Foliage")
    tube("Vein", [Vector((0, -0.65, 0.01)), Vector((0, -0.2, 0.05)), Vector((0, 0.45, 0.025))], [0.016, 0.012, 0.003], 5, "Bark")


def moss():
    for i in range(14):
        a, r = random.uniform(0, math.tau), random.uniform(0, 0.4)
        blob(f"Tuft{i}", (math.cos(a) * r, math.sin(a) * r, 0.02), (0.16, 0.16, 0.1 + random.uniform(0, 0.12)), "Moss", 0.35, 2)


def dewdrop():
    blob("Drop", (0, 0, 0.42), (0.5, 0.5, 0.45), "Dew", 0.0, 3)


if __name__ == "__main__":
    for model in (colossus, blade_clump, mushroom, fallen_leaf, moss, dewdrop):
        export(model.__name__, model)
