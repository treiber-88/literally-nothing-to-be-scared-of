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
BOOK_TAGS = ["liar", "door", "catalogue", "zeno", "visitors", "kennel", "minutes", "stairs", "ship", "round", "pipes", "seventeen", "orientation", "containment", "incident", "petrov", "water", "dontread", "trial", "csharp", "electricity", "stations"]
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
tex_mat("fur", "fur_col.jpg", "fur_nrm.jpg", "fur_orm.jpg")
tex_mat("fur_belly", "fur_belly_col.jpg", "fur_nrm.jpg", "fur_orm.jpg")
flat_mat("rabbit_pink", (0.62, 0.30, 0.30), 0.0, 0.6)
flat_mat("tooth", (0.82, 0.78, 0.64), 0.0, 0.35)
flat_mat("gunmetal", (0.035, 0.035, 0.04), 1.0, 0.36)
flat_mat("brass", (0.70, 0.50, 0.18), 1.0, 0.32)
flat_mat("copper", (0.62, 0.30, 0.16), 1.0, 0.36)
flat_mat("black", (0.004, 0.004, 0.004), 0.0, 0.9)
flat_mat("sclera", (0.42, 0.38, 0.34), 0.0, 0.25)
flat_mat("tube", (0.9, 0.95, 0.9), 0.0, 0.3, emission=((0.85, 1.0, 0.86), 4.0))
flat_mat("casing", (0.33, 0.31, 0.25), 0.0, 0.55)
flat_mat("keys", (0.20, 0.19, 0.16), 0.0, 0.6)
flat_mat("screen", (0.004, 0.012, 0.006), 0.0, 0.10, emission=((0.10, 0.55, 0.22), 0.5))
flat_mat("lens", (0.25, 0.01, 0.01), 0.0, 0.15, emission=((1.0, 0.06, 0.03), 5.0))
flat_mat("pilot", (0.95, 0.55, 0.12), 0.0, 0.25, emission=((1.0, 0.55, 0.12), 4.0))
# level -17: modern machines, and the five wires of a 480 V supply (also in game/scripts/Elevator.cs)
flat_mat("plastic_dark", (0.016, 0.017, 0.02), 0.0, 0.42)
flat_mat("plastic_grey", (0.42, 0.43, 0.42), 0.0, 0.55)
flat_mat("glass_dark", (0.004, 0.005, 0.007), 0.0, 0.06)
flat_mat("led_green", (0.1, 0.9, 0.3), 0.0, 0.3, emission=((0.15, 1.0, 0.35), 4.0))
flat_mat("led_amber", (0.9, 0.55, 0.1), 0.0, 0.3, emission=((1.0, 0.55, 0.10), 4.0))
flat_mat("shell", (0.009, 0.009, 0.011), 0.0, 0.46)
flat_mat("visor", (0.55, 0.70, 0.80), 0.0, 0.2, emission=((0.70, 0.88, 1.0), 4.0))
flat_mat("button_red", (0.50, 0.03, 0.02), 0.0, 0.35)
flat_mat("led_blue", (0.2, 0.45, 1.0), 0.0, 0.3, emission=((0.25, 0.5, 1.0), 4.0))
WIRES = [("brown", (0.20, 0.09, 0.035)), ("orange", (0.85, 0.30, 0.02)), ("yellow", (0.85, 0.68, 0.03)), ("grey", (0.36, 0.36, 0.36)), ("green", (0.02, 0.36, 0.07))]
for wname, wcol in WIRES:
    flat_mat(f"wire_{wname}", wcol, 0.0, 0.5)
# the six circuits out of the breaker box; game/scripts/Power.cs uses the same colours
CABLES = [(0.55, 0.03, 0.02), (0.75, 0.55, 0.03), (0.04, 0.14, 0.60), (0.04, 0.38, 0.09), (0.75, 0.75, 0.70), (0.33, 0.07, 0.50)]
for i, c in enumerate(CABLES):
    flat_mat(f"cable_{i}", c, 0.0, 0.55)
# which circuit each breaker (left to right) switches, and how high the beams are: also in Power.cs
BOX_ORDER = [4, 0, 5, 1, 2, 3]
LASER_HEIGHTS = [0.35, 0.80, 1.25, 1.70, 2.15]


# level -25, and above it
tex_mat("ramesh", "ramesh_col.jpg")
flat_mat("frame_wood", (0.045, 0.026, 0.014), 0.0, 0.45)
flat_mat("envelope", (0.78, 0.74, 0.64), 0.0, 0.9)
flat_mat("milk", (0.72, 0.72, 0.66), 0.0, 0.35)
flat_mat("gum", (0.20, 0.018, 0.02), 0.0, 0.22)
flat_mat("maw_dark", (0.012, 0.008, 0.008), 0.0, 0.30)
flat_mat("suit", (0.014, 0.015, 0.019), 0.0, 0.78)
flat_mat("shirt", (0.80, 0.80, 0.78), 0.0, 0.7)
flat_mat("tie", (0.020, 0.004, 0.005), 0.0, 0.5)
flat_mat("car_paint", (0.004, 0.004, 0.005), 0.6, 0.16)
flat_mat("car_glass", (0.006, 0.008, 0.010), 0.2, 0.05)
flat_mat("tyre", (0.012, 0.012, 0.012), 0.0, 0.92)
flat_mat("chrome", (0.75, 0.75, 0.75), 1.0, 0.12)
flat_mat("led_white", (1.0, 0.96, 0.86), 0.0, 0.3, emission=((1.0, 0.96, 0.86), 6.0))
flat_mat("led_tail", (0.9, 0.03, 0.02), 0.0, 0.3, emission=((1.0, 0.04, 0.02), 3.0))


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
    body = [(-0.105, 0.105, 0.082, 0.000), (-0.050, 0.150, 0.102, 0.000), (0.020, 0.158, 0.108, 0.004), (0.100, 0.150, 0.104, 0.008),
            (0.200, 0.158, 0.110, 0.012), (0.300, 0.172, 0.120, 0.016), (0.380, 0.190, 0.118, 0.010), (0.440, 0.212, 0.104, 0.002),
            (0.482, 0.196, 0.090, -0.004), (0.522, 0.112, 0.076, -0.006), (0.550, 0.070, 0.064, -0.006), (0.578, 0.060, 0.060, -0.004)]
    tube(mb, body, J, n=24)

    # how far forward the cloth is down the middle of the chest, at any height: what the zip has to lie on
    profile = []
    for k in range((len(body) - 1) * 8 + 1):
        z, _, hd, yo = (spline(c, k / 8) for c in zip(*body))
        profile.append((z, yo + hd))

    def front(z):
        for (z0, y0), (z1, y1) in zip(profile, profile[1:]):
            if z0 <= z <= z1:
                return y0 + (y1 - y0) * (z - z0) / max(z1 - z0, 1e-6)
        return profile[-1][1]

    def lie(z):
        """Where a thing on the zip sits, and which way it leans to lie flat on the chest there."""
        y = front(z)
        slope = math.degrees(math.atan2(front(z + 0.006) - front(z - 0.006), 0.012))
        return y, R(-slope, 0, 0)
    for s in (-1, 1):
        mb.box((0.085, 0.006, 0.075), (s * 0.085, 0.130, 0.335), J, rot=R(-4, 0, 0))          # breast pockets
        mb.box((0.090, 0.008, 0.016), (s * 0.085, 0.133, 0.366), J, rot=R(-4, 0, 0))
        mb.seg((s * 0.058, 0.046, 0.572), (s * 0.022, 0.076, 0.528), 0.015, 0.011, J, n=8)    # collar points
    mb.seg((-0.060, -0.006, 0.578), (0.060, -0.006, 0.578), 0.015, 0.015, J, n=8)
    # the zip: two tapes sewn into the cloth, a row of teeth meshed down the middle of them, and the slider at the throat with its tab hanging
    ZIP0, ZIP1 = 0.128, 0.500
    n_tape = 40
    for k in range(n_tape):
        z = ZIP0 + (ZIP1 - ZIP0) * (k + 0.5) / n_tape
        y, tilt = lie(z)
        for sx in (-1, 1):
            mb.box((0.0085, 0.0022, (ZIP1 - ZIP0) / n_tape * 1.08), (sx * 0.0062, y + 0.0002, z), "black", rot=tilt)
            mb.box((0.0030, 0.0030, (ZIP1 - ZIP0) / n_tape * 1.08), (sx * 0.0118, y + 0.0003, z), J, rot=tilt)       # the fold of cloth along each side
    n_teeth = 124
    for k in range(n_teeth):
        z = ZIP0 + 0.004 + (ZIP1 - ZIP0 - 0.008) * k / (n_teeth - 1)
        y, tilt = lie(z)
        sx = -1 if k % 2 else 1
        mb.box((0.0040, 0.0020, 0.0019), (sx * 0.0011, y + 0.0019, z), "brass", rot=tilt)
    y, tilt = lie(ZIP1)
    mb.box((0.0105, 0.0052, 0.0135), (0, y + 0.0030, ZIP1), "brass", rot=tilt)                 # slider
    mb.box((0.0050, 0.0030, 0.0050), (0, y + 0.0062, ZIP1 - 0.0030), "brass", rot=tilt)
    y, tilt = lie(ZIP1 - 0.016)
    mb.box((0.0058, 0.0014, 0.0230), (0, y + 0.0050, ZIP1 - 0.0165), "steel", rot=tilt @ R(7, 0, 0))   # pull tab
    mb.box((0.0030, 0.0016, 0.0060), (0, y + 0.0050, ZIP1 - 0.0200), "black", rot=tilt @ R(7, 0, 0))   # the hole in it
    y, tilt = lie(ZIP0)
    mb.box((0.0090, 0.0030, 0.0050), (0, y + 0.0016, ZIP0), "brass", rot=tilt)                 # bottom stop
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
        GL = "glove"
        mb.seg((0, 0, -0.245), (0, 0, -0.285), 0.029, 0.027, GL, n=12)                            # wrist
        tube(mb, [(-0.232, 0.0425, 0.0435, 0), (-0.262, 0.0400, 0.0410, 0), (-0.284, 0.0330, 0.0350, 0.001)], GL, n=16, power=1.0, sub=2)   # the cuff of the glove, over the sleeve
        tube(mb, [(-0.230, 0.0440, 0.0450, 0), (-0.236, 0.0445, 0.0455, 0), (-0.242, 0.0440, 0.0450, 0)], GL, n=16, power=1.0, sub=1)       # and its hem
        tube(mb, [(-0.275, 0.0175, 0.0315, 0.000), (-0.300, 0.0205, 0.0435, 0.004), (-0.335, 0.0195, 0.0465, 0.008), (-0.364, 0.0155, 0.0435, 0.012)], GL, n=14)   # palm
        for i in range(4):
            y = -0.024 + i * 0.0205
            k = (0.82, 1.0, 1.05, 0.95)[i]      # little finger at the back, index next to the thumb
            p0 = Vector((0.000, y + 0.010, -0.360))
            p1 = p0 + Vector((-0.010 * sx, 0.002, -0.036 * k))
            p2 = p1 + Vector((-0.016 * sx, 0.001, -0.024 * k))
            mb.seg(p0, p1, 0.0108, 0.0100, GL, n=8)
            mb.ball((0.0104,) * 3, p1, GL, n=8, rings=5)
            mb.seg(p1, p2, 0.0098, 0.0086, GL, n=8)
            mb.ball((0.0088,) * 3, p2, GL, n=8, rings=5)
        mb.seg((-0.004 * sx, 0.036, -0.300), (-0.016 * sx, 0.060, -0.332), 0.0138, 0.0118, GL, n=8)        # thumb
        mb.seg((-0.016 * sx, 0.060, -0.332), (-0.022 * sx, 0.066, -0.360), 0.0114, 0.0094, GL, n=8)
        mb.ball((0.0116,) * 3, (-0.016 * sx, 0.060, -0.332), GL, n=8, rings=5)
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

    # ---- the rabbit behind the DO NOT ENTER door on -15: upright, about as tall as a man with its ears, and armed.
    # Three pieces: the body standing on the floor, the head (origin at the neck), and the right arm (origin at the shoulder).
    F, FB, PK = "fur", "fur_belly", "rabbit_pink"
    furs = {F: uv_tube(5, 2.6), FB: uv_tube(5, 2.6)}

    def ear(mb, base, lean, back, L):
        rot = R(back, lean, 0)
        N, M = 16, 14
        shape = lambda t: math.sin(math.pi * (0.10 + 0.86 * t))
        outer, inner = [], []
        for k in range(N + 1):
            t = k / N
            w, d, bend = 0.060 * shape(t) ** 0.75, 0.018 * shape(t) ** 0.5, -0.06 * t * t
            ring = []
            for j in range(M):
                a = 2 * math.pi * j / M
                ring.append(Vector(base) + rot @ Vector((w * math.cos(a), d * math.sin(a) - 0.5 * d * math.cos(a) ** 2 + bend, L * t)))
            outer.append(ring)
            t2 = 0.09 + 0.82 * t
            w, d, bend = 0.036 * shape(t2) ** 0.75, 0.018 * shape(t2) ** 0.5, -0.06 * t2 * t2
            ring = []
            for j in range(M):
                a = 2 * math.pi * j / M
                ring.append(Vector(base) + rot @ Vector((w * math.cos(a), 0.004 * math.sin(a) + d * 0.72 - 0.3 * d * math.cos(a) ** 2 + bend, L * t2)))
            inner.append(ring)
        mb.loft(outer, F)
        mb.loft(inner, PK)

    mb = MB()
    tube(mb, [(0.13, 0.09, 0.08, -0.010), (0.20, 0.19, 0.17, -0.010), (0.34, 0.262, 0.240, 0.000), (0.50, 0.285, 0.262, 0.012), (0.66, 0.268, 0.245, 0.012),
              (0.80, 0.222, 0.200, 0.004), (0.92, 0.165, 0.150, -0.004), (1.01, 0.115, 0.108, -0.006), (1.08, 0.088, 0.086, -0.004)], F, n=28, power=1.0)
    mb.ball((0.180, 0.050, 0.280), (0, 0.232, 0.50), FB, n=18, rings=12)                     # the pale front
    for i, x in enumerate((-0.11, -0.055, 0.0, 0.055, 0.11)):                                 # and the ruff at the top of it
        mb.ball((0.052, 0.046, 0.075), (x, 0.118 - abs(x) * 0.35, 0.95 - abs(x) * 0.2), FB, n=10, rings=7)
    for s in (-1, 1):
        mb.ball((0.125, 0.185, 0.175), (s * 0.20, 0.0, 0.24), F, n=16, rings=10)             # haunches
        mb.ball((0.080, 0.205, 0.056), (s * 0.165, 0.165, 0.056), F, n=16, rings=10)         # the feet are very large
        for i in (-1, 0, 1):
            x = s * 0.165 + i * 0.047
            mb.ball((0.030, 0.048, 0.034), (x, 0.345 - abs(i) * 0.012, 0.044), F, n=10, rings=6)
            mb.seg((x, 0.385 - abs(i) * 0.012, 0.036), (x, 0.418 - abs(i) * 0.012, 0.016), 0.008, 0.0015, "black", n=6)
        mb.ball((0.072, 0.070, 0.070), (s * 0.205, 0.015, 0.905), F, n=12, rings=8)          # shoulders
    mb.ball((0.105, 0.100, 0.100), (0, -0.280, 0.30), FB, n=14, rings=9)                     # tail
    for a in range(6):
        ang = a * math.pi / 3
        mb.ball((0.045, 0.045, 0.045), (0.07 * math.cos(ang), -0.325, 0.30 + 0.07 * math.sin(ang)), FB, n=8, rings=5)
    # the left arm hangs, the paw a little forward
    mb.seg((-0.205, 0.015, 0.905), (-0.290, 0.030, 0.670), 0.060, 0.052, F, n=14)
    mb.ball((0.053, 0.053, 0.053), (-0.290, 0.030, 0.670), F, n=10, rings=7)
    mb.seg((-0.290, 0.030, 0.670), (-0.275, 0.110, 0.500), 0.052, 0.047, F, n=14)
    mb.ball((0.062, 0.068, 0.058), (-0.272, 0.125, 0.478), FB, n=12, rings=8)
    for i in range(3):
        mb.ball((0.020, 0.024, 0.026), (-0.300 + i * 0.028, 0.170, 0.455), FB, n=8, rings=5)
    finish("rabbit_body", mb, smooth=85, default_scale=2.6, fix_normals=True, uv=furs)

    mb = MB()
    tube(mb, [(-0.02, 0.100, 0.098, 0.000), (0.03, 0.118, 0.112, 0.006), (0.08, 0.100, 0.100, 0.012)], F, n=20, power=1.0)
    mb.ball((0.165, 0.185, 0.160), (0, 0.035, 0.175), F, n=26, rings=18)
    mb.ball((0.070, 0.072, 0.054), (0, 0.185, 0.125), FB, n=14, rings=9)                     # muzzle
    mb.ball((0.025, 0.017, 0.018), (0, 0.252, 0.142), PK, n=10, rings=6)                     # nose
    mb.seg((0, 0.255, 0.128), (0, 0.250, 0.098), 0.0040, 0.0040, "black", n=6)
    for s in (-1, 1):
        mb.ball((0.088, 0.086, 0.076), (s * 0.085, 0.135, 0.112), FB, n=14, rings=9)         # cheeks
        mb.seg((0, 0.250, 0.098), (s * 0.040, 0.232, 0.080), 0.0040, 0.0030, "black", n=6)   # mouth
        mb.box((0.021, 0.008, 0.042), (s * 0.0115, 0.236, 0.066), "tooth")                   # the two teeth
        mb.ball((0.033, 0.027, 0.035), (s * 0.098, 0.158, 0.215), "eye", n=16, rings=10)
        mb.ball((0.007, 0.007, 0.007), (s * 0.098 + 0.011, 0.181, 0.229), "tooth", n=6, rings=4)
        mb.seg((s * 0.152, 0.150, 0.272), (s * 0.038, 0.198, 0.238), 0.019, 0.015, F, n=8)   # it is not pleased to see you
        for k, dz in enumerate((-0.030, 0.004, 0.040)):
            mb.seg((s * 0.075, 0.205, 0.118 + dz * 0.3), (s * 0.270, 0.180 - k * 0.012, 0.118 + dz * 2.0), 0.0022, 0.0006, "tooth", n=5)
    ear(mb, (0.072, -0.030, 0.300), 9, 9, 0.44)
    ear(mb, (-0.072, -0.030, 0.300), -13, 5, 0.42)
    finish("rabbit_head", mb, smooth=85, default_scale=2.6, fix_normals=True, uv=furs)

    mb = MB()
    mb.ball((0.070, 0.068, 0.068), (0, 0, 0), F, n=12, rings=8)
    mb.seg((0, 0, 0), (0, 0, -0.250), 0.060, 0.052, F, n=14)
    mb.ball((0.053, 0.053, 0.053), (0, 0, -0.250), F, n=10, rings=7)
    mb.seg((0, 0, -0.250), (0, 0, -0.450), 0.052, 0.047, F, n=14)
    mb.ball((0.064, 0.064, 0.070), (0, 0, -0.482), FB, n=14, rings=9)
    for i in range(3):
        mb.ball((0.020, 0.028, 0.022), (-0.030 + i * 0.030, 0.050, -0.505), FB, n=8, rings=5)
    finish("rabbit_arm", mb, smooth=85, default_scale=2.6, fix_normals=True, uv={F: uv_tube(2, 2.6), FB: uv_tube(2, 2.6)})

    # their torch
    mb = MB()
    mb.cyl(0.017, 0.130, (0, 0.000, 0), "gunmetal", axis="y", n=12)
    mb.cyl(0.026, 0.040, (0, 0.082, 0), "gunmetal", axis="y", n=14, r2=0.030)
    mb.cyl(0.024, 0.004, (0, 0.103, 0), "tube", axis="y", n=14)
    finish("mate_torch", mb, smooth=60)


# ------------------------------------------------------------------ turrets, and something heavy to throw at them
def combat():
    # The mount: bolted to the ceiling. Origin where it meets the ceiling; it hangs down.
    mb = MB()
    mb.box((0.46, 0.46, 0.05), (0, 0, -0.025), "wall_b")
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.cyl(0.018, 0.016, (sx * 0.18, sy * 0.18, -0.056), "steel", n=6)
    mb.cyl(0.075, 0.07, (0, 0, -0.085), "gunmetal", n=16)
    mb.cyl(0.050, 0.16, (0, 0, -0.16), "gunmetal", n=14)
    mb.cyl(0.095, 0.03, (0, 0, -0.235), "steel", n=18)                     # the turning ring
    mb.seg((0.16, 0.16, -0.05), (0.07, 0.05, -0.22), 0.012, 0.012, "black", n=6)   # cable
    finish("turret_base", mb, bevel=0.004, default_scale=0.9)

    # The head: a housing cast in the same concrete as the walls, so that it reads as part of
    # the building until it moves. Origin at the pivot; +Y is where it looks.
    mb = MB()
    mb.box((0.34, 0.44, 0.24), (0, 0.02, -0.14), "wall_b")
    mb.box((0.30, 0.10, 0.20), (0, 0.27, -0.14), "wall_b", rot=R(0, 0, 0))      # snout
    mb.box((0.36, 0.014, 0.26), (0, -0.205, -0.14), "steel")                    # back plate
    mb.box((0.26, 0.012, 0.16), (0, 0.326, -0.14), "steel")                     # face plate
    for sx in (-1, 1):
        mb.cyl(0.030, 0.36, (sx * 0.185, 0.0, -0.14), "gunmetal", axis="x", n=10)    # trunnions
        mb.box((0.02, 0.30, 0.03), (sx * 0.176, 0.02, -0.03), "steel")
        for k in range(3):
            mb.cyl(0.011, 0.012, (sx * 0.172, -0.12 + k * 0.14, -0.21), "steel", axis="x", n=6)
    mb.cyl(0.024, 0.30, (0.055, 0.47, -0.165), "gunmetal", axis="y", n=12)      # barrel
    mb.cyl(0.036, 0.11, (0.055, 0.385, -0.165), "gunmetal", axis="y", n=12)     # shroud
    mb.cyl(0.031, 0.03, (0.055, 0.62, -0.165), "gunmetal", axis="y", n=12)      # muzzle brake
    mb.cyl(0.014, 0.012, (0.055, 0.636, -0.165), "black", axis="y", n=8)
    mb.cyl(0.046, 0.03, (-0.075, 0.338, -0.115), "gunmetal", axis="y", n=16)    # the eye
    mb.cyl(0.034, 0.012, (-0.075, 0.356, -0.115), "lens", axis="y", n=16)
    mb.box((0.12, 0.16, 0.14), (-0.235, -0.05, -0.15), "ammobox")               # feed box
    mb.seg((-0.19, 0.05, -0.20), (0.0, 0.22, -0.25), 0.02, 0.02, "steel", n=6)  # feed chute
    finish("turret_head", mb, bevel=0.006, default_scale=1.3)

    # A lump of broken concrete, heavy enough to matter. Origin underneath it.
    mb = MB()
    r = random.Random(23)
    b = len(mb.v)
    mb.ball((0.115, 0.095, 0.075), (0, 0, 0.07), "ceiling", n=9, rings=6)
    for i in range(b, len(mb.v)):
        v = mb.v[i] - Vector((0, 0, 0.07))
        mb.v[i] = Vector((0, 0, 0.07)) + v * r.uniform(0.72, 1.18)
    mb.seg((0.03, 0.0, 0.08), (0.17, 0.03, 0.12), 0.007, 0.007, "bars", n=6)    # a stub of reinforcing bar
    finish("chunk", mb, smooth=18, default_scale=1.6, fix_normals=True)


# ------------------------------------------------------------------ the breaker box and the laser gate
def power():
    # The cabinet, door hanging open. Origin on the wall behind it, at its middle; +Y is out into the room.
    mb = MB()
    mb.box((0.62, 0.02, 0.86), (0, 0.01, 0), "locker")
    for sx in (-1, 1):
        mb.box((0.02, 0.16, 0.86), (sx * 0.30, 0.08, 0), "locker")
    for sz in (-1, 1):
        mb.box((0.62, 0.16, 0.02), (0, 0.08, sz * 0.42), "locker")
    mb.box((0.56, 0.008, 0.80), (0, 0.026, 0), "plate")
    th = math.radians(112)
    hinge = Vector((-0.31, 0.165, 0))
    mb.box((0.60, 0.015, 0.84), hinge + Vector((math.cos(th), math.sin(th), 0)) * 0.30, "locker", rot=R(0, 0, 112))
    mb.box((0.02, 0.03, 0.10), hinge + Vector((math.cos(th), math.sin(th), 0)) * 0.56 + Vector((0.012, 0.008, 0)), "steel", rot=R(0, 0, 112))   # latch
    for z in (-0.3, 0.3):
        mb.cyl(0.012, 0.09, (-0.31, 0.165, z), "steel", n=8)                       # hinges
    mb.box((0.52, 0.014, 0.03), (0, 0.040, -0.06), "steel")                         # rail
    for i in range(6):
        x = (i - 2.5) * 0.082
        mb.box((0.058, 0.07, 0.13), (x, 0.068, -0.06), "black")                      # breaker bodies
        mb.box((0.040, 0.004, 0.022), (x, 0.105, -0.108), "paper")                   # number plates
        mb.seg((x, 0.06, 0.005), (x * 0.25, 0.07, 0.40), 0.007, 0.007, f"cable_{BOX_ORDER[5 - i]}", n=6)   # the wire up from each (the box faces the room, so its left is +X here)
    mb.box((0.50, 0.006, 0.05), (0, 0.032, -0.30), "paper")                         # what is left of the schedule
    mb.cyl(0.055, 0.07, (0, 0.08, 0.45), "gunmetal", n=14)                          # the gland the cables leave by
    mb.box((0.30, 0.004, 0.10), (0, 0.031, 0.30), "ammobox")
    finish("breaker_box", mb, bevel=0.004, default_scale=1.2)

    mb = MB()   # one breaker handle. Origin at its pivot; it sticks out along +Y.
    mb.box((0.024, 0.050, 0.022), (0, 0.025, 0), "steel")
    mb.box((0.030, 0.014, 0.028), (0, 0.052, 0), "lens")
    finish("breaker_handle", mb, bevel=0.003)

    # One post of the laser gate: stands against the wall, lenses facing +Y. Origin at the floor.
    mb = MB()
    mb.box((0.16, 0.12, 0.03), (0, 0.0, 0.015), "steel")
    mb.box((0.085, 0.07, 2.50), (0, 0.0, 1.25), "gunmetal")
    for sx in (-1, 1):
        mb.box((0.012, 0.085, 2.50), (sx * 0.048, 0.0, 1.25), "steel")
    for h in LASER_HEIGHTS:
        mb.cyl(0.034, 0.05, (0, 0.050, h), "gunmetal", axis="y", n=12)
        mb.cyl(0.019, 0.012, (0, 0.078, h), "lens", axis="y", n=12)
        mb.box((0.11, 0.02, 0.012), (0, 0.03, h - 0.06), "steel")
    mb.box((0.17, 0.11, 0.17), (0, 0.0, 2.585), "locker")                           # junction box on top
    mb.cyl(0.022, 0.05, (0, 0.0, 2.69), "gunmetal", n=8)
    finish("laser_post", mb, bevel=0.004, default_scale=1.4)


# ------------------------------------------------------------------ the cistern on -12, its valves on -9, and what guards it
class SMB(MB):
    """The same builder, with everything it is given made larger or smaller about the origin."""
    def __init__(self, s):
        super().__init__()
        self.s = s

    def box(self, size, loc, mat, rot=None):
        super().box([c * self.s for c in size], [c * self.s for c in loc], mat, rot)

    def cyl(self, r, h, loc, mat, axis="z", n=12, r2=None, rot=None, caps=True):
        super().cyl(r * self.s, h * self.s, [c * self.s for c in loc], mat, axis, n, None if r2 is None else r2 * self.s, rot, caps)

    def seg(self, p0, p1, r0, r1, mat, n=8):
        MB.seg(self, p0, p1, r0, r1, mat, n)   # (cyl does the scaling)


def big_head(mb):
    """The head of the tripod, and (smaller) of the things that walk."""
    mb.box((0.62, 0.80, 0.44), (0, 0.0, 0), "wall_b")
    mb.box((0.54, 0.16, 0.36), (0, 0.47, 0), "wall_b")
    mb.box((0.64, 0.016, 0.46), (0, -0.405, 0), "steel")
    mb.box((0.46, 0.014, 0.28), (0, 0.556, 0), "steel")
    mb.box((0.26, 0.36, 0.15), (0, -0.14, 0.295), "ammobox")
    for sx in (-1, 1):
        mb.cyl(0.055, 0.16, (sx * 0.34, 0, 0), "gunmetal", axis="x", n=12)       # trunnions
        mb.box((0.02, 0.56, 0.05), (sx * 0.318, 0.02, 0.17), "steel")
        for k in range(4):
            mb.cyl(0.014, 0.014, (sx * 0.314, -0.28 + k * 0.19, -0.15), "steel", axis="x", n=6)
        mb.cyl(0.046, 1.00, (sx * 0.15, 0.98, -0.07), "gunmetal", axis="y", n=14)   # barrel
        mb.cyl(0.074, 0.36, (sx * 0.15, 0.72, -0.07), "gunmetal", axis="y", n=14)   # shroud
        for k in range(4):
            mb.cyl(0.078, 0.012, (sx * 0.15, 0.60 + k * 0.08, -0.07), "steel", axis="y", n=14)
        mb.cyl(0.064, 0.09, (sx * 0.15, 1.47, -0.07), "gunmetal", axis="y", n=14)   # muzzle brake
        mb.cyl(0.030, 0.012, (sx * 0.15, 1.516, -0.07), "black", axis="y", n=10)
        mb.seg((sx * 0.10, -0.14, 0.24), (sx * 0.15, 0.50, 0.12), 0.03, 0.03, "steel", n=6)   # feed chutes
    mb.cyl(0.090, 0.04, (0, 0.568, 0.085), "gunmetal", axis="y", n=20)              # the eye
    mb.cyl(0.066, 0.014, (0, 0.592, 0.085), "lens", axis="y", n=20)


# The legs of the things that walk. game/scripts/Walker.cs puts them together and has to agree with these.
WALK_THIGH, WALK_SHIN, WALK_ANKLE = 0.56, 0.60, 0.09


def walker():
    # ---- the block the two legs hang from, and what the head turns on. Origin at the middle of the hip axle; it faces +Y.
    mb = MB()
    mb.box((0.34, 0.40, 0.24), (0, -0.02, 0.02), "wall_b")
    mb.box((0.36, 0.016, 0.26), (0, -0.225, 0.02), "steel")
    mb.box((0.30, 0.014, 0.20), (0, 0.186, 0.02), "steel")
    mb.cyl(0.052, 0.62, (0, 0, 0), "gunmetal", axis="x", n=14)                  # the axle
    for sx in (-1, 1):
        mb.cyl(0.085, 0.03, (sx * 0.185, 0, 0), "steel", axis="x", n=16)
        for k in range(4):
            mb.cyl(0.012, 0.012, (sx * 0.176, -0.16 + k * 0.105, 0.11), "steel", axis="x", n=6)
    mb.box((0.26, 0.24, 0.20), (0, -0.20, -0.16), "locker")                      # whatever it runs on, slung behind
    mb.box((0.16, 0.006, 0.08), (0, -0.322, -0.14), "paper")
    mb.cyl(0.10, 0.07, (0, 0, 0.17), "gunmetal", n=16)
    mb.cyl(0.14, 0.022, (0, 0, 0.212), "steel", n=20)                            # the turning ring
    for sx in (-1, 1):                                                           # the yoke the head hangs in
        mb.box((0.03, 0.09, 0.19), (sx * 0.22, 0, 0.31), "gunmetal")
        mb.box((0.14, 0.09, 0.026), (sx * 0.155, 0, 0.228), "gunmetal")
    mb.seg((0.10, -0.20, -0.08), (0.13, -0.05, 0.16), 0.011, 0.011, "black", n=6)
    mb.seg((-0.10, -0.20, -0.08), (-0.13, -0.05, 0.16), 0.011, 0.011, "black", n=6)
    finish("walker_hub", mb, bevel=0.004, smooth=45, default_scale=1.3)

    # ---- thigh. Origin at the hip; it hangs straight down, and the knee is WALK_THIGH below.
    mb = MB()
    mb.cyl(0.075, 0.07, (0, 0, 0), "steel", axis="x", n=14)
    mb.seg((0, 0, 0), (0, 0, -WALK_THIGH), 0.060, 0.048, "gunmetal", n=10)
    mb.box((0.085, 0.12, 0.30), (0, 0.0, -0.20), "wall_b")                       # a slab of the building bolted round it
    mb.box((0.092, 0.126, 0.014), (0, 0, -0.06), "steel")
    mb.box((0.092, 0.126, 0.014), (0, 0, -0.34), "steel")
    mb.ball((0.070, 0.070, 0.070), (0, 0, -WALK_THIGH), "steel", n=12, rings=8)
    mb.seg((0.05, -0.03, -0.06), (0.05, -0.03, -WALK_THIGH + 0.05), 0.010, 0.010, "black", n=6)
    finish("walker_thigh", mb, bevel=0.003, smooth=50, default_scale=1.3)

    # ---- shin. Origin at the knee; the ankle is WALK_SHIN below. The ram that works the knee runs down its back.
    mb = MB()
    mb.seg((0, 0, 0), (0, 0, -WALK_SHIN), 0.046, 0.034, "gunmetal", n=10)
    mb.seg((0, -0.055, -0.06), (0, -0.05, -0.40), 0.018, 0.018, "steel", n=8)
    mb.seg((0, -0.055, -0.10), (0, -0.052, -0.28), 0.027, 0.027, "brass", n=10)
    mb.box((0.03, 0.07, 0.03), (0, -0.03, -0.40), "steel")
    mb.box((0.03, 0.07, 0.03), (0, -0.03, -0.06), "steel")
    mb.ball((0.045, 0.045, 0.045), (0, 0, -WALK_SHIN), "steel", n=10, rings=7)
    finish("walker_shin", mb, bevel=0.002, smooth=50, default_scale=1.3)

    # ---- foot. Origin at the ankle, WALK_ANKLE above the floor. Two toes forward and a spur behind.
    mb = MB()
    z = -WALK_ANKLE
    mb.box((0.10, 0.12, 0.05), (0, 0.0, z + 0.045), "gunmetal")
    for sx in (-1, 1):
        mb.box((0.055, 0.25, 0.035), (sx * 0.055, 0.16, z + 0.022), "gunmetal", rot=R(0, 0, -sx * 14))
        mb.box((0.060, 0.07, 0.012), (sx * 0.083, 0.265, z + 0.006), "steel", rot=R(0, 0, -sx * 14))
    mb.box((0.05, 0.15, 0.03), (0, -0.11, z + 0.02), "gunmetal")
    mb.box((0.056, 0.05, 0.012), (0, -0.165, z + 0.006), "steel")
    mb.cyl(0.03, 0.12, (0, 0, 0), "steel", axis="x", n=10)
    finish("walker_foot", mb, bevel=0.003, default_scale=1.3)

    # ---- and its head: the tripod's, a little over half the size
    mb = SMB(0.55)
    big_head(mb)
    finish("walker_head", mb, bevel=0.004, default_scale=1.3)


def cistern():
    # One 3 m length of railing along X. Origin on the floor under its middle.
    mb = MB()
    for x in (-1.46, -0.49, 0.49, 1.46):
        mb.box((0.045, 0.045, 1.05), (x, 0, 0.525), "bars")
        mb.box((0.11, 0.11, 0.012), (x, 0, 0.006), "steel")
    mb.cyl(0.026, 3.0, (0, 0, 1.06), "steel", axis="x", n=10)
    mb.cyl(0.018, 3.0, (0, 0, 0.56), "steel", axis="x", n=8)
    mb.box((3.0, 0.012, 0.11), (0, 0, 0.065), "bars")
    finish("rail", mb, smooth=60, default_scale=2.0)

    # The tripod. Three legs that have not moved in a long time, and a block of the building's
    # own concrete where they meet. Origin on the floor under the hub; it faces +Y.
    mb = MB()
    H = 3.05
    mb.cyl(0.31, 0.24, (0, 0, H), "wall_b", n=6)
    mb.cyl(0.33, 0.02, (0, 0, H + 0.13), "steel", n=6)
    mb.cyl(0.33, 0.02, (0, 0, H - 0.13), "steel", n=6)
    mb.cyl(0.17, 0.12, (0, 0, H + 0.19), "gunmetal", n=18)
    mb.cyl(0.24, 0.035, (0, 0, H + 0.265), "steel", n=22)                  # the turning ring
    for sx in (-1, 1):                                                      # the yoke the head hangs in
        mb.box((0.05, 0.16, 0.30), (sx * 0.40, 0, H + 0.36), "gunmetal")
        mb.box((0.26, 0.16, 0.04), (sx * 0.29, 0, H + 0.24), "gunmetal")
    mb.cyl(0.06, 0.55, (0, 0, H - 0.38), "gunmetal", n=12)
    mb.box((0.34, 0.30, 0.36), (0, -0.02, H - 0.62), "locker")              # whatever it runs on
    mb.box((0.20, 0.006, 0.12), (0, 0.133, H - 0.60), "paper")
    for k in range(3):
        a = math.radians(270 + 120 * k)
        ca, sa = math.cos(a), math.sin(a)
        hip = Vector((0.27 * ca, 0.27 * sa, H - 0.02))
        knee = Vector((0.98 * ca, 0.98 * sa, 2.02))
        foot = Vector((1.55 * ca, 1.55 * sa, 0.05))
        mb.seg(hip, knee, 0.085, 0.068, "gunmetal", n=10)
        mb.ball((0.105, 0.105, 0.105), knee, "steel", n=12, rings=8)
        mb.seg(knee, foot, 0.066, 0.046, "gunmetal", n=10)
        mb.cyl(0.21, 0.03, (foot.x, foot.y, 0.015), "steel", n=8)            # foot plate, bolted down
        for j in range(4):
            b = a + math.radians(45 + 90 * j)
            mb.cyl(0.018, 0.02, (foot.x + 0.15 * math.cos(b), foot.y + 0.15 * math.sin(b), 0.04), "bars", n=6)
        # the strut that braces each leg, a brass sleeve where it slides
        low = knee + (foot - knee) * 0.42
        top = Vector((0.07 * ca, 0.07 * sa, H - 0.50))
        mb.seg(top, low, 0.022, 0.022, "steel", n=8)
        mb.seg(top + (low - top) * 0.25, top + (low - top) * 0.62, 0.034, 0.034, "brass", n=10)
        mb.seg(knee + Vector((0, 0, 0.09)), hip + Vector((0, 0, -0.16)), 0.013, 0.013, "black", n=6)   # cable
    finish("tripod_legs", mb, bevel=0.004, smooth=50, default_scale=1.3)

    # Its head: twice the ceiling guns in every direction, and two barrels. Origin at the pivot; +Y is where it looks.
    mb = MB()
    big_head(mb)
    finish("tripod_head", mb, bevel=0.007, default_scale=1.3)

    # One line of the valve wall: a painted pipe from floor to header with a gate valve in it.
    # Origin on the floor at the wall face; the wall is on +Y and the wheel's stem points into the room.
    PY = -0.18
    mb = MB()
    mb.cyl(0.07, 2.62, (0, PY, 1.31), "door", n=16, caps=False)
    for z in (0.02, 0.92, 1.38, 2.3):
        mb.cyl(0.108, 0.035, (0, PY, z), "steel", n=16)
        for j in range(6):
            b = math.radians(60 * j + 30)
            mb.cyl(0.011, 0.05, (0.088 * math.cos(b), PY + 0.088 * math.sin(b), z), "bars", n=6)
    for z in (0.5, 2.05):
        mb.box((0.24, 0.20, 0.04), (0, -0.10, z), "bars")
    mb.box((0.21, 0.21, 0.30), (0, PY, 1.15), "gunmetal")                             # valve body
    mb.cyl(0.085, 0.12, (0, PY - 0.16, 1.15), "gunmetal", axis="y", n=14)             # bonnet
    mb.cyl(0.10, 0.02, (0, PY - 0.225, 1.15), "steel", axis="y", n=14)
    mb.cyl(0.018, 0.20, (0, PY - 0.30, 1.15), "brass", axis="y", n=8)                 # stem
    mb.box((0.12, 0.004, 0.08), (0, PY - 0.072, 1.66), "paper")                       # what is left of its label
    finish("valve_pipe", mb, smooth=60, bevel=0.003)

    # The handwheel. Origin at its hub; it turns about Y.
    mb = MB()
    n, r = 18, 0.17
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        mb.seg((r * math.cos(a0), 0, r * math.sin(a0)), (r * math.cos(a1), 0, r * math.sin(a1)), 0.017, 0.017, "door", n=8)
    for k in range(4):
        a = math.pi * k / 2 + math.pi / 4
        mb.seg((0, 0.02, 0), (r * math.cos(a), 0, r * math.sin(a)), 0.012, 0.012, "door", n=6)
    mb.cyl(0.036, 0.05, (0, 0.012, 0), "steel", axis="y", n=10)
    mb.cyl(0.02, 0.02, (0, -0.02, 0), "brass", axis="y", n=6)
    finish("valve_hand", mb, smooth=70)

    # The header the five lines hang from. Origin on the floor at the wall face, under its middle.
    mb = MB()
    mb.cyl(0.095, 5.5, (0, PY, 2.62), "door", axis="x", n=16)
    for x in (-2.75, 2.75):
        mb.cyl(0.125, 0.04, (x, PY, 2.62), "steel", axis="x", n=16)
    for x in (-2.45, 2.45):
        mb.cyl(0.075, 0.40, (x, PY, 2.82), "door", n=14, caps=False)                 # up into the ceiling
        mb.cyl(0.11, 0.03, (x, PY, 2.985), "steel", n=14)
    for x in (-1.9, 0.0, 1.9):
        mb.box((0.05, 0.28, 0.26), (x, -0.14, 2.62), "bars")
    mb.cyl(0.012, 0.10, (0.9, PY, 2.47), "brass", n=6)                                # a gauge that reads nothing
    mb.cyl(0.062, 0.03, (0.9, PY - 0.01, 2.37), "brass", axis="y", n=16)
    mb.cyl(0.054, 0.006, (0.9, PY - 0.028, 2.37), "paper", axis="y", n=16)
    mb.box((0.004, 0.003, 0.04), (0.9, PY - 0.033, 2.385), "black", rot=R(0, 35, 0))
    finish("valve_header", mb, smooth=60, bevel=0.003)

    # The riser the pit drains by: 7 m up the pit wall, past the gallery, to the ceiling. Origin on the pit
    # floor at the wall face; the wall is on +Y.
    mb = MB()
    mb.cyl(0.17, 6.75, (0, -0.26, 3.625), "door", n=18, caps=False)
    for z in (0.5, 2.0, 3.5, 5.0, 6.5):
        mb.cyl(0.225, 0.045, (0, -0.26, z), "steel", n=18)
        mb.box((0.50, 0.30, 0.05), (0, -0.15, z + 0.2), "bars")
    mb.box((0.70, 0.56, 0.42), (0, -0.30, 0.21), "gunmetal")                          # the intake
    for k in range(7):
        mb.box((0.025, 0.02, 0.34), (-0.27 + k * 0.09, -0.59, 0.20), "bars")
    finish("cistern_pipe", mb, smooth=60, bevel=0.004)

    # A bomb somebody made: a tin packed tight, bound with wire, a cap and a stub of fuse.
    # Origin underneath it; it stands upright.
    mb = MB()
    mb.cyl(0.042, 0.115, (0, 0, 0.0575), "can", n=16)
    mb.cyl(0.044, 0.006, (0, 0, 0.003), "steel", n=16)
    mb.cyl(0.044, 0.006, (0, 0, 0.112), "steel", n=16)
    for z in (0.030, 0.058, 0.086):
        mb.cyl(0.0445, 0.007, (0, 0, z), "bars", n=16)                    # wire wound round it
    mb.box((0.012, 0.092, 0.118), (0, 0, 0.058), "black")                  # tape over the seam
    mb.cyl(0.011, 0.03, (0.012, 0, 0.128), "brass", n=10)                  # the cap
    mb.seg((0.012, 0, 0.14), (0.02, 0.012, 0.165), 0.004, 0.004, "paper", n=6)
    mb.seg((0.02, 0.012, 0.165), (0.006, 0.026, 0.178), 0.004, 0.0035, "paper", n=6)
    mb.cyl(0.0045, 0.006, (0.006, 0.026, 0.180), "black", n=6)
    finish("bomb", mb, uv={"can": uv_cyl(0.115, 0.0)}, smooth=60, default_scale=6.0)

    # The keypad on the door to -14. Origin on the door face behind it; it stands out along -Y.
    mb = MB()
    mb.box((0.15, 0.03, 0.25), (0, -0.015, 0), "gunmetal")
    mb.box((0.165, 0.008, 0.265), (0, -0.004, 0), "steel")
    mb.box((0.118, 0.006, 0.05), (0, -0.032, 0.082), "black")                 # the two windows
    mb.box((0.004, 0.008, 0.05), (0, -0.033, 0.082), "gunmetal")
    for r in range(4):
        for c in range(3):
            mb.box((0.03, 0.012, 0.026), ((c - 1) * 0.04, -0.034, 0.03 - r * 0.036), "plate")
    mb.cyl(0.006, 0.008, (0.055, -0.032, 0.112), "lens", axis="y", n=10)      # it has been waiting a long time
    mb.seg((0, -0.01, -0.125), (0.03, 0.0, -0.30), 0.006, 0.006, "black", n=6)
    finish("keypad", mb, bevel=0.002)

    # The grating over the sump in the middle of the pit floor. Origin on the floor.
    mb = MB()
    for s in (-1, 1):
        mb.box((1.30, 0.07, 0.03), (0, s * 0.615, 0.015), "steel")
        mb.box((0.07, 1.30, 0.03), (s * 0.615, 0, 0.015), "steel")
    for k in range(13):
        mb.box((0.022, 1.18, 0.022), (-0.54 + k * 0.09, 0, 0.012), "bars")
    mb.box((1.18, 1.18, 0.004), (0, 0, 0.002), "black")
    finish("drain_grate", mb, bevel=0.002)


def deep():
    # The rifle from the armoury of -14. Barrel along +X; its grip is where the pistol's is, so the same hand holds it.
    mb = MB()
    grip_rot = R(0, 14, 0)
    mb.box((0.040, 0.028, 0.100), (-0.058, 0, -0.040), "grip", rot=grip_rot)
    mb.box((0.200, 0.032, 0.050), (0.020, 0, 0.030), "gunmetal")                 # lower receiver
    mb.box((0.225, 0.036, 0.046), (0.035, 0, 0.076), "gunmetal")                 # upper receiver
    mb.box((0.052, 0.004, 0.016), (0.050, 0.019, 0.074), "black")                # ejection port
    mb.cyl(0.008, 0.012, (-0.010, 0.022, 0.070), "gunmetal", axis="y", n=8)      # forward assist
    mb.cyl(0.005, 0.040, (0.020, 0, 0.046), "steel", axis="y", n=8)              # pins
    mb.cyl(0.005, 0.040, (0.100, 0, 0.040), "steel", axis="y", n=8)
    mb.box((0.004, 0.010, 0.040), (0.012, 0, -0.012), "gunmetal")                # trigger guard
    mb.box((0.052, 0.010, 0.004), (-0.012, 0, -0.031), "gunmetal")
    mb.box((0.005, 0.006, 0.020), (-0.020, 0, -0.008), "gunmetal", rot=R(0, -18, 0))
    mag_rot = R(0, -7, 0)
    mb.box((0.062, 0.026, 0.060), (0.075, 0, -0.010), "gunmetal")                # magazine well
    mb.box((0.056, 0.020, 0.130), (0.084, 0, -0.085), "gunmetal", rot=mag_rot)   # the magazine
    mb.box((0.060, 0.023, 0.008), Vector((0.084, 0, -0.085)) + mag_rot @ Vector((0, 0, -0.066)), "gunmetal", rot=mag_rot)
    for i in range(3):
        mb.box((0.058, 0.0215, 0.004), Vector((0.084, 0, -0.085)) + mag_rot @ Vector((0, 0, -0.035 + i * 0.03)), "gunmetal", rot=mag_rot)
    for x in (-0.050, 0.070):                                                    # carry handle
        mb.box((0.014, 0.020, 0.044), (x, 0, 0.118), "gunmetal")
    mb.box((0.150, 0.020, 0.012), (0.010, 0, 0.142), "gunmetal")
    mb.box((0.022, 0.028, 0.018), (-0.058, 0, 0.152), "gunmetal")                # rear sight
    mb.box((0.004, 0.030, 0.008), (-0.058, 0, 0.165), "black")
    mb.box((0.030, 0.014, 0.010), (-0.088, 0, 0.100), "gunmetal")                # charging handle
    mb.cyl(0.016, 0.200, (-0.170, 0, 0.068), "gunmetal", axis="x", n=12)         # buffer tube
    mb.box((0.150, 0.036, 0.052), (-0.215, 0, 0.062), "black")                   # stock
    mb.box((0.110, 0.034, 0.060), (-0.245, 0, 0.022), "black", rot=R(0, 20, 0))
    mb.box((0.012, 0.040, 0.128), (-0.296, 0, 0.032), "grip")                    # butt plate
    mb.cyl(0.028, 0.270, (0.283, 0, 0.076), "black", axis="x", n=14)             # handguard
    for i in range(7):
        mb.cyl(0.0298, 0.009, (0.170 + i * 0.038, 0, 0.076), "black", axis="x", n=14)
    mb.cyl(0.031, 0.014, (0.150, 0, 0.076), "gunmetal", axis="x", n=14)          # delta ring
    mb.cyl(0.030, 0.008, (0.421, 0, 0.076), "gunmetal", axis="x", n=14)
    mb.cyl(0.0095, 0.230, (0.535, 0, 0.076), "gunmetal", axis="x", n=12)         # barrel
    mb.cyl(0.006, 0.300, (0.300, 0, 0.100), "steel", axis="x", n=8)              # gas tube
    mb.box((0.030, 0.014, 0.058), (0.462, 0, 0.104), "gunmetal")                 # front sight tower
    mb.box((0.044, 0.014, 0.010), (0.462, 0, 0.128), "gunmetal")
    mb.box((0.004, 0.004, 0.018), (0.462, 0, 0.142), "gunmetal")
    mb.cyl(0.012, 0.044, (0.662, 0, 0.076), "gunmetal", axis="x", n=10)          # flash hider
    mb.cyl(0.0056, 0.045, (0.6625, 0, 0.076), "black", axis="x", n=8)
    finish("rifle", mb, bevel=0.0016, default_scale=8.0)

    mb = MB()   # its magazine, on its own: twenty rounds, the top one showing
    rot = R(0, -7, 0)
    mb.box((0.056, 0.020, 0.130), (0, 0, 0), "gunmetal", rot=rot)
    mb.box((0.060, 0.023, 0.008), rot @ Vector((0, 0, -0.066)), "gunmetal", rot=rot)
    for i in range(3):
        mb.box((0.058, 0.0215, 0.004), rot @ Vector((0, 0, -0.035 + i * 0.03)), "gunmetal", rot=rot)
    cartridge(mb, rot @ Vector((-0.004, 0, 0.066)), rot)
    finish("riflemag", mb, bevel=0.0012, smooth=50)

    # A book left open on a desk, face up. Spine along Y, origin on the desk under the gutter.
    mb = MB()
    w, h = 0.150, 0.220
    mb.box((2 * w + 0.014, h + 0.010, 0.003), (0, 0, 0.0015), "cover_petrov")
    for s in (-1, 1):
        for i, (t, inset) in enumerate(((0.007, 0.0), (0.005, 0.004), (0.003, 0.010))):
            z = 0.003 + sum(q[0] for q in ((0.007, 0), (0.005, 0), (0.003, 0))[:i]) + t / 2
            mb.box((w - 0.006 - inset, h - 0.012 - inset, t), (s * (w / 2 + 0.001 - inset / 2), 0, z), "pages", rot=R(0, s * 2.5, 0))
    mb.box((0.006, h - 0.02, 0.004), (0, 0, 0.006), "pages")
    mb.seg((0.05, -0.02, 0.022), (0.13, 0.07, 0.026), 0.0038, 0.0034, "black", n=6)   # the pencil he counted with
    mb.seg((0.13, 0.07, 0.026), (0.139, 0.080, 0.0265), 0.0034, 0.0006, "brass", n=6)
    finish("openbook", mb, bevel=0.0008, smooth=50, default_scale=6.0)

    # One length of sprinkler main with a head on it. Origin on the ceiling over the middle of the cell; it runs along Y.
    mb = MB()
    mb.cyl(0.024, 3.0, (0, 0, -0.11), "door", axis="y", n=10, caps=False)
    for y in (-1.1, 1.1):
        mb.cyl(0.006, 0.10, (0, y, -0.05), "bars", n=6)
        mb.box((0.06, 0.02, 0.012), (0, y, -0.094), "bars")
    mb.cyl(0.030, 0.05, (0, 0, -0.11), "steel", axis="y", n=10)
    mb.cyl(0.013, 0.07, (0, 0, -0.165), "brass", n=8)
    mb.box((0.004, 0.034, 0.040), (0, 0, -0.215), "brass")
    mb.cyl(0.032, 0.005, (0, 0, -0.237), "brass", n=12)
    mb.cyl(0.004, 0.016, (0, 0, -0.205), "lens", n=6)                              # the glass bulb that is supposed to burst
    finish("sprinkler", mb, smooth=60)


def terminal():
    # The computer beside the door to -16: a steel bench bolted to the wall, the box, the monitor on top of it,
    # a keyboard. Origin on the floor at the wall face; it stands out along -Y. game/scripts/Terminal.cs puts
    # the writing on the glass, which is at (0, -0.415, 1.245) and 0.33 x 0.25.
    mb = MB()
    top = 0.92
    mb.box((1.10, 0.72, 0.04), (0, -0.36, top - 0.02), "steel")                     # bench top
    for s in (-1, 1):
        mb.box((0.04, 0.66, top - 0.04), (s * 0.51, -0.35, (top - 0.04) / 2), "locker")
        mb.box((0.10, 0.05, 0.012), (s * 0.51, -0.35, 0.006), "bars")              # feet
    mb.box((0.98, 0.03, 0.50), (0, -0.03, top - 0.30), "locker")                    # back panel
    mb.box((0.98, 0.60, 0.03), (0, -0.34, 0.30), "locker")                          # shelf underneath
    mb.box((0.30, 0.34, 0.22), (-0.26, -0.36, 0.425), "gunmetal")                   # something heavy on it, humming
    for k in range(6):
        mb.box((0.22, 0.004, 0.008), (-0.26, -0.532, 0.36 + k * 0.026), "black")
    mb.cyl(0.03, 0.30, (0.25, -0.36, 0.33), "door", axis="x", n=10)
    # the box
    mb.box((0.46, 0.42, 0.11), (0, -0.25, top + 0.055), "casing")
    mb.box((0.14, 0.006, 0.012), (0.12, -0.462, top + 0.066), "black")              # the slot for a disk
    mb.box((0.14, 0.006, 0.012), (0.12, -0.462, top + 0.034), "black")
    mb.box((0.020, 0.008, 0.008), (0.205, -0.462, top + 0.05), "keys")
    for k in range(7):
        mb.box((0.006, 0.006, 0.07), (-0.20 + k * 0.018, -0.462, top + 0.055), "black")   # vents
    mb.cyl(0.005, 0.008, (-0.045, -0.462, top + 0.03), "lens", axis="y", n=8)       # it has been left on
    # the monitor: a deep body, and a frame standing proud of the glass
    mz = top + 0.11 + 0.012
    mb.box((0.26, 0.20, 0.012), (0, -0.25, mz - 0.006), "keys")                     # its foot
    rings = []
    for y, w, h, dz in ((-0.07, 0.24, 0.20, 0.02), (-0.20, 0.34, 0.28, 0.0), (-0.37, 0.42, 0.345, 0.0)):
        z0 = mz + (0.345 - h) / 2 + dz
        rings.append([(-w / 2, y, z0), (w / 2, y, z0), (w / 2, y, z0 + h), (-w / 2, y, z0 + h)])
    mb.loft(rings, "casing")
    cz = mz + 0.1725 + 0.01
    for s in (-1, 1):
        mb.box((0.045, 0.05, 0.345), (s * 0.1875, -0.395, mz + 0.1725), "casing")
    mb.box((0.33, 0.05, 0.040), (0, -0.395, mz + 0.325), "casing")
    mb.box((0.33, 0.05, 0.055), (0, -0.395, mz + 0.0275), "casing")
    mb.box((0.335, 0.006, 0.255), (0, -0.412, cz), "screen")
    mb.cyl(0.007, 0.010, (0.14, -0.421, mz + 0.026), "keys", axis="y", n=8)         # two knobs nobody has touched
    mb.cyl(0.007, 0.010, (0.115, -0.421, mz + 0.026), "keys", axis="y", n=8)
    mb.box((0.07, 0.002, 0.05), (-0.165, -0.4215, mz + 0.30), "paper", rot=R(0, 6, 0))   # a note stuck to the frame
    # the keyboard, tipped toward whoever is standing there
    kr = R(7, 0, 0)
    kc = Vector((0, -0.585, top + 0.022))
    mb.box((0.44, 0.17, 0.026), kc, "casing", rot=kr)
    for row in range(4):
        for col in range(13):
            if row == 3 and 3 <= col <= 8:
                continue
            mb.box((0.026, 0.026, 0.010), kc + kr @ Vector((-0.186 + col * 0.031, 0.048 - row * 0.032, 0.017)), "keys", rot=kr)
    mb.box((0.18, 0.026, 0.010), kc + kr @ Vector((-0.0155, -0.048, 0.017)), "keys", rot=kr)
    mb.seg((0.15, -0.50, top + 0.012), (0.19, -0.44, top + 0.008), 0.005, 0.005, "black", n=6)
    # the cables: one up the wall and away, and the one that goes to the door
    mb.seg((0.16, -0.05, top + 0.06), (0.16, -0.022, top + 0.40), 0.008, 0.008, "black", n=6)
    mb.seg((0.16, -0.022, top + 0.40), (0.16, -0.022, 2.72), 0.008, 0.008, "black", n=6)
    mb.seg((-0.12, -0.05, top + 0.04), (-0.12, -0.02, 0.50), 0.007, 0.007, "black", n=6)
    for z in (1.6, 2.2):
        mb.box((0.05, 0.012, 0.018), (0.16, -0.012, z), "bars")
    finish("terminal", mb, bevel=0.003, smooth=40, default_scale=1.2)


# ------------------------------------------------------------------ the slide under -16
# All of these numbers are also in game/scripts/Slide.cs: change one, change the other.
SL_RC, SL_HALF, SL_SHAFT, SL_COL = 2.7, 0.62, 3.5, 0.5        # centre line of the trough, half its width, the shaft, the column
SL_K = 4.0 / (2 * math.pi)                                    # metres down for each radian round: 4 m a turn
SL_DROP, SL_END_H = 68.0, 0.15                                # floor of -16 to floor of -17; how high the trough ends above that floor
SL_T0, SL_EIN, SL_EOUT, SL_RUN = -0.5, 0.6, math.pi / 2, 1.6   # where it starts (flat), how long it takes to tip over, to level out, and the run-off
SL_D = SL_DROP - SL_END_H
SL_T1 = (SL_D - SL_K * SL_EOUT / 2) / SL_K + SL_EIN / 2
SL_TE = SL_T1 + SL_EOUT
SL_SEGS, SL_ROW = 48, 0.5                                     # the shaft wall is made of panels this many round and this tall
SL_ROOMS = ((2, 1.9), (5, 4.4), (8, 0.9), (11, 3.4), (14, 5.6))   # the rooms off it: which turn, and how far round


def sl_y(th):
    """Height of the trough's floor (0 at the floor of -16, going down) when you are th radians round."""
    if th <= 0:
        return 0.0
    if th < SL_EIN:
        return -SL_K * th * th / (2 * SL_EIN)
    if th <= SL_T1:
        return -SL_K * (th - SL_EIN / 2)
    if th < SL_TE:
        u = th - SL_T1
        return -(SL_K * (SL_T1 - SL_EIN / 2) + SL_K * (u - u * u / (2 * SL_EOUT)))
    return -SL_D


def sl_pt(r, th, z):
    """Blender point at radius r, th radians round from north going east, height z. (Godot: x = r sin, z = -r cos.)"""
    return Vector((r * math.sin(th), r * math.cos(th), z))


def sl_room(turn, phi):
    """The opening of one room: first and last panel round the shaft, and the height of its floor."""
    c = round(phi / (2 * math.pi / SL_SEGS))
    floor = math.floor((sl_y(2 * math.pi * turn + c * 2 * math.pi / SL_SEGS) + 0.95 - 1.45) / SL_ROW) * SL_ROW
    return c - 3, c + 3, floor


def slide():
    seg = 2 * math.pi / SL_SEGS

    def rz(th):
        return R(0, 0, math.degrees(math.pi / 2 - th))        # local x points outward at th

    # ---- the trough: one length of sheet steel all the way down, round a column
    mb = MB()

    def section(th, grow=0.0, d=0.0):
        """The U of the trough where you are th round (d: metres along the run-off after the end)."""
        ho_f = 1.0
        if th < 0.15:
            ho_f = 0.11
        elif th < 0.7:
            ho_f = 0.11 + 0.89 * (th - 0.15) / 0.55
        hi_f = 1.0
        if d > 0:
            hi_f = ho_f = 1 - 0.85 * d / SL_RUN
        g = grow
        prof = []
        for s, h, side in (
                (-0.62 + 0, 0.36, -1), (-0.62, 0.10, -1), (-0.52, 0.0, 0), (0.52, 0.0, 0), (0.62, 0.10, 1), (0.62, 0.36, 1),
                (0.62, 0.385, 1), (0.68, 0.385, 1), (0.68, 0.33, 1), (0.65, 0.33, 1), (0.65, 0.085, 1), (0.535, -0.03, 0),
                (-0.535, -0.03, 0), (-0.65, 0.085, -1), (-0.65, 0.33, -1), (-0.68, 0.33, -1), (-0.68, 0.385, -1), (-0.62, 0.385, -1)):
            f = ho_f if side > 0 else hi_f if side < 0 else 1.0
            hh = h * f if h > 0 else h
            # the flange at a joint is the same shape a little larger
            if g:
                s += g * (1 if s > 0 else -1) * (1 if abs(s) > 0.6 else 0.3)
                hh += g * (1 if hh > 0.2 else -1 if hh <= 0.0 else 0)
            prof.append((s, hh))
        if d > 0:
            base = sl_pt(SL_RC, SL_TE, sl_y(SL_TE)) + Vector((math.cos(SL_TE), -math.sin(SL_TE), 0)) * d
            o = Vector((math.sin(SL_TE), math.cos(SL_TE), 0))
            return [tuple(base + o * s + Vector((0, 0, h))) for s, h in prof]
        z = sl_y(th)
        return [tuple(sl_pt(SL_RC + s, th, z + h)) for s, h in prof]

    steps = int((SL_TE - SL_T0) / (2 * math.pi / 64)) + 1
    rings = [section(SL_T0 + (SL_TE - SL_T0) * i / steps) for i in range(steps + 1)]
    rings += [section(SL_TE, d=SL_RUN * i / 6) for i in range(1, 7)]
    mb.loft(rings, "steel")
    # the joints: a flange round it every eighth of a turn, bolted
    k = 1
    while k * math.pi / 4 < SL_TE - 0.1:
        th = k * math.pi / 4
        mb.loft([section(th - 0.012, grow=0.022), section(th + 0.012, grow=0.022)], "bars")
        z = sl_y(th)
        for s in (-0.30, 0.0, 0.30):
            mb.cyl(0.012, 0.05, sl_pt(SL_RC + s, th, z - 0.045), "gunmetal", axis="x", n=6, rot=rz(th + math.pi / 2))
        k += 1
    # the back of it, where you get on, and the plate from the ledge across to it
    mb.box((1.36, 0.03, 0.40), sl_pt(SL_RC, SL_T0, 0.185), "steel", rot=rz(SL_T0))
    plate = []
    for i in range(9):
        th = SL_T0 + (0.62 - SL_T0) * i / 8
        plate.append([tuple(sl_pt(SL_RC + 0.64, th, sl_y(th) * 0 + 0.012)), tuple(sl_pt(SL_SHAFT + 0.12, th, 0.012)),
                      tuple(sl_pt(SL_SHAFT + 0.12, th, -0.02)), tuple(sl_pt(SL_RC + 0.64, th, -0.02))])
    mb.loft(plate[:3], "plate")
    # the column, with a collar and an arm out to the trough every quarter turn
    mb.cyl(SL_COL, SL_DROP + 3.0, (0, 0, 3.0 - (SL_DROP + 3.0) / 2), "locker", n=24)
    k = 1
    while k * math.pi / 2 < SL_TE - 0.2:
        th = k * math.pi / 2
        z = sl_y(th) - 0.03
        mb.cyl(SL_COL + 0.05, 0.16, (0, 0, z - 0.07), "bars", n=24)
        mb.box((SL_RC - 0.60 - SL_COL, 0.09, 0.11), sl_pt((SL_COL + SL_RC - 0.60) / 2, th, z - 0.055), "bars", rot=rz(th))
        mb.box((0.10, 1.22, 0.012), sl_pt(SL_RC, th, z - 0.006), "bars", rot=rz(th + math.pi / 2))      # the saddle under the sheet
        mb.seg(sl_pt(SL_COL, th, z - 0.95), sl_pt(SL_RC - 0.75, th, z - 0.10), 0.03, 0.03, "bars", n=8)
        mb.cyl(SL_COL + 0.04, 0.10, (0, 0, z - 0.95), "bars", n=24)
        k += 1
    # a lamp on the column every turn, facing the way you have just come from
    for n_turn in range(17):
        th = 2 * math.pi * n_turn + math.pi
        z = sl_y(th) + 2.0
        mb.box((0.16, 0.10, 0.22), sl_pt(SL_COL + 0.04, th, z), "gunmetal", rot=rz(th + math.pi / 2))
        mb.ball((0.05, 0.06, 0.085), sl_pt(SL_COL + 0.10, th, z), "pilot", n=10, rings=7)
        for dz in (-0.05, 0.0, 0.05):
            mb.box((0.15, 0.012, 0.012), sl_pt(SL_COL + 0.155, th, z + dz), "bars", rot=rz(th + math.pi / 2))
        mb.seg(sl_pt(SL_COL + 0.02, th, z + 0.11), sl_pt(SL_COL + 0.02, th, z + 1.2), 0.012, 0.012, "black", n=6)

    def uv_trough(co, n):
        a = math.atan2(co.x, co.y)
        guess = -co.z / SL_K + SL_EIN / 2
        th = a + 2 * math.pi * round((guess - a) / (2 * math.pi))
        r = math.hypot(co.x, co.y)
        return (th * SL_RC / 1.5, (r - SL_RC + (co.z - sl_y(th))) / 1.5)

    finish("slide", mb, uv={"steel": uv_trough, "locker": uv_tube(3, 1 / 2.0)}, smooth=50, default_scale=1.5, fix_normals=True)

    # ---- the shaft: 64 m of poured wall, with five rooms opening off it
    mb = MB()
    rows = int((SL_DROP - 3.0 - 1.0) / SL_ROW)                 # from under the slab at the top to the ceiling of -17
    top = -1.0
    rooms = [sl_room(t, p) for t, p in SL_ROOMS]

    def open_at(i, zc):
        for a0, a1, fl in rooms:
            if fl <= zc <= fl + 2.5 and (a0 <= i < a1 or a0 <= i - SL_SEGS < a1 or a0 <= i + SL_SEGS < a1):
                return True
        return False

    b = len(mb.v)
    for j in range(rows + 1):
        for i in range(SL_SEGS):
            mb.v.append(sl_pt(SL_SHAFT, i * seg, top - j * SL_ROW))
    wall = mb.mi("wall_b")
    for j in range(rows):
        for i in range(SL_SEGS):
            if open_at(i, top - (j + 0.5) * SL_ROW):
                continue
            i2 = (i + 1) % SL_SEGS
            mb.f.append([b + j * SL_SEGS + i, b + (j + 1) * SL_SEGS + i, b + (j + 1) * SL_SEGS + i2, b + j * SL_SEGS + i2])
            mb.m.append(wall)
    # a steel band where each lift of concrete met the next
    for j in range(0, rows, 8):
        z = top - j * SL_ROW
        ring = [[tuple(sl_pt(SL_SHAFT - 0.03, i * seg, z + dz)) for i in range(SL_SEGS)] for dz in (0.05, -0.05)]
        bb = len(mb.v)
        for rr in ring:
            mb.v.extend(Vector(q) for q in rr)
        km = mb.mi("bars")
        for i in range(SL_SEGS):
            if open_at(i, z + 0.01) or open_at(i, z - 0.01):
                continue
            i2 = (i + 1) % SL_SEGS
            mb.f.append([bb + i, bb + SL_SEGS + i, bb + SL_SEGS + i2, bb + i2])
            mb.m.append(km)
    # the rooms: a floor, a ceiling, three walls, and the thickness of the shaft wall round the opening
    for a0, a1, fl in rooms:
        phi = (a0 + a1) / 2 * seg
        o = Vector((math.sin(phi), math.cos(phi), 0))
        tv = Vector((math.cos(phi), -math.sin(phi), 0))
        near, far, half, high = 3.55, 8.0, 2.2, 2.5

        def P(oo, tt, zz):
            return tuple(o * oo + tv * tt + Vector((0, 0, fl + zz)))
        mb.quad([P(near, -half, 0), P(near, half, 0), P(far, half, 0), P(far, -half, 0)], "floor")
        mb.quad([P(near, -half, high), P(far, -half, high), P(far, half, high), P(near, half, high)], "ceiling")
        mb.quad([P(far, -half, 0), P(far, half, 0), P(far, half, high), P(far, -half, high)], "wall_c")
        mb.quad([P(near, -half, 0), P(far, -half, 0), P(far, -half, high), P(near, -half, high)], "wall_a")
        mb.quad([P(near, half, 0), P(near, half, high), P(far, half, high), P(far, half, 0)], "wall_a")
        # the reveal: from each panel edge of the opening back to the room
        for i in range(a0, a1):
            p0, p1 = sl_pt(SL_SHAFT, i * seg, 0), sl_pt(SL_SHAFT, (i + 1) * seg, 0)
            t0, t1 = p0.dot(tv), p1.dot(tv)
            mb.quad([(p0.x, p0.y, fl), (p1.x, p1.y, fl), P(near, t1, 0), P(near, t0, 0)], "floor")
            mb.quad([(p0.x, p0.y, fl + high), P(near, t0, high), P(near, t1, high), (p1.x, p1.y, fl + high)], "ceiling")
        for i, sgn in ((a0, 1), (a1, -1)):
            p = sl_pt(SL_SHAFT, i * seg, 0)
            t = p.dot(tv)
            q = [(p.x, p.y, fl), P(near, t, 0), P(near, t, high), (p.x, p.y, fl + high)]
            mb.quad(q if sgn > 0 else q[::-1], "wall_a")
            # and the bit of front wall you can see past the corner
            q = [P(near, t, 0), P(near, -half * sgn, 0), P(near, -half * sgn, high), P(near, t, high)]
            mb.quad(q if sgn > 0 else q[::-1], "wall_a")
        # a rail across the opening, because somebody once thought of it
        for zz in (0.55, 1.05):
            for i in range(a0, a1):
                mb.seg(sl_pt(SL_SHAFT + 0.05, i * seg, fl + zz), sl_pt(SL_SHAFT + 0.05, (i + 1) * seg, fl + zz), 0.022, 0.022, "bars", n=6)
        for i in (a0, (a0 + a1) // 2, a1):
            mb.seg(sl_pt(SL_SHAFT + 0.05, i * seg, fl), sl_pt(SL_SHAFT + 0.05, i * seg, fl + 1.05), 0.025, 0.025, "bars", n=6)

    def uv_shaft(co, n):
        r = math.hypot(co.x, co.y)
        if r > SL_SHAFT + 0.2 and abs(n.z) < 0.5:
            return ((co.x * n.y - co.y * n.x) / 3.0, co.z / 3.0)      # a room wall: true scale along it
        return ((math.atan2(co.x, co.y) / (2 * math.pi)) % 1.0 * 7.0, co.z / 3.0)
    uv_shaft.wrap = 7.0

    import bmesh
    obj = finish("shaft", mb, uv={"wall_a": uv_shaft, "wall_b": uv_shaft, "wall_c": uv_shaft}, smooth=50, default_scale=1 / 2.0)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
    bm.to_mesh(obj.data)
    bm.free()

    # ---- the slab the shaft goes through: 9 m square, a metre thick, with a round hole. Used at the top and at the bottom.
    mb = MB()
    n = SL_SEGS

    def edge(th):
        sx, cy = math.sin(th), math.cos(th)
        m = 4.5 / max(abs(sx), abs(cy))
        return (sx * m, cy * m)
    for i in range(n):
        a, a2 = i * seg, (i + 1) * seg
        c0, c1 = sl_pt(SL_SHAFT, a, 0), sl_pt(SL_SHAFT, a2, 0)
        e0, e1 = edge(a), edge(a2)
        mb.quad([(c0.x, c0.y, 0), (e0[0], e0[1], 0), (e1[0], e1[1], 0), (c1.x, c1.y, 0)], "floor")
        mb.quad([(c0.x, c0.y, -1), (c1.x, c1.y, -1), (e1[0], e1[1], -1), (e0[0], e0[1], -1)], "ceiling")
        mb.quad([(c0.x, c0.y, 0), (c1.x, c1.y, 0), (c1.x, c1.y, -1), (c0.x, c0.y, -1)], "wall_b")
    obj = finish("shaft_slab", mb, uv={"wall_b": uv_shaft}, smooth=50, default_scale=1 / 1.5)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
    bm.to_mesh(obj.data)
    bm.free()

    # ---- the railing round the hole at the top, with the gap in it where you get on
    mb = MB()
    rr = SL_SHAFT + 0.06
    posts = [i for i in range(n) if not (i * seg > 2 * math.pi - 0.70 or i * seg < 0.72)]
    for i in posts:
        if i % 2 == 0 or i in (posts[0], posts[-1]):
            mb.seg(sl_pt(rr, i * seg, 0), sl_pt(rr, i * seg, 1.08), 0.024, 0.024, "bars", n=8)
            mb.cyl(0.05, 0.012, sl_pt(rr, i * seg, 0.006), "bars", n=8)
    for a, b2 in zip(posts, posts[1:]):
        for zz in (0.55, 1.08):
            mb.seg(sl_pt(rr, a * seg, zz), sl_pt(rr, b2 * seg, zz), 0.02 if zz < 1 else 0.026, 0.02 if zz < 1 else 0.026, "bars", n=8)
        mb.box((0.012, seg * rr + 0.01, 0.10), sl_pt(rr, (a + 0.5) * seg, 0.05), "bars", rot=rz((a + 0.5) * seg))   # a kick plate
    finish("slide_rail", mb, smooth=50, default_scale=1.5)

    # ---- the two walls of lights: nineteen in a row, fifteen in a column. Origin on the floor at the wall face.
    for name, count, down in (("lights_across", 19, False), ("lights_down", 15, True)):
        mb = MB()
        pitch = 0.13
        if down:
            zs = [2.55 - i * pitch for i in range(count)]
            xs = [0.0] * count
            mb.box((0.085, 0.04, pitch * (count - 1) + 0.16), (0, -0.02, (zs[0] + zs[-1]) / 2), "locker")
            mb.seg((0, -0.03, zs[0] + 0.07), (0, -0.03, 2.98), 0.011, 0.011, "bars", n=8)
        else:
            xs = [(i - (count - 1) / 2) * pitch for i in range(count)]
            zs = [1.55] * count
            mb.box((pitch * (count - 1) + 0.16, 0.04, 0.085), (0, -0.02, 1.55), "locker")
            mb.seg((xs[-1] + 0.06, -0.03, 1.55), (xs[-1] + 0.14, -0.03, 1.55), 0.011, 0.011, "bars", n=8)
            mb.seg((xs[-1] + 0.14, -0.03, 1.55), (xs[-1] + 0.14, -0.03, 2.98), 0.011, 0.011, "bars", n=8)
            for zz in (1.9, 2.5):
                mb.box((0.04, 0.008, 0.016), (xs[-1] + 0.14, -0.012, zz), "bars")
        for x, z in zip(xs, zs):
            mb.cyl(0.030, 0.016, (x, -0.048, z), "gunmetal", axis="y", n=12)
            mb.cyl(0.021, 0.012, (x, -0.060, z), "bars", axis="y", n=12)
            mb.ball((0.017, 0.017, 0.017), (x, -0.064, z), "pilot", n=10, rings=7)
        finish(name, mb, bevel=0.0015, smooth=50, default_scale=1.5)


# ------------------------------------------------------------------ level -17: the computer room, the elevator and its box
# Where the glass of each screen is, is also in game/scripts/Elevator.cs (Screens): change one, change the other.
LIFT_TERMS = [-0.24, -0.13, -0.02, 0.09, 0.30]       # L1 L2 L3 N and the ground bar, across the box
LIFT_RAIL_Z, LIFT_GLAND = 1.16, (-0.10, -0.07, 1.90)   # game/scripts/Elevator.cs draws the wires between these


def seventeen():
    # ---- a desk against the wall with two flat monitors, a keyboard and the machine under it. Origin on the floor at the wall face.
    mb = MB()
    top = 0.74
    mb.box((1.60, 0.75, 0.03), (0, -0.375, top - 0.015), "plastic_grey")
    for sx in (-1, 1):
        mb.box((0.04, 0.68, top - 0.03), (sx * 0.76, -0.375, (top - 0.03) / 2), "steel")
        mb.box((0.06, 0.72, 0.02), (sx * 0.76, -0.375, 0.01), "steel")
    mb.box((1.48, 0.018, 0.34), (0, -0.05, 0.50), "plastic_grey")
    mb.box((1.30, 0.10, 0.05), (0, -0.10, top - 0.07), "plastic_dark")                 # the tray the cables lie in
    for sx, ang in ((-0.31, 12), (0.31, -12)):
        rot = R(0, 0, ang)
        c = Vector((sx, -0.26, 0))
        mb.box((0.24, 0.17, 0.012), c + Vector((0, 0.02, top + 0.006)), "plastic_dark", rot=rot)
        mb.box((0.045, 0.03, 0.20), c + rot @ Vector((0, 0.035, 0)) + Vector((0, 0, top + 0.10)), "plastic_dark", rot=rot)
        mb.box((0.56, 0.024, 0.335), c + Vector((0, 0, 1.085)), "plastic_dark", rot=rot)
        mb.box((0.535, 0.004, 0.31), c + rot @ Vector((0, -0.0125, 0)) + Vector((0, 0, 1.085)), "glass_dark", rot=rot)
        mb.box((0.10, 0.02, 0.10), c + rot @ Vector((0, 0.022, 0)) + Vector((0, 0, 1.06)), "plastic_dark", rot=rot)
    kr = R(4, 0, 2)
    kc = Vector((0.02, -0.53, top + 0.012))
    mb.box((0.43, 0.14, 0.016), kc, "plastic_dark", rot=kr)
    for row in range(5):
        mb.box((0.40, 0.019, 0.006), kc + kr @ Vector((0, 0.05 - row * 0.025, 0.011)), "keys", rot=kr)
    mb.ball((0.031, 0.05, 0.018), (0.34, -0.53, top + 0.014), "plastic_dark", n=12, rings=7)
    mb.box((0.24, 0.20, 0.003), (0.34, -0.53, top + 0.0015), "black")
    mb.box((0.19, 0.44, 0.42), (-0.52, -0.38, 0.23), "plastic_dark")                    # the tower
    mb.box((0.15, 0.006, 0.36), (-0.52, -0.603, 0.23), "gunmetal")
    mb.cyl(0.007, 0.006, (-0.47, -0.607, 0.40), "led_blue", axis="y", n=8)
    mb.box((0.012, 0.004, 0.004), (-0.50, -0.607, 0.40), "led_green")
    mb.box((0.11, 0.005, 0.012), (-0.52, -0.607, 0.34), "black")
    for i in range(3):                                                                   # cables down the back
        mb.seg((-0.3 + i * 0.3, -0.07, top - 0.06), (-0.45, -0.12, 0.42), 0.006, 0.006, "black", n=5)
    mb.box((0.21, 0.297, 0.002), (-0.52, -0.50, top + 0.001), "paper", rot=R(0, 0, 14))
    mb.cyl(0.038, 0.09, (0.58, -0.30, top + 0.045), "plastic_grey", n=12)               # a mug nobody is coming back for
    finish("pc_desk", mb, bevel=0.003, smooth=40, default_scale=1.0)

    # ---- two big flat screens on brackets above head height, tipped down. Origin on the floor at the wall face.
    mb = MB()
    tilt = R(10, 0, 0)
    for sx in (-0.50, 0.50):
        c = Vector((sx, -0.07, 2.0))
        mb.box((0.92, 0.03, 0.54), c, "plastic_dark", rot=tilt)
        mb.box((0.89, 0.004, 0.51), c + tilt @ Vector((0, -0.016, 0)), "glass_dark", rot=tilt)
        mb.box((0.20, 0.07, 0.20), (sx, -0.03, 2.0), "gunmetal")
        mb.seg((sx, -0.02, 2.2), (sx, -0.02, 2.98), 0.008, 0.008, "black", n=5)
    finish("wall_screens", mb, bevel=0.003, smooth=40)

    # ---- the big screen. Origin on the floor at the wall face, under its middle.
    mb = MB()
    mb.box((5.74, 0.07, 2.14), (0, -0.045, 1.65), "plastic_dark")
    mb.box((5.60, 0.004, 2.00), (0, -0.082, 1.65), "glass_dark")
    for x in (-2.0, 0.0, 2.0):
        mb.box((0.16, 0.02, 1.2), (x, -0.008, 1.65), "gunmetal")
        mb.seg((x, -0.02, 2.72), (x, -0.02, 2.98), 0.012, 0.012, "black", n=6)
    mb.box((0.30, 0.012, 0.05), (2.5, -0.086, 0.61), "plastic_grey")                     # the maker's plate nobody can read
    mb.cyl(0.006, 0.004, (2.74, -0.083, 0.61), "led_green", axis="y", n=8)
    finish("big_screen", mb, bevel=0.004, smooth=40)

    # ---- a rack of machines. Origin on the floor at the wall face; its doors are toward -Y.
    mb = MB()
    mb.box((0.60, 0.95, 2.00), (0, -0.495, 1.0), "plastic_dark")
    mb.box((0.62, 0.97, 0.04), (0, -0.495, 2.02), "gunmetal")
    for sx in (-1, 1):
        mb.box((0.03, 0.02, 1.96), (sx * 0.285, -0.975, 1.0), "gunmetal")
    rr = random.Random(17)
    for u in range(15):
        z = 0.14 + u * 0.125
        kind = rr.random()
        if kind < 0.15:
            mb.box((0.52, 0.006, 0.105), (0, -0.972, z), "black")                         # an empty bay
            continue
        mb.box((0.52, 0.012, 0.105), (0, -0.975, z), "gunmetal" if kind < 0.7 else "plastic_grey")
        mb.box((0.30, 0.004, 0.06), (-0.08, -0.983, z), "black")
        for j in range(rr.randint(2, 6)):
            mb.box((0.011, 0.004, 0.011), (0.12 + j * 0.022, -0.983, z + rr.choice((-0.025, 0.0, 0.025))), rr.choice(("led_green", "led_green", "led_green", "led_amber", "led_blue")))
    for x in (-0.15, 0.0, 0.15):
        mb.seg((x, -0.40, 2.04), (x * 0.4, -0.25, 2.98), 0.014, 0.014, "black", n=6)
    finish("server_rack", mb, bevel=0.003, smooth=40)

    # ---- a chair on five castors. Origin on the floor under the column.
    mb = MB()
    for i in range(5):
        a = i * 2 * math.pi / 5
        mb.seg((0, 0, 0.09), (0.30 * math.cos(a), 0.30 * math.sin(a), 0.055), 0.022, 0.017, "plastic_dark", n=6)
        mb.cyl(0.028, 0.03, (0.30 * math.cos(a), 0.30 * math.sin(a), 0.028), "black", axis="x", n=10, rot=R(0, 0, math.degrees(a) + 90))
    mb.cyl(0.028, 0.34, (0, 0, 0.26), "steel", n=10)
    mb.box((0.46, 0.46, 0.07), (0, 0, 0.465), "black")
    mb.box((0.30, 0.30, 0.03), (0, 0, 0.42), "plastic_dark")
    mb.box((0.06, 0.03, 0.34), (0, 0.24, 0.60), "plastic_dark", rot=R(-8, 0, 0))
    mb.box((0.42, 0.05, 0.50), (0, 0.27, 0.90), "black", rot=R(-8, 0, 0))
    for sx in (-1, 1):
        mb.box((0.03, 0.03, 0.20), (sx * 0.25, 0.04, 0.58), "plastic_dark")
        mb.box((0.05, 0.26, 0.03), (sx * 0.25, 0.02, 0.69), "plastic_dark")
    finish("office_chair", mb, bevel=0.006, smooth=40)

    # ---- the elevator. Origin on the floor at the middle of the car; the doors are toward -Y.
    mb = MB()   # the wall the doors are in
    for sx in (-1, 1):
        mb.box((0.90, 0.20, 3.0), (sx * 1.05, -1.40, 1.5), "locker")
        mb.box((0.07, 0.24, 2.10), (sx * 0.635, -1.40, 1.05), "steel")
    mb.box((1.20, 0.20, 0.90), (0, -1.40, 2.55), "locker")
    mb.box((1.34, 0.24, 0.07), (0, -1.40, 2.135), "steel")
    mb.box((1.20, 0.22, 0.012), (0, -1.40, 0.006), "plate")
    mb.box((0.11, 0.012, 0.24), (0.85, -1.506, 1.10), "steel")                          # the plate the call button is on
    mb.cyl(0.026, 0.012, (0.85, -1.516, 1.10), "gunmetal", axis="y", n=14)
    mb.box((0.36, 0.03, 0.14), (0, -1.512, 2.38), "plastic_dark")                        # where the number shows, outside
    mb.box((0.36, 0.03, 0.14), (0, -1.288, 2.30), "plastic_dark")                        # and inside
    finish("lift_front", mb, bevel=0.004, smooth=40, default_scale=1.3)

    mb = MB()   # one leaf of the doors. Origin at the bottom of its middle.
    mb.box((0.61, 0.04, 2.10), (0, 0, 1.05), "steel")
    mb.box((0.50, 0.006, 1.90), (0, -0.022, 1.07), "steel")
    mb.box((0.012, 0.05, 2.10), (0.299, 0, 1.05), "black")
    mb.box((0.012, 0.05, 2.10), (-0.299, 0, 1.05), "black")
    finish("lift_leaf", mb, bevel=0.003, smooth=40, default_scale=0.9)

    mb = MB()   # the inside of the car
    for sx in (-1, 1):
        mb.box((0.02, 2.58, 2.5), (sx * 1.29, 0.0, 1.25), "steel")
        mb.box((0.70, 0.02, 2.5), (sx * 0.95, -1.29, 1.25), "steel")
        mb.seg((sx * 1.22, -0.95, 0.95), (sx * 1.22, 1.05, 0.95), 0.02, 0.02, "bars", n=8)
        for y in (-0.8, 0.9):
            mb.seg((sx * 1.22, y, 0.95), (sx * 1.28, y, 0.95), 0.012, 0.012, "bars", n=6)
        mb.box((0.012, 2.58, 0.22), (sx * 1.275, 0, 0.11), "gunmetal")
        for y in (-0.43, 0.43):
            mb.box((0.006, 0.008, 2.5), (sx * 1.278, y, 1.25), "black")
        mb.box((0.50, 1.60, 0.012), (sx * 0.62, 0, 2.494), "tube")
    mb.box((2.60, 0.02, 2.5), (0, 1.29, 1.25), "steel")
    mb.box((1.20, 0.02, 0.42), (0, -1.29, 2.31), "steel")
    mb.seg((-1.05, 1.22, 0.95), (1.05, 1.22, 0.95), 0.02, 0.02, "bars", n=8)
    for x in (-0.9, 0.9):
        mb.seg((x, 1.22, 0.95), (x, 1.28, 0.95), 0.012, 0.012, "bars", n=6)
    for x in (-0.43, 0.43):
        mb.box((0.008, 0.006, 2.5), (x, 1.278, 1.25), "black")
    mb.box((2.60, 0.012, 0.22), (0, 1.275, 0.11), "gunmetal")
    mb.box((2.60, 2.60, 0.05), (0, 0, 2.525), "locker")
    mb.box((2.60, 2.60, 0.012), (0, 0, 0.006), "plate")
    mb.box((0.26, 0.014, 0.66), (-0.95, -1.273, 1.27), "gunmetal")                      # the panel the buttons are on
    mb.box((0.20, 0.004, 0.06), (-0.95, -1.264, 1.55), "paper")
    finish("lift_cab", mb, bevel=0.003, smooth=40, default_scale=1.1)

    # ---- the elevator's supply box, as somebody left it. Origin on the floor at the wall face.
    mb = MB()
    cz = 1.40
    mb.box((0.80, 0.02, 1.10), (0, -0.01, cz), "locker")
    for sx in (-1, 1):
        mb.box((0.02, 0.24, 1.10), (sx * 0.39, -0.12, cz), "locker")
    for sz in (-1, 1):
        mb.box((0.80, 0.24, 0.02), (0, -0.12, cz + sz * 0.54), "locker")
    mb.box((0.72, 0.008, 1.00), (0, -0.026, cz), "plate")
    th = math.radians(118)
    hinge = Vector((-0.40, -0.245, cz))
    out = Vector((math.cos(th), -math.sin(th), 0))
    mb.box((0.78, 0.016, 1.08), hinge + out * 0.39 + Vector((0, 0, -0.035)), "locker", rot=R(0, 5, -118))   # the door, off its top hinge
    mb.cyl(0.013, 0.10, (-0.40, -0.245, cz - 0.38), "steel", n=8)
    mb.box((0.60, 0.012, 0.035), (-0.02, -0.036, LIFT_RAIL_Z), "steel")                  # the rail the terminals sit on
    names = 0
    for i, x in enumerate(LIFT_TERMS[:4]):
        mb.box((0.085, 0.07, 0.10), (x, -0.07, LIFT_RAIL_Z), "plastic_grey")
        mb.cyl(0.013, 0.012, (x, -0.108, LIFT_RAIL_Z + 0.02), "brass", axis="y", n=10)
        mb.box((0.06, 0.004, 0.022), (x, -0.107, LIFT_RAIL_Z - 0.032), "paper")
    gx = LIFT_TERMS[4]
    mb.box((0.13, 0.022, 0.035), (gx, -0.045, LIFT_RAIL_Z), "copper")                    # the ground bar
    for dx in (-0.04, 0.0, 0.04):
        mb.cyl(0.009, 0.012, (gx + dx, -0.06, LIFT_RAIL_Z), "brass", axis="y", n=8)
    mb.box((0.18, 0.11, 0.30), (0.22, -0.08, 1.66), "black")                             # the disconnect
    mb.box((0.14, 0.004, 0.05), (0.22, -0.137, 1.78), "paper")
    mb.box((0.22, 0.12, 0.18), (-0.18, -0.085, 1.62), "plastic_grey")                    # the contactor
    mb.box((0.16, 0.02, 0.06), (-0.18, -0.15, 1.62), "black")
    for dx in (-0.06, 0.0, 0.06):
        mb.cyl(0.008, 0.01, (-0.18 + dx, -0.148, 1.69), "brass", axis="y", n=8)
        mb.seg((-0.18 + dx, -0.10, 1.53), (LIFT_TERMS[0] + 0.11 + dx, -0.06, LIFT_RAIL_Z + 0.34), 0.005, 0.005, "black", n=5)
    mb.box((0.12, 0.09, 0.12), (0.0, -0.07, 1.62), "plastic_dark")                       # the relay that watches the phases
    mb.cyl(0.006, 0.006, (0.03, -0.117, 1.65), "gunmetal", axis="y", n=8)
    mb.cyl(0.045, 0.10, (LIFT_GLAND[0], LIFT_GLAND[1], 1.97), "gunmetal", n=14)          # the gland, and the conduit up from it
    mb.cyl(0.032, 1.0, (LIFT_GLAND[0], LIFT_GLAND[1], 2.50), "gunmetal", n=12)
    mb.cyl(0.026, 0.9, (0.39 + 0.45, -0.06, 1.75), "gunmetal", axis="x", n=10)           # and the one away to the motor
    # what the last attempt did to it
    mb.box((0.34, 0.003, 0.30), (0.0, -0.032, LIFT_RAIL_Z + 0.10), "black", rot=R(0, 12, 0))
    mb.box((0.20, 0.003, 0.42), (0.26, -0.033, LIFT_RAIL_Z + 0.16), "black", rot=R(0, -20, 0))
    mb.box((0.5, 0.2, 0.004), (0.05, -0.12, cz + 0.552), "black")
    mb.box((0.30, 0.004, 0.14), (-0.16, -0.031, 1.02), "ammobox")
    finish("lift_box", mb, bevel=0.004, smooth=40, default_scale=1.2)

    mb = MB()   # the handle of the disconnect. Origin at its pivot; it sticks out along -Y.
    mb.box((0.05, 0.09, 0.03), (0, -0.045, 0), "steel")
    mb.box((0.07, 0.03, 0.05), (0, -0.10, 0), "lens")
    finish("lift_handle", mb, bevel=0.004)


def under():
    # ---- a laptop, open. Black, and nothing written on it. Origin under the middle of its base; the screen is at the back (+Y).
    mb = MB()
    mb.box((0.36, 0.25, 0.016), (0, 0, 0.008), "plastic_dark")
    mb.box((0.30, 0.11, 0.003), (0, 0.035, 0.0170), "keys")                         # the keys, and the pad under them
    for row in range(5):
        mb.box((0.30, 0.004, 0.0035), (0, -0.012 + row * 0.022, 0.0172), "plastic_dark")
    mb.box((0.11, 0.065, 0.002), (0, -0.075, 0.0165), "black")
    mb.cyl(0.006, 0.34, (0, 0.122, 0.016), "plastic_dark", axis="x", n=8)             # hinge
    tilt = R(-18, 0, 0)                                                              # leaning back from upright
    up = tilt @ Vector((0, 0, 1))
    c = Vector((0, 0.122, 0.016)) + up * 0.118
    mb.box((0.36, 0.008, 0.236), c, "plastic_dark", rot=tilt)
    mb.box((0.335, 0.002, 0.205), c + tilt @ Vector((0, -0.0048, 0.004)), "glass_dark", rot=tilt)
    mb.box((0.006, 0.0022, 0.004), c + tilt @ Vector((0, -0.0048, 0.112)), "black", rot=tilt)       # the camera
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.cyl(0.008, 0.003, (sx * 0.15, sy * 0.10, 0.0015), "black", n=8)
    mb.box((0.012, 0.004, 0.006), (-0.181, 0.05, 0.008), "steel")                    # a socket in its side
    mb.cyl(0.002, 0.0015, (0.15, -0.105, 0.0165), "led_blue", n=6)
    finish("laptop", mb, bevel=0.002, default_scale=1.0)

    # ---- the box CRUC speaks for. Origin on the floor at the wall face; the wall is on +Y. One conduit in, four out.
    mb = MB()
    mb.box((0.76, 0.24, 1.20), (0, -0.12, 1.45), "locker")
    mb.box((0.70, 0.012, 1.12), (0, -0.246, 1.45), "gunmetal")                       # the door of it
    mb.box((0.74, 0.02, 0.03), (0, -0.25, 2.03), "steel")
    mb.box((0.74, 0.02, 0.03), (0, -0.25, 0.87), "steel")
    for sz in (1.05, 1.85):
        mb.cyl(0.012, 0.03, (-0.335, -0.255, sz), "steel", axis="x", n=8)             # hinges
    mb.box((0.035, 0.03, 0.14), (0.31, -0.262, 1.50), "steel")                       # the handle, with a lock through it
    mb.cyl(0.02, 0.012, (0.31, -0.28, 1.44), "brass", axis="y", n=10)
    mb.box((0.60, 0.006, 0.20), (0, -0.253, 1.27), "plastic_dark")                   # where the lamps are
    mb.box((0.36, 0.006, 0.22), (0, -0.253, 1.80), "paper")
    mb.cyl(0.050, 0.95, (-0.22, -0.12, 2.52), "gunmetal", n=14)                       # the supply
    mb.cyl(0.062, 0.05, (-0.22, -0.12, 2.07), "steel", n=14)
    for k in range(4):
        x = -0.02 + k * 0.10
        mb.cyl(0.022, 0.95, (x, -0.12, 2.52), "gunmetal", n=10)
        mb.cyl(0.030, 0.04, (x, -0.12, 2.065), "steel", n=10)
    mb.cyl(0.018, 0.30, (-0.38 - 0.15, -0.10, 1.00), "gunmetal", axis="x", n=8)       # and the lead away to the machine
    mb.cyl(0.026, 0.03, (-0.385, -0.10, 1.00), "steel", axis="x", n=10)
    for sx in (-1, 1):
        for sz in (0.90, 2.00):
            mb.cyl(0.012, 0.012, (sx * 0.33, -0.253, sz), "steel", axis="y", n=6)
    finish("cruc_box", mb, bevel=0.004, smooth=40, default_scale=1.2)


# The laboratory's assistant, on -23. game/scripts/Robot.cs hinges it together and has to agree with these.
BOT_THIGH, BOT_SHIN, BOT_UPPER, BOT_FORE = 0.50, 0.56, 0.44, 0.42
BOT_SHOULDER = (0.25, 0.62)      # out from the middle, and up from the hips
BOT_NECK = 0.76
BOT_MUZZLE = (0.0, 0.075, -0.76)


def robot():
    S, G, ST = "shell", "gunmetal", "steel"

    def ellipse(z, hw, hd, y=0.0, n=18, power=0.8):
        ring = []
        for j in range(n):
            a = 2 * math.pi * j / n
            ca, sa = math.cos(a), math.sin(a)
            ring.append((hw * math.copysign(abs(ca) ** power, ca), y + hd * math.copysign(abs(sa) ** power, sa), z))
        return ring

    # ---- torso. Origin at the middle of the hips; it faces +Y. A narrow waist of bare spine, and a chest too small for the arms.
    mb = MB()
    mb.loft([ellipse(-0.07, 0.10, 0.075), ellipse(-0.03, 0.150, 0.095), ellipse(0.04, 0.155, 0.095), ellipse(0.085, 0.10, 0.07)], S)
    mb.cyl(0.040, 0.30, (0, 0, 0), G, axis="x", n=12)                              # the hip axle
    for sx in (-1, 1):
        mb.ball((0.066, 0.066, 0.066), (sx * 0.115, 0, 0), ST, n=12, rings=8)
    for k in range(6):                                                              # the spine, and what runs up either side of it
        mb.cyl(0.046 if k % 2 == 0 else 0.034, 0.036, (0, -0.01, 0.105 + k * 0.038), G if k % 2 == 0 else ST, n=12)
    for sx in (-1, 1):
        mb.seg((sx * 0.07, 0.03, 0.07), (sx * 0.085, 0.035, 0.34), 0.011, 0.011, "black", n=6)
        mb.seg((sx * 0.06, -0.06, 0.07), (sx * 0.10, -0.07, 0.36), 0.014, 0.014, ST, n=8)   # two rams that bend it
        mb.seg((sx * 0.06, -0.06, 0.07), (sx * 0.085, -0.066, 0.24), 0.021, 0.021, "brass", n=10)
    mb.loft([ellipse(0.30, 0.10, 0.075), ellipse(0.36, 0.165, 0.110), ellipse(0.50, 0.215, 0.128, 0.008), ellipse(0.61, 0.205, 0.112), ellipse(0.675, 0.13, 0.085, -0.005), ellipse(0.70, 0.07, 0.06, -0.01)], S)
    mb.box((0.012, 0.012, 0.28), (0, 0.128, 0.48), ST)                              # the seam the chest opens on
    for sx in (-1, 1):
        for sz in (0.40, 0.56):
            mb.cyl(0.010, 0.012, (sx * 0.10, 0.118, sz), ST, axis="y", n=6)
    mb.box((0.085, 0.004, 0.05), (-0.105, 0.124, 0.555), "paper", rot=R(0, 0, 9))  # what it is, typed on a label
    mb.cyl(0.012, 0.010, (0.11, 0.122, 0.59), "led_amber", axis="y", n=8)
    mb.cyl(0.048, 0.50, (0, -0.005, BOT_SHOULDER[1]), G, axis="x", n=12)           # the yoke the arms hang from
    for sx in (-1, 1):
        mb.ball((0.072, 0.072, 0.072), (sx * BOT_SHOULDER[0], -0.005, BOT_SHOULDER[1]), ST, n=12, rings=8)
        mb.box((0.11, 0.15, 0.022), (sx * 0.225, -0.005, BOT_SHOULDER[1] + 0.078), S, rot=R(0, sx * 14, 0))
    mb.box((0.25, 0.085, 0.27), (0, -0.155, 0.47), "locker")                        # whatever it runs on
    mb.box((0.26, 0.012, 0.02), (0, -0.20, 0.585), ST)
    mb.box((0.26, 0.012, 0.02), (0, -0.20, 0.355), ST)
    for k in range(5):
        mb.box((0.17, 0.006, 0.012), (0, -0.20, 0.40 + k * 0.032), "black")
    mb.seg((0.09, -0.17, 0.60), (0.03, -0.05, 0.73), 0.012, 0.012, "black", n=6)
    mb.seg((-0.09, -0.17, 0.60), (-0.03, -0.05, 0.73), 0.012, 0.012, "black", n=6)
    mb.cyl(0.036, 0.09, (0, -0.01, 0.725), G, n=12)                                 # neck
    mb.cyl(0.046, 0.016, (0, -0.01, 0.765), ST, n=12)
    finish("robot_torso", mb, bevel=0.003, smooth=50, default_scale=1.2, fix_normals=True)

    # ---- head. Origin at the top of the neck. No face: a dark plate where one would be, and one strip of light across it.
    mb = MB()
    mb.ball((0.094, 0.118, 0.128), (0, -0.005, 0.125), S, n=18, rings=12)
    mb.ball((0.078, 0.052, 0.100), (0, 0.078, 0.112), "glass_dark", n=16, rings=10)
    mb.box((0.118, 0.010, 0.012), (0, 0.1255, 0.128), "visor")
    mb.cyl(0.030, 0.205, (0, -0.005, 0.105), ST, axis="x", n=12)                    # where ears would be
    mb.cyl(0.018, 0.215, (0, -0.005, 0.105), "black", axis="x", n=8)
    mb.cyl(0.040, 0.03, (0, -0.005, 0.012), G, n=12)
    mb.seg((0.03, -0.09, 0.02), (0.045, -0.085, 0.10), 0.008, 0.008, "black", n=6)
    finish("robot_head", mb, bevel=0.0, smooth=60, default_scale=1.2, fix_normals=True)

    # ---- upper arm. Origin at the shoulder; it hangs straight down, and the elbow is BOT_UPPER below.
    mb = MB()
    mb.seg((0, 0, 0), (0, 0, -BOT_UPPER), 0.040, 0.034, G, n=10)
    mb.loft([ellipse(-0.07, 0.036, 0.040, n=12), ellipse(-0.11, 0.050, 0.055, n=12), ellipse(-0.30, 0.044, 0.048, n=12), ellipse(-0.34, 0.032, 0.036, n=12)], S)
    mb.ball((0.047, 0.047, 0.047), (0, 0, -BOT_UPPER), ST, n=12, rings=8)
    mb.seg((0.0, -0.05, -0.08), (0.0, -0.045, -BOT_UPPER + 0.05), 0.008, 0.008, "black", n=6)
    finish("robot_upper_arm", mb, bevel=0.002, smooth=55, default_scale=1.2, fix_normals=True)

    # ---- forearm and hand. Origin at the elbow; the wrist is BOT_FORE below. Three fingers and a thumb.
    def forearm(name, gun):
        mb = MB()
        mb.seg((0, 0, 0), (0, 0, -BOT_FORE), 0.034, 0.027, G, n=10)
        mb.loft([ellipse(-0.05, 0.030, 0.034, n=12), ellipse(-0.09, 0.044, 0.046, n=12), ellipse(-0.27, 0.036, 0.038, n=12), ellipse(-0.31, 0.027, 0.030, n=12)], S)
        mb.seg((0, -0.042, -0.06), (0, -0.036, -0.36), 0.009, 0.009, ST, n=8)
        mb.seg((0, -0.042, -0.08), (0, -0.038, -0.24), 0.015, 0.015, "brass", n=8)
        mb.ball((0.032, 0.032, 0.032), (0, 0, -BOT_FORE), ST, n=10, rings=7)
        mb.box((0.070, 0.030, 0.085), (0, -0.004, -BOT_FORE - 0.060), S)           # the palm
        if gun:
            # the fingers are shut round a grip. The gun lies along the arm, over the hand: it points where the arm points.
            for k in range(3):
                mb.seg((-0.026 + k * 0.026, 0.012, -BOT_FORE - 0.100), (-0.026 + k * 0.026, 0.048, -BOT_FORE - 0.085), 0.010, 0.009, G, n=6)
                mb.seg((-0.026 + k * 0.026, 0.048, -BOT_FORE - 0.085), (-0.026 + k * 0.026, 0.050, -BOT_FORE - 0.045), 0.009, 0.008, G, n=6)
            mb.seg((0.036, 0.0, -BOT_FORE - 0.035), (0.030, 0.045, -BOT_FORE - 0.050), 0.010, 0.009, G, n=6)
            z0 = -BOT_FORE - 0.065
            mb.box((0.030, 0.105, 0.042), (0, 0.030, z0), "plastic_dark", rot=R(-8, 0, 0))     # grip
            mb.box((0.034, 0.050, 0.290), (0, BOT_MUZZLE[1], z0 - 0.085), G)                    # the body of it
            mb.box((0.036, 0.012, 0.130), (0, BOT_MUZZLE[1] + 0.027, z0 - 0.02), ST)
            mb.cyl(0.011, 0.07, (0, BOT_MUZZLE[1], BOT_MUZZLE[2] + 0.035), G, n=10)             # barrel
            mb.cyl(0.0065, 0.004, (0, BOT_MUZZLE[1], BOT_MUZZLE[2] - 0.001), "black", n=8)
            mb.box((0.026, 0.150, 0.034), (0, -0.045, z0 - 0.075), "plastic_dark", rot=R(-6, 0, 0))   # a long magazine
            mb.box((0.006, 0.014, 0.010), (0, BOT_MUZZLE[1] + 0.032, z0 - 0.215), ST)           # sights
            mb.box((0.014, 0.012, 0.010), (0, BOT_MUZZLE[1] + 0.032, z0 + 0.05), ST)
        else:
            for k in range(3):
                x = -0.026 + k * 0.026
                mb.seg((x, 0.0, -BOT_FORE - 0.100), (x, 0.012, -BOT_FORE - 0.150), 0.010, 0.009, G, n=6)
                mb.seg((x, 0.012, -BOT_FORE - 0.150), (x, 0.034, -BOT_FORE - 0.190), 0.009, 0.007, G, n=6)
                mb.ball((0.011, 0.011, 0.011), (x, 0.012, -BOT_FORE - 0.150), ST, n=8, rings=5)
            mb.seg((-0.036, 0.0, -BOT_FORE - 0.035), (-0.052, 0.03, -BOT_FORE - 0.085), 0.010, 0.008, G, n=6)
        finish(name, mb, bevel=0.002, smooth=55, default_scale=1.2, fix_normals=True)

    forearm("robot_forearm_gun", True)
    forearm("robot_forearm", False)

    # ---- thigh. Origin at the hip; the knee is BOT_THIGH below.
    mb = MB()
    mb.seg((0, 0, 0), (0, 0, -BOT_THIGH), 0.052, 0.042, G, n=10)
    mb.loft([ellipse(-0.06, 0.048, 0.050, n=14), ellipse(-0.11, 0.066, 0.070, 0.006, n=14), ellipse(-0.33, 0.056, 0.060, 0.004, n=14), ellipse(-0.39, 0.040, 0.044, n=14)], S)
    mb.ball((0.056, 0.056, 0.056), (0, 0, -BOT_THIGH), ST, n=12, rings=8)
    mb.box((0.075, 0.020, 0.07), (0, 0.052, -BOT_THIGH + 0.005), S)                # a cap over the knee
    mb.seg((0.03, -0.05, -0.08), (0.03, -0.048, -BOT_THIGH + 0.06), 0.009, 0.009, "black", n=6)
    finish("robot_thigh", mb, bevel=0.002, smooth=55, default_scale=1.2, fix_normals=True)

    # ---- shin and foot. Origin at the knee; the sole is BOT_SHIN below.
    mb = MB()
    az = -BOT_SHIN + 0.065
    mb.seg((0, 0, 0), (0, 0, az), 0.042, 0.030, G, n=10)
    mb.loft([ellipse(-0.07, 0.040, 0.044, 0.004, n=14), ellipse(-0.12, 0.054, 0.058, 0.004, n=14), ellipse(-0.34, 0.040, 0.044, n=14), ellipse(-0.40, 0.030, 0.034, n=14)], S)
    mb.seg((0, -0.050, -0.08), (0, -0.040, -0.42), 0.009, 0.009, ST, n=8)
    mb.seg((0, -0.050, -0.10), (0, -0.044, -0.27), 0.016, 0.016, "brass", n=8)
    mb.ball((0.036, 0.036, 0.036), (0, 0, az), ST, n=10, rings=7)
    mb.box((0.085, 0.215, 0.040), (0, 0.045, -BOT_SHIN + 0.022), S)
    mb.box((0.088, 0.050, 0.012), (0, 0.130, -BOT_SHIN + 0.006), ST)
    mb.box((0.088, 0.050, 0.012), (0, -0.04, -BOT_SHIN + 0.006), ST)
    finish("robot_shin", mb, bevel=0.002, smooth=55, default_scale=1.2, fix_normals=True)

    # ---- where it is kept. Origin on the floor at the wall face; the wall is on +Y. A frame to stand in, and what charges it.
    mb = MB()
    mb.box((0.96, 0.60, 0.035), (0, -0.30, 0.0175), ST)
    for sx in (-1, 1):
        mb.box((0.06, 0.09, 2.16), (sx * 0.44, -0.05, 1.08), G)
        mb.box((0.06, 0.42, 0.05), (sx * 0.44, -0.26, 2.13), G)
        mb.box((0.035, 0.30, 0.035), (sx * 0.44, -0.20, 1.02), ST, rot=R(0, 0, 0))   # two arms that close on it
        mb.cyl(0.02, 0.07, (sx * 0.44, -0.36, 1.02), "brass", axis="x", n=10)
    mb.box((0.94, 0.06, 0.06), (0, -0.05, 2.16), G)
    mb.box((0.80, 0.02, 1.70), (0, -0.012, 1.10), "locker")
    mb.box((0.30, 0.10, 0.46), (0.68, -0.05, 1.32), "locker")                      # the box beside it
    mb.box((0.24, 0.006, 0.16), (0.68, -0.103, 1.43), "plastic_dark")
    mb.box((0.20, 0.006, 0.09), (0.68, -0.103, 1.22), "paper")
    for k, m in enumerate(("led_amber", "led_green", "led_amber")):
        mb.cyl(0.010, 0.008, (0.61 + k * 0.07, -0.107, 1.44), m if k != 1 else "black", axis="y", n=8)
    mb.seg((0.54, -0.05, 1.20), (0.30, -0.10, 1.62), 0.016, 0.016, "black", n=8)   # the lead that goes into its back
    mb.seg((0.30, -0.10, 1.62), (0.06, -0.16, 1.50), 0.016, 0.016, "black", n=8)
    mb.cyl(0.026, 0.05, (0.04, -0.17, 1.49), ST, axis="y", n=10)
    mb.cyl(0.03, 0.90, (0.68, -0.05, 2.02), G, n=10)
    finish("robot_dock", mb, bevel=0.003, smooth=40, default_scale=1.2)


# ------------------------------------------------------------------ level -24: the test hall, seven metres high, and the grid over it
def tall():
    # The wall from three metres up to seven. Origin on the floor, on the middle of the wall under it.
    mb = MB()
    mb.box((3.0, 0.24, 4.0), (0, 0, 5.0), "wall_b")
    for s in (-1, 1):
        mb.box((0.19, 0.38, 4.0), (s * 1.405, 0, 5.0), "wall_a")                      # half a pilaster at each end: two make one
    mb.box((3.0, 0.34, 0.22), (0, 0, 3.11), "ceiling")                               # where one pour stopped and the next began
    mb.box((3.0, 0.30, 0.34), (0, 0, 6.83), "ceiling")
    finish("tall_wall", mb, uv={"wall_b": uv_wall(), "wall_a": uv_wall(0.31)}, bevel=0.012, default_scale=1 / 2.0)

    # The same wall over the windows of the control room, which stand a metre and a half up: from 4.5 m to seven.
    mb = MB()
    mb.box((3.0, 0.24, 2.5), (0, 0, 5.75), "wall_b")
    for s in (-1, 1):
        mb.box((0.19, 0.38, 2.5), (s * 1.405, 0, 5.75), "wall_a")
    mb.box((3.0, 0.30, 0.34), (0, 0, 6.83), "ceiling")
    finish("tall_top", mb, uv={"wall_b": uv_wall(), "wall_a": uv_wall(0.31)}, bevel=0.012, default_scale=1 / 2.0)

    # A metre and a half of wall: what the control room stands on, and what closes its stair in above three metres.
    mb = MB()
    mb.box((3.0, 0.24, 1.5), (0, 0, 0.75), "wall_b")
    finish("wall_half", mb, uv={"wall_b": uv_wall()})

    # The stair up to the control room: a metre and a half over one cell, climbing toward +X. Origin: the middle of the cell, on the floor.
    mb = MB()
    for i in range(10):
        top = 0.15 * (i + 1)
        mb.box((0.30, 2.76, top), (-1.5 + 0.3 * i + 0.15, 0, top / 2), "floor")
        mb.box((0.035, 2.76, 0.012), (-1.5 + 0.3 * i + 0.02, 0, top + 0.004), "plate")   # a steel nosing on every tread
    slope = math.degrees(math.atan2(1.5, 3.0))
    for s in (-1, 1):
        mb.cyl(0.022, 3.30, (0, s * 1.30, 0.75 + 0.92), "steel", axis="x", n=10, rot=R(0, -slope, 0))
        for k in range(4):
            x = -1.3 + k * 0.85
            z = (x + 1.5) * 0.5 + 0.92
            mb.box((0.03, 0.09, 0.03), (x, s * 1.345, z), "bars")
    finish("ctrl_stair", mb, bevel=0.008, smooth=50, default_scale=1 / 1.5)

    mb = MB()
    mb.quad([(-1.5, 1.5, 7), (1.5, 1.5, 7), (1.5, -1.5, 7), (-1.5, -1.5, 7)], "ceiling")
    for s in (-1, 1):
        mb.box((3.0, 0.26, 0.46), (0, s * 1.37, 6.77), "ceiling")
        mb.box((0.26, 2.48, 0.46), (s * 1.37, 0, 6.77), "ceiling")
    finish("tall_ceiling", mb, default_scale=1 / 2.0, bevel=0.012)

    # The wall of the control room, with the window in it. The glass is put in by the game.
    mb = MB()
    mb.box((3.0, 0.24, 0.95), (0, 0, 0.475), "wall_a")
    mb.box((3.0, 0.24, 0.75), (0, 0, 2.625), "wall_a")
    for s in (-1, 1):
        mb.box((0.35, 0.24, 1.30), (s * 1.325, 0, 1.60), "wall_a")
        mb.box((0.05, 0.30, 1.30), (s * 1.125, 0, 1.60), "door")
        for side in (-1, 1):
            mb.box((0.10, 0.016, 1.42), (s * 1.17, side * 0.128, 1.60), "door")
    for z in (0.975, 2.225):
        mb.box((2.30, 0.30, 0.05), (0, 0, z), "door")
        for side in (-1, 1):
            mb.box((2.44, 0.016, 0.10), (0, side * 0.128, z + (0.045 if z > 1.6 else -0.045)), "door")
            for i in range(10):
                mb.cyl(0.011, 0.008, (-1.08 + i * 0.24, side * 0.138, z + (0.045 if z > 1.6 else -0.045)), "steel", axis="y", n=8)
    mb.box((0.05, 0.12, 1.20), (0, 0, 1.60), "door")                                  # the bar down the middle
    for side in (-1, 1):
        mb.box((2.20, 0.012, 0.03), (0, side * 0.03, 1.015), "black")                 # the rubber the glass sits in
        mb.box((2.20, 0.012, 0.03), (0, side * 0.03, 2.185), "black")
        for s in (-1, 1):
            for z in (1.15, 1.60, 2.05):
                mb.cyl(0.011, 0.008, (s * 1.17, side * 0.138, z), "steel", axis="y", n=8)
    finish("window_wall", mb, uv={"wall_a": uv_wall()}, bevel=0.004, default_scale=1.0)

    # One of the masts the grid climbs. Origin on the floor, on the middle of the wall; the hall is on -Y.
    mb = MB()
    mb.box((0.30, 0.03, 0.30), (0, -0.135, 0.15), "steel")
    mb.box((0.13, 0.10, 6.55), (0, -0.17, 3.40), "gunmetal")
    for sx in (-1, 1):
        mb.box((0.012, 0.13, 6.55), (sx * 0.071, -0.175, 3.40), "steel")
    for i in range(64):
        mb.box((0.05, 0.022, 0.045), (0, -0.228, 0.30 + i * 0.10), "steel")           # the rack
    for z in (0.6, 1.8, 3.0, 4.2, 5.4, 6.5):
        mb.box((0.30, 0.05, 0.09), (0, -0.145, z), "locker")
        for sx in (-1, 1):
            mb.cyl(0.013, 0.012, (sx * 0.12, -0.175, z), "steel", axis="y", n=6)
    mb.box((0.30, 0.22, 0.26), (0, -0.23, 6.80), "locker")                            # the motor, at the top of it
    mb.cyl(0.07, 0.10, (0, -0.39, 6.80), "gunmetal", axis="y", n=14)
    mb.cyl(0.018, 0.36, (0.10, -0.20, 6.74), "gunmetal", axis="x", n=8)
    finish("grid_mast", mb, bevel=0.003, smooth=40, default_scale=1.4)

    # Three metres of the rail that rides on them: an emitter every 75 cm, looking across the hall (-Y). Origin at the height of the beams.
    mb = MB()
    mb.box((3.0, 0.10, 0.15), (0, -0.33, 0), "gunmetal")
    for sz in (-1, 1):
        mb.box((3.0, 0.15, 0.012), (0, -0.33, sz * 0.081), "steel")
    mb.cyl(0.015, 3.0, (0, -0.30, 0.115), "black", axis="x", n=8, caps=False)          # the loom along the top of it
    mb.cyl(0.010, 3.0, (0, -0.335, 0.108), "cable_0", axis="x", n=6, caps=False)
    for k in range(4):
        x = -1.5 + k * 0.75
        mb.box((0.13, 0.05, 0.13), (x, -0.40, 0), "locker")
        mb.cyl(0.044, 0.09, (x, -0.455, 0), "gunmetal", axis="y", n=14)
        for j in range(3):
            mb.cyl(0.056, 0.008, (x, -0.43 - j * 0.022, 0), "steel", axis="y", n=14)   # fins: they run hot
        mb.cyl(0.024, 0.012, (x, -0.504, 0), "lens", axis="y", n=12)
        mb.seg((x, -0.40, 0.06), (x, -0.31, 0.11), 0.007, 0.007, "black", n=6)
    # the truck that holds it to the mast, behind it
    mb.box((0.24, 0.07, 0.24), (0, -0.265, 0), "steel")
    for sz in (-1, 1):
        mb.cyl(0.035, 0.05, (0, -0.25, sz * 0.085), "gunmetal", axis="x", n=12)
    finish("grid_rail", mb, bevel=0.003, smooth=40, default_scale=1.4)

    # The button. Origin on the wall behind it, at its middle; it faces -Y.
    mb = MB()
    mb.box((0.22, 0.09, 0.36), (0, -0.045, 0), "locker")
    mb.box((0.19, 0.006, 0.33), (0, -0.092, 0), "gunmetal")
    mb.cyl(0.066, 0.022, (0, -0.105, -0.03), "steel", axis="y", n=18)
    mb.cyl(0.050, 0.034, (0, -0.128, -0.03), "button_red", axis="y", n=18)
    mb.cyl(0.058, 0.010, (0, -0.148, -0.03), "button_red", axis="y", n=18)
    mb.cyl(0.026, 0.016, (0, -0.100, 0.115), "gunmetal", axis="y", n=12)               # what the lamp sits in
    mb.box((0.15, 0.004, 0.035), (0, -0.096, -0.135), "paper")
    for sx in (-1, 1):
        for sz in (-1, 1):
            mb.cyl(0.008, 0.008, (sx * 0.085, -0.097, sz * 0.155), "steel", axis="y", n=6)
    mb.cyl(0.017, 1.30, (0, -0.035, 0.83), "gunmetal", n=10)                           # the conduit up from it
    mb.cyl(0.024, 0.03, (0, -0.035, 0.195), "steel", n=10)
    for z in (0.6, 1.2):
        mb.box((0.07, 0.012, 0.03), (0, -0.035, z), "steel")
    finish("grid_button", mb, bevel=0.003, smooth=40, default_scale=1.4)


def last():
    """Level -25: the picture and the envelope, the screen on its stand, the cage, the jaws. And what is at the top:
    the car and the jacket of a suit."""

    def outward(mb, start, inward=False):
        """Turn the faces added since `start` so that they face out of the shell they make (or into it)."""
        vol = 0.0
        for f in mb.f[start:]:
            a = mb.v[f[0]]
            for i in range(1, len(f) - 1):
                vol += a.dot(mb.v[f[i]].cross(mb.v[f[i + 1]]))
        if (vol < 0) != inward:
            for k in range(start, len(mb.f)):
                mb.f[k] = list(reversed(mb.f[k]))

    def spline(vals, t):
        i = min(int(t), len(vals) - 2)
        f = t - i
        p0, p1, p2, p3 = vals[max(i - 1, 0)], vals[i], vals[i + 1], vals[min(i + 2, len(vals) - 1)]
        return 0.5 * (2 * p1 + (p2 - p0) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f * f + (3 * p1 - p0 - 3 * p2 + p3) * f ** 3)

    def sp(c, p):
        return math.copysign(abs(c) ** p, c)

    # ---- the picture: 3 by 4, in a narrow dark frame that leans back on a strut. It faces -Y.
    PW, PH, LEAN = 0.105, 0.140, 12
    tilt = R(LEAN, 0, 0)
    mb = MB()
    up = tilt @ Vector((0, 0, 1))
    c = Vector((0, 0, 0.012)) + up * (PH / 2 + 0.012)
    mb.box((PW + 0.024, 0.010, PH + 0.024), c, "frame_wood", rot=tilt)
    face = c + tilt @ Vector((0, -0.0056, 0))
    mb.box((PW, 0.0012, PH), face, "ramesh", rot=tilt)
    for sx in (-1, 1):
        mb.box((0.013, 0.006, PH + 0.026), c + tilt @ Vector((sx * (PW / 2 + 0.0065), -0.006, 0)), "frame_wood", rot=tilt)
    for sz in (-1, 1):
        mb.box((PW + 0.026, 0.006, 0.013), c + tilt @ Vector((0, -0.006, sz * (PH / 2 + 0.0065))), "frame_wood", rot=tilt)
    mb.box((0.030, 0.004, 0.125), (0, 0.047, 0.060), "frame_wood", rot=R(-22, 0, 0))

    def uv_photo(co, n):
        q = tilt.inverted() @ (Vector(co) - c)
        return (0.5 + q.x / PW, 0.5 + q.z / PH)
    finish("photo_frame", mb, uv={"ramesh": uv_photo}, bevel=0.0012)

    # ---- the envelope: slit along the top, and the flap left standing a little
    mb = MB()
    mb.box((0.220, 0.110, 0.0032), (0, 0, 0.0016), "envelope")
    mb.box((0.220, 0.050, 0.0010), (0, 0.055 + 0.022, 0.0125), "envelope", rot=R(28, 0, 0))
    mb.box((0.216, 0.106, 0.0006), (0, 0, 0.0035), "envelope")
    finish("envelope", mb, bevel=0.0004)

    # ---- the screen: a large flat one on a stand with castors, the kind that is wheeled into a meeting. It faces -Y.
    mb = MB()
    mb.box((1.13, 0.060, 0.666), (0, -0.008, 1.50), "plastic_dark")
    mb.box((1.066, 0.004, 0.602), (0, -0.040, 1.50), "glass_dark")
    for sx in (-1, 1):
        mb.box((0.030, 0.014, 0.666), (sx * 0.550, -0.043, 1.50), "plastic_dark")
    for sz in (-1, 1):
        mb.box((1.13, 0.014, 0.030), (0, -0.043, 1.50 + sz * 0.318), "plastic_dark")
    mb.box((0.006, 0.004, 0.006), (0.50, -0.051, 1.186), "led_green")
    mb.box((0.30, 0.050, 0.30), (0, 0.040, 1.46), "plastic_grey")                 # the bracket behind it
    for sx in (-1, 1):
        mb.box((0.050, 0.030, 1.55), (sx * 0.10, 0.075, 0.855), "steel")          # two uprights
        mb.box((0.060, 0.78, 0.040), (sx * 0.36, 0.0, 0.085), "steel")            # feet, front to back
        for sy in (-1, 1):
            mb.cyl(0.030, 0.024, (sx * 0.36, sy * 0.35, 0.030), "tyre", axis="x", n=12)
            mb.box((0.020, 0.036, 0.040), (sx * 0.36, sy * 0.35, 0.052), "steel")
    mb.box((0.78, 0.060, 0.040), (0, 0.075, 0.085), "steel")
    mb.box((0.62, 0.30, 0.016), (0, 0.02, 0.86), "plastic_grey")                  # a shelf, with the box that plays the thing
    mb.box((0.30, 0.20, 0.045), (0.08, 0.02, 0.891), "plastic_dark")
    mb.box((0.006, 0.003, 0.006), (0.19, -0.081, 0.891), "led_amber")
    mb.seg((0.0, 0.085, 0.92), (0.02, 0.070, 1.35), 0.006, 0.006, "black", n=6)
    finish("tv_stand", mb, bevel=0.003, smooth=40)

    # ---- the cage: a goods lift of the old kind. Sheet to the waist, lattice above it, a plate floor, and a gate that folds.
    # 2.5 m square inside and 2.5 m high; the way out is -Y, 1.26 m wide.
    def lattice(mb, a, ux, uz, wd, ht, pitch=0.17, r=0.0045):
        """Flat bars crossing on the diagonal, filling a rectangle that starts at `a` and runs wd along ux and ht along uz."""
        a, ux, uz = Vector(a), Vector(ux), Vector(uz)
        k = -int(ht / pitch) - 1
        while k * pitch < wd:
            c0 = k * pitch
            p0, p1 = (max(c0, 0.0), max(-c0, 0.0)), (min(wd, ht + c0), min(ht, wd - c0))
            if p1[0] - p0[0] > 0.02:
                mb.seg(a + ux * p0[0] + uz * p0[1], a + ux * p1[0] + uz * p1[1], r, r, "bars", n=4)
                mb.seg(a + ux * (wd - p0[0]) + uz * p0[1], a + ux * (wd - p1[0]) + uz * p1[1], r, r, "bars", n=4)
            k += 1

    mb = MB()
    mb.box((2.50, 2.50, 0.050), (0, 0, -0.025), "plate")
    mb.box((2.56, 2.56, 0.060), (0, 0, -0.080), "steel")
    mb.box((2.50, 2.50, 0.030), (0, 0, 2.485), "locker")
    mb.box((0.90, 0.20, 0.045), (0, 0, 2.448), "milk")                             # the lamp in the roof
    mb.box((0.96, 0.26, 0.020), (0, 0, 2.466), "steel")
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.box((0.060, 0.060, 2.47), (sx * 1.22, sy * 1.22, 1.235), "steel")
    Z = Vector((0, 0, 1))
    sides = [((-1.19, 1.235, 0), (1, 0, 0), 2.38), ((-1.235, -1.19, 0), (0, 1, 0), 2.38), ((1.235, -1.19, 0), (0, 1, 0), 2.38),
             ((-1.19, -1.235, 0), (1, 0, 0), 0.56), ((0.63, -1.235, 0), (1, 0, 0), 0.56)]
    for a, ux, wd in sides:
        a, ux = Vector(a), Vector(ux)
        mid = a + ux * wd / 2
        thick = (wd, 0.012, 1) if ux.x else (0.012, wd, 1)
        mb.box((thick[0], thick[1], 0.96), mid + Z * 0.52, "locker")
        for z, hgt in ((1.02, 0.045), (2.44, 0.045), (0.035, 0.05)):
            mb.box((wd if ux.x else 0.035, 0.035 if ux.x else wd, hgt), mid + Z * z, "steel")
        lattice(mb, a + Z * 1.04, ux, Z, wd, 1.38)
    for sx in (-1, 1):                                                              # the posts the gate shuts against
        mb.box((0.050, 0.050, 2.44), (sx * 0.655, -1.235, 1.22), "steel")
    mb.box((2.50, 0.050, 0.14), (0, -1.235, 2.39), "steel")                        # and the track it hangs from
    mb.cyl(0.018, 2.30, (0, 1.17, 1.02), "steel", axis="x", n=10)                  # a rail to hold on to
    for sx in (-1, 1):
        mb.cyl(0.010, 0.06, (sx * 1.0, 1.20, 1.02), "steel", axis="y", n=8)
    mb.box((0.018, 0.13, 0.30), (-1.222, -0.62, 1.34), "brass")                    # the plate the button is on
    finish("lift_cage", mb, bevel=0.003, smooth=40, default_scale=1.0)

    mb = MB()
    GX0, GX1, GY = -0.63, 0.63, -1.285
    n_bar = 9
    for k in range(n_bar):
        x = GX0 + 0.02 + (GX1 - GX0 - 0.04) * k / (n_bar - 1)
        mb.box((0.016, 0.008, 2.26), (x, GY, 1.17), "bars")
    # the scissor work is below the waist and over the head: at the height of the eyes there are only the bars
    for z0, ht in ((0.10, 0.84), (1.98, 0.30)):
        lattice(mb, (GX0 + 0.02, GY - 0.008, z0), (1, 0, 0), Z, GX1 - GX0 - 0.04, ht, pitch=0.21, r=0.005)
    mb.box((1.26, 0.022, 0.030), (0, GY, 2.30), "steel")
    mb.box((1.26, 0.022, 0.030), (0, GY, 0.045), "steel")
    mb.box((0.035, 0.030, 2.28), (GX0 + 0.02, GY, 1.17), "steel")
    mb.box((0.020, 0.050, 0.12), (GX0 + 0.02, GY - 0.03, 1.15), "brass")
    for x in (-0.4, 0.4):
        mb.cyl(0.022, 0.014, (x, GY, 2.335), "steel", axis="y", n=10)
    finish("lift_cage_gate", mb, bevel=0.0015, smooth=40)

    # ---- the jaws. They face -Y and hinge on X at the origin. Two rows of teeth all the way round each.
    def arcade(s, scale=1.0, inset=0.0):
        a = s * math.pi / 2
        return Vector(((0.27 - inset) * scale * math.sin(a), -(0.56 - inset) * scale * abs(math.cos(a)) ** 0.75, 0))

    jr = random.Random(2525)
    for name, sign, scale in (("maw_upper", 1, 1.0), ("maw_lower", -1, 0.93)):
        mb = MB()
        up = Vector((0, 0, sign))
        base = up * 0.02
        n_g = 40
        gum = [arcade(-1 + 2 * k / n_g, scale) + base for k in range(n_g + 1)]
        for a, b in zip(gum, gum[1:]):
            mb.seg(a, b, 0.030, 0.030, "gum", n=8)
        inner = [arcade(-1 + 2 * k / n_g, scale, 0.05) + base * 1.6 for k in range(n_g + 1)]
        for a, b in zip(inner, inner[1:]):
            mb.seg(a, b, 0.024, 0.024, "gum", n=8)
        # the roof (or the floor) of the mouth, ridged, running back into the dark
        start = len(mb.f)
        for k in range(n_g):
            c0 = Vector((0, gum[k].y * 0.55, 0)) + up * 0.085
            c1 = Vector((0, gum[k + 1].y * 0.55, 0)) + up * 0.085
            mb.quad([gum[k] + up * 0.02, gum[k + 1] + up * 0.02, c1, c0], "gum")
        for f in range(start, len(mb.f)):
            # they must face away from `up`: into the mouth
            q = mb.f[f]
            nrm = (mb.v[q[1]] - mb.v[q[0]]).cross(mb.v[q[2]] - mb.v[q[0]])
            if nrm.dot(up) > 0:
                mb.f[f] = list(reversed(q))
        # the outside of it: wet and black
        mb.ball((0.31 * scale, 0.40 * scale, 0.11), Vector((0, -0.24 * scale, 0)) + up * 0.125, "maw_dark", n=18, rings=10)
        mb.ball((0.26 * scale, 0.20, 0.13), Vector((0, 0.04, 0)) + up * 0.11, "maw_dark", n=14, rings=8)
        # the teeth
        n_t = 46
        for row, (inset, lo, hi, rad) in enumerate(((0.0, 0.085, 0.175, 0.016), (0.05, 0.05, 0.10, 0.012))):
            for k in range(n_t):
                s = -0.97 + 1.94 * (k + (0.5 if row else 0.0)) / n_t
                p = arcade(s, scale, inset) + base * (1.6 if row else 1.0)
                front = 1 - abs(s)
                ln = jr.uniform(lo, hi) * (0.55 + 0.6 * front) * (1.35 if row == 0 and k in (17, 28) else 1.0)
                out = Vector((p.x, p.y, 0)).normalized() * jr.uniform(-0.012, 0.02) + Vector((jr.uniform(-0.01, 0.01), 0, 0))
                tip = p - up * ln + out
                mb.seg(p + up * 0.012, tip, rad * jr.uniform(0.8, 1.15), 0.0015, "tooth", n=7)
        if sign < 0:
            mb.ball((0.12, 0.26, 0.035), (0, -0.20, -0.055), "gum", n=14, rings=8)    # the tongue
        finish(name, mb, smooth=70)

    # ---- a suit jacket, shirt and tie, hung on the same frame as the jumpsuit (origin between the hips, facing +Y)
    def tube(mb, sections, mat, n=24, power=0.85, sub=4):
        cols = list(zip(*sections))
        rings = []
        m = (len(sections) - 1) * sub
        for k in range(m + 1):
            z, hw, hd, yo = (spline(c, k / sub) for c in cols)
            rings.append([(hw * sp(math.cos(2 * math.pi * j / n), power), yo + hd * sp(math.sin(2 * math.pi * j / n), power), z) for j in range(n)])
        start = len(mb.f)
        mb.loft(rings, mat)
        outward(mb, start)

    mb = MB()
    tube(mb, [(-0.200, 0.170, 0.118, 0.004), (-0.105, 0.166, 0.116, 0.002), (-0.050, 0.160, 0.112, 0.000), (0.020, 0.162, 0.112, 0.004), (0.100, 0.156, 0.108, 0.008),
              (0.200, 0.164, 0.114, 0.012), (0.300, 0.178, 0.124, 0.016), (0.380, 0.196, 0.122, 0.010), (0.440, 0.220, 0.108, 0.002),
              (0.482, 0.204, 0.094, -0.004), (0.522, 0.116, 0.080, -0.006), (0.550, 0.074, 0.068, -0.006), (0.570, 0.064, 0.064, -0.004)], "suit")
    lean = R(13, 0, 0)
    mb.box((0.105, 0.010, 0.215), (0, 0.1255, 0.405), "shirt", rot=lean)                       # the shirt, in the V of the jacket
    mb.box((0.038, 0.008, 0.200), (0, 0.1345, 0.400), "tie", rot=lean)
    mb.box((0.044, 0.014, 0.036), (0, 0.1150, 0.505), "tie", rot=lean)                         # the knot
    for sx in (-1, 1):
        mb.box((0.060, 0.012, 0.235), (sx * 0.078, 0.1290, 0.400), "suit", rot=lean @ R(0, sx * 14, 0))    # lapels
        mb.box((0.050, 0.010, 0.050), (sx * 0.045, 0.1010, 0.530), "shirt", rot=lean @ R(0, sx * 28, 0))   # collar points
        mb.box((0.090, 0.006, 0.012), (sx * 0.105, 0.1230, 0.150), "suit")                     # pocket flaps
    mb.seg((0, -0.004, 0.535), (0, -0.004, 0.572), 0.057, 0.055, "shirt", n=16)                # the collar round the neck
    for z in (0.215, 0.145):
        mb.cyl(0.008, 0.006, (0.004, 0.1265 - (z - 0.215) * 0.06, z), "black", axis="y", n=10)
    finish("suit_torso", mb, smooth=80)

    # ---- the car: long, low and black. Its nose is at -Y. The two front doors are their own pieces, hinged at their front edges.
    def ring(y, w, zb, zt, n=28, px=0.30, pz=0.45):
        zc, hz = (zb + zt) / 2, (zt - zb) / 2
        return [Vector((w * sp(math.cos(2 * math.pi * j / n), px), y, zc + hz * sp(math.sin(2 * math.pi * j / n), pz))) for j in range(n)]

    def shell(mb, rings, mat, skip=None, inward=False, caps=True):
        n = len(rings[0])
        b = len(mb.v)
        start = len(mb.f)
        k = mb.mi(mat)
        for rg in rings:
            mb.v.extend(rg)
        for j in range(len(rings) - 1):
            for i in range(n):
                i2 = (i + 1) % n
                q = [b + j * n + i, b + j * n + i2, b + (j + 1) * n + i2, b + (j + 1) * n + i]
                mid = sum((mb.v[x] for x in q), Vector()) / 4
                if skip and skip(mid):
                    continue
                mb.f.append(q)
                mb.m.append(k)
        if caps:
            mb.f.append([b + i for i in reversed(range(n))])
            mb.m.append(k)
            mb.f.append([b + (len(rings) - 1) * n + i for i in range(n)])
            mb.m.append(k)
        # which way round: by the first ring's own turn against the way the shell runs
        area = sum(rings[0][i].x * rings[0][(i + 1) % n].z - rings[0][(i + 1) % n].x * rings[0][i].z for i in range(n))
        run = rings[-1][0].y - rings[0][0].y
        is_out = (area * run) < 0
        if is_out == inward:
            for f in range(start, len(mb.f)):
                mb.f[f] = list(reversed(mb.f[f]))

    D0, D1 = -0.80, 0.30                       # the front doors, nose end and tail end
    BODY = [(-2.42, 0.66, 0.44, 0.62), (-2.34, 0.84, 0.31, 0.72), (-1.95, 0.915, 0.22, 0.84), (-1.30, 0.925, 0.20, 0.90), (D0, 0.925, 0.20, 0.945),
            (D1, 0.925, 0.20, 0.955), (1.60, 0.925, 0.20, 0.96), (1.98, 0.915, 0.22, 0.97), (2.32, 0.85, 0.31, 0.90), (2.42, 0.70, 0.45, 0.72)]
    TOP = [(-0.98, 0.80, 0.90, 0.955), (D0, 0.775, 0.90, 1.07), (-0.28, 0.70, 0.90, 1.415), (D1, 0.695, 0.90, 1.44), (1.05, 0.70, 0.90, 1.43), (1.55, 0.74, 0.90, 1.16), (1.88, 0.79, 0.90, 0.975)]

    def door_gap(lo, hi):
        return lambda m: D0 < m.y < D1 and abs(m.x) > 0.55 and lo < m.z < hi

    mb = MB()
    shell(mb, [ring(*b) for b in BODY], "car_paint", skip=door_gap(0.30, 2.0))
    shell(mb, [ring(*t, px=0.42, pz=0.55) for t in TOP], "car_glass", skip=door_gap(0.0, 2.0))
    # the same again, turned inside out, so that there is something to see through the doors
    shell(mb, [ring(y, w - 0.03, zb + 0.06, zt - 0.02) for y, w, zb, zt in BODY[3:8]], "black", skip=door_gap(0.30, 2.0), inward=True)
    shell(mb, [ring(y, w - 0.03, zb, zt - 0.03, px=0.42, pz=0.55) for y, w, zb, zt in TOP], "black", skip=door_gap(0.0, 2.0), inward=True, caps=False)
    shell(mb, [ring(y, w * 0.93, zt - 0.045, zt + 0.012, px=0.42, pz=0.7) for y, w, zb, zt in TOP[2:5]], "car_paint")     # the roof skin
    for sx in (-1, 1):
        mb.box((0.05, 0.06, 0.50), (sx * 0.80, D1 + 0.03, 1.18), "car_paint", rot=R(0, sx * -24, 0))    # the post behind each front door
        for y in (-1.47, 1.45):
            mb.cyl(0.335, 0.235, (sx * 0.845, y, 0.335), "tyre", axis="x", n=24)
            mb.cyl(0.205, 0.245, (sx * 0.845, y, 0.335), "chrome", axis="x", n=16)
            mb.cyl(0.060, 0.262, (sx * 0.845, y, 0.335), "black", axis="x", n=10)
        mb.box((0.36, 0.05, 0.115), (sx * 0.56, -2.385, 0.615), "led_white")
        mb.box((0.40, 0.03, 0.150), (sx * 0.56, -2.375, 0.615), "chrome")
        mb.box((0.34, 0.05, 0.105), (sx * 0.56, 2.395, 0.78), "led_tail")
        mb.box((0.10, 0.07, 0.07), (sx * 0.985, -0.72, 1.00), "car_paint")                    # mirrors
        # seats
        mb.box((0.50, 0.50, 0.14), (sx * 0.40, -0.10, 0.44), "black")
        mb.box((0.50, 0.12, 0.62), (sx * 0.40, 0.20, 0.78), "black", rot=R(-12, 0, 0))
    mb.box((0.60, 0.04, 0.20), (0, -2.40, 0.60), "black")                                     # grille
    for k in range(5):
        mb.box((0.58, 0.012, 0.012), (0, -2.425, 0.53 + k * 0.035), "chrome")
    mb.box((1.80, 0.07, 0.10), (0, -2.40, 0.40), "chrome")                                    # bumpers
    mb.box((1.80, 0.07, 0.10), (0, 2.40, 0.42), "chrome")
    mb.box((1.70, 1.0, 0.04), (0, -0.25, 0.30), "black")                                      # the floor inside
    mb.box((1.60, 0.30, 0.30), (0, -0.92, 0.80), "black")                                     # dash
    mb.cyl(0.17, 0.03, (0.40, -0.66, 0.93), "black", axis="y", n=16, rot=R(-20, 0, 0))        # wheel
    finish("car", mb, smooth=50)

    for name, sx in (("car_door_r", 1), ("car_door_l", -1)):
        mb = MB()
        L = D1 - D0
        # the skin below the glass: bowed like the body it is cut from
        n_v = 8
        for k in range(n_v):
            z0, z1 = 0.30 + (0.95 - 0.30) * k / n_v, 0.30 + (0.95 - 0.30) * (k + 1) / n_v
            bow = lambda z: -0.035 * (abs((z - 0.60) / 0.36)) ** 2.2
            x0, x1 = sx * bow(z0), sx * bow(z1)
            pts = [Vector((x0, 0.006, z0)), Vector((x0, L - 0.006, z0)), Vector((x1, L - 0.006, z1)), Vector((x1, 0.006, z1))]
            if sx < 0:
                pts.reverse()
            mb.quad(pts, "car_paint")
            back = [p - Vector((sx * 0.05, 0, 0)) for p in reversed(pts)]
            mb.quad(back, "black")
        mb.box((0.05, L - 0.012, 0.012), (-sx * 0.025, L / 2, 0.30), "black")
        mb.box((0.05, 0.012, 0.65), (-sx * 0.025, 0.012, 0.625), "black")
        mb.box((0.05, 0.012, 0.65), (-sx * 0.025, L - 0.012, 0.625), "black")
        # the glass, leaning in to meet the roof, and the frame round it
        lean_in = lambda z: -sx * (0.0 + (z - 0.95) * 0.48)
        g = [Vector((lean_in(0.955), 0.01, 0.955)), Vector((lean_in(0.955), L - 0.01, 0.955)), Vector((lean_in(1.425), L - 0.01, 1.425)),
             Vector((lean_in(1.405), 0.52, 1.405)), Vector((lean_in(1.06), 0.01, 1.06))]
        b0 = len(mb.v)
        mb.v.extend(g)
        mb.v.extend(p - Vector((sx * 0.006, 0, 0)) for p in g)
        order = [0, 1, 2, 3, 4] if sx > 0 else [4, 3, 2, 1, 0]
        mb.f.append([b0 + i for i in order])
        mb.m.append(mb.mi("car_glass"))
        mb.f.append([b0 + 5 + i for i in reversed(order)])
        mb.m.append(mb.mi("car_glass"))
        for a, b in ((g[4], g[3]), (g[3], g[2]), (g[2], g[1])):
            mb.seg(a, b, 0.016, 0.016, "car_paint", n=6)
        mb.box((0.05, L, 0.03), (-sx * 0.012, L / 2, 0.95), "car_paint")
        mb.box((0.020, 0.12, 0.022), (sx * 0.012, L - 0.16, 0.86), "chrome")                  # handle
        finish(name, mb, smooth=50)


arch()
props()
pickups()
creatures()
person()
combat()
power()
cistern()
deep()
terminal()
slide()
seventeen()
walker()
under()
robot()
tall()
last()

names = sorted(o.name for o in bpy.context.scene.objects)
tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.context.scene.objects)
print("KIT OBJECTS:", len(names), names)
print("KIT TRIANGLES:", tris)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_apply=True, export_yup=True)
print("EXPORTED", OUT, os.path.getsize(OUT) // 1024, "KiB")
