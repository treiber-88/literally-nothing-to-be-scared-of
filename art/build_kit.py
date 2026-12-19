"""Builds every 3D model in the game and exports them as one GLB kit.

Run headless:
    blender --background --python art/build_kit.py
Output: game/assets/kit.glb  (each root object is one kit piece, looked up by name in Godot)

Conventions (Blender space): X = width, Z = up, Y = depth. 1 unit = 1 metre.
A map cell is 3 x 3 x 3 m. Wall-like pieces run along X and are centred on the origin at floor level.
"""
import math
import os
import random

import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
GEN = os.path.join(HERE, "generated")
OUT = os.path.join(HERE, "..", "game", "assets", "kit.glb")

bpy.ops.wm.read_factory_settings(use_empty=True)
rnd = random.Random(1234)


# ------------------------------------------------------------------ materials
MATS = {}


def tex_mat(name, col, nrm=None, orm=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def img(file, color):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(GEN, file), check_existing=True)
        if not color:
            n.image.colorspace_settings.name = "Non-Color"
        return n

    nt.links.new(img(col, True).outputs["Color"], bsdf.inputs["Base Color"])
    if nrm:
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(img(nrm, False).outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if orm:
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(img(orm, False).outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
        nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])
    else:
        bsdf.inputs["Roughness"].default_value = 0.85
    MATS[name] = m


def flat_mat(name, color, metallic=0.0, rough=0.5, emission=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = rough
    if emission:
        bsdf.inputs["Emission Color"].default_value = (*emission[0], 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission[1]
    MATS[name] = m


for v in "abcde":
    tex_mat(f"wall_{v}", f"wall_{v}_col.jpg", f"wall_{v}_nrm.jpg", f"wall_{v}_orm.jpg")
for n in ("floor", "ceiling", "door", "bars", "steel", "locker", "plate", "mattress", "grip", "can"):
    tex_mat(n, f"{n}_col.jpg", f"{n}_nrm.jpg", f"{n}_orm.jpg")
BOOK_TAGS = ["liar", "door", "catalogue", "zeno", "visitors", "kennel", "minutes", "stairs", "ship", "round"]
for b in BOOK_TAGS:
    tex_mat(f"cover_{b}", f"book_{b}_col.jpg", "book_nrm.jpg", "book_orm.jpg")
tex_mat("pages", "pages_col.jpg")
tex_mat("ammobox", "ammobox_col.jpg")
tex_mat("paper", "paper_col.jpg")
tex_mat("spider", "spider_col.jpg", "spider_nrm.jpg", "spider_orm.jpg")
flat_mat("sleeve", (0.018, 0.020, 0.018), 0.0, 0.95)
tex_mat("jumpsuit", "jumpsuit_col.jpg", "jumpsuit_nrm.jpg", "jumpsuit_orm.jpg")
tex_mat("skin", "skin_col.jpg", "skin_nrm.jpg", "skin_orm.jpg")
tex_mat("knit", "knit_col.jpg", "knit_nrm.jpg", "knit_orm.jpg")
tex_mat("glove", "glove_col.jpg", "glove_nrm.jpg", "glove_orm.jpg")
flat_mat("eye", (0.002, 0.002, 0.002), 0.0, 0.08)
flat_mat("gunmetal", (0.035, 0.035, 0.04), 1.0, 0.36)
flat_mat("brass", (0.70, 0.50, 0.18), 1.0, 0.32)
flat_mat("copper", (0.62, 0.30, 0.16), 1.0, 0.36)
flat_mat("black", (0.004, 0.004, 0.004), 0.0, 0.9)
flat_mat("sclera", (0.42, 0.38, 0.34), 0.0, 0.25)
flat_mat("tube", (0.9, 0.95, 0.9), 0.0, 0.3, emission=((0.85, 1.0, 0.86), 4.0))


# ------------------------------------------------------------------ mesh builder
def R(x=0.0, y=0.0, z=0.0):
    return Euler((math.radians(x), math.radians(y), math.radians(z))).to_matrix()


class MB:
    def __init__(self):
        self.v, self.f, self.m, self.mats = [], [], [], []

    def mi(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def box(self, size, loc, mat, rot=None):
        sx, sy, sz = (s / 2 for s in size)
        rot = rot or Matrix.Identity(3)
        loc = Vector(loc)
        b = len(self.v)
        for x, y, z in ((-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1), (-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)):
            self.v.append(loc + rot @ Vector((x * sx, y * sy, z * sz)))
        for q in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            self.f.append([b + i for i in q])
            self.m.append(self.mi(mat))

    def cyl(self, r, h, loc, mat, axis="z", n=12, r2=None, rot=None, caps=True):
        """Cylinder/frustum of height h centred on loc, running along `axis`."""
        r2 = r if r2 is None else r2
        base = {"z": Matrix.Identity(3), "x": R(0, 90, 0), "y": R(-90, 0, 0)}[axis]
        rot = (rot or Matrix.Identity(3)) @ base
        loc = Vector(loc)
        b = len(self.v)
        for i in range(n):
            a = 2 * math.pi * i / n
            self.v.append(loc + rot @ Vector((r * math.cos(a), r * math.sin(a), -h / 2)))
        for i in range(n):
            a = 2 * math.pi * i / n
            self.v.append(loc + rot @ Vector((r2 * math.cos(a), r2 * math.sin(a), h / 2)))
        k = self.mi(mat)
        for i in range(n):
            j = (i + 1) % n
            self.f.append([b + i, b + j, b + n + j, b + n + i])
            self.m.append(k)
        if caps:
            self.f.append([b + i for i in reversed(range(n))])
            self.m.append(k)
            self.f.append([b + n + i for i in range(n)])
            self.m.append(k)

    def seg(self, p0, p1, r0, r1, mat, n=8):
        """Tapered limb from p0 to p1 (both in the XZ plane or anywhere)."""
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
        self.cyl(r0, d.length, (p0 + p1) / 2, mat, axis="z", n=n, r2=r1, rot=rot)

    def ball(self, radii, loc, mat, n=14, rings=9):
        """Ellipsoid."""
        rx, ry, rz = radii
        loc = Vector(loc)
        b = len(self.v)
        k = self.mi(mat)
        for j in range(1, rings):
            ph = math.pi * j / rings
            for i in range(n):
                a = 2 * math.pi * i / n
                self.v.append(loc + Vector((rx * math.cos(ph), ry * math.sin(ph) * math.cos(a), rz * math.sin(ph) * math.sin(a))))
        top = len(self.v)
        self.v.append(loc + Vector((rx, 0, 0)))
        self.v.append(loc + Vector((-rx, 0, 0)))
        for j in range(rings - 2):
            for i in range(n):
                i2 = (i + 1) % n
                self.f.append([b + j * n + i, b + j * n + i2, b + (j + 1) * n + i2, b + (j + 1) * n + i])
                self.m.append(k)
        for i in range(n):
            i2 = (i + 1) % n
            self.f.append([top, b + i2, b + i])
            self.m.append(k)
            self.f.append([top + 1, b + (rings - 2) * n + i, b + (rings - 2) * n + i2])
            self.m.append(k)

    def loft(self, rings, mat):
        """Skin a row of closed rings (equal vertex counts) and cap both ends."""
        k = self.mi(mat)
        n = len(rings[0])
        b = len(self.v)
        for ring in rings:
            self.v.extend(Vector(p) for p in ring)
        for j in range(len(rings) - 1):
            for i in range(n):
                i2 = (i + 1) % n
                self.f.append([b + j * n + i, b + j * n + i2, b + (j + 1) * n + i2, b + (j + 1) * n + i])
                self.m.append(k)
        self.f.append([b + i for i in reversed(range(n))])
        self.m.append(k)
        self.f.append([b + (len(rings) - 1) * n + i for i in range(n)])
        self.m.append(k)

    def quad(self, pts, mat):
        b = len(self.v)
        self.v.extend(Vector(p) for p in pts)
        self.f.append([b, b + 1, b + 2, b + 3])
        self.m.append(self.mi(mat))


def uv_box(scale):
    def f(co, n):
        ax = max(range(3), key=lambda i: abs(n[i]))
        if ax == 0:
            return (co.y * scale, co.z * scale)
        if ax == 1:
            return (co.x * scale, co.z * scale)
        return (co.x * scale, co.y * scale)
    return f


def uv_wall(u_offset=0.5):
    """True-scale wall mapping: the 3 m x 3 m wall texture, readable from both sides."""
    def f(co, n):
        if abs(n.x) > abs(n.y):
            u = u_offset + (co.y / 3.0) * (1 if n.x > 0 else -1)
        else:
            u = u_offset + (co.x / 3.0) * (-1 if n.y > 0 else 1)
        return (u, co.z / 3.0)
    return f


def uv_cyl(height, z0=0.0):
    def f(co, n):
        return ((math.atan2(co.y, co.x) / (2 * math.pi)) % 1.0, (co.z - z0) / height)
    return f


def uv_tube(reps, vscale, v0=0.0):
    """Wrap a texture round a limb that stands on the Z axis: `reps` repeats round it, true scale up it."""
    def f(co, n):
        return ((math.atan2(co.y, co.x) / (2 * math.pi)) % 1.0 * reps, (co.z - v0) * vscale)
    f.wrap = reps
    return f


def finish(name, mb, uv=None, bevel=0.0, smooth=35.0, default_scale=1.0, fix_normals=False):
    """Turn a builder into a real object: bevel, shade, UV-map, assign materials."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in mb.v], [], mb.f)
    for mname in mb.mats:
        mesh.materials.append(MATS[mname])
    mesh.polygons.foreach_set("material_index", mb.m)
    mesh.update()
    if fix_normals:
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if bevel > 0:
        mod = obj.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.limit_method = "ANGLE"
        mod.angle_limit = math.radians(40)
        dg = bpy.context.evaluated_depsgraph_get()
        new = bpy.data.meshes.new_from_object(obj.evaluated_get(dg))
        obj.modifiers.clear()
        obj.data = new
        mesh = new
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.set_sharp_from_angle(angle=math.radians(smooth))
    uv = uv or {}
    layer = mesh.uv_layers.new(name="UVMap")
    default = uv_box(default_scale)
    for poly in mesh.polygons:
        mname = mesh.materials[poly.material_index].name
        fn = uv.get(mname, default)
        ref = None
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            u, v = fn(co, poly.normal)
            wrap = getattr(fn, "wrap", 1.0 if mname == "can" and fn.__closure__ else None)
            if ref is None:
                ref = u
            elif wrap and u - ref > wrap / 2:
                u -= wrap
            elif wrap and ref - u > wrap / 2:
                u += wrap
            layer.data[li].uv = (u, v)
    return obj


# ------------------------------------------------------------------ architecture
def arch():
    mb = MB()
    mb.quad([(-1.5, -1.5, 0), (1.5, -1.5, 0), (1.5, 1.5, 0), (-1.5, 1.5, 0)], "floor")
    finish("floor", mb, default_scale=1 / 1.5)

    mb = MB()
    mb.quad([(-1.5, 1.5, 3), (1.5, 1.5, 3), (1.5, -1.5, 3), (-1.5, -1.5, 3)], "ceiling")
    for s in (-1, 1):
        mb.box((3.0, 0.20, 0.28), (0, s * 1.40, 2.86), "ceiling")
        mb.box((0.20, 2.6, 0.28), (s * 1.40, 0, 2.86), "ceiling")
    finish("ceiling", mb, default_scale=1 / 2.0, bevel=0.012)

    for v in "abcde":
        mb = MB()
        mb.box((3.0, 0.24, 3.0), (0, 0, 1.5), f"wall_{v}")
        finish(f"wall_{v}", mb, uv={f"wall_{v}": uv_wall()})

    # the metre of slab between two levels, where a stairwell cuts through it
    mb = MB()
    mb.box((3.0, 0.24, 1.0), (0, 0, 0.5), "ceiling")
    finish("wall_low", mb, default_scale=1 / 2.0)

    # one straight flight, 4 m down over 6 m, descending toward +X. Origin: centre of the first
    # of its two cells, at the upper floor.
    mb = MB()
    for i in range(19):
        top = -0.2 * (i + 1)
        mb.box((0.30, 2.76, 4.0 + top), (-1.5 + 0.3 * i + 0.15, 0, (top - 4.0) / 2), "floor")
    slope = math.degrees(math.atan2(4.0, 6.0))
    for s in (-1, 1):
        mb.cyl(0.022, 7.0, (1.5, s * 1.30, -2.0 + 0.92), "steel", axis="x", n=10, rot=R(0, slope, 0))
        for k in range(5):
            x = -1.2 + k * 1.35
            z = -(x + 1.5) * 4.0 / 6.0 + 0.92
            mb.box((0.03, 0.09, 0.03), (x, s * 1.345, z), "bars")
    finish("stairs", mb, bevel=0.012, smooth=50, default_scale=1 / 1.5)

    mb = MB()
    mb.box((0.38, 0.38, 3.0), (0, 0, 1.5), "wall_a")
    finish("pillar", mb, uv={"wall_a": uv_wall(0.31)}, bevel=0.018)

    # wall with a doorway, steel frame both sides
    mb = MB()
    mb.box((0.95, 0.24, 3.0), (-1.025, 0, 1.5), "wall_a")
    mb.box((0.95, 0.24, 3.0), (1.025, 0, 1.5), "wall_a")
    mb.box((1.10, 0.24, 0.85), (0, 0, 2.575), "wall_a")
    for s in (-1, 1):
        mb.box((0.05, 0.30, 2.15), (s * 0.525, 0, 1.075), "door")
        for side in (-1, 1):
            mb.box((0.09, 0.016, 2.22), (s * 0.565, side * 0.128, 1.11), "door")
    mb.box((1.10, 0.30, 0.05), (0, 0, 2.125), "door")
    for side in (-1, 1):
        mb.box((1.22, 0.016, 0.09), (0, side * 0.128, 2.175), "door")
    mb.box((1.0, 0.26, 0.012), (0, 0, 0.006), "plate")   # threshold
    finish("doorwall", mb, uv={"wall_a": uv_wall()}, bevel=0.004, default_scale=1.0)

    # door leaf, origin on the hinge line
    mb = MB()
    W, H, T = 1.0, 2.09, 0.05
    mb.box((W, T, H), (W / 2, 0, H / 2 + 0.012), "door")
    for side in (-1, 1):
        y = side * (T / 2 + 0.004)
        for x in (0.035, W - 0.035):
            mb.box((0.07, 0.008, H - 0.02), (x, y, H / 2 + 0.012), "door")
        for z in (0.06, 1.05, H - 0.03):
            mb.box((W - 0.14, 0.008, 0.07), (W / 2, y, z), "door")
        mb.box((W - 0.16, 0.006, 0.28), (W / 2, side * (T / 2 + 0.003), 0.25), "plate")
        # rivets
        for z in (0.06, 1.05, H - 0.03):
            for i in range(7):
                mb.cyl(0.009, 0.006, (0.12 + i * (W - 0.24) / 6, side * (T / 2 + 0.010), z), "door", axis="y", n=8)
        # viewing hatch
        mb.box((0.34, 0.012, 0.16), (W / 2, side * (T / 2 + 0.004), 1.55), "door")
        mb.box((0.26, 0.016, 0.09), (W / 2, side * (T / 2 + 0.004), 1.55), "black")
        for i in range(4):
            mb.cyl(0.006, 0.09, (W / 2 - 0.09 + i * 0.06, side * (T / 2 + 0.012), 1.55), "bars", n=6)
        # handle
        mb.box((0.06, 0.012, 0.20), (W - 0.09, side * (T / 2 + 0.006), 1.02), "steel")
        mb.cyl(0.012, 0.06, (W - 0.09, side * (T / 2 + 0.036), 1.04), "steel", axis="y", n=10)
        mb.cyl(0.011, 0.13, (W - 0.145, side * (T / 2 + 0.06), 1.04), "steel", axis="x", n=10)
    for z in (0.25, 1.05, 1.85):
        mb.cyl(0.016, 0.13, (0.0, -0.034, z), "steel", n=10)
    finish("door", mb, bevel=0.003, default_scale=0.8)

    # cell front: bars with a gate opening in the middle
    mb = MB()
    gate_l, gate_r, gate_h = -0.47, 0.47, 2.06
    x = -1.26
    while x <= 1.27:
        if x < gate_l - 0.04 or x > gate_r + 0.04:
            mb.cyl(0.014, 2.86, (x, 0, 1.47), "bars", n=6)
        else:
            mb.cyl(0.014, 2.93 - gate_h, (x, 0, (2.93 + gate_h) / 2), "bars", n=6)
        x += 0.105
    for z in (0.05, 2.94):
        mb.box((2.64, 0.045, 0.06), (0, 0, z), "bars")
    mb.box((1.04, 0.045, 0.06), (0, 0, gate_h + 0.03), "bars")
    for s in (-1, 1):
        mb.box((0.05, 0.05, 2.98), (s * 0.495, 0, 1.49), "bars")
        mb.box((0.84, 0.04, 0.05), (s * 0.915, 0, 1.08), "bars")
    finish("bars", mb, smooth=80, default_scale=2.0)

    mb = MB()   # the gate, origin on its hinge
    GW = 0.90
    for i in range(8):
        mb.cyl(0.014, 1.96, (0.06 + i * (GW - 0.12) / 7, 0, 1.03), "bars", n=6)
    for z in (0.07, 1.05, 1.99):
        mb.box((GW, 0.04, 0.05), (GW / 2, 0, z), "bars")
    for x in (0.02, GW - 0.02):
        mb.box((0.04, 0.045, 1.97), (x, 0, 1.03), "bars")
    mb.box((0.13, 0.06, 0.20), (GW - 0.085, 0, 1.05), "steel")
    mb.cyl(0.012, 0.07, (GW - 0.085, 0, 1.02), "black", axis="y", n=8)
    finish("bars_gate", mb, smooth=80, default_scale=2.0)

    # conduit run along a wall (mounted on the -Y face), continuous from cell to cell
    mb = MB()
    mb.cyl(0.032, 3.0, (0, -0.17, 2.42), "steel", axis="x", n=10, caps=False)
    mb.cyl(0.018, 3.0, (0, -0.15, 2.30), "bars", axis="x", n=8, caps=False)
    for x in (-0.9, 0.9):
        mb.box((0.04, 0.07, 0.22), (x, -0.155, 2.37), "bars")
    mb.cyl(0.042, 0.07, (0.35, -0.17, 2.42), "bars", axis="x", n=10)
    finish("conduit", mb, smooth=60, default_scale=1.5)

    # fluorescent batten, origin at the ceiling
    mb = MB()
    mb.box((1.26, 0.17, 0.05), (0, 0, -0.025), "locker")
    for s in (-1, 1):
        mb.box((0.03, 0.17, 0.085), (s * 0.615, 0, -0.045), "locker")
        mb.cyl(0.016, 1.19, (0, s * 0.042, -0.075), "tube", axis="x", n=10)
    finish("lamp", mb, smooth=60, default_scale=2.0)


# ------------------------------------------------------------------ furniture / dressing
def props():
    mb = MB()   # bunk: steel shelf bed bolted to the wall, with a rotten mattress
    mb.box((1.95, 0.78, 0.03), (0, 0, 0.42), "steel")
    for s in (-1, 1):
        mb.box((1.95, 0.03, 0.07), (0, s * 0.39, 0.40), "steel")
        for e in (-1, 1):
            mb.box((0.04, 0.04, 0.42), (e * 0.93, s * 0.36, 0.21), "steel")
    mb.box((1.86, 0.70, 0.085), (0.0, 0.0, 0.48), "mattress", rot=R(0, 0.6, 1.5))
    mb.box((0.42, 0.56, 0.07), (-0.66, 0.02, 0.555), "mattress", rot=R(2, -2, 6))
    finish("bunk", mb, bevel=0.012, default_scale=1.2)

    mb = MB()   # steel toilet / sink combination
    mb.box((0.46, 0.22, 0.95), (0, 0.11, 0.475), "steel")
    mb.box((0.38, 0.30, 0.36), (0, 0.36, 0.18), "steel")
    mb.cyl(0.20, 0.07, (0, 0.44, 0.395), "steel", n=16, r2=0.21)
    mb.cyl(0.155, 0.01, (0, 0.44, 0.432), "black", n=16)
    mb.cyl(0.11, 0.012, (0, 0.13, 0.953), "black", n=14)
    mb.cyl(0.015, 0.03, (0.16, 0.2, 0.80), "bars", axis="y", n=8)
    mb.cyl(0.012, 0.05, (0, 0.05, 0.98), "bars", n=8)
    finish("toilet", mb, bevel=0.008, default_scale=1.2)

    mb = MB()   # desk
    mb.box((1.40, 0.70, 0.035), (0, 0, 0.745), "locker")
    for s in (-1, 1):
        mb.box((0.03, 0.66, 0.73), (s * 0.67, 0, 0.365), "locker")
    mb.box((1.32, 0.02, 0.45), (0, 0.31, 0.49), "locker")
    mb.box((0.40, 0.62, 0.52), (0.45, 0, 0.465), "locker")
    for i in range(3):
        mb.box((0.36, 0.012, 0.15), (0.45, -0.316, 0.30 + i * 0.165), "locker")
        mb.box((0.12, 0.02, 0.018), (0.45, -0.33, 0.30 + i * 0.165), "steel")
    finish("desk", mb, bevel=0.005, default_scale=1.0)

    def locker(name, door_angle):
        mb = MB()
        w, d, h, t = 0.45, 0.50, 1.85, 0.015
        mb.box((w, t, h), (0, d / 2 - t / 2, h / 2), "locker")
        for s in (-1, 1):
            mb.box((t, d, h), (s * (w / 2 - t / 2), 0, h / 2), "locker")
        mb.box((w, d, t), (0, 0, h - t / 2), "locker")
        mb.box((w, d, 0.08), (0, 0, 0.04), "locker")
        mb.box((w - 2 * t, d - t, t), (0, 0, 1.45), "locker")
        mb.box((w - 0.03, d - 0.04, 0.005), (0, 0.01, 0.75), "black", rot=R(0, 0, 0))
        hinge = Vector((-w / 2, -d / 2, 0))
        rot = R(0, 0, -door_angle)

        def dbox(size, loc, mat):
            mb.box(size, hinge + rot @ Vector(loc), mat, rot=rot)

        dbox((w, 0.014, h - 0.09), (w / 2, -0.007, h / 2 + 0.04), "locker")
        for i in range(4):
            dbox((0.22, 0.004, 0.012), (w / 2, -0.016, 1.55 + i * 0.035), "black")
        dbox((0.02, 0.02, 0.10), (w - 0.05, -0.024, 1.0), "steel")
        finish(name, mb, bevel=0.003, default_scale=1.0)

    locker("locker", 0)
    locker("locker_open", 72)

    mb = MB()   # drum
    mb.cyl(0.29, 0.88, (0, 0, 0.44), "bars", n=18)
    for z in (0.015, 0.30, 0.58, 0.865):
        mb.cyl(0.302, 0.03, (0, 0, z), "bars", n=18)
    mb.cyl(0.03, 0.02, (0.17, 0, 0.885), "steel", n=10)
    finish("barrel", mb, bevel=0.004, smooth=50, default_scale=1.0)

    def shelf(name, books):
        mb = MB()
        w, d, h = 1.2, 0.40, 1.9
        for sx in (-1, 1):
            for sy in (-1, 1):
                mb.box((0.035, 0.035, h), (sx * (w / 2 - 0.02), sy * (d / 2 - 0.02), h / 2), "bars")
        levels = [0.12, 0.55, 0.98, 1.41, 1.84]
        for z in levels:
            mb.box((w, d, 0.025), (0, 0, z), "locker")
        if books:
            r = random.Random(77)
            cov = [f"cover_{b}" for b in BOOK_TAGS] + ["grip", "grip", "grip"]
            for z in levels[:-1]:
                x = -w / 2 + 0.06
                while x < w / 2 - 0.08:
                    if r.random() < 0.22:
                        x += r.uniform(0.04, 0.2)
                        continue
                    t = r.uniform(0.022, 0.055)
                    bh = r.uniform(0.19, 0.30)
                    lean = r.choice([0, 0, 0, 0, r.uniform(-12, 12)])
                    mb.box((t, r.uniform(0.15, 0.2), bh), (x + t / 2, 0.02, z + 0.0125 + bh / 2 + abs(lean) * 0.0006), r.choice(cov), rot=R(0, lean, 0))
                    x += t + 0.003 + abs(lean) * 0.003
        finish(name, mb, bevel=0.003, default_scale=2.5)

    shelf("shelf", False)
    shelf("bookshelf", True)


    mb = MB()   # steel table
    mb.box((1.30, 0.75, 0.03), (0, 0, 0.745), "steel")
    mb.box((1.22, 0.67, 0.06), (0, 0, 0.70), "locker")
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.box((0.045, 0.045, 0.70), (sx * 0.58, sy * 0.31, 0.35), "locker")
        mb.box((0.03, 0.60, 0.03), (sx * 0.58, 0, 0.16), "locker")
    finish("table", mb, bevel=0.005, default_scale=1.0)

    mb = MB()   # steel chair, pushed back a little crooked
    mb.box((0.40, 0.40, 0.025), (0, 0, 0.45), "locker")
    mb.box((0.40, 0.025, 0.34), (0, 0.19, 0.78), "locker", rot=R(-6, 0, 0))
    for sx in (-1, 1):
        mb.cyl(0.013, 0.45, (sx * 0.18, -0.18, 0.225), "steel", n=8)
        mb.cyl(0.013, 0.98, (sx * 0.18, 0.19, 0.49), "steel", n=8, rot=R(-4, 0, 0))
        mb.cyl(0.010, 0.36, (sx * 0.18, 0, 0.14), "steel", axis="y", n=8)
    finish("chair", mb, bevel=0.004, smooth=50, default_scale=1.5)

    mb = MB()   # gurney
    mb.box((1.90, 0.62, 0.03), (0, 0, 0.80), "steel")
    mb.box((1.80, 0.56, 0.06), (0, 0, 0.845), "mattress", rot=R(0, 0.4, 0))
    for sx in (-1, 1):
        mb.cyl(0.014, 0.62, (sx * 0.95, 0, 0.90), "steel", axis="y", n=8)
        for sy in (-1, 1):
            mb.cyl(0.016, 0.72, (sx * 0.80, sy * 0.27, 0.44), "steel", n=8)
            mb.cyl(0.014, 0.12, (sx * 0.95, sy * 0.30, 0.85), "steel", n=8)
            mb.cyl(0.05, 0.03, (sx * 0.80, sy * 0.27, 0.05), "black", axis="y", n=12)
        mb.cyl(0.012, 0.54, (sx * 0.80, 0, 0.25), "steel", axis="y", n=8)
    for sy in (-1, 1):
        mb.cyl(0.012, 1.60, (0, sy * 0.27, 0.25), "steel", axis="x", n=8)
    mb.box((0.50, 0.03, 0.10), (0.2, 0.0, 0.89), "grip")     # a restraint strap, buckled over nothing
    mb.box((0.03, 0.64, 0.012), (0.2, 0.0, 0.885), "grip")
    finish("gurney", mb, bevel=0.004, smooth=50, default_scale=1.2)

    mb = MB()   # kennel cage, door hanging open
    w, d, h = 1.10, 0.75, 0.85
    for z in (0.02, h):
        for sy in (-1, 1):
            mb.box((w, 0.03, 0.03), (0, sy * d / 2, z), "bars")
        for sx in (-1, 1):
            mb.box((0.03, d, 0.03), (sx * w / 2, 0, z), "bars")
    mb.box((w, d, 0.012), (0, 0, 0.012), "plate")
    n = 11
    for i in range(n + 1):
        x = -w / 2 + i * w / n
        mb.cyl(0.007, h, (x, d / 2, h / 2), "bars", n=6)
        mb.cyl(0.007, d, (x, 0, h), "bars", axis="y", n=6)
    for i in range(8):
        y = -d / 2 + i * d / 7
        for sx in (-1, 1):
            mb.cyl(0.007, h, (sx * w / 2, y, h / 2), "bars", n=6)
    hinge = Vector((-w / 2, -d / 2, 0))
    rot = R(0, 0, -105)
    for i in range(n + 1):
        if 3 <= i <= 6:
            mb.cyl(0.007, h, hinge + rot @ Vector((i * w / n, 0, h / 2)), "bars", n=6)   # the door, bent open
        else:
            mb.cyl(0.007, h, (-w / 2 + i * w / n, -d / 2, h / 2), "bars", n=6)
    mb.box((0.34, 0.24, 0.05), (0.25, 0.1, 0.045), "steel")     # bowl
    mb.box((0.28, 0.18, 0.012), (0.25, 0.1, 0.071), "black")
    finish("cage", mb, smooth=70, default_scale=2.0)

    mb = MB()   # boiler: a riveted tank on two saddles
    mb.cyl(0.55, 1.90, (0, 0, 0.80), "bars", axis="x", n=24)
    for x in (-0.94, -0.32, 0.32, 0.94):
        mb.cyl(0.565, 0.05, (x, 0, 0.80), "bars", axis="x", n=24)
    for x in (-0.6, 0.6):
        mb.box((0.16, 0.90, 0.36), (x, 0, 0.18), "ceiling")
    mb.cyl(0.19, 0.03, (0.965, 0, 0.72), "door", axis="x", n=16)      # fire door
    mb.box((0.02, 0.05, 0.16), (0.985, 0.14, 0.72), "steel")
    mb.cyl(0.07, 1.75, (-0.45, 0.1, 2.12), "steel", n=12)             # flue
    mb.cyl(0.035, 1.2, (0.35, -0.1, 1.9), "steel", n=10)
    mb.cyl(0.035, 0.9, (0.35, 0.33, 2.5), "steel", axis="y", n=10)
    mb.cyl(0.06, 0.03, (0.35, -0.1, 1.38), "plate", n=12)
    mb.cyl(0.065, 0.025, (0.0, -0.56, 1.0), "plate", axis="y", n=14)  # pressure gauge
    mb.cyl(0.055, 0.03, (0.0, -0.565, 1.0), "paper", axis="y", n=14)
    finish("boiler", mb, bevel=0.004, smooth=50, default_scale=1.0)

    mb = MB()   # pipe run with a valve, standing against a wall (wall on +Y)
    for i, (x, r) in enumerate(((-0.42, 0.05), (-0.22, 0.035), (0.05, 0.065), (0.34, 0.04))):
        mb.cyl(r, 3.0, (x, 0.08, 1.5), "steel" if i % 2 else "bars", n=12, caps=False)
        for z in (0.5, 1.7, 2.6):
            mb.box((r * 2 + 0.05, 0.14, 0.035), (x, 0.11, z + i * 0.07), "bars")
    mb.cyl(0.04, 0.20, (0.05, -0.06, 1.15), "steel", axis="y", n=10)
    mb.cyl(0.13, 0.022, (0.05, -0.17, 1.15), "door", axis="y", n=16)   # valve wheel
    mb.cyl(0.085, 0.03, (0.05, -0.17, 1.15), "black", axis="y", n=16)
    for a in (0, 60, 120):
        mb.box((0.25, 0.02, 0.022), (0.05, -0.172, 1.15), "door", rot=R(0, a, 0))
    finish("pipes", mb, smooth=60, default_scale=1.0)

    mb = MB()   # broken concrete
    r = random.Random(5)
    for i in range(11):
        s = r.uniform(0.08, 0.34)
        mb.box((s, s * r.uniform(0.5, 1.2), s * r.uniform(0.25, 0.6)),
               (r.gauss(0, 0.33), r.gauss(0, 0.33), s * 0.16),
               "ceiling", rot=R(r.uniform(-25, 25), r.uniform(-25, 25), r.uniform(0, 360)))
    finish("rubble", mb, bevel=0.012, default_scale=1.0)

    mb = MB()   # loose pages on the floor
    r = random.Random(6)
    for i in range(6):
        rot = R(0, 0, r.uniform(0, 360))
        c = Vector((r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), 0.004 + i * 0.002))
        pts = [c + rot @ Vector(p) for p in ((-0.105, -0.148, 0), (0.105, -0.148, 0), (0.105, 0.148, 0), (-0.105, 0.148, 0))]
        mb.quad(pts, "paper")
    obj = finish("papers", mb)
    # per-sheet UVs 0..1
    uvl = obj.data.uv_layers[0]
    for poly in obj.data.polygons:
        for li, uv in zip(poly.loop_indices, ((0, 0), (1, 0), (1, 1), (0, 1))):
            uvl.data[li].uv = uv

    mb = MB()   # spent casings
    r = random.Random(8)
    for i in range(11):
        mb.cyl(0.0052, 0.019, (r.gauss(0, 0.22), r.gauss(0, 0.22), 0.0052), "brass", axis="x", n=8, rot=R(0, 0, r.uniform(0, 360)))
    finish("casings", mb, smooth=60)


# ------------------------------------------------------------------ things to pick up
def cartridge(mb, loc, rot):
    loc = Vector(loc)
    mb.cyl(0.0050, 0.019, loc, "brass", axis="x", n=10, rot=rot)
    mb.cyl(0.0054, 0.0012, loc + rot @ Vector((-0.0089, 0, 0)), "brass", axis="x", n=10, rot=rot)
    mb.cyl(0.0045, 0.006, loc + rot @ Vector((0.0125, 0, 0)), "copper", axis="x", n=10, rot=rot)
    mb.cyl(0.0045, 0.006, loc + rot @ Vector((0.0185, 0, 0)), "copper", axis="x", n=10, r2=0.0018, rot=rot)


def pickups():
    # pistol: generic service automatic, barrel along +X, origin at the centre of mass
    mb = MB()
    mb.box((0.190, 0.026, 0.030), (0.020, 0, 0.040), "gunmetal")            # slide
    mb.box((0.150, 0.024, 0.020), (0.022, 0, 0.016), "gunmetal")            # frame / dust cover
    grip_rot = R(0, 14, 0)
    mb.box((0.038, 0.025, 0.105), (-0.058, 0, -0.040), "gunmetal", rot=grip_rot)
    for s in (-1, 1):
        mb.box((0.030, 0.005, 0.082), (-0.058, s * 0.0145, -0.042), "grip", rot=grip_rot)
        mb.cyl(0.003, 0.002, (-0.052, s * 0.0175, -0.012), "steel", axis="y", n=8)
        mb.cyl(0.003, 0.002, (-0.066, s * 0.0175, -0.070), "steel", axis="y", n=8)
    mb.box((0.046, 0.026, 0.010), (-0.071, 0, -0.094), "gunmetal", rot=grip_rot)   # magazine floor plate
    mb.box((0.004, 0.010, 0.040), (0.012, 0, -0.012), "gunmetal")            # trigger guard
    mb.box((0.052, 0.010, 0.004), (-0.012, 0, -0.031), "gunmetal")
    mb.box((0.005, 0.006, 0.020), (-0.020, 0, -0.008), "gunmetal", rot=R(0, -18, 0))   # trigger
    mb.cyl(0.0075, 0.012, (0.117, 0, 0.042), "gunmetal", axis="x", n=12)     # barrel
    mb.cyl(0.0046, 0.0125, (0.1175, 0, 0.042), "black", axis="x", n=10)
    mb.box((0.004, 0.004, 0.006), (0.106, 0, 0.058), "gunmetal")            # front sight
    mb.box((0.008, 0.016, 0.006), (-0.066, 0, 0.058), "gunmetal")           # rear sight
    mb.box((0.012, 0.008, 0.018), (-0.080, 0, 0.040), "gunmetal", rot=R(0, -25, 0))   # hammer
    mb.box((0.040, 0.004, 0.012), (0.012, 0.0125, 0.048), "black")          # ejection port
    for i in range(7):
        mb.box((0.0018, 0.0275, 0.020), (-0.066 + i * 0.0045, 0, 0.040), "gunmetal")   # serrations
    mb.box((0.012, 0.027, 0.006), (-0.020, 0, 0.022), "gunmetal")           # slide stop
    finish("pistol", mb, bevel=0.0016, default_scale=8.0)

    mb = MB()   # magazine with the top round showing
    rot = R(0, 12, 0)
    mb.box((0.031, 0.021, 0.112), (0, 0, 0), "gunmetal", rot=rot)
    mb.box((0.038, 0.024, 0.006), rot @ Vector((0.001, 0, -0.058)), "gunmetal", rot=rot)
    for i in range(4):
        mb.cyl(0.0022, 0.0225, rot @ Vector((0.008, 0, -0.035 + i * 0.02)), "black", axis="y", n=8)
    cartridge(mb, rot @ Vector((-0.002, 0, 0.0565)), rot @ R(0, 0, 0))
    finish("magazine", mb, bevel=0.0012, smooth=50)

    mb = MB()   # a few loose rounds
    r = random.Random(12)
    for i in range(7):
        cartridge(mb, (r.uniform(-0.05, 0.05), r.uniform(-0.04, 0.04), 0.0052), R(0, 0, r.uniform(0, 360)))
    finish("rounds", mb, smooth=60)

    mb = MB()   # cardboard box of cartridges, one flap torn open
    mb.box((0.125, 0.075, 0.036), (0, 0, 0.018), "ammobox")
    mb.box((0.118, 0.028, 0.0015), (0, 0.047, 0.040), "ammobox", rot=R(38, 0, 0))
    for i in range(3):
        cartridge(mb, (0.105 + i * 0.006, -0.02 + i * 0.022, 0.0052), R(0, 0, 40 + i * 50))
    obj = finish("ammobox", mb, bevel=0.0012, smooth=50, default_scale=8.0)
    uvl = obj.data.uv_layers[0]
    for poly in obj.data.polygons:
        if obj.data.materials[poly.material_index].name == "ammobox" and poly.normal.z > 0.9:
            for li in poly.loop_indices:
                co = obj.data.vertices[obj.data.loops[li].vertex_index].co
                uvl.data[li].uv = (co.x / 0.125 + 0.5, co.y / 0.075 + 0.5)

    mb = MB()   # poison can
    mb.cyl(0.050, 0.118, (0, 0, 0.060), "can", n=24, caps=False)
    for z in (0.003, 0.117):
        mb.cyl(0.052, 0.006, (0, 0, z), "bars", n=24)
    mb.cyl(0.049, 0.002, (0, 0, 0.113), "bars", n=24)
    mb.cyl(0.012, 0.008, (0.022, 0, 0.118), "bars", n=10)
    finish("can", mb, uv={"can": uv_cyl(0.118, 0.001)}, smooth=60, default_scale=6.0)

    # books: lying flat, front cover up, spine on -X
    for b in BOOK_TAGS:
        cm = f"cover_{b}"
        mb = MB()
        w, h, t = 0.150, 0.220, 0.032
        mb.box((w, h, 0.003), (0, 0, t - 0.0015), cm)
        mb.box((w, h, 0.003), (0, 0, 0.0015), cm)
        mb.box((0.004, h, t), (-w / 2 - 0.001, 0, t / 2), cm)
        mb.box((w - 0.007, h - 0.012, t - 0.006), (0.002, 0, t / 2), "pages")

        def cover_uv(co, n, w=w, h=h):
            if n.z > 0.5:
                return ((co.x / w + 0.5) * 0.5, co.y / h + 0.5)
            return (0.5 + (0.5 - co.x / w) * 0.5 * 0.98, co.y / h + 0.5)

        finish(f"book_{b}", mb, uv={cm: cover_uv}, bevel=0.0012, smooth=50, default_scale=6.0)


# ------------------------------------------------------------------ the spider, and the hand that holds the pistol
def creatures():
    # body: head toward +X, origin on the floor under the middle
    mb = MB()
    mb.ball((0.105, 0.078, 0.070), (-0.105, 0, 0.088), "spider", n=16, rings=10)     # abdomen
    mb.ball((0.070, 0.058, 0.040), (0.040, 0, 0.066), "spider", n=14, rings=8)       # cephalothorax
    mb.ball((0.020, 0.022, 0.018), (-0.012, 0, 0.070), "spider", n=8, rings=5)       # waist
    for s in (-1, 1):
        mb.ball((0.026, 0.014, 0.020), (0.102, s * 0.018, 0.050), "spider", n=8, rings=5)   # chelicerae
        mb.seg((0.118, s * 0.018, 0.045), (0.128, s * 0.010, 0.016), 0.006, 0.001, "eye", n=6)   # fangs
        mb.seg((0.085, s * 0.040, 0.060), (0.150, s * 0.050, 0.040), 0.009, 0.006, "spider", n=6)   # palps
        mb.seg((0.150, s * 0.050, 0.040), (0.170, s * 0.036, 0.012), 0.006, 0.003, "spider", n=6)
        mb.ball((0.007, 0.007, 0.007), (0.092, s * 0.016, 0.088), "eye", n=8, rings=5)
        mb.ball((0.005, 0.005, 0.005), (0.084, s * 0.032, 0.084), "eye", n=6, rings=4)
        mb.ball((0.004, 0.004, 0.004), (0.098, s * 0.030, 0.078), "eye", n=6, rings=4)
        mb.ball((0.004, 0.004, 0.004), (0.103, s * 0.011, 0.079), "eye", n=6, rings=4)
    mb.seg((-0.205, 0, 0.080), (-0.232, 0, 0.066), 0.010, 0.003, "spider", n=6)      # spinnerets
    finish("spider_body", mb, smooth=80, default_scale=14.0)

    # one leg, hip at the origin, reaching out along +X; the foot is 0.066 below the hip
    mb = MB()
    pts = [(0, 0, 0), (0.035, 0, 0.012), (0.150, 0, 0.105), (0.185, 0, 0.100), (0.295, 0, -0.012), (0.345, 0, -0.066)]
    rad = [0.013, 0.012, 0.010, 0.008, 0.006, 0.0025]
    for i in range(5):
        mb.seg(pts[i], pts[i + 1], rad[i], rad[i + 1], "spider", n=7)
        if 0 < i:
            mb.ball((rad[i] * 1.25,) * 3, pts[i], "spider", n=7, rings=5)
    finish("spider_leg", mb, smooth=80, default_scale=14.0)

    # gloved right hand and sleeve, in the pistol's own coordinates so the two line up.
    # X = toward the muzzle, Y = the shooter's left, Z = up.
    mb = MB()
    G = "glove"

    def rake(z):
        """The grip leans back toward its foot; everything wrapped round it leans with it."""
        return (z + 0.040) * 0.25

    def chain(pts, radii, n=10):
        for i in range(len(pts) - 1):
            mb.seg(pts[i], pts[i + 1], radii[i], radii[i + 1], G, n=n)
            mb.ball((radii[i] * 1.04,) * 3, pts[i], G, n=n, rings=6)
        mb.ball((radii[-1] * 1.02,) * 3, pts[-1], G, n=n, rings=6)

    # three fingers round the front strap: knuckle on the right, across the front, tip coming back on the left
    for i, (z, k) in enumerate(((-0.027, 1.0), (-0.047, 0.97), (-0.066, 0.86))):
        x = rake(z)
        chain([(-0.060 + x, -0.0275, z + 0.003), (-0.034 + x, -0.0240, z), (-0.0245 + x, -0.004, z - 0.002),
               (-0.030 + x, 0.0190, z - 0.003), (-0.047 + x, 0.0235, z - 0.003)],
              [0.0105 * k, 0.0096 * k, 0.0090 * k, 0.0084 * k, 0.0072 * k])
        mb.ball((0.0115 * k, 0.0070 * k, 0.0105 * k), (-0.062 + x, -0.0285, z + 0.004), G, n=10, rings=6)   # knuckle
    # index finger laid along the frame, its tip just inside the guard
    chain([(-0.052, -0.0275, -0.006), (-0.026, -0.0225, -0.003), (-0.004, -0.0185, -0.006), (0.006, -0.0095, -0.011)],
          [0.0102, 0.0092, 0.0082, 0.0070])
    mb.ball((0.0115, 0.0070, 0.0105), (-0.056, -0.0285, -0.005), G, n=10, rings=6)
    # thumb: up the left side and forward under the slide
    chain([(-0.098, -0.0080, -0.030), (-0.088, 0.0070, -0.012), (-0.070, 0.0190, -0.003), (-0.048, 0.0235, 0.002), (-0.028, 0.0225, 0.003)],
          [0.0150, 0.0132, 0.0112, 0.0098, 0.0080])
    # the hand itself, skinned from wrist to knuckles as one surface: round at the wrist, broad and
    # flat across the back, curling from behind the backstrap round to the right side of the grip
    up = Vector((0.243, 0, 0.970))     # along the grip, pinky side to thumb side
    spine = [  # x, y of the centre line seen from above; height of the middle; half width; half thickness
        (-0.126, -0.0090, -0.090, 0.0250, 0.0235),
        (-0.114, -0.0070, -0.074, 0.0315, 0.0240),
        (-0.103, -0.0050, -0.058, 0.0400, 0.0245),
        (-0.093, -0.0060, -0.047, 0.0465, 0.0240),   # the heel and web, closed over the backstrap
        (-0.083, -0.0130, -0.042, 0.0480, 0.0200),
        (-0.072, -0.0225, -0.039, 0.0455, 0.0150),
        (-0.062, -0.0285, -0.037, 0.0420, 0.0115),
        (-0.055, -0.0295, -0.037, 0.0370, 0.0080),
        (-0.050, -0.0270, -0.037, 0.0280, 0.0040),
    ]
    centres = [Vector((x + rake(z), y, z)) for x, y, z, _, _ in spine]
    rings = []
    for i, (_, _, _, hw, ht) in enumerate(spine):
        t = centres[min(i + 1, len(spine) - 1)] - centres[max(i - 1, 0)]
        out = Vector((t.y, -t.x, 0)).normalized()      # square to the centre line, pointing away from the pistol
        ring = []
        for j in range(16):
            a = 2 * math.pi * j / 16
            # a little squarer than an ellipse, so the back of the hand is a plane and not a tube
            ca, sa = math.cos(a), math.sin(a)
            ca = math.copysign(abs(ca) ** 0.8, ca)
            sa = math.copysign(abs(sa) ** 0.8, sa)
            ring.append(centres[i] + up * hw * ca + out * ht * sa)
        rings.append(ring)
    mb.loft(rings, G)
    # wrist, cuff with a strap, and the sleeve running back out of sight
    wrist = centres[0]
    elbow = Vector((-0.370, -0.0450, -0.300))
    u = (elbow - wrist).normalized()
    mb.seg(wrist - u * 0.016, wrist + u * 0.050, 0.0240, 0.0265, G, n=14)
    mb.seg(wrist + u * 0.046, wrist + u * 0.082, 0.0300, 0.0335, G, n=14)       # flared cuff
    mb.seg(wrist + u * 0.020, wrist + u * 0.033, 0.0285, 0.0290, "grip", n=14)  # strap
    mb.box((0.012, 0.010, 0.014), wrist + u * 0.0265 + Vector((0.004, -0.028, 0.006)), "steel")   # buckle
    mb.seg(wrist + u * 0.070, elbow, 0.0370, 0.0480, "sleeve", n=14)
    mb.seg(wrist + u * 0.066, wrist + u * 0.078, 0.0390, 0.0385, "sleeve", n=14)                  # sleeve hem
    finish("gunhand", mb, smooth=85, default_scale=9.0, fix_normals=True)



# ------------------------------------------------------------------ the other prisoner
def person():
    """The second player, in pieces that Godot hinges together: each piece's origin is its joint.
    Blender +Y is the way they face, +X their right, +Z up."""
    J, SK, KN = "jumpsuit", "skin", "knit"
    cloth = lambda reps: {J: uv_tube(reps, 2.4)}

    def tube(mb, sections, mat, n=20, power=0.85, sub=4):
        """Loft of flattened rings (z, half width, half depth, y offset), smoothed between the sections."""
        cols = list(zip(*[sec[:4] for sec in sections]))
        rings = []
        m = (len(sections) - 1) * sub
        for k in range(m + 1):
            z, hw, hd, yo = (spline(c, k / sub) for c in cols)
            ring = []
            for j in range(n):
                a = 2 * math.pi * j / n
                ca, sa = math.cos(a), math.sin(a)
                ring.append((hw * math.copysign(abs(ca) ** power, ca), yo + hd * math.copysign(abs(sa) ** power, sa), z))
            rings.append(ring)
        mb.loft(rings, mat)

    def spline(vals, t):
        """Catmull-Rom through evenly spaced values."""
        i = min(int(t), len(vals) - 2)
        f = t - i
        p0, p1, p2, p3 = vals[max(i - 1, 0)], vals[i], vals[i + 1], vals[min(i + 2, len(vals) - 1)]
        return 0.5 * (2 * p1 + (p2 - p0) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f * f + (3 * p1 - p0 - 3 * p2 + p3) * f ** 3)

    # torso: origin between the hips
    mb = MB()
    tube(mb, [(-0.105, 0.105, 0.082, 0.000), (-0.050, 0.150, 0.102, 0.000), (0.020, 0.158, 0.108, 0.004), (0.100, 0.150, 0.104, 0.008),
              (0.200, 0.158, 0.110, 0.012), (0.300, 0.172, 0.120, 0.016), (0.380, 0.190, 0.118, 0.010), (0.440, 0.212, 0.104, 0.002),
              (0.482, 0.196, 0.090, -0.004), (0.522, 0.112, 0.076, -0.006), (0.550, 0.070, 0.064, -0.006), (0.578, 0.060, 0.060, -0.004)], J, n=24)
    for s in (-1, 1):
        mb.box((0.085, 0.006, 0.075), (s * 0.085, 0.130, 0.335), J, rot=R(-4, 0, 0))          # breast pockets
        mb.box((0.090, 0.008, 0.016), (s * 0.085, 0.133, 0.366), J, rot=R(-4, 0, 0))
        mb.seg((s * 0.058, 0.046, 0.572), (s * 0.022, 0.076, 0.528), 0.015, 0.011, J, n=8)    # collar points
    mb.seg((-0.060, -0.006, 0.578), (0.060, -0.006, 0.578), 0.015, 0.015, J, n=8)
    mb.box((0.012, 0.006, 0.540), (0.0, 0.127, 0.262), "black", rot=R(-2.5, 0, 0))            # zip
    mb.box((0.012, 0.010, 0.022), (0.0, 0.126, 0.515), "steel")
    mb.box((0.075, 0.004, 0.034), (0.085, 0.134, 0.395), "paper", rot=R(-4, 0, 0))            # number patch
    tube(mb, [(0.080, 0.156, 0.109, 0.007), (0.100, 0.156, 0.110, 0.008), (0.120, 0.156, 0.109, 0.009)], J, n=24, sub=1)   # waistband
    finish("mate_torso", mb, smooth=80, default_scale=2.4, fix_normals=True, uv=cloth(3))

    # head in a full-face ski mask: origin at the base of the neck. One sculpted surface; the
    # only skin showing is in the two eye holes.
    HZ = (0.058, 0.074, 0.095, 0.120, 0.145, 0.170, 0.195, 0.225, 0.255, 0.280, 0.298, 0.307)
    HW = (0.046, 0.054, 0.063, 0.070, 0.075, 0.078, 0.080, 0.080, 0.074, 0.060, 0.036, 0.010)
    HF = (0.050, 0.078, 0.090, 0.095, 0.097, 0.096, 0.099, 0.095, 0.083, 0.062, 0.036, 0.010)
    HB = (0.050, 0.056, 0.062, 0.072, 0.082, 0.090, 0.096, 0.098, 0.092, 0.076, 0.048, 0.014)
    EYE_A, EYE_Z = math.radians(22), 0.183

    def bump(a, z, a0, z0, sa, sz):
        return math.exp(-((a - a0) / sa) ** 2 - ((z - z0) / sz) ** 2)

    def head(a, t, out=0.0):
        """Point on the mask: a is the angle round the head (90 degrees = face), t runs chin to crown."""
        z, w, f, b = (spline(c, t) for c in (HZ, HW, HF, HB))
        ca, sa = math.cos(a), math.sin(a)
        d = f if sa > 0 else b
        fr = a - math.pi / 2                                  # angle away from straight ahead
        push = out
        if sa > 0:
            push += 0.020 * bump(fr, z, 0, 0.152, 0.20, 0.026)            # nose under the wool
            push += 0.004 * bump(fr, z, 0, 0.200, 0.55, 0.012)            # brow
            for s in (-1, 1):
                push -= 0.009 * bump(fr, z, s * EYE_A, EYE_Z, 0.17, 0.013)    # eye holes sit back a little
            push -= 0.003 * bump(fr, z, 0, 0.118, 0.30, 0.007)            # the line of the mouth
        x = w * math.copysign(abs(ca) ** 0.92, ca)
        y = d * math.copysign(abs(sa) ** 0.92, sa)
        r = math.hypot(x, y) or 1.0
        return Vector((x + push * x / r, y + push * y / r - 0.002, z))

    def in_eye(a, z):
        fr = a - math.pi / 2
        return any(((fr - s * EYE_A) / 0.215) ** 2 + ((z - EYE_Z) / 0.0125) ** 2 < 1 for s in (-1, 1))

    mb = MB()
    mb.seg((0, -0.004, -0.030), (0, 0.004, 0.085), 0.053, 0.050, KN, n=18)                     # the mask runs down into the collar
    n, m = 48, 66
    b0 = len(mb.v)
    ts = [k / m * (len(HZ) - 1) for k in range(m + 1)]
    for t in ts:
        for j in range(n):
            mb.v.append(head(2 * math.pi * j / n, t))
    kn, sk = mb.mi(KN), mb.mi(SK)
    for k in range(m):
        zc = (spline(HZ, ts[k]) + spline(HZ, ts[k + 1])) / 2
        for j in range(n):
            j2 = (j + 1) % n
            mb.f.append([b0 + k * n + j, b0 + k * n + j2, b0 + (k + 1) * n + j2, b0 + (k + 1) * n + j])
            mb.m.append(sk if in_eye(2 * math.pi * (j + 0.5) / n, zc) else kn)
    mb.f.append([b0 + j for j in reversed(range(n))])
    mb.m.append(kn)
    mb.f.append([b0 + m * n + j for j in range(n)])
    mb.m.append(kn)

    def t_of(z):
        return min(ts, key=lambda t: abs(spline(HZ, t) - z))

    for s in (-1, 1):
        # the rolled edge of each eye hole
        pts = []
        for i in range(20):
            q = 2 * math.pi * i / 20
            pts.append(head(math.pi / 2 + s * EYE_A + 0.225 * math.cos(q), t_of(EYE_Z + 0.0135 * math.sin(q)), 0.0015))
        for i in range(20):
            mb.seg(pts[i], pts[(i + 1) % 20], 0.0032, 0.0032, KN, n=6)
        # the eye itself, and a heavy lid over it
        c = head(math.pi / 2 + s * EYE_A, t_of(EYE_Z))
        mb.ball((0.0125, 0.0080, 0.0090), c + Vector((0, -0.0035, -0.0005)), "sclera", n=12, rings=8)
        mb.ball((0.0068, 0.0040, 0.0068), c + Vector((0, 0.0012, -0.0005)), "eye", n=10, rings=6)
        mb.ball((0.0150, 0.0080, 0.0050), c + Vector((0, -0.0015, 0.0078)), SK, n=10, rings=6)
        mb.ball((0.011, 0.016, 0.026), (s * 0.080, -0.004, 0.172), KN, n=10, rings=6)         # ears under the wool
    tube(mb, [(0.030, 0.056, 0.055, 0.000), (0.046, 0.057, 0.056, 0.001), (0.060, 0.055, 0.054, 0.002)], KN, n=20, sub=1)   # ribbed hem
    finish("mate_head", mb, smooth=85, default_scale=6.0, fix_normals=True, uv={KN: uv_tube(1.5, 4.5)})

    # upper arm: origin at the shoulder, hanging down
    mb = MB()
    tube(mb, [(0.046, 0.020, 0.026, 0), (0.030, 0.046, 0.052, 0), (-0.030, 0.057, 0.062, 0), (-0.150, 0.053, 0.055, 0), (-0.260, 0.047, 0.049, 0), (-0.312, 0.045, 0.047, 0)], J, n=16, power=1.0)
    mb.ball((0.046, 0.048, 0.044), (0, 0, -0.300), J, n=12, rings=7)
    finish("mate_upperarm", mb, smooth=85, default_scale=2.4, fix_normals=True, uv=cloth(1))

    # forearm and hand: origin at the elbow. One for each side, so the thumbs and the curl of the fingers are right.
    for side, sx in (("", 1.0), ("_l", -1.0)):
        mb = MB()
        tube(mb, [(0.015, 0.045, 0.047, 0), (-0.050, 0.047, 0.048, 0), (-0.160, 0.041, 0.042, 0), (-0.235, 0.037, 0.038, 0), (-0.252, 0.039, 0.040, 0)], J, n=16, power=1.0)
        tube(mb, [(-0.236, 0.040, 0.041, 0), (-0.250, 0.0405, 0.0415, 0), (-0.264, 0.040, 0.041, 0)], J, n=16, power=1.0, sub=1)   # cuff
        mb.seg((0, 0, -0.245), (0, 0, -0.285), 0.027, 0.025, SK, n=12)                            # wrist
        tube(mb, [(-0.275, 0.016, 0.030, 0.000), (-0.300, 0.019, 0.042, 0.004), (-0.335, 0.018, 0.045, 0.008), (-0.362, 0.014, 0.042, 0.012)], SK, n=14)   # palm
        for i in range(4):
            y = -0.024 + i * 0.0205
            k = (0.82, 1.0, 1.05, 0.95)[i]      # little finger at the back, index next to the thumb
            p0 = Vector((0.000, y + 0.010, -0.360))
            p1 = p0 + Vector((-0.010 * sx, 0.002, -0.036 * k))
            p2 = p1 + Vector((-0.016 * sx, 0.001, -0.024 * k))
            mb.seg(p0, p1, 0.0095, 0.0088, SK, n=8)
            mb.ball((0.0092,) * 3, p1, SK, n=8, rings=5)
            mb.seg(p1, p2, 0.0086, 0.0072, SK, n=8)
            mb.ball((0.0074,) * 3, p2, SK, n=8, rings=5)
        mb.seg((-0.004 * sx, 0.036, -0.300), (-0.016 * sx, 0.060, -0.332), 0.0125, 0.0105, SK, n=8)        # thumb
        mb.seg((-0.016 * sx, 0.060, -0.332), (-0.022 * sx, 0.066, -0.360), 0.0100, 0.0080, SK, n=8)
        mb.ball((0.0102,) * 3, (-0.016 * sx, 0.060, -0.332), SK, n=8, rings=5)
        finish("mate_forearm" + side, mb, smooth=85, default_scale=2.4, fix_normals=True, uv=cloth(1))

    # thigh: origin at the hip joint
    mb = MB()
    tube(mb, [(0.060, 0.066, 0.078, 0), (0.000, 0.090, 0.098, 0), (-0.120, 0.088, 0.094, 0), (-0.300, 0.074, 0.078, 0), (-0.430, 0.068, 0.070, 0), (-0.456, 0.066, 0.068, 0)], J, n=18, power=1.0)
    mb.ball((0.066, 0.068, 0.060), (0, 0.004, -0.440), J, n=12, rings=7)
    finish("mate_thigh", mb, smooth=85, default_scale=2.4, fix_normals=True, uv=cloth(1))

    # shin and boot: origin at the knee
    mb = MB()
    tube(mb, [(0.020, 0.064, 0.066, 0.000), (-0.060, 0.066, 0.070, -0.006), (-0.200, 0.060, 0.063, -0.004), (-0.320, 0.057, 0.060, 0.000), (-0.362, 0.060, 0.064, 0.004), (-0.382, 0.054, 0.058, 0.004)], J, n=18, power=1.0)
    tube(mb, [(-0.360, 0.045, 0.050, 0.002), (-0.400, 0.043, 0.050, 0.004), (-0.440, 0.046, 0.058, 0.012)], "glove", n=14)                              # boot shaft
    tube(mb, [(-0.474, 0.046, 0.128, 0.048), (-0.450, 0.047, 0.125, 0.046), (-0.425, 0.043, 0.100, 0.030), (-0.405, 0.036, 0.062, 0.010)], "glove", n=16)   # foot
    tube(mb, [(-0.480, 0.049, 0.132, 0.048), (-0.468, 0.049, 0.132, 0.048)], "black", n=16, sub=1)   # sole
    mb.ball((0.042, 0.040, 0.026), (0, 0.140, -0.448), "glove", n=10, rings=6)                # toe cap
    finish("mate_shin", mb, smooth=85, default_scale=2.4, fix_normals=True, uv=cloth(1))

    # their torch
    mb = MB()
    mb.cyl(0.017, 0.130, (0, 0.000, 0), "gunmetal", axis="y", n=12)
    mb.cyl(0.026, 0.040, (0, 0.082, 0), "gunmetal", axis="y", n=14, r2=0.030)
    mb.cyl(0.024, 0.004, (0, 0.103, 0), "tube", axis="y", n=14)
    finish("mate_torch", mb, smooth=60)


arch()
props()
pickups()
creatures()
person()

names = sorted(o.name for o in bpy.context.scene.objects)
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.context.scene.objects)
print("KIT OBJECTS:", len(names), names)
print("KIT TRIANGLES:", tris)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_apply=True, export_yup=True)
print("EXPORTED", OUT, os.path.getsize(OUT) // 1024, "KiB")
