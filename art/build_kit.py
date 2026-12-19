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


for v in "abcd":
    tex_mat(f"wall_{v}", f"wall_{v}_col.jpg", f"wall_{v}_nrm.jpg", f"wall_{v}_orm.jpg")
for n in ("floor", "ceiling", "door", "bars", "steel", "locker", "plate", "mattress", "grip", "can"):
    tex_mat(n, f"{n}_col.jpg", f"{n}_nrm.jpg", f"{n}_orm.jpg")
BOOK_TAGS = ["liar", "door", "catalogue", "zeno", "visitors"]
for b in BOOK_TAGS:
    tex_mat(f"cover_{b}", f"book_{b}_col.jpg", "book_nrm.jpg", "book_orm.jpg")
tex_mat("pages", "pages_col.jpg")
tex_mat("ammobox", "ammobox_col.jpg")
tex_mat("paper", "paper_col.jpg")
flat_mat("gunmetal", (0.035, 0.035, 0.04), 1.0, 0.36)
flat_mat("brass", (0.70, 0.50, 0.18), 1.0, 0.32)
flat_mat("copper", (0.62, 0.30, 0.16), 1.0, 0.36)
flat_mat("black", (0.004, 0.004, 0.004), 0.0, 0.9)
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


def finish(name, mb, uv=None, bevel=0.0, smooth=35.0, default_scale=1.0):
    """Turn a builder into a real object: bevel, shade, UV-map, assign materials."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in mb.v], [], mb.f)
    for mname in mb.mats:
        mesh.materials.append(MATS[mname])
    mesh.polygons.foreach_set("material_index", mb.m)
    mesh.update()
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
            if ref is None:
                ref = u
            elif fn.__closure__ and u - ref > 0.5 and mname in ("can",):
                u -= 1.0
            elif fn.__closure__ and ref - u > 0.5 and mname in ("can",):
                u += 1.0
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

    for v in "abcd":
        mb = MB()
        mb.box((3.0, 0.24, 3.0), (0, 0, 1.5), f"wall_{v}")
        finish(f"wall_{v}", mb, uv={f"wall_{v}": uv_wall()})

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


arch()
props()
pickups()

names = sorted(o.name for o in bpy.context.scene.objects)
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.context.scene.objects)
print("KIT OBJECTS:", len(names), names)
print("KIT TRIANGLES:", tris)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_apply=True, export_yup=True)
print("EXPORTED", OUT, os.path.getsize(OUT) // 1024, "KiB")
