"""Builds the game objects as .glb files, with their own colors.

  blender --background --python tools/art/make_props.py
Sizes match the collision shapes in the game: stone and slab are 1 x 1 x 1 around their centre or
on their base (the game scales them), rope strands are 1 m long, the jar is 1 m tall.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.append(os.path.join(os.getcwd(), "tools", "art"))
from make_models import COLORS, blob, export, material, mesh_object, tube  # noqa: E402

COLORS.update({
    "Stone": "8A857C", "Moss": "5F7F45", "Clay": "B58A45", "ClayDark": "6E4A22",
    "Fiber": "6F8F3A", "Wood": "6B4A2F", "Blossom": "F2C6E0", "Heart": "FFD36B",
})


def stone():
    bpy.ops.mesh.primitive_cube_add(size=1)
    cube = bpy.context.object
    bpy.ops.object.modifier_add(type="BEVEL")
    cube.modifiers[-1].width = 0.2
    cube.modifiers[-1].segments = 2
    bpy.ops.object.modifier_apply(modifier=cube.modifiers[-1].name)
    for v in cube.data.vertices:
        v.co *= 1 + random.uniform(-0.05, 0.02)
    cube.data.materials.append(material("Stone"))
    for i in range(4):
        blob(f"Moss{i}", (random.uniform(-0.3, 0.3), random.uniform(-0.3, 0.3), 0.47),
             (0.2, 0.17, 0.05), "Moss", 0.3, 1)


def lathe(name, profile, sides, mat):
    """Revolves (radius, height) pairs around the vertical axis."""
    verts, faces = [], []
    for radius, height in profile:
        for s in range(sides):
            a = math.tau * s / sides
            verts.append(Vector((math.cos(a) * radius, math.sin(a) * radius, height)))
    for i in range(len(profile) - 1):
        for s in range(sides):
            a, b = i * sides + s, i * sides + (s + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    return mesh_object(name, verts, faces, mat)


def jar():
    """A ripe seed pod standing on end: it bursts when something is thrown at it."""
    lathe("Foot", [(0.02, 0.0), (0.2, 0.0), (0.27, 0.09)], 10, "ClayDark")
    lathe("Belly", [(0.27, 0.09), (0.43, 0.32), (0.42, 0.55), (0.3, 0.75), (0.14, 0.9), (0.02, 1.02)], 10, "Clay")
    for i in range(5):
        a = math.tau * i / 5
        rim = [(0.29, 0.1), (0.45, 0.33), (0.44, 0.55), (0.32, 0.75), (0.15, 0.91), (0.02, 1.04)]
        tube(f"Seam{i}", [Vector((math.cos(a) * r, math.sin(a) * r, z)) for r, z in rim], [0.025] * 6, 4, "ClayDark")


def rope():
    """Two strands twisted around each other, 1 m long: the game stretches it in height."""
    for strand in range(2):
        points = []
        for i in range(25):
            a = math.tau * 2 * i / 24 + math.pi * strand
            points.append(Vector((math.cos(a) * 0.035, math.sin(a) * 0.035, i / 24 - 0.5)))
        tube(f"Strand{strand}", points, [0.04] * 25, 5, "Fiber")


def handle():
    """A wooden ring with a knot, hanging from the rope."""
    ring = [Vector((math.cos(a) * 0.24, 0, math.sin(a) * 0.24)) for a in [math.tau * i / 16 for i in range(17)]]
    tube("Ring", ring, [0.055] * 17, 6, "Wood")
    blob("Knot", (0, 0, 0.26), (0.1, 0.1, 0.1), "Fiber", 0.2, 1)


def slab():
    """A pressure plate: a carved round stone, 1 m wide and 1 m high (the game flattens it)."""
    lathe("Rim", [(0.5, 0.0), (0.49, 0.8), (0.43, 1.0), (0.37, 0.9), (0.02, 0.9)], 10, "Stone")


def flower():
    for i in range(6):
        a = math.tau * i / 6
        petal = blob(f"Petal{i}", (math.cos(a) * 0.15, math.sin(a) * 0.15, 0.2), (0.14, 0.09, 0.025), "Blossom", 0.1, 1)
        petal.rotation_euler = (0, -0.35, a)
    blob("Heart", (0, 0, 0.23), (0.08, 0.08, 0.06), "Heart", 0.15, 1)
    tube("Stem", [Vector((0, 0, 0)), Vector((0, 0, 0.2))], [0.025, 0.02], 5, "Moss")
    for side in (-1, 1):
        blob(f"Leaf{side}", (side * 0.13, 0.05 * side, 0.05), (0.14, 0.06, 0.015), "Moss", 0.1, 1)


if __name__ == "__main__":
    for model in (stone, jar, rope, handle, slab, flower):
        export(model.__name__, model)
