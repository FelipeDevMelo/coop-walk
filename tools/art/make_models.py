"""Builds the low-poly environment kit as .glb files.

Run from the project root:
  blender --background --python tools/art/make_models.py
Shapes are random but seeded, so a rebuild gives the same models. Material names (Bark, Foliage,
Ground, Rock, Cactus, Petal) are what the game recolors when an area blooms.
"""
import math
import os
import random

import bpy
from mathutils import Vector

OUT = os.path.join(os.getcwd(), "Assets", "Models")
COLORS = {
    "Bark": "46332B", "Foliage": "9A7B3F", "Ground": "7A5C40",
    "Rock": "6E6A66", "Cactus": "56704A", "Petal": "E8E0D0",
}


def linear(hex_color):
    def channel(i):
        c = int(hex_color[i:i + 2], 16) / 255
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (channel(0), channel(2), channel(4), 1.0)


def material(name):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = linear(COLORS[name])
    shader.inputs["Roughness"].default_value = 0.95
    return mat


def mesh_object(name, verts, faces, mat):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.materials.append(material(mat))
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def tube(name, points, radii, sides, mat, jitter=0.0):
    """A faceted tube along a path (Blender is Z up): trunks, branches, roots, cactus arms."""
    verts, faces = [], []
    for i, (p, r) in enumerate(zip(points, radii)):
        ahead = points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]
        side = ahead.orthogonal().normalized()
        if i > 0:  # keep the rings aligned, or the tube pinches
            previous = verts[-sides] - points[i - 1]
            side = (previous - ahead.normalized() * previous.dot(ahead.normalized())).normalized()
        up = ahead.normalized().cross(side)
        for s in range(sides):
            a = math.tau * s / sides
            wobble = 1 + random.uniform(-jitter, jitter)
            verts.append(p + (side * math.cos(a) + up * math.sin(a)) * r * wobble)
    for i in range(len(points) - 1):
        for s in range(sides):
            a, b = i * sides + s, i * sides + (s + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    last = (len(points) - 1) * sides
    faces.append(tuple(range(last, last + sides)))
    return mesh_object(name, verts, faces, mat)


def blob(name, center, scale, mat, jitter=0.25, subdivisions=2):
    """A lumpy icosphere: rocks and leaf clumps."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, location=center)
    obj = bpy.context.object
    obj.name = name
    for v in obj.data.vertices:
        v.co *= 1 + random.uniform(-jitter, jitter)
    obj.scale = scale
    obj.data.materials.append(material(mat))
    return obj


def bend(start, end, steps, wander):
    points = []
    for i in range(steps + 1):
        t = i / steps
        offset = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-0.5, 0.5)))
        points.append(start.lerp(end, t) + offset * wander * math.sin(math.pi * t))
    return points


def taper(r0, r1, count):
    return [r0 + (r1 - r0) * i / (count - 1) for i in range(count)]


def mother_tree():
    trunk = bend(Vector((0, 0, 0)), Vector((0.6, 0.3, 13)), 7, 0.9)
    tube("Trunk", trunk, [3.3, 2.5, 2.1, 1.9, 1.75, 1.6, 1.4, 1.2], 9, "Bark", 0.14)
    for i in range(8):  # buttress roots crawling over the ground
        a = math.tau * i / 8 + random.uniform(-0.2, 0.2)
        out = Vector((math.cos(a), math.sin(a), 0))
        length = random.uniform(5, 7.5)
        path = [Vector((0, 0, 3.2)) + out * 1.6, out * 3.4 + Vector((0, 0, 0.9)),
                out * (length * 0.8) + Vector((0, 0, 0.35)), out * length + Vector((0, 0, -0.3))]
        tube(f"Root{i}", path, [0.9, 0.65, 0.4, 0.15], 6, "Bark", 0.2)
    for i in range(7):  # limbs, each ending in a clump of leaves
        a = math.tau * i / 7 + random.uniform(-0.3, 0.3)
        start = trunk[random.randint(5, 7)]
        end = start + Vector((math.cos(a) * random.uniform(4, 7), math.sin(a) * random.uniform(4, 7),
                              random.uniform(2.5, 6)))
        path = bend(start, end, 4, 1.1)
        tube(f"Limb{i}", path, taper(0.8, 0.15, 5), 6, "Bark", 0.15)
        blob(f"Leaves{i}", end, (2.6, 2.6, 1.5), "Foliage", 0.3)
    blob("LeavesTop", trunk[-1] + Vector((0, 0, 3.2)), (3.8, 3.8, 2.2), "Foliage", 0.3)


def dead_tree():
    trunk = bend(Vector((0, 0, -0.2)), Vector((0.4, -0.3, 5)), 5, 0.6)
    tube("Trunk", trunk, taper(0.55, 0.18, 6), 6, "Bark", 0.2)
    for i in range(4):
        start = trunk[2 + i % 4]
        a = i * 2.1
        end = start + Vector((math.cos(a) * 1.8, math.sin(a) * 1.8, random.uniform(0.8, 2)))
        tube(f"Limb{i}", bend(start, end, 3, 0.4), taper(0.2, 0.04, 4), 5, "Bark", 0.2)
        blob(f"Leaves{i}", end, (0.8, 0.8, 0.5), "Foliage", 0.35, 1)


def rock():
    blob("Rock", (0, 0, 0.35), (1.0, 0.85, 0.65), "Rock", 0.3, 2)
    blob("Pebble", (0.95, 0.3, 0.1), (0.35, 0.3, 0.22), "Rock", 0.3, 1)


def mandacaru():
    def column(name, path, radius):
        tube(name, path, [radius] * (len(path) - 1) + [radius * 0.6], 7, "Cactus", 0.08)
    column("Stem", [Vector((0, 0, 0)), Vector((0, 0, 1.4)), Vector((0.05, 0, 3.2))], 0.28)
    for side, height in ((1, 1.2), (-1, 1.8)):
        elbow = Vector((side * 0.75, 0, height + 0.25))
        column(f"Arm{side}", [Vector((0, 0, height)), elbow, elbow + Vector((side * 0.05, 0, 1.1))], 0.18)
    blob("Bloom", (0.05, 0, 3.35), (0.22, 0.22, 0.12), "Petal", 0.35, 1)


def grass_tuft():
    verts, faces = [], []
    for i in range(11):
        a = random.uniform(0, math.tau)
        base = Vector((math.cos(a), math.sin(a), 0)) * random.uniform(0, 0.22)
        width = Vector((-math.sin(a), math.cos(a), 0)) * 0.045
        tip = base * 2.2 + Vector((0, 0, random.uniform(0.28, 0.62)))
        n = len(verts)
        verts += [base - width, base + width, tip]
        faces += [(n, n + 1, n + 2)]
    mesh_object("Blades", verts, faces, "Foliage")


def ground():
    """A gently uneven disc; it stays within a few centimetres of the flat collision floor."""
    rings, sides = 14, 40
    verts, faces = [Vector((0, 0, 0))], []
    for r in range(1, rings + 1):
        for s in range(sides):
            a = math.tau * (s + (r % 2) * 0.5) / sides
            radius = 26 * r / rings * random.uniform(0.96, 1.04)
            verts.append(Vector((math.cos(a) * radius, math.sin(a) * radius, random.uniform(-0.07, 0.07))))
    for s in range(sides):
        faces.append((0, 1 + s, 1 + (s + 1) % sides))
    for r in range(rings - 1):
        for s in range(sides):
            a, b = 1 + r * sides + s, 1 + r * sides + (s + 1) % sides
            faces.append((a, a + sides, b + sides, b))
    mesh_object("Soil", verts, faces, "Ground")


def ground_square():
    """The hub's 40 x 40 m floor, uneven by a few centimetres and slightly wider than the collision."""
    cells, size = 24, 41.0
    verts, faces = [], []
    for j in range(cells + 1):
        for i in range(cells + 1):
            inner = 0 < i < cells and 0 < j < cells
            jitter = Vector((random.uniform(-0.5, 0.5), random.uniform(-0.5, 0.5), random.uniform(-0.05, 0.06)))
            point = Vector((size * (i / cells - 0.5), size * (j / cells - 0.5), 0))
            verts.append(point + (jitter if inner else Vector((0, 0, 0))))
    for j in range(cells):
        for i in range(cells):
            a = j * (cells + 1) + i
            faces.append((a, a + 1, a + cells + 2))
            faces.append((a, a + cells + 2, a + cells + 1))
    mesh_object("Soil", verts, faces, "Ground")


def cliff():
    """A faceted rock face, 18 m wide and 12 m high, to lay over a flat wall. The face looks toward
    -Y here (+Z in the game) and bulges less than half a metre, so the wall's collision still fits."""
    columns, rows = 12, 8
    verts, faces = [], []
    for j in range(rows + 1):
        for i in range(columns + 1):
            x = 18 * (i / columns - 0.5)
            z = 12 * j / rows
            if 0 < i < columns:
                x += random.uniform(-0.5, 0.5)
            if 0 < j < rows:
                z += random.uniform(-0.5, 0.5)
            else:
                z += random.uniform(0, 0.9) if j == rows else 0
            verts.append(Vector((x, -random.uniform(0.02, 0.45), z)))
    for j in range(rows):
        for i in range(columns):
            a = j * (columns + 1) + i
            faces.append((a, a + 1, a + columns + 2))
            faces.append((a, a + columns + 2, a + columns + 1))
    mesh_object("Face", verts, faces, "Rock")


def export(name, build):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    random.seed(name)
    build()
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), export_format="GLB")
    print("built", name)


if __name__ == "__main__":
    for model in (mother_tree, dead_tree, rock, mandacaru, grass_tuft, ground, ground_square, cliff):
        export(model.__name__, model)
