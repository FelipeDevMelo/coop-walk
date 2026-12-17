"""Builds the four fairies as .glb files.

  blender --background --python tools/art/make_fairies.py
Each fairy is about 1.8 units tall, stands at the origin and faces +Y here (-Z in the game).
The objects Body, ArmL, ArmR, LegL, LegR, WingL and WingR are separate, with their origin at the
joint: Scripts/Fairies/FairyModel.cs moves them.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.append(os.path.join(os.getcwd(), "tools", "art"))
from make_models import OUT, linear  # noqa: E402

UP = Vector((0, 0, 1))


def paint(name, hex_color, glow=0.0):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = linear(hex_color)
    shader.inputs["Roughness"].default_value = 0.8
    if glow:
        shader.inputs["Emission Color"].default_value = linear(hex_color)
        shader.inputs["Emission Strength"].default_value = glow
    return mat


class Part:
    """One movable piece, collected from simple surfaces, with its origin at the joint."""

    def __init__(self, name, joint=(0, 0, 0)):
        self.name, self.joint = name, Vector(joint)
        self.verts, self.faces, self.mats, self.slots = [], [], [], []

    def grid(self, rows, mat, closed=True):
        """Joins rings of equal length into a surface."""
        if mat not in self.slots:
            self.slots.append(mat)
        start, n = len(self.verts), len(rows[0])
        for row in rows:
            self.verts += [Vector(v) - self.joint for v in row]
        for i in range(len(rows) - 1):
            for s in range(n if closed else n - 1):
                a, b = start + i * n + s, start + i * n + (s + 1) % n
                self.faces.append((a, b, b + n, a + n))
                self.mats.append(self.slots.index(mat))

    def ball(self, center, radii, mat, tilt=None, sides=16, rings=10, ribs=0):
        rows = []
        turn = tilt or Matrix.Identity(3)
        for i in range(rings + 1):
            lat = -math.pi / 2 + math.pi * i / rings
            row = []
            for s in range(sides):
                lon = math.tau * s / sides
                r = math.cos(lat) * (1 + 0.07 * math.cos(lon * ribs) if ribs else 1)
                p = Vector((math.cos(lon) * r * radii[0], math.sin(lon) * r * radii[1], math.sin(lat) * radii[2]))
                row.append(Vector(center) + turn @ p)
            rows.append(row)
        self.grid(rows, mat)

    def tube(self, points, radii, mat, sides=10):
        points = [Vector(p) for p in points]
        rows, side = [], None
        for i, p in enumerate(points):
            ahead = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            side = ahead.orthogonal() if side is None else side - ahead * side.dot(ahead)
            side.normalize()
            other = ahead.cross(side)
            rows.append([p + (side * math.cos(math.tau * s / sides) + other * math.sin(math.tau * s / sides)) * radii[i]
                         for s in range(sides)])
        self.grid(rows, mat)

    def petal(self, base, direction, length, width, mat, curl=0.25, face=None):
        """A pointed, cupped leaf shape from base toward direction; it curls toward `face`."""
        base, ahead = Vector(base), Vector(direction).normalized()
        face = Vector(face) if face else (UP if abs(ahead.z) < 0.9 else Vector((0, 1, 0)))
        face = (face - ahead * face.dot(ahead)).normalized()
        side = ahead.cross(face)
        rows = []
        for i in range(7):
            t = i / 6
            spread = math.sin(math.pi * min(0.97, t * 0.85 + 0.08)) * width / 2
            mid = base + ahead * length * t + face * curl * length * t * t
            rows.append([mid + side * spread * k + face * (k * k) * spread * 0.45 for k in (-1, -0.5, 0, 0.5, 1)])
        self.grid(rows, mat, closed=False)

    def ring(self, center, count, radius, length, width, mat, lift, curl=0.2, offset=0.0):
        """Petals around a vertical axis; lift is their angle above horizontal."""
        for i in range(count):
            a = math.tau * (i + offset) / count
            out = Vector((math.cos(a), math.sin(a), 0))
            direction = out * math.cos(lift) + UP * math.sin(lift)
            self.petal(Vector(center) + out * radius, direction, length, width, mat, curl, face=UP)

    def build(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        for mat in self.slots:
            mesh.materials.append(mat)
        for polygon, slot in zip(mesh.polygons, self.mats):
            polygon.material_index = slot
            polygon.use_smooth = True
        mesh.update()
        obj = bpy.data.objects.new(self.name, mesh)
        obj.location = self.joint
        bpy.context.collection.objects.link(obj)


def face(body, skin, z=1.36, r=0.27):
    """A big round head with large eyes, a tiny mouth and blush, looking toward +Y."""
    body.ball((0, 0, z), (r, r * 0.94, r * 0.93), skin, sides=22, rings=14)
    dark, shine = paint("Eye", "1B1420"), paint("Shine", "FFFFFF", 1.0)
    blush, mouth = paint("Blush", "E98A8A"), paint("Mouth", "7A3A44")
    for x in (-0.1, 0.1):
        body.ball((x, r * 0.86, z + 0.0), (0.052, 0.035, 0.075), dark)
        body.ball((x + 0.018, r * 0.99, z + 0.028), (0.018, 0.01, 0.022), shine, sides=8, rings=6)
        body.ball((x * 1.65, r * 0.8, z - 0.085), (0.042, 0.02, 0.024), blush, sides=10, rings=6)
    body.ball((0, r * 0.9, z - 0.11), (0.032, 0.018, 0.012), mouth, sides=10, rings=6)


def wings(prefix, hex_color, size):
    mat = paint("Wing" + prefix, hex_color)
    for name, side in (("WingL", -1), ("WingR", 1)):
        root = Vector((side * 0.05, -0.17, 1.02))
        part = Part(name, root)
        part.petal(root, (side * 0.8, -0.12, 0.6), 0.74 * size, 0.38 * size, mat, 0.08, face=(0, -1, 0))
        part.petal(root, (side * 0.85, -0.1, -0.4), 0.48 * size, 0.28 * size, mat, 0.06, face=(0, -1, 0))
        part.build()


def limbs(leg_mat, hand_mat, arm_mat, hip=0.1, shoulder=0.16, thick=0.055):
    for name, side in (("LegL", -1), ("LegR", 1)):
        top = Vector((side * hip, 0, 0.55))
        leg = Part(name, top)
        leg.tube([top, (side * hip, 0.01, 0.3), (side * hip, 0, 0.08)], [thick * 1.25, thick, thick * 0.8], leg_mat)
        leg.ball((side * hip, 0.05, 0.055), (thick * 1.25, thick * 1.9, thick), leg_mat)
        leg.build()
    for name, side in (("ArmL", -1), ("ArmR", 1)):
        top = Vector((side * shoulder, 0, 1.03))
        arm = Part(name, top)
        hand = Vector((side * (shoulder + 0.2), 0.03, 0.68))
        arm.tube([top, top.lerp(hand, 0.5) + Vector((side * 0.04, 0, 0)), hand], [thick * 0.85, thick * 0.7, thick * 0.55], arm_mat)
        arm.ball(hand, (thick, thick, thick * 1.1), hand_mat)
        arm.petal(top, (side * 0.6, -0.1, -0.8), 0.24, 0.14, hand_mat, 0.15, face=(side, 0, 0.5))
        arm.build()


def heavy():
    """Jaru, the mandacaru: a broad ribbed barrel, thorns, thick limbs and a white night flower."""
    skin, deep = paint("CactusSkin", "5E9B57"), paint("CactusDeep", "3C6E40")
    white, pink = paint("NightPetal", "F7F3E6"), paint("NightInner", "F3C9D6")
    gold, thorn = paint("Pollen", "E9CF55", 0.4), paint("Thorn", "F1EAD0")
    body = Part("Body")
    body.ball((0, 0, 0.82), (0.38, 0.34, 0.44), skin, sides=48, rings=14, ribs=8)
    face(body, paint("CactusFace", "93BF72"), 1.37, 0.26)
    for row, z in enumerate((0.58, 0.78, 0.98)):
        for i in range(8):
            a = math.tau * (i + row * 0.5) / 8
            if math.sin(a) > 0.8 and z > 0.9:
                continue  # keep thorns out of her chin
            r = 0.4 * math.cos(math.asin(min(0.9, abs(z - 0.82) / 0.44)))
            out = Vector((math.cos(a), math.sin(a) * 0.9, 0))
            body.tube([out * r + UP * z, out * (r + 0.09) + UP * (z + 0.02)], [0.014, 0.001], thorn, 5)
    body.ring((0, 0, 0.55), 11, 0.27, 0.22, 0.17, deep, -0.9)
    body.ring((0, -0.02, 1.55), 13, 0.12, 0.38, 0.14, white, 0.35, 0.3)
    body.ring((0, -0.02, 1.59), 10, 0.07, 0.3, 0.12, white, 0.8, 0.15, 0.5)
    body.ring((0, -0.02, 1.62), 8, 0.03, 0.2, 0.09, pink, 1.15, 0.05)
    body.ball((0, -0.02, 1.66), (0.09, 0.09, 0.06), gold)
    body.build()
    limbs(deep, skin, skin, hip=0.17, shoulder=0.33, thick=0.095)
    wings("Heavy", "BFF2C0", 0.9)


def small():
    """The orchid: tiny and slender, a purple petal skirt and great orchid petals around her face."""
    skin, purple = paint("OrchidSkin", "F1DDF4"), paint("OrchidPurple", "8E3FB5")
    pink, lip = paint("OrchidPink", "F08FD8"), paint("OrchidLip", "C0267E")
    gold, leaf = paint("Pollen", "FFE066", 0.5), paint("Leaf", "4E8F4A")
    body = Part("Body")
    body.tube([(0, 0, 0.62), (0, 0, 0.85), (0, 0, 1.12)], [0.13, 0.11, 0.09], paint("OrchidStem", "B98AD0"))
    body.ring((0, 0, 0.76), 6, 0.08, 0.4, 0.27, purple, -0.95, 0.2)
    body.ring((0, 0, 0.8), 6, 0.08, 0.28, 0.2, pink, -0.8, 0.2, 0.5)
    face(body, skin, 1.38, 0.27)
    back = (0, -0.1, 1.45)
    for direction, length, width, mat in (((0, -0.2, 1), 0.52, 0.34, purple), ((-0.95, -0.15, 0.35), 0.5, 0.4, pink),
                                          ((0.95, -0.15, 0.35), 0.5, 0.4, pink), ((-0.55, -0.2, -0.6), 0.4, 0.22, purple),
                                          ((0.55, -0.2, -0.6), 0.4, 0.22, purple)):
        body.petal(back, direction, length, width, mat, 0.18, face=(0, 1, 0))
    body.petal((0, 0.16, 1.58), (0, 0.5, 0.45), 0.17, 0.13, lip, 0.5)
    for side in (-1, 1):
        body.tube([(side * 0.07, 0.08, 1.6), (side * 0.13, 0.17, 1.74), (side * 0.18, 0.2, 1.76)], [0.01, 0.008, 0.007], leaf, 5)
        body.ball((side * 0.18, 0.2, 1.76), (0.028, 0.028, 0.028), gold)
    body.build()
    limbs(leaf, skin, paint("OrchidStem", "B98AD0"), hip=0.075, shoulder=0.1, thick=0.045)
    wings("Small", "E6BCFF", 1.05)


def swift():
    """Ipe, the golden trumpet tree: slim and bark brown, with trumpet flowers streaming back."""
    bark, skin = paint("IpeBark", "7A5233"), paint("IpeSkin", "F6D9A8")
    yellow, light = paint("IpeYellow", "F7BE12"), paint("IpeLight", "FFE15C")
    throat, leaf = paint("IpeThroat", "D9731A"), paint("Leaf", "4E8F4A")
    body = Part("Body")
    body.tube([(0, 0, 0.56), (0, 0, 0.85), (0, 0, 1.12)], [0.12, 0.095, 0.1], bark)
    body.ring((0, 0, 0.8), 8, 0.07, 0.38, 0.2, yellow, -1.0, 0.35)
    body.ring((0, 0, 0.84), 8, 0.07, 0.24, 0.15, light, -0.75, 0.3, 0.5)
    face(body, skin, 1.37, 0.26)
    body.ball((0, -0.05, 1.45), (0.285, 0.26, 0.22), bark)
    random.seed(4)
    spots = [(-0.17, 0.08, 1.58), (0.02, 0.11, 1.63), (0.19, 0.06, 1.57), (-0.23, -0.1, 1.52), (0.0, -0.1, 1.67),
             (0.23, -0.1, 1.5), (-0.14, -0.26, 1.48), (0.13, -0.27, 1.46), (0.0, -0.3, 1.32)]
    for i, spot in enumerate(spots):
        start = Vector(spot)
        direction = Vector((start.x * 1.2, -0.7, 0.35 - i * 0.05)).normalized()
        mouth = start + direction * 0.2
        body.tube([start, start + direction * 0.11, mouth], [0.03, 0.06, 0.115], yellow if i % 3 else light)
        side = direction.orthogonal().normalized()
        for k in range(5):
            lobe = Matrix.Rotation(math.tau * k / 5, 3, direction) @ side
            body.petal(mouth + lobe * 0.08, lobe + direction * 0.5, 0.11, 0.11, light, 0.2, face=direction)
        body.ball(mouth - direction * 0.02, (0.03, 0.03, 0.03), throat, sides=8, rings=6)
    body.petal((0.1, -0.2, 1.55), (0.3, -1, 0.5), 0.3, 0.16, leaf, 0.2)
    body.petal((-0.12, -0.2, 1.5), (-0.4, -1, 0.2), 0.26, 0.14, leaf, 0.2)
    body.build()
    limbs(bark, skin, bark, hip=0.08, shoulder=0.11, thick=0.048)
    wings("Swift", "FFF0A0", 1.0)


def lantern():
    """Irupe, the Victoria water lily: pale and glowing, a lily pad hem and a layered bloom."""
    skin = paint("LilySkin", "F7EFEF", 0.03)
    white, pink = paint("LilyWhite", "F4EFFA", 0.08), paint("LilyPink", "F79BC0", 0.2)
    deep, pad = paint("LilyDeep", "E0558F", 0.2), paint("LilyPad", "3E7F52")
    gold, stem = paint("Pollen", "FFD36B", 1.5), paint("LilyStem", "BFE3CC")
    body = Part("Body")
    body.tube([(0, 0, 0.62), (0, 0, 0.88), (0, 0, 1.12)], [0.15, 0.11, 0.095], stem)
    body.ring((0, 0, 0.84), 9, 0.08, 0.34, 0.21, white, -0.95, 0.2)
    body.ring((0, 0, 0.9), 9, 0.07, 0.2, 0.14, pink, -0.7, 0.25, 0.5)
    body.ring((0, 0, 0.55), 16, 0.12, 0.38, 0.19, pad, -0.12, 0.28)
    face(body, skin, 1.37, 0.26)
    body.ring((0, -0.04, 1.52), 12, 0.15, 0.32, 0.17, white, 0.15, 0.45)
    body.ring((0, -0.04, 1.57), 11, 0.1, 0.3, 0.15, white, 0.65, 0.3, 0.5)
    body.ring((0, -0.04, 1.61), 9, 0.06, 0.25, 0.13, pink, 0.95, 0.2)
    body.ring((0, -0.04, 1.64), 7, 0.03, 0.18, 0.1, deep, 1.2, 0.1, 0.5)
    body.ball((0, -0.04, 1.69), (0.075, 0.075, 0.075), gold)
    body.ball((0, 0.12, 0.98), (0.04, 0.025, 0.04), gold, sides=10, rings=6)
    body.build()
    limbs(pad, skin, stem, hip=0.085, shoulder=0.11, thick=0.05)
    wings("Lantern", "C8FFF0", 1.0)


if __name__ == "__main__":
    for build in (lantern,):  # Heavy, Small and Swift are built by make_jaru.py, make_sumare.py and make_ipe.py
        bpy.ops.wm.read_factory_settings(use_empty=True)
        build()
        bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, f"fairy_{build.__name__}.glb"), export_format="GLB")
        print("built", build.__name__)
