"""
Forest Outpost structures for Unity (Assets/Art/ForestOutpost/Models/*.fbx).

Run inside Blender (Text Editor > Run Script, or through an MCP bridge). It builds every mesh in a scene
called "ForestOutpost", exports one FBX per structure and saves a copy of the .blend next to this script.

All geometry is written in *Unity* local coordinates (x right, y up, z forward) of the matching root that
Assets/Scripts/Editor/ForestOutpostMapBuilder.cs creates, so the meshes drop in at identity under those roots
and line up with the collider boxes the builder keeps for gameplay. Unity (x, y, z) == Blender (-x, -z, y) with
the FBX settings used below (verified with a test export), which is a mirror, so face winding is flipped.
"""
import bpy, bmesh, math, os, random
from mathutils import Matrix, Vector

PROJECT = r"C:/Users/FERRA/OneDrive/Documents/VR/ARshootingmultyplayer"
OUT_DIR = PROJECT + "/Assets/Art/ForestOutpost/Models"
BLEND_COPY = PROJECT + "/ArtSource/ForestOutpost_Structures.blend"

MATS = ["OP_Concrete", "OP_Wood", "OP_Hessian", "OP_Metal"]
CONCRETE, WOOD, HESSIAN, METAL = range(4)
UV_SCALE = {CONCRETE: 1 / 2.5, WOOD: 1 / 1.6, HESSIAN: 1 / 0.6, METAL: 1 / 2.0}  # texture repeats per metre

TOWER_P = 4.5  # TowerPlatformHeight in the builder


class Builder:
    """Collects polygons (unity-space positions, uvs, material) and turns them into one Blender mesh."""

    def __init__(self, name, seed):
        self.name = name
        self.polys = []  # (list[Vector], list[(u, v)], mat)
        self.rng = random.Random(seed)

    # -------------------------------------------------------------- primitives

    def box(self, centre, size, mat, yaw=0.0, pitch=0.0, roll=0.0, bevel=0.0, uv="root", jitter_uv=True):
        """Axis-aligned box of `size`, rotated (degrees: roll about z, pitch about x, then yaw about y) and moved to `centre`."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        sx, sy, sz = size
        for v in bm.verts:
            v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
        if bevel > 0:
            b = min(bevel, 0.45 * min(size))
            bmesh.ops.bevel(bm, geom=list(bm.edges) + list(bm.verts), offset=b, offset_type='OFFSET',
                            segments=1, profile=0.5, affect='EDGES', clamp_overlap=True)
        rot = (Matrix.Rotation(math.radians(yaw), 4, 'Y') @
               Matrix.Rotation(math.radians(pitch), 4, 'X') @
               Matrix.Rotation(math.radians(roll), 4, 'Z'))
        off = (self.rng.random(), self.rng.random()) if jitter_uv else (0.0, 0.0)
        self._take(bm, rot, Vector(centre), mat, uv, size, off)

    def bag(self, centre, length, width, height, yaw=0.0, tilt=0.0):
        """A sandbag: a squashed rounded box (superellipsoid) along local x."""
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=7, radius=1.0)
        for v in bm.verts:
            x, y, z = v.co
            f = lambda a, e: math.copysign(abs(a) ** e, a)
            # boxy along the length/width, pillowy on top; slight sag in the middle
            x, z, y = f(x, 0.35), f(z, 0.45), f(y, 0.7)
            sag = 1.0 - 0.18 * (1.0 - abs(x)) * (1 if y > 0 else 0)
            v.co = Vector((x * length / 2, y * height / 2 * sag, z * width / 2))
        rot = Matrix.Rotation(math.radians(yaw), 4, 'Y') @ Matrix.Rotation(math.radians(tilt), 4, 'X')
        self._take(bm, rot, Vector(centre), HESSIAN, "local", (length, height, width),
                   (self.rng.random(), self.rng.random()))

    # -------------------------------------------------------------- internals

    def _take(self, bm, rot, centre, mat, uv_mode, size, off):
        bm.normal_update()
        s = UV_SCALE[mat]
        sx, sy, sz = size
        for f in bm.faces:
            n = f.normal
            loc = [l.vert.co.copy() for l in f.loops]
            world = [(rot @ p) + centre for p in loc]
            # project from local coords (grain follows the longest edge) or root coords (continuous concrete)
            if uv_mode == "local":
                pts, nn = loc, n
                ax = [abs(nn.x), abs(nn.y), abs(nn.z)]
                dom = ax.index(max(ax))
                others = [i for i in range(3) if i != dom]
                dims = (sx, sy, sz)
                if dims[others[1]] > dims[others[0]]:
                    others.reverse()
                uvs = [(p[others[0]] * s + off[0], p[others[1]] * s + off[1]) for p in pts]
            else:
                wn = (rot.to_3x3() @ n)
                ax = [abs(wn.x), abs(wn.y), abs(wn.z)]
                dom = ax.index(max(ax))
                if dom == 1:
                    uvs = [(p.x * s, p.z * s) for p in world]
                elif dom == 0:
                    uvs = [(p.z * s, p.y * s) for p in world]
                else:
                    uvs = [(p.x * s, p.y * s) for p in world]
            self.polys.append((world, uvs, mat))
        bm.free()

    def build(self):
        verts, faces, uvs, mats = [], [], [], []
        for pts, puv, mat in self.polys:
            base = len(verts)
            # Unity (x, y, z) -> Blender (-x, -z, y); a mirror, so reverse the winding
            verts.extend((-p.x, -p.z, p.y) for p in pts)
            idx = list(range(base, base + len(pts)))
            faces.append(idx[::-1])
            uvs.append(puv[::-1])
            mats.append(mat)
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(verts, [], faces)
        uv_layer = me.uv_layers.new(name="UVMap")
        li = 0
        for poly, puv in zip(me.polygons, uvs):
            for k, loop_index in enumerate(poly.loop_indices):
                uv_layer.data[loop_index].uv = puv[k]
        for poly, m in zip(me.polygons, mats):
            poly.material_index = m
        for name in MATS:
            me.materials.append(material(name))
        me.validate(clean_customdata=False)
        # merge coincident verts per box (keeps uv seams), flat shading with auto-smooth-like split normals
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
        bm.to_mesh(me); bm.free()
        for p in me.polygons:
            p.use_smooth = False
        return me


_MAT_COLOURS = {"OP_Concrete": (0.47, 0.46, 0.43, 1), "OP_Wood": (0.33, 0.23, 0.14, 1),
                "OP_Hessian": (0.5, 0.45, 0.33, 1), "OP_Metal": (0.3, 0.3, 0.3, 1)}


def material(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = _MAT_COLOURS[name]
    return m


# ====================================================================== structures

def bunker():
    b = Builder("SM_Bunker", 11)
    h, t = 2.6, 0.4
    bev = 0.03
    b.box((0, 0.05, 0), (8.0, 0.3, 6.0), CONCRETE, bevel=bev)
    # roof slab with a chamfered overhang and a thinner cap
    b.box((0, h + 0.175, 0), (8.6, 0.35, 6.6), CONCRETE, bevel=0.06)
    b.box((0, h + 0.38, 0), (7.6, 0.06, 5.6), CONCRETE, bevel=0.02)
    # south / north walls with doors (1.4 m wide, 2.2 m high)
    b.box((-1.6, h / 2, -2.8), (4.8, h, t), CONCRETE, bevel=bev)
    b.box((3.1, h / 2, -2.8), (1.8, h, t), CONCRETE, bevel=bev)
    b.box((1.5, 2.4, -2.8), (1.4, 0.4, t), CONCRETE, bevel=bev)
    b.box((-3.1, h / 2, 2.8), (1.8, h, t), CONCRETE, bevel=bev)
    b.box((1.6, h / 2, 2.8), (4.8, h, t), CONCRETE, bevel=bev)
    b.box((-1.5, 2.4, 2.8), (1.4, 0.4, t), CONCRETE, bevel=bev)
    # steel door frames (inside the openings, flush with the wall faces)
    for dx, dz in ((1.5, -2.8), (-1.5, 2.8)):
        for side in (-1, 1):
            b.box((dx + side * 0.67, 1.1, dz), (0.06, 2.2, t + 0.04), METAL, bevel=0.005)
        b.box((dx, 2.19, dz), (1.4, 0.06, t + 0.04), METAL, bevel=0.005)
    # east / west walls with two firing slits each (1.2 .. 1.65 m)
    for side in (1, -1):
        x = 3.8 * side
        b.box((x, 0.6, 0), (t, 1.2, 5.2), CONCRETE, bevel=bev)
        b.box((x, 2.125, 0), (t, 0.95, 5.2), CONCRETE, bevel=bev)
        for z, w in ((-2.4, 0.4), (0.0, 0.6), (2.4, 0.4)):
            b.box((x, 1.425, z), (t, 0.45, w), CONCRETE, bevel=0.015)
        # steel sills under the slits
        for z in (-1.2, 1.2):
            b.box((x + side * 0.02, 1.215, z), (t + 0.08, 0.03, 1.9), METAL, bevel=0.005)
    # corner buttresses (outside the collider by 0.1 m at most, purely visual)
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.box((sx * 3.85, 1.2, sz * 2.85), (0.5, 2.4, 0.5), CONCRETE, bevel=0.05)
    # sandbag parapet on the roof, front and back edges
    for z in (-2.95, 2.95):
        x = -3.9
        while x < 3.9:
            b.bag((x + 0.28, h + 0.43, z), 0.56, 0.32, 0.15, yaw=b.rng.uniform(-6, 6))
            x += 0.6
    return b


def watchtower():
    b = Builder("SM_Watchtower", 23)
    p = TOWER_P
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.box((1.45 * sx, p / 2, 1.45 * sz), (0.25, p, 0.25), WOOD, bevel=0.015, uv="local")
            b.box((1.5 * sx, p + 1.2, 1.5 * sz), (0.15, 2.4, 0.15), WOOD, bevel=0.01, uv="local")
            # concrete footing
            b.box((1.45 * sx, 0.05, 1.45 * sz), (0.5, 0.3, 0.5), CONCRETE, bevel=0.03)
    # X bracing on all four sides (two bays), and horizontal ties
    span = 2.9
    for face in range(4):
        for y0 in (0.2, p / 2):
            y1 = y0 + p / 2 - 0.25
            L = math.hypot(span, y1 - y0)
            ang = math.degrees(math.atan2(y1 - y0, span))
            for sgn in (1, -1):
                mid_y = (y0 + y1) / 2
                if face in (0, 1):  # north / south faces, run along x
                    z = 1.45 * (1 if face == 0 else -1) + (0.16 if face == 0 else -0.16)
                    b.box((0, mid_y, z), (L, 0.12, 0.06), WOOD, roll=ang * sgn, bevel=0.008, uv="local")
                else:  # east / west, run along z
                    x = 1.45 * (1 if face == 2 else -1) + (0.16 if face == 2 else -0.16)
                    b.box((x, mid_y, 0), (0.06, 0.12, L), WOOD, pitch=-ang * sgn, bevel=0.008, uv="local")
        y = p / 2
        if face in (0, 1):
            z = 1.45 * (1 if face == 0 else -1) + (0.16 if face == 0 else -0.16)
            b.box((0, y, z), (3.2, 0.16, 0.08), WOOD, bevel=0.01, uv="local")
        else:
            x = 1.45 * (1 if face == 2 else -1) + (0.16 if face == 2 else -0.16)
            b.box((x, y, 0), (0.08, 0.16, 3.2), WOOD, bevel=0.01, uv="local")
    # platform: joists + deck boards
    for z in (-1.2, -0.4, 0.4, 1.2):
        b.box((0, p - 0.27, z), (3.2, 0.14, 0.1), WOOD, bevel=0.01, uv="local")
    n = 16
    for i in range(n):
        z = -1.6 + (i + 0.5) * 3.2 / n
        b.box((0, p - 0.1 + b.rng.uniform(-0.004, 0.004), z), (3.2 + b.rng.uniform(-0.04, 0.04), 0.2, 3.2 / n - 0.012),
              WOOD, bevel=0.006, uv="local")
    # railings: posts, top/mid rails and plank cladding (1 m high; gap on the west side for the stairs)
    def rail_run(a, b2, fixed, along_x):
        length = abs(b2 - a)
        mid = (a + b2) / 2
        boards = 5
        for k in range(boards):
            y = p + 0.1 + (k + 0.5) * 0.85 / boards
            sz = (length, 0.85 / boards - 0.02, 0.04)
            c = (mid, y, fixed) if along_x else (fixed, y, mid)
            s = sz if along_x else (sz[2], sz[1], sz[0])
            b.box(c, s, WOOD, bevel=0.005, uv="local")
        top = (mid, p + 0.98, fixed) if along_x else (fixed, p + 0.98, mid)
        b.box(top, (length + 0.1, 0.06, 0.12) if along_x else (0.12, 0.06, length + 0.1), WOOD, bevel=0.01, uv="local")
    rail_run(-1.6, 1.6, 1.56, True)
    rail_run(-1.6, 1.6, -1.56, True)
    rail_run(-1.6, 1.6, 1.56, False)
    rail_run(-1.6, -0.65, -1.56, False)
    rail_run(0.65, 1.6, -1.56, False)
    for x, z in ((-1.56, -0.62), (-1.56, 0.62)):
        b.box((x, p + 0.5, z), (0.1, 1.0, 0.1), WOOD, bevel=0.01, uv="local")
    # roof: frame + corrugated sheet with a slight pitch
    for z in (-1.5, 1.5):
        b.box((0, p + 2.36, z), (3.3, 0.12, 0.1), WOOD, bevel=0.01, uv="local")
    for x in (-1.5, 0, 1.5):
        b.box((x, p + 2.44, 0), (0.1, 0.1, 3.3), WOOD, bevel=0.01, uv="local")
    b.box((0, p + 2.52, 0), (3.9, 0.03, 3.9), METAL, roll=3.0, uv="root")
    # stairs (west side): two stringers and 18 treads; the builder keeps an invisible ramp collider
    steps, run, width = 18, 0.35, 1.2
    rise = p / steps
    dx = steps * run
    L = math.hypot(dx, p)
    ang = math.degrees(math.atan2(p, dx))
    for zs in (-width / 2 - 0.03, width / 2 + 0.03):
        b.box((-1.6 - dx / 2, p / 2 - 0.12, zs), (L + 0.2, 0.28, 0.06), WOOD, roll=ang, bevel=0.008, uv="local")
    for i in range(steps):
        top = (i + 1) * rise
        x_low = -1.6 - (steps - i) * run
        b.box((x_low + run / 2, top - 0.025, 0), (run + 0.03, 0.05, width), WOOD, bevel=0.006, uv="local")
    # hand rail on the open (south) side of the stairs
    b.box((-1.6 - dx / 2, p / 2 + 0.95, -width / 2 - 0.06), (L, 0.06, 0.06), WOOD, roll=ang, bevel=0.008, uv="local")
    for i in (2, 8, 14):
        x = -1.6 - (steps - i) * run + run / 2
        top = (i + 1) * rise
        b.box((x, top + 0.45, -width / 2 - 0.06), (0.06, 0.95, 0.06), WOOD, bevel=0.008, uv="local")
    return b


def perimeter_wall(name, height, seed):
    """Both wall segments + gate posts. Precast panels ~1.4 m wide with small joints."""
    b = Builder(name, seed)
    sink, gate_half, extent = 0.4, 2.0, 13.2
    seg_len = extent - gate_half
    panels = 8
    pw = seg_len / panels
    for sgn in (-1, 1):
        for i in range(panels):
            x0 = gate_half + i * pw
            cx = sgn * (x0 + pw / 2)
            hh = height + sink + b.rng.uniform(-0.03, 0.02)
            b.box((cx, hh / 2 - sink, 0), (pw - 0.035, hh, 0.4), CONCRETE, bevel=0.035,
                  roll=b.rng.uniform(-0.4, 0.4), pitch=b.rng.uniform(-0.6, 0.6))
            # lifting lug recess suggestion: a thin cap on top of every other panel
            if i % 2 == 0:
                b.box((cx, height + 0.015, 0), (pw * 0.55, 0.03, 0.26), CONCRETE, bevel=0.01)
    post_h = height + 0.2 + sink
    for sgn in (-1, 1):
        b.box((sgn * (gate_half + 0.2), (height + 0.2 - sink) / 2, 0), (0.5, post_h, 0.55), CONCRETE, bevel=0.05)
        b.box((sgn * (gate_half + 0.2), height + 0.22, 0), (0.6, 0.08, 0.65), CONCRETE, bevel=0.02)
    return b


def sandbag_line():
    b = Builder("SM_SandbagLine", 31)
    y_base = -0.15
    courses = 6
    bag_l, bag_w, bag_h = 0.56, 0.34, 0.15
    for cx, cz, yaw in ((0.0, 0.0, 0.0), (-2.45, -0.5, -25.0), (2.45, -0.5, 25.0)):
        rot = Matrix.Rotation(math.radians(yaw), 3, 'Y')
        for c in range(courses):
            y = y_base + (c + 0.5) * 0.142
            rows = (-0.19, 0.19) if c < courses - 1 else (0.0,)
            count = 5 if c % 2 == 0 else 4
            start = -(count * 0.52) / 2 + 0.26
            for rz in rows:
                for k in range(count):
                    lx = start + k * 0.52 + b.rng.uniform(-0.02, 0.02)
                    local = Vector((lx, y, rz + b.rng.uniform(-0.015, 0.015)))
                    w = rot @ local + Vector((cx, 0, cz))
                    b.bag(tuple(w), bag_l, bag_w, bag_h, yaw=yaw + b.rng.uniform(-5, 5), tilt=b.rng.uniform(-3, 3))
    return b


def crate():
    """Unit crate centred on the origin (the builder's Crate boxes are scaled 1.1)."""
    b = Builder("SM_Crate", 41)
    s = 1.0
    b.box((0, 0, 0), (0.96, 0.96, 0.96), WOOD, uv="local")
    e = 0.08
    h = s / 2 - e / 2 + 0.005
    for a in (-1, 1):
        for c in (-1, 1):
            b.box((0, a * h, c * h), (s, e, e), WOOD, bevel=0.008, uv="local")
            b.box((a * h, 0, c * h), (e, s - 2 * e, e), WOOD, bevel=0.008, uv="local")
            b.box((a * h, c * h, 0), (e, e, s - 2 * e), WOOD, bevel=0.008, uv="local")
    # diagonal braces on the four sides
    L = math.hypot(s - 2 * e, s - 2 * e)
    for a in (-1, 1):
        b.box((0, 0, a * h), (L - 0.06, e * 0.9, e * 0.6), WOOD, roll=45 * a, bevel=0.006, uv="local")
        b.box((a * h, 0, 0), (e * 0.6, e * 0.9, L - 0.06), WOOD, pitch=45 * a, bevel=0.006, uv="local")
    return b


# ====================================================================== scene + export

def main():
    scene = bpy.context.scene
    coll = bpy.data.collections.get("ForestOutpost_Structures")
    if coll is None:
        coll = bpy.data.collections.new("ForestOutpost_Structures")
    if coll.name not in scene.collection.children:
        scene.collection.children.link(coll)
    for ob in list(coll.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    os.makedirs(OUT_DIR, exist_ok=True)

    builders = [bunker(), watchtower(), perimeter_wall("SM_PerimeterWall_High", 2.4, 51),
                perimeter_wall("SM_PerimeterWall_Low", 1.3, 52), sandbag_line(), crate()]
    report = {}
    for i, bld in enumerate(builders):
        old = bpy.data.meshes.get(bld.name)
        if old is not None and old.users == 0:
            bpy.data.meshes.remove(old)
        me = bld.build()
        ob = bpy.data.objects.new(bld.name, me)
        coll.objects.link(ob)
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        path = os.path.join(OUT_DIR, bld.name + ".fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                                 axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                                 object_types={'MESH'}, mesh_smooth_type='FACE', use_mesh_modifiers=True,
                                 add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
        ob.location = (20.0 + i * 14.0, 0, 0)  # spread out for viewing after export
        tris = sum(len(p.vertices) - 2 for p in me.polygons)
        report[bld.name] = {"tris": tris, "verts": len(me.vertices), "dims_blender": [round(d, 3) for d in me.vertices and ob.dimensions]}
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_COPY, copy=True)
    return report


result = main()
print(result)
