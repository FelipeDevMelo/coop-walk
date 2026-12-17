"""Shared building blocks for the cel-shaded characters (Blender, run inside blender --python).

Part collects surfaces (rings of points joined into quads) into one mesh, with materials and optional
per-vertex colors, which the toon shader multiplies with the material color. Bodies are usually built
from overlapping volumes and fused with fuse() (voxel remesh + smoothing).
"""
import math

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

UP = Vector((0, 0, 1))
WHITE = Vector((1, 1, 1))


def lin(h):
    """Hex sRGB color to linear RGB."""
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


class Part:
    def __init__(self, name):
        self.name = name
        self.verts, self.cols, self.faces, self.mats, self.slots = [], [], [], [], []

    def _slot(self, mat):
        if mat not in self.slots:
            self.slots.append(mat)
        return self.slots.index(mat)

    def grid(self, rows, mat, cap=True, colors=None):
        """Joins rings of equal length; colors: one color, or rows of colors like rows."""
        m = self._slot(mat)
        start, n = len(self.verts), len(rows[0])
        for i, row in enumerate(rows):
            self.verts += [Vector(v) for v in row]
            if colors is None:
                self.cols += [WHITE] * n
            elif isinstance(colors, Vector):
                self.cols += [colors] * n
            else:
                self.cols += [Vector(c) for c in colors[i]]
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
                self.cols.append(sum((self.cols[base + s] for s in range(n)), Vector()) / n)
                for s in range(n):
                    f = (base + s, base + (s + 1) % n, ci)
                    self.faces.append(f[::-1] if flip else f)
                    self.mats.append(m)

    def blob(self, c, r, mat, turn=None, sides=24, rings=14, shape=None, color=None):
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
        self.grid(rows, mat, colors=color)

    def tube(self, pts, radii, mat, sides=12, cap=True, colors=None):
        """colors: None, one color, or one color per point."""
        pts = [Vector(p) for p in pts]
        rows, side = [], None
        for i, p in enumerate(pts):
            ahead = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            side = ahead.orthogonal() if side is None else side - ahead * side.dot(ahead)
            side.normalize()
            other = ahead.cross(side)
            rows.append([p + (side * math.cos(math.tau * s / sides) + other * math.sin(math.tau * s / sides)) * radii[i] for s in range(sides)])
        if isinstance(colors, list):
            colors = [[c] * sides for c in colors]
        self.grid(rows, mat, cap, colors)

    def lathe(self, profile, mat, center=(0, 0, 0), turn=None, sides=32, squash=1.0, color=None):
        """profile: (height, radius) pairs along the local Z axis."""
        turn = turn or Matrix.Identity(3)
        rows = []
        for z, r in profile:
            rows.append([Vector(center) + turn @ Vector((math.cos(math.tau * s / sides) * r, math.sin(math.tau * s / sides) * r * squash, z))
                         for s in range(sides)])
        self.grid(rows, mat, colors=color)

    def petal(self, base, direction, length, width, mat, curl=0.2, face=None, thick=0.01, steps=9,
              ruffle=0.0, waves=5, tint=None, cols=None):
        """A closed, slightly thick petal. ruffle: height of a wavy edge; tint(t, k) -> color, with
        t along the petal (0 base, 1 tip) and k across it (-1..1)."""
        base, ahead = Vector(base), Vector(direction).normalized()
        face = Vector(face) if face else (UP if abs(ahead.z) < 0.9 else Vector((0, 1, 0)))
        face = (face - ahead * face.dot(ahead)).normalized()
        side = ahead.cross(face)
        cols = cols or [-1, -0.75, -0.45, -0.15, 0.15, 0.45, 0.75, 1]
        rows, colors = [], []
        for i in range(steps):
            t = i / (steps - 1)
            spread = math.sin(math.pi * min(0.985, t * 0.9 + 0.06)) ** 0.8 * width / 2
            mid = base + ahead * length * t + face * curl * length * t * t
            body = thick * math.sin(math.pi * min(0.97, t * 0.9 + 0.05))

            def wave(k):
                return ruffle * math.sin(k * math.pi * waves + t * 9) * (abs(k) ** 2) * t if ruffle else 0.0
            top = [mid + side * spread * k + face * ((k * k) * spread * 0.35 + body / 2 + wave(k)) for k in cols]
            bot = [mid + side * spread * k + face * ((k * k) * spread * 0.35 - body / 2 + wave(k)) for k in cols]
            rows.append(top + bot[::-1])
            if tint:
                row = [tint(t, k) for k in cols]
                colors.append(row + row[::-1])
        self.grid(rows, mat, colors=colors if tint else None)

    def superblob(self, c, r, mat, e=0.35, sides=40, rings=24, color=None):
        """A rounded box (superellipsoid)."""
        def sp(x, k):
            return math.copysign(abs(x) ** k, x)
        rows = []
        for i in range(1, rings):
            lat = -math.pi / 2 + math.pi * i / rings
            rows.append([Vector(c) + Vector((r[0] * sp(math.cos(lat), e) * sp(math.cos(math.tau * j / sides), e),
                                             r[1] * sp(math.cos(lat), e) * sp(math.sin(math.tau * j / sides), e),
                                             r[2] * sp(math.sin(lat), e))) for j in range(sides)])
        self.grid(rows, mat, colors=color)

    def build(self, smooth=True):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        for mat in self.slots:
            mesh.materials.append(mat)
        for poly, slot in zip(mesh.polygons, self.mats):
            poly.material_index = slot
            poly.use_smooth = smooth
        if any(c != WHITE for c in self.cols):
            attr = mesh.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT')
            for i, c in enumerate(self.cols):
                attr.data[i].color = (*c, 1.0)
            mesh.color_attributes.active_color = attr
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


def fuse(obj, voxel=0.0095, smooth=12, factor=0.7):
    """Fuses overlapping volumes into one surface, so limbs grow out of the body."""
    apply_modifier(obj, 'REMESH', mode='VOXEL', voxel_size=voxel, adaptivity=0.0)
    apply_modifier(obj, 'SMOOTH', factor=factor, iterations=smooth)


class Surface:
    """Ray casts onto a built object, to place details on its surface."""

    def __init__(self, obj):
        self.bvh = BVHTree.FromObject(obj, bpy.context.evaluated_depsgraph_get())

    def hit(self, origin, toward):
        origin = Vector(origin)
        h = self.bvh.ray_cast(origin, (Vector(toward) - origin).normalized())
        return (h[0], h[1]) if h[0] else (None, None)


def paint_vertices(obj, color_at):
    """Paints a fused body: color_at(position, normal) -> linear color, per vertex."""
    mesh = obj.data
    attr = mesh.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT')
    for v in mesh.vertices:
        attr.data[v.index].color = (*color_at(v.co, v.normal), 1.0)
    mesh.color_attributes.active_color = attr
