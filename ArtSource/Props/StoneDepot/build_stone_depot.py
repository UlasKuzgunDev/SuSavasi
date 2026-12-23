# Builds the team water stone and the water depot from code and exports one FBX for each.
# Written for Blender 5.3.1 (Steam build auto-updates; re-check the version if it breaks).
#
# Run (paths default to repo-relative locations derived from this script):
#   blender.exe --background --factory-startup --python build_stone_depot.py
#   blender.exe --background --factory-startup --python build_stone_depot.py -- --render-dir <dir>
#
# Model space: Blender Z up, -Y forward (Unity +Z), 1 unit = 1 m, root pivot at floor level, horizontally centred.
import argparse
import math
import os
import random
import re
import sys
import traceback

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
PROPS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "_Project", "Art", "Props")
STONE_FBX = os.path.join(PROPS_DIR, "Stone", "Stone.fbx")
DEPOT_FBX = os.path.join(PROPS_DIR, "Depot", "Depot.fbx")
TEAM_MATERIAL_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "_Project", "Art", "Materials", "Team")

TEAMS = ("White", "Pink", "Green", "Red", "Yellow")
VISIBLE_TRIS_BUDGET = 1500
SHARD_TRIS_BUDGET = 600
COLLIDER_TRIS_LIMIT = 255
DEPOT_MAX_WIDTH = 1.2
STONE_MAX_WIDTH = 1.6

# Solid sRGB colours; Unity creates the real materials by slot name.
MATERIAL_COLORS = {
    "M_TeamColor": (0.30, 0.65, 0.40, 1.0),
    "M_StoneRock": (0.17, 0.12, 0.32, 1.0),
    "M_StoneRing": (0.29, 0.21, 0.47, 1.0),
    "M_StoneStar": (0.30, 0.65, 0.40, 1.0),  # Tint with the team colour and make it glow in the engine.
    "M_StoneGlow": (0.30, 0.65, 0.40, 1.0),  # Same.
    "M_StoneCrack": (0.09, 0.08, 0.13, 1.0),
    "M_DepotFrame": (0.50, 0.53, 0.58, 1.0),
    "M_DepotTank": (0.80, 0.93, 0.96, 0.16),
    "M_DepotWater": (0.08, 0.66, 0.86, 0.90),
}


def is_inside_repo(path):
    try:
        return os.path.commonpath([path, REPO_ROOT]) == REPO_ROOT
    except ValueError:
        return False  # Different drive: cannot be inside the repo.


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="build_stone_depot.py")
    parser.add_argument("--render-dir", default=None, help="write preview PNGs here (outside the repo)")
    parser.add_argument("--only", nargs="+", default=None,
                        help="previews to render: hero stages team_colors side_back colliders shards depot")
    args = parser.parse_args(argv)
    if args.render_dir:
        args.render_dir = os.path.abspath(args.render_dir)
        if is_inside_repo(args.render_dir):
            parser.error("--render-dir must be outside the repository")
    return args


def require(condition, message):
    if not condition:
        raise RuntimeError(f"Stone/depot validation failed: {message}")


# ---------------------------------------------------------------- mesh helpers

def to_linear(channel):
    return channel / 12.92 if channel <= 0.04045 else ((channel + 0.055) / 1.055) ** 2.4


def material(name, color=None, emission=0.0, key=None):
    key = key or name
    mat = bpy.data.materials.get(key)
    if mat:
        return mat
    color = color or MATERIAL_COLORS[name]
    linear = tuple(to_linear(c) for c in color[:3])
    mat = bpy.data.materials.new(key)
    mat.use_nodes = True
    mat.diffuse_color = (*linear, color[3])
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*linear, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.9
    bsdf.inputs["Specular IOR Level"].default_value = 0.15
    bsdf.inputs["Alpha"].default_value = color[3]
    if emission:
        bsdf.inputs["Emission Color"].default_value = (*linear, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission
    if color[3] < 1.0:
        mat.surface_render_method = 'BLENDED'
        mat.use_backface_culling = True
    return mat


class MeshData:
    """Collect faces with per-face material names before creating a Blender object."""

    def __init__(self):
        self.verts = []
        self.faces = []
        self.face_materials = []

    def add(self, verts, faces, material_name):
        start = len(self.verts)
        self.verts.extend(Vector(v) for v in verts)
        for face in faces:
            self.faces.append([start + i for i in face])
            self.face_materials.append(material_name)

    def add_object(self, obj):
        names = [slot.material.name for slot in obj.material_slots]
        start = len(self.verts)
        self.verts.extend(obj.matrix_world @ v.co for v in obj.data.vertices)
        for poly in obj.data.polygons:
            self.faces.append([start + i for i in poly.vertices])
            self.face_materials.append(names[poly.material_index])

    def create(self, name, parent=None, origin=None):
        origin = Vector(origin) if origin is not None else Vector()
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([v - origin for v in self.verts], [], self.faces)
        names = list(dict.fromkeys(self.face_materials))
        for mat_name in names:
            mesh.materials.append(material(mat_name))
        for poly, mat_name in zip(mesh.polygons, self.face_materials):
            poly.material_index = names.index(mat_name)
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        obj.location = origin
        obj.parent = parent
        return obj


def make_empty(name, parent=None, location=(0, 0, 0)):
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_size = 0.1
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.location = location
    return obj


def regular_polygon(count, radius, start_deg):
    return [(radius * math.cos(math.radians(start_deg + 360 * i / count)),
             radius * math.sin(math.radians(start_deg + 360 * i / count))) for i in range(count)]


def hull_geometry(points):
    """Return (verts, faces) of the outward-facing triangulated convex hull."""
    bm = bmesh.new()
    for point in points:
        bm.verts.new(point)
    result = bmesh.ops.convex_hull(bm, input=bm.verts)
    unused = [v for v in result["geom_interior"] + result["geom_unused"] if isinstance(v, bmesh.types.BMVert)]
    bmesh.ops.delete(bm, geom=list(set(unused)), context='VERTS')
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.verts.index_update()
    verts = [v.co.copy() for v in bm.verts]
    faces = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    return verts, faces


def octagon(apothem, z):
    """Octagon ring with flat sides facing the four axes."""
    radius = apothem / math.cos(math.radians(22.5))
    return [Vector((x, y, z)) for x, y in regular_polygon(8, radius, 22.5)]


def loft(rings, cap_bottom=True, cap_top=True):
    """Return (verts, faces) joining equally sized counter-clockwise rings from bottom to top."""
    count = len(rings[0])
    verts = [v for ring in rings for v in ring]
    faces = []
    for level in range(len(rings) - 1):
        low, high = level * count, (level + 1) * count
        for i in range(count):
            j = (i + 1) % count
            faces.append([low + i, low + j, high + j, high + i])
    if cap_bottom:
        faces.append(list(reversed(range(count))))
    if cap_top:
        faces.append([(len(rings) - 1) * count + i for i in range(count)])
    return verts, faces


def box(center, size):
    c, h = Vector(center), Vector(size) / 2
    ring = [(-h.x, -h.y), (h.x, -h.y), (h.x, h.y), (-h.x, h.y)]
    return loft([[c + Vector((x, y, z)) for x, y in ring] for z in (-h.z, h.z)])


# ---------------------------------------------------------------- stone

STAR_CENTER = Vector((0.0, 0.0, 1.66))
STAR_RADIUS = 0.33
RINGS = {"Ring_1": (0.600, 0.027, 22.0, 10.0), "Ring_2": (0.510, 0.019, -38.0, -24.0)}  # radius, tube, tilts
BLADE_AZIMUTHS = (315, 45, 135, 225)  # Blade_1 is front right, so the break shows.
# Blade sections as (distance from the axis, height, half width); tips alternate between two heights.
BLADE_PROFILES = [
    [(0.19, 0.42, 0.10), (0.46, 0.58, 0.17), (0.64, 0.84, 0.17), (0.69, 1.09, 0.11), (reach, tip, 0.012)]
    for reach, tip in ((0.66, 1.37), (0.69, 1.22), (0.66, 1.37), (0.69, 1.22))
]
BLADE_SPLIT = 2  # Section where the lower and upper blade colliders meet.
STAGE_PARTS = {
    "100": ["Base", "Blade_1", "Blade_2", "Blade_3", "Blade_4", "Star_100", "Ring_1", "Ring_2"],
    "75": ["Base", "Blade_1", "Blade_2", "Blade_3", "Blade_4", "Star_75", "Ring_1", "Ring_2"],
    "50": ["Base", "Blade_1", "Blade_2", "Blade_3", "Blade_4", "Star_50", "Ring_1"],
    "25": ["Base", "Blade_1_Broken", "Blade_2", "Blade_3", "Blade_4", "Star_25"],
    "Broken": ["Base_Broken"],
}
INTACT_COLLIDERS = ["Collider_Base", "Collider_Stem", "Collider_Star"] + [
    f"Collider_{part}_{n}" for part in ("Blade", "BladeTip") for n in range(1, 5)]
STAGE_COLLIDERS = {
    "100": INTACT_COLLIDERS,
    "75": INTACT_COLLIDERS,
    "50": INTACT_COLLIDERS,
    "25": [name for name in INTACT_COLLIDERS if name != "Collider_BladeTip_1"],
    "Broken": ["Collider_Base", "Collider_Stem", "Collider_Core", "Collider_Blade_2", "Collider_Blade_4"],
}


def fix_normals(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()


def closed_mesh(data, verts, faces, material_name):
    """Add a closed mesh after making its normals point outwards."""
    piece = MeshData()
    piece.add(verts, faces, material_name)
    obj = piece.create("Part")
    fix_normals(obj)
    bpy.context.view_layer.update()
    data.add_object(obj)
    bpy.data.objects.remove(obj)


def tube(data, points, radii, material_name, sides=3):
    rings, previous = [], None
    for i, point in enumerate(points):
        direction = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        side = direction.orthogonal() if previous is None else previous - direction * previous.dot(direction)
        previous = side.normalized()
        other = direction.cross(previous)
        rings.append([point + (previous * math.cos(2 * math.pi * k / sides) + other * math.sin(2 * math.pi * k / sides))
                      * radii[i] for k in range(sides)])
    closed_mesh(data, *loft(rings), material_name)


def azimuth_axes(azimuth):
    a = math.radians(azimuth)
    return Vector((math.cos(a), math.sin(a), 0.0)), Vector((-math.sin(a), math.cos(a), 0.0))


def blade_sections(index):
    out, side = azimuth_axes(BLADE_AZIMUTHS[index])
    sections = []
    for reach, z, half in BLADE_PROFILES[index]:
        centre = out * reach + Vector((0, 0, z))
        sections.append([centre + side * half - out * 0.04, centre - side * half - out * 0.04,
                         centre + out * (0.02 + half * 0.6)])
    return sections


def add_blade(data, index, last=4, glow="M_StoneGlow", jagged=False, transform=None):
    """One curved shell blade with a glowing spine and inner plate; last < 4 leaves a broken stump."""
    move = transform or (lambda p: p)
    sections = [[move(p) for p in section] for section in blade_sections(index)[:last + 1]]
    if jagged:
        low, top = sections[-2], sections[-1]
        sections[-1] = [low[i].lerp(top[i], k) for i, k in enumerate((0.75, 0.15, 0.45))]
    closed_mesh(data, *loft(sections), "M_StoneRock")
    if jagged:
        # Cap the break with a dark wound.
        closed_mesh(data, *hull_geometry([p + Vector((0, 0, 0.012)) for p in sections[-1]] + sections[-1]),
                    "M_StoneCrack")
    spine = [section[2] + (section[2] - (section[0] + section[1]) / 2).normalized() * 0.012 for section in sections]
    tube(data, spine, [0.022, 0.030, 0.028, 0.020, 0.006][:len(spine)], glow)
    out, _ = azimuth_axes(BLADE_AZIMUTHS[index])
    out = (move(out) - move(Vector())).normalized()
    inner = [s[0].lerp(s[1], k) - out * 0.012 for s in sections[1:min(len(sections), 4)] for k in (0.3, 0.7)]
    if len(inner) >= 4:
        closed_mesh(data, *hull_geometry(inner + [p + out * 0.02 for p in inner]), glow)


def add_plinth(data, glow):
    # Keep the front face (-Y) of the lowest tier flat and empty for a later team emblem.
    data.add(*loft([octagon(0.68, 0.0), octagon(0.63, 0.28)]), "M_StoneRock")
    data.add(*loft([octagon(0.50, 0.28), octagon(0.38, 0.40)], cap_bottom=False), "M_StoneRing")
    data.add(*loft([octagon(0.18, 0.40), octagon(0.25, 0.62)], cap_bottom=False), "M_StoneRock")
    for azimuth in (0, 45, 90, 135, 180, 225, 315):  # No strip at 270: that is the front.
        out, _ = azimuth_axes(azimuth)
        points = [out * r + Vector((0, 0, z)) for r, z in ((0.615, 0.281), (0.505, 0.284), (0.388, 0.402), (0.262, 0.408), (0.248, 0.55))]
        tube(data, points, [0.010, 0.020, 0.018, 0.016, 0.008], glow)


def build_base(root):
    data = MeshData()
    add_plinth(data, "M_StoneGlow")
    return data.create("Base", root)


def build_blades(root):
    blades = []
    for index in range(4):
        data = MeshData()
        add_blade(data, index)
        blades.append(data.create(f"Blade_{index + 1}", root))
    data = MeshData()
    add_blade(data, 0, last=2, jagged=True)
    blades.append(data.create("Blade_1_Broken", root))
    return blades


def dead_core_points():
    rng = random.Random(23)
    return [Vector((x, y, z)) * rng.uniform(0.17, 0.24) + Vector((0.03, -0.02, 0.76))
            for x, y, z in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1),
                            (.6, .6, .5), (-.6, -.6, .5), (.6, -.6, -.4))]


def build_base_broken(root):
    """Dead stone: stumps, blade tips lying on the plinth, a burnt out core and fallen ring pieces."""
    data = MeshData()
    add_plinth(data, "M_StoneCrack")
    rng = random.Random(17)
    for index in range(4):
        add_blade(data, index, last=1 + index % 2, glow="M_StoneCrack", jagged=True)
        out, side = azimuth_axes(BLADE_AZIMUTHS[index])
        sections = blade_sections(index)[2:]
        middle = sum((p for s in sections for p in s), Vector()) / (3 * len(sections))
        # Lay the fallen upper half flat on the ground, leaning against the plinth.
        turn = Matrix.Rotation(math.radians(rng.uniform(-20, 20)), 3, 'Z') @ Matrix.Rotation(math.radians(108), 3, side)
        moved = [[turn @ (p - middle) for p in s] for s in sections]
        lowest = min(p.z for s in moved for p in s)
        target = out * 0.76 + Vector((0, 0, -lowest))
        closed_mesh(data, *loft([[p + target for p in s] for s in moved]), "M_StoneRock")
    closed_mesh(data, *hull_geometry(dead_core_points()), "M_StoneCrack")
    for azimuth, span in ((5, 46), (100, 34), (190, 50)):
        points = [azimuth_axes(azimuth + span * i / 4)[0] * 0.75 + Vector((0, 0, 0.03)) for i in range(5)]
        tube(data, points, [0.028] * 5, "M_StoneRing", sides=4)
    return data.create("Base_Broken", root)


def ring_matrix(name):
    _, _, tilt_y, tilt_x = RINGS[name]
    return Matrix.Rotation(math.radians(tilt_y), 3, 'Y') @ Matrix.Rotation(math.radians(tilt_x), 3, 'X')


def build_ring(root, name):
    radius, tube_radius, _, _ = RINGS[name]
    turn = ring_matrix(name)
    segments = 24
    data = MeshData()
    verts, faces, names = [], [], []
    for i in range(segments):
        a = 2 * math.pi * i / segments
        out = Vector((math.cos(a), math.sin(a), 0))
        verts += [turn @ (out * (radius + u * tube_radius) + Vector((0, 0, v * tube_radius)))
                  for u, v in ((-1, 0), (0, -1), (1, 0), (0, 1))]
    for i in range(segments):
        j = (i + 1) % segments
        accent = i % 6 < 2 if name == "Ring_1" else i % 6 != 0
        for k in range(4):
            data_face = [i * 4 + k, j * 4 + k, j * 4 + (k + 1) % 4, i * 4 + (k + 1) % 4]
            faces.append(data_face)
            names.append("M_StoneGlow" if accent else "M_StoneRing")
    data.verts = [v + STAR_CENTER for v in verts]
    data.faces = faces
    data.face_materials = names
    ring = data.create(name, root, STAR_CENTER)
    fix_normals(ring)
    return ring


def icosphere(radius, subdivisions, jitter=0.0, seed=0, center=STAR_CENTER):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=radius)
    rng = random.Random(seed)
    for v in bm.verts:
        v.co = v.co * (1 + rng.uniform(-jitter, jitter)) + center
    bm.verts.index_update()
    verts = [v.co.copy() for v in bm.verts]
    faces = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    return verts, faces


def spike_list():
    """(direction, length from the centre): a long vertical pair and two staggered rings."""
    spikes = [(Vector((0, 0, 1)), 0.50), (Vector((0, 0, -1)), 0.46)]
    for i in range(10):
        a = 2 * math.pi * i / 10 + 0.3
        lift = math.radians(27 if i % 2 else -27)
        direction = Vector((math.cos(a) * math.cos(lift), math.sin(a) * math.cos(lift), math.sin(lift)))
        spikes.append((direction, 0.45 if i % 4 in (0, 3) else 0.38))
    return spikes


def add_spike(data, direction, length, width, base_radius):
    u = direction.orthogonal().normalized()
    w = direction.cross(u)
    foot = [STAR_CENTER + direction * base_radius + (u * math.cos(t) + w * math.sin(t)) * width
            for t in (0, 2.094, 4.189)]
    closed_mesh(data, *hull_geometry(foot + [STAR_CENTER + direction * length]), "M_StoneStar")


def boolean_difference(target, cutter_verts, cutter_faces):
    cutter_data = MeshData()
    cutter_data.add(cutter_verts, cutter_faces, "M_StoneCrack")
    cutter = cutter_data.create("Cutter")
    fix_normals(cutter)
    modifier = target.modifiers.new("Cut", 'BOOLEAN')
    modifier.operation = 'DIFFERENCE'
    modifier.solver = 'EXACT'
    modifier.material_mode = 'TRANSFER'
    modifier.object = cutter
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    bpy.data.objects.remove(cutter)


def jagged_slab(normal, width, offset, seed):
    """Thin zig-zag disc through the star; fan caps keep it from intersecting itself."""
    rng = random.Random(seed)
    n = Vector(normal).normalized()
    u = n.orthogonal().normalized()
    w = n.cross(u)
    count = 12
    jag = [rng.uniform(0.35, 1.0) * (0.07 if i % 2 else -0.07) for i in range(count)]
    centre = STAR_CENTER + n * offset
    verts = [centre + (u * math.cos(2 * math.pi * i / count) + w * math.sin(2 * math.pi * i / count)) * 0.7
             + n * (side * width / 2 + jag[i]) for side in (-1, 1) for i in range(count)]
    verts += [centre - n * width / 2, centre + n * width / 2]
    faces = []
    for i in range(count):
        j = (i + 1) % count
        faces += [[i, j, j + count, i + count], [j, i, 2 * count], [i + count, j + count, 2 * count + 1]]
    return verts, faces


def build_star(root, stage):
    data = MeshData()
    if stage == "25":
        # Three small separate pieces around a burnt heart.
        rng = random.Random(8)
        for piece, azimuth in enumerate((265, 25, 145)):
            a = math.radians(azimuth)
            lean = (-0.04, 0.09, -0.02)[piece]
            centre = STAR_CENTER + Vector((math.cos(a) * 0.21, math.sin(a) * 0.21, lean))
            points = [centre + Vector((x, y, z)) * rng.uniform(0.12, 0.17)
                      for x, y, z in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1.3), (0, 0, -1.3),
                                      (.6, .6, .5), (-.6, -.6, -.5))]
            closed_mesh(data, *hull_geometry(points), "M_StoneStar")
        closed_mesh(data, *icosphere(0.085, 1, 0.25, 3), "M_StoneCrack")
    else:
        body_data = MeshData()
        body_data.add(*icosphere(STAR_RADIUS, 2, 0.08, 2), "M_StoneStar")
        body = body_data.create("Body")
        if stage == "75":
            boolean_difference(body, *jagged_slab((0.55, -0.25, 0.80), 0.085, 0.02, 1))
        elif stage == "50":
            boolean_difference(body, *jagged_slab((0.55, -0.25, 0.80), 0.085, 0.02, 1))
            boolean_difference(body, *jagged_slab((-0.75, -0.15, 0.55), 0.075, -0.04, 5))
            # Two big missing chunks on opposite sides, so the loss shows from every direction.
            for direction, size, seed in (((0.55, -0.70, 0.45), 0.22, 4), ((-0.55, 0.70, 0.30), 0.20, 6)):
                boolean_difference(body, *icosphere(size, 1, 0.3, seed,
                                                    STAR_CENTER + Vector(direction).normalized() * 0.31))
        bpy.context.view_layer.update()
        data.add_object(body)
        bpy.data.objects.remove(body)
        if stage != "100":
            closed_mesh(data, *icosphere(STAR_RADIUS * (0.80 if stage == "75" else 0.66), 1, 0.05, 9), "M_StoneCrack")
        keep = {"100": range(12), "75": (0, 1, 2, 3, 5, 6, 7, 8, 10, 11), "50": (1, 4, 7, 10)}[stage]
        for index, (direction, length) in enumerate(spike_list()):
            if index in keep:
                add_spike(data, direction, length, 0.10, STAR_RADIUS * 0.80)
    return data.create(f"Star_{stage}", root, STAR_CENTER)


def build_shards(root):
    rng = random.Random(31)
    for number in range(1, 11):
        z = 1 - 2 * (number - 0.5) / 10
        a = number * 2.39996
        radial = Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z))
        centre = STAR_CENTER + radial * 0.19
        u = radial.orthogonal().normalized()
        w = radial.cross(u)
        points = [centre + radial * rng.uniform(0.14, 0.19), centre - radial * rng.uniform(0.07, 0.10)]
        for i in range(4):
            t = math.pi * i / 2 + rng.uniform(-0.35, 0.35)
            points.append(centre + (u * math.cos(t) + w * math.sin(t)) * rng.uniform(0.07, 0.11))
        verts, faces = hull_geometry(points)
        data = MeshData()
        data.add(verts, faces, "M_StoneStar")
        data.create(f"Shard_{number:02d}", root, sum(verts, Vector()) / len(verts))


def make_collider(root, name, points):
    """Convex hull of the points, simplified until it fits the triangle limit."""
    step = 0.0
    while True:
        chosen = points
        if step:
            cells = {}
            for p in points:
                cell = tuple(int(math.floor(c / step)) for c in p)
                if cell not in cells or p.length > cells[cell].length:
                    cells[cell] = p
            chosen = list(cells.values())
        verts, faces = hull_geometry(chosen)
        if len(faces) < COLLIDER_TRIS_LIMIT:
            break
        step += 0.02
    data = MeshData()
    data.add(verts, faces, "M_StoneRock")
    collider = data.create(name, root)
    collider.hide_render = True
    return collider


def build_collider(root, sources):
    """One convex collider around the source meshes."""
    bpy.context.view_layer.update()
    return make_collider(root, "Collider", [o.matrix_world @ v.co for o in sources for v in o.data.vertices])


def build_stone_colliders(root):
    make_collider(root, "Collider_Base", octagon(0.68, 0.0) + octagon(0.63, 0.28) + octagon(0.50, 0.28)
                  + octagon(0.38, 0.40))
    make_collider(root, "Collider_Stem", octagon(0.18, 0.40) + octagon(0.25, 0.62))
    for index in range(4):
        sections = blade_sections(index)
        for name, part in ((f"Collider_Blade_{index + 1}", sections[:BLADE_SPLIT + 1]),
                           (f"Collider_BladeTip_{index + 1}", sections[BLADE_SPLIT:])):
            make_collider(root, name, [p for section in part for p in section])
    # Reach part of the way up the spikes; leave room for the star to bob a few centimetres.
    points = [STAR_CENTER + (v - STAR_CENTER) * 1.06 for v in icosphere(STAR_RADIUS, 2, 0.08, 2)[0]]
    points += [STAR_CENTER + d * (STAR_RADIUS + (length - STAR_RADIUS) * 0.55) for d, length in spike_list()]
    make_collider(root, "Collider_Star", points)
    make_collider(root, "Collider_Core", dead_core_points())  # Enable only when broken.


def build_stone():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    root = make_empty("Stone")
    build_base(root)
    build_blades(root)
    for stage in ("100", "75", "50", "25"):
        build_star(root, stage)
    build_base_broken(root)
    build_ring(root, "Ring_1")
    build_ring(root, "Ring_2")
    build_shards(root)
    build_stone_colliders(root)
    make_empty("StarCenter", root, STAR_CENTER)
    return root


# ---------------------------------------------------------------- depot

PLINTH_TOP = 0.28
TANK_APOTHEM = 0.47
TANK_TOP = 1.18
WATER_APOTHEM = 0.452
WATER_BOTTOM = PLINTH_TOP + 0.006
WATER_HEIGHT = TANK_TOP - 0.012 - WATER_BOTTOM
HEADER_APOTHEM = 0.53
HEADER_TOP = 1.39
DEPOT_HEIGHT = 1.50
TAP_REACH = 0.598
REFILL_POINT = (0.0, -0.568, 0.205)


def build_frame(root):
    data = MeshData()
    plinth = [octagon(0.55, 0.0), octagon(0.55, 0.07), octagon(0.50, 0.11), octagon(0.50, 0.22),
              octagon(0.53, 0.23), octagon(0.53, PLINTH_TOP)]
    data.add(*loft(plinth), "M_DepotFrame")
    # Keep the posts on the diagonals so the four sides stay open for reading the water level.
    post_reach = TANK_APOTHEM + 0.014
    for azimuth in (45, 135, 225, 315):
        turn = Matrix.Rotation(math.radians(azimuth), 3, 'Z')
        verts, faces = box((post_reach, 0, (PLINTH_TOP + TANK_TOP) / 2), (0.05, 0.085, TANK_TOP - PLINTH_TOP))
        data.add([turn @ v for v in verts], faces, "M_DepotFrame")
    # Team coloured band under a grey lid.
    band = [octagon(0.50, TANK_TOP - 0.01), octagon(HEADER_APOTHEM, TANK_TOP + 0.015),
            octagon(HEADER_APOTHEM, TANK_TOP + 0.14), octagon(0.51, TANK_TOP + 0.155)]
    data.add(*loft(band), "M_TeamColor")
    lid = [octagon(0.51, TANK_TOP + 0.15), octagon(0.51, TANK_TOP + 0.17), octagon(0.36, HEADER_TOP)]
    data.add(*loft(lid), "M_DepotFrame")

    def disc(radius, z):
        return [Vector((x, y, z)) for x, y in regular_polygon(10, radius, 0)]

    data.add(*loft([disc(0.16, HEADER_TOP - 0.01), disc(0.16, HEADER_TOP + 0.04)]), "M_DepotFrame")
    cap = [disc(0.21, HEADER_TOP + 0.035), disc(0.21, DEPOT_HEIGHT - 0.02), disc(0.18, DEPOT_HEIGHT)]
    data.add(*loft(cap), "M_TeamColor")

    # Tap: a stub out of the plinth, a downward spout and a team coloured handle.
    data.add(*box((0, -0.532, 0.265), (0.09, 0.12, 0.08)), "M_StoneCrack")
    data.add(*box((0, REFILL_POINT[1], 0.232), (0.07, 0.06, 0.05)), "M_StoneCrack")
    data.add(*box((0, -0.550, 0.325), (0.03, 0.03, 0.05)), "M_StoneCrack")
    data.add(*box((0, -0.550, 0.355), (0.17, 2 * (TAP_REACH - 0.550), 0.032)), "M_TeamColor")
    return data.create("Frame", root)


def build_depot():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    root = make_empty("Depot")
    frame = build_frame(root)

    tank_data = MeshData()
    tank_data.add(*loft([octagon(TANK_APOTHEM, PLINTH_TOP), octagon(TANK_APOTHEM, TANK_TOP)],
                        cap_bottom=False, cap_top=False), "M_DepotTank")
    tank = tank_data.create("Tank", root)

    water_data = MeshData()
    water_data.add(*loft([octagon(WATER_APOTHEM, WATER_BOTTOM),
                          octagon(WATER_APOTHEM, WATER_BOTTOM + WATER_HEIGHT)]), "M_DepotWater")
    water_data.create("Water", root, (0, 0, WATER_BOTTOM))

    build_collider(root, [frame, tank])
    make_empty("RefillPoint", root, REFILL_POINT)
    return root


# ---------------------------------------------------------------- validation and export

def tris(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def world_bounds(objects):
    bpy.context.view_layer.update()
    points = [o.matrix_world @ v.co for o in objects for v in o.data.vertices]
    low = Vector(tuple(min(p[i] for p in points) for i in range(3)))
    high = Vector(tuple(max(p[i] for p in points) for i in range(3)))
    return low, high


def fmt(vector):
    return "(" + ", ".join(f"{c:+.3f}" for c in vector) + ")"


def check_closed_convex(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    require(all(len(e.link_faces) == 2 and e.is_contiguous for e in bm.edges), f"{obj.name} is not closed manifold")
    bm.normal_update()
    require(bm.calc_volume(signed=True) > 0, f"{obj.name} normals point inwards")
    worst = max((v.co - f.verts[0].co).dot(f.normal) for f in bm.faces for v in bm.verts)
    require(worst < 1e-4, f"{obj.name} is not convex (deviation {worst:.5f} m)")
    bm.free()


def report(root):
    print(f"\n== {root.name} ==")
    for obj in root.children:
        if obj.type == 'MESH':
            low, high = world_bounds([obj])
            print(f"  {obj.name:20s} tris={tris(obj):4d} pivot={fmt(obj.location)} min={fmt(low)} max={fmt(high)}")
        else:
            print(f"  {obj.name:20s} empty     pivot={fmt(obj.location)}")


def surface_samples(objects, count, seed):
    """Random points spread by area over the surfaces of the objects."""
    triangles, areas = [], []
    for obj in objects:
        obj.data.calc_loop_triangles()
        for t in obj.data.loop_triangles:
            triangles.append([obj.matrix_world @ obj.data.vertices[i].co for i in t.vertices])
            areas.append((triangles[-1][1] - triangles[-1][0]).cross(triangles[-1][2] - triangles[-1][0]).length / 2)
    rng = random.Random(seed)
    points = []
    for a, b, c in rng.choices(triangles, weights=areas, k=count):
        u, v = rng.random(), rng.random()
        if u + v > 1:
            u, v = 1 - u, 1 - v
        points.append(a + (b - a) * u + (c - a) * v)
    return points


def surface_tree(objects):
    verts, faces = [], []
    for obj in objects:
        start = len(verts)
        verts += [obj.matrix_world @ v.co for v in obj.data.vertices]
        faces += [[start + i for i in p.vertices] for p in obj.data.polygons]
    return BVHTree.FromPolygons(verts, faces)


def is_inside(point, collider):
    return all((point - collider.data.vertices[p.vertices[0]].co).dot(p.normal) <= 0.005 for p in collider.data.polygons)


def gap_report(label, colliders, visible):
    """Print how far the collider surfaces and the visible surface are from each other."""
    bpy.context.view_layer.update()
    tree = surface_tree(visible)
    # Skip collider faces buried inside a neighbouring collider: nothing can hit them.
    samples = [p for i, c in enumerate(colliders) for p in surface_samples([c], 1500, i)
               if not any(is_inside(p, other) for other in colliders if other is not c)]
    outward = sorted(tree.find_nearest(p)[3] for p in samples)
    collider_tree = surface_tree(colliders)
    missed = sorted(0.0 if any(is_inside(p, c) for c in colliders) else collider_tree.find_nearest(p)[3]
                    for p in surface_samples(visible, 4000, 99))
    for text, values in (("collider to mesh", outward), ("mesh outside collider", missed)):
        print(f"  GAP {label:6s} {text:22s} mean={sum(values) / len(values):.3f} "
              f"p90={values[int(len(values) * 0.9)]:.3f} max={values[-1]:.3f}")


def validate_stone(root):
    report(root)
    bpy.context.view_layer.update()
    parts = {o.name: o for o in root.children}
    for stage, names in STAGE_PARTS.items():
        total = sum(tris(parts[n]) for n in names)
        print(f"  stage {stage:6s} visible tris={total}")
        require(total <= VISIBLE_TRIS_BUDGET, f"stage {stage} uses {total} tris")
        low, high = world_bounds([parts[n] for n in names])
        require(abs(low.z) < 1e-4, f"stage {stage} does not stand on the floor (z={low.z:.4f})")
        width = [2 * max(-low[i], high[i]) for i in (0, 1)]
        print(f"               size={fmt(high - low)} centred width={width[0]:.3f} x {width[1]:.3f}")
        require(max(width) <= STONE_MAX_WIDTH, f"stage {stage} footprint is wider than the limit")
    _, high = world_bounds([parts[n] for n in STAGE_PARTS["100"]])
    require(2.0 <= high.z <= 2.2, f"stone height {high.z:.3f} is outside 2.0-2.2 m")
    shards = [o for o in root.children if o.name.startswith("Shard_")]
    shard_total = sum(tris(o) for o in shards)
    print(f"  shards={len(shards)} with {shard_total} tris")
    require(8 <= len(shards) <= 12 and shard_total <= SHARD_TRIS_BUDGET, "shard count or budget")
    for name in ["Star_100", "Star_75", "Star_50", "Star_25", "Ring_1", "Ring_2", "StarCenter"]:
        require((parts[name].location - STAR_CENTER).length < 1e-6, f"{name} origin is not at the star centre")
    # The star floats: keep clear air under it and keep the blades outside the sweep of the spinning rings.
    fixed = [parts[n] for n in ("Base", "Blade_1", "Blade_2", "Blade_3", "Blade_4")]
    nearest = min((o.matrix_world @ v.co - STAR_CENTER).length for o in fixed for v in o.data.vertices)
    reach = max(radius + thickness for radius, thickness, _, _ in RINGS.values())
    top_of_fixed = world_bounds(fixed)[1].z
    air = world_bounds([parts["Star_100"]])[0].z - world_bounds([parts["Base"]])[1].z
    print(f"  air under star={air:.3f} nearest blade to centre={nearest:.3f} ring reach={reach:.3f} "
          f"blade tops={top_of_fixed:.3f}")
    require(air >= 0.35, "the star does not clearly float")
    require(nearest > reach + 0.03, "a spinning ring would cut through a blade")
    front = [parts["Base"].matrix_world @ parts["Base"].data.vertices[i].co
             for p in parts["Base"].data.polygons
             if parts["Base"].data.materials[p.material_index].name == "M_StoneGlow" for i in p.vertices]
    require(not any(v.y < -0.60 and abs(v.x) < 0.25 for v in front), "a glow strip crosses the emblem area")
    colliders = [o for o in root.children if o.name.startswith("Collider_")]
    for collider in colliders:
        require(tris(collider) < COLLIDER_TRIS_LIMIT, f"{collider.name} has too many tris")
        check_closed_convex(collider)
    print(f"  {len(colliders)} colliders: closed, outward, convex, under {COLLIDER_TRIS_LIMIT} tris")
    gap_report("base", [parts[n] for n in STAGE_COLLIDERS["100"] if n != "Collider_Star"], fixed)
    gap_report("star", [parts["Collider_Star"]], [parts["Star_100"]])
    for stage in ("75", "50", "25"):
        gap_report(f"star{stage}", [parts["Collider_Star"]], [parts[f"Star_{stage}"]])
    gap_report("blade25", [parts[n] for n in STAGE_COLLIDERS["25"] if n != "Collider_Star"],
               [parts[n] for n in STAGE_PARTS["25"] if n.startswith(("Base", "Blade"))])
    gap_report("broken", [parts[n] for n in STAGE_COLLIDERS["Broken"]], [parts["Base_Broken"]])


def validate_depot(root):
    report(root)
    parts = {o.name: o for o in root.children if o.type == 'MESH'}
    visible = sum(tris(parts[n]) for n in ("Frame", "Tank", "Water"))
    print(f"  visible tris={visible}")
    require(visible <= VISIBLE_TRIS_BUDGET, f"depot uses {visible} tris")
    require(tris(parts["Collider"]) < COLLIDER_TRIS_LIMIT, "collider has too many tris")
    check_closed_convex(parts["Collider"])
    check_closed_convex(parts["Water"])
    low, high = world_bounds(list(parts.values()))
    # Limit twice the farthest reach from the pivot, since the tap makes the footprint off-centre.
    reach = [2 * max(-low[i], high[i]) for i in (0, 1)]
    print(f"  size={fmt(high - low)} twice-farthest-reach={reach[0]:.3f} x {reach[1]:.3f}")
    require(all(r <= DEPOT_MAX_WIDTH for r in reach), "depot footprint leaves the centred limit square")
    require(abs(low.z) < 1e-5, "depot does not stand on the floor")


def snapshot(root):
    bpy.context.view_layer.update()
    result = {}
    for obj in [root] + list(root.children_recursive):
        entry = {"parent": obj.parent.name if obj.parent else None,
                 "position": obj.matrix_world.translation.copy(),
                 "scale": obj.matrix_world.to_scale()}
        if obj.type == 'MESH':
            entry["verts"] = [obj.matrix_world @ v.co for v in obj.data.vertices]
            entry["tris"] = tris(obj)
            entry["materials"] = sorted(slot.material.name for slot in obj.material_slots)
        result[obj.name] = entry
    return result


def export_fbx(root, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for child in root.children_recursive:
        child.hide_set(False)
        child.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={'EMPTY', 'MESH'},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='AUTO',
    )


def verify_reimport(path, expected):
    """Import the FBX into an empty scene and fail if it differs from the expected snapshot."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    bpy.context.view_layer.update()
    found = {o.name: o for o in bpy.data.objects}
    require(set(found) == set(expected), f"names differ after re-import: {set(found) ^ set(expected)}")
    for name, want in expected.items():
        obj = found[name]
        require((obj.parent.name if obj.parent else None) == want["parent"], f"{name} parent changed")
        require((obj.matrix_world.translation - want["position"]).length < 1e-4, f"{name} pivot moved")
        require((obj.matrix_world.to_scale() - want["scale"]).length < 1e-4, f"{name} scale changed")
        if obj.type == 'MESH':
            require(len(obj.data.vertices) == len(want["verts"]) and tris(obj) == want["tris"],
                    f"{name} topology changed")
            require(all((obj.matrix_world @ v.co - w).length < 1e-4 for v, w in zip(obj.data.vertices, want["verts"])),
                    f"{name} vertices moved")
            require(sorted(s.material.name for s in obj.material_slots) == want["materials"],
                    f"{name} material slots changed")
    print(f"  re-import OK: {len(found)} objects; names, hierarchy, pivots, scale, vertices and slots match ({path})")


def export_if_changed(builder, validator, path):
    """Export only when the geometry differs, because every export changes the bytes of the file."""
    root = builder()
    validator(root)
    expected = snapshot(root)
    if os.path.isfile(path):
        try:
            verify_reimport(path, expected)
            print("UNCHANGED:", path)
            return
        except RuntimeError as difference:
            print(f"  {os.path.basename(path)} is out of date: {difference}")
    export_fbx(builder(), path)
    verify_reimport(path, expected)
    print("EXPORTED:", path)


# ---------------------------------------------------------------- previews
# Blender-only stand-ins for the engine shaders, particles and bloom; none of this is exported.

def team_colors():
    colors = {}
    for team in TEAMS:
        with open(os.path.join(TEAM_MATERIAL_DIR, f"M_Team{team}.mat"), encoding="utf-8") as handle:
            match = re.search(r"_BaseColor: \{r: ([\d.]+), g: ([\d.]+), b: ([\d.]+)", handle.read())
        require(match, f"no _BaseColor in the {team} team material")
        colors[team] = tuple(float(v) for v in match.groups())
    return colors


def glow_color(srgb):
    linear = [to_linear(c) for c in srgb]
    linear = [c / max(linear) for c in linear]
    low = min(linear)
    if low < 0.8:  # Push the saturation of coloured teams; leave white alone.
        linear = [max(0.0, (c - low * 0.6) / (1 - low * 0.6)) for c in linear]
    return tuple(c ** 1.7 for c in linear)


def node_math(tree, operation, first, second=None):
    node = tree.nodes.new("ShaderNodeMath")
    node.operation = operation
    for socket, value in zip(node.inputs, (first, second)):
        if isinstance(value, (int, float)):
            socket.default_value = value
        elif value is not None:
            tree.links.new(value, socket)
    return node.outputs[0]


def glow_material(key, color, strength, cosmic=False):
    """Faceted emission; cosmic adds a dark swirl and specks, like the chosen concept."""
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    mat = bpy.data.materials.new(key)
    mat.use_nodes = True
    tree = mat.node_tree
    tree.nodes.clear()
    output = tree.nodes.new("ShaderNodeOutputMaterial")
    weight = tree.nodes.new("ShaderNodeLayerWeight")
    weight.inputs["Blend"].default_value = 0.35
    facing = weight.outputs["Facing"]
    centre = node_math(tree, 'POWER', node_math(tree, 'SUBTRACT', 1.0, facing), 3.0)
    hot = tree.nodes.new("ShaderNodeMix")
    hot.data_type = 'RGBA'
    tree.links.new(node_math(tree, 'MULTIPLY', centre, 0.45 if cosmic else 0.15), hot.inputs[0])
    hot.inputs[6].default_value = (*color, 1)
    hot.inputs[7].default_value = (*[c * 0.3 + 0.7 for c in color], 1)
    final = hot.outputs[2]
    specks = 0.0
    if cosmic:
        coords = tree.nodes.new("ShaderNodeTexCoord")
        noise = tree.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 3.6
        noise.inputs["Distortion"].default_value = 2.2
        tree.links.new(coords.outputs["Object"], noise.inputs["Vector"])
        remap = tree.nodes.new("ShaderNodeMapRange")
        remap.inputs[1].default_value, remap.inputs[2].default_value = 0.42, 0.58
        tree.links.new(noise.outputs["Fac"], remap.inputs[0])
        swirl = tree.nodes.new("ShaderNodeMix")
        swirl.data_type = 'RGBA'
        tree.links.new(node_math(tree, 'MAXIMUM', remap.outputs[0], centre), swirl.inputs[0])
        swirl.inputs[6].default_value = (color[0] * 0.10 + 0.03, color[1] * 0.10, color[2] * 0.10 + 0.14, 1)
        tree.links.new(final, swirl.inputs[7])
        final = swirl.outputs[2]
        cells = tree.nodes.new("ShaderNodeTexVoronoi")
        cells.inputs["Scale"].default_value = 14.0
        tree.links.new(coords.outputs["Object"], cells.inputs["Vector"])
        specks = node_math(tree, 'MULTIPLY', node_math(tree, 'LESS_THAN', cells.outputs["Distance"], 0.16),
                           1.8 * strength)
    geometry = tree.nodes.new("ShaderNodeNewGeometry")
    dot = tree.nodes.new("ShaderNodeVectorMath")
    dot.operation = 'DOT_PRODUCT'
    dot.inputs[1].default_value = Vector((0.3, -0.6, 0.75)).normalized()
    tree.links.new(geometry.outputs["True Normal"], dot.inputs[0])
    shade = node_math(tree, 'ADD', node_math(tree, 'MULTIPLY', dot.outputs["Value"], 0.85), 0.68)
    emission = tree.nodes.new("ShaderNodeEmission")
    tree.links.new(final, emission.inputs["Color"])
    tree.links.new(node_math(tree, 'ADD', node_math(tree, 'MULTIPLY', shade, strength), specks),
                   emission.inputs["Strength"])
    tree.links.new(emission.outputs[0], output.inputs[0])
    return mat


def additive_material(key, color, strength, soft=False):
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    mat = bpy.data.materials.new(key)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED'
    tree = mat.node_tree
    tree.nodes.clear()
    output = tree.nodes.new("ShaderNodeOutputMaterial")
    emission = tree.nodes.new("ShaderNodeEmission")
    emission.inputs["Color"].default_value = (*color, 1)
    emission.inputs["Strength"].default_value = strength
    if soft:
        weight = tree.nodes.new("ShaderNodeLayerWeight")
        fade = node_math(tree, 'POWER', node_math(tree, 'SUBTRACT', 1.0, weight.outputs["Facing"]), 2.0)
        tree.links.new(node_math(tree, 'MULTIPLY', fade, strength), emission.inputs["Strength"])
    through = tree.nodes.new("ShaderNodeBsdfTransparent")
    both = tree.nodes.new("ShaderNodeAddShader")
    tree.links.new(through.outputs[0], both.inputs[0])
    tree.links.new(emission.outputs[0], both.inputs[1])
    tree.links.new(both.outputs[0], output.inputs[0])
    return mat


def duplicate(source, position):
    copy = source.copy()
    copy.data = source.data.copy()
    bpy.context.scene.collection.objects.link(copy)
    copy.parent = None
    copy.location = Vector(position) + source.location
    copy.hide_render = False
    return copy


def link_mesh(name, verts, faces, mat, smooth=False):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    for polygon in mesh.polygons:
        polygon.use_smooth = smooth
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def place_stone(root, team, colors, position, stage, turn=0.0, effects=True):
    """Show one damage stage of the stone with preview glow, sparks and halo."""
    color = glow_color(colors[team])
    dim = {"100": 1.0, "75": 0.75, "50": 0.55, "25": 0.30, "Broken": 0.0}[stage]
    key = f"{team}{stage}"
    materials = {
        "M_StoneStar": glow_material("star" + key, color, 1.05 * dim + 0.05, cosmic=True),
        "M_StoneGlow": glow_material("glow" + key, color, 1.0 * dim + 0.08),
    }
    spin = Matrix.Rotation(turn, 4, 'Z')
    for source in [o for o in root.children if o.name in STAGE_PARTS[stage]]:
        copy = duplicate(source, position)
        copy.location = Vector(position) + spin @ source.location
        copy.rotation_euler = (0, 0, turn)
        for index, mat in enumerate(copy.data.materials):
            if mat.name in materials:
                copy.data.materials[index] = materials[mat.name]
    if not (effects and dim):
        return
    centre = Vector(position) + STAR_CENTER
    halo_radius = 0.50 if stage != "25" else 0.36
    link_mesh("Halo", [v - STAR_CENTER + centre for v in icosphere(halo_radius, 3)[0]], icosphere(halo_radius, 3)[1],
              additive_material("halo" + key, color, 0.13 * dim, soft=True), smooth=True)
    rng = random.Random(9)
    spark = additive_material("spark" + key, tuple(c * 0.7 + 0.3 for c in color), 2.4 * dim)
    for _ in range(int(30 * dim)):
        a, reach = rng.uniform(0, 6.28), rng.uniform(0.45, 0.85)
        p = centre + Vector((math.cos(a) * reach, math.sin(a) * reach, rng.uniform(-0.6, 0.55)))
        size = rng.uniform(0.006, 0.014)
        points = [p + Vector(d) * size for d in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 2), (0, 0, -2))]
        link_mesh("Spark", *hull_geometry(points), spark)
    for dy, energy in ((-0.8, 9), (0.8, 6)):
        light = bpy.data.lights.new("Glow", 'POINT')
        light.energy, light.color, light.shadow_soft_size = energy * dim, color, 0.35
        obj = bpy.data.objects.new("Glow", light)
        bpy.context.scene.collection.objects.link(obj)
        obj.location = centre + Vector((0, dy, -0.2))


def add_human(position):
    """Simple 1.8 m stand-in for judging scale."""
    def part(radius, z0, z1, x=0.0):
        rings = [[Vector(position) + Vector((x + u, v, z)) for u, v in regular_polygon(8, radius, 22.5)]
                 for z in (z0, z1)]
        link_mesh("Human", *loft(rings), material("M_StoneRock", (0.30, 0.33, 0.44, 1.0), key="Preview_Human"))

    for x in (-0.11, 0.11):
        part(0.085, 0.0, 0.75, x)
    for x in (-0.29, 0.29):
        part(0.065, 0.7, 1.33, x)
    part(0.22, 0.72, 1.35)
    part(0.20, 1.40, 1.80)


def setup_scene(day=True):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    background = world.node_tree.nodes["Background"]
    sky = (0.66, 0.74, 0.86) if day else (0.33, 0.32, 0.44)
    background.inputs["Color"].default_value = (*[to_linear(c) for c in sky], 1.0)
    background.inputs["Strength"].default_value = 0.85 if day else 0.75
    lights = (("Key", (0.45, -0.7, 0.75), 3.0 if day else 1.3, (1.0, 0.95, 0.88) if day else (1.0, 0.82, 0.72)),
              ("Fill", (-0.8, -0.2, 0.4), 0.8 if day else 0.6, (0.75, 0.8, 1.0)))
    for name, direction, energy, color in lights:
        light = bpy.data.lights.new(name, 'SUN')
        light.energy, light.color, light.angle = energy, color, math.radians(8)
        obj = bpy.data.objects.new(name, light)
        scene.collection.objects.link(obj)
        obj.rotation_euler = (-Vector(direction)).to_track_quat('-Z', 'Y').to_euler()
    ground = (0.66, 0.62, 0.52, 1.0) if day else (0.34, 0.31, 0.36, 1.0)
    link_mesh("Ground", [(-60, -60, -0.002), (60, -60, -0.002), (60, 60, -0.002), (-60, 60, -0.002)], [[0, 1, 2, 3]],
              material("M_StoneRock", ground, key="Preview_Ground"))
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    return camera


def bloom(rgb, threshold, intensity):
    peak = rgb.max(axis=2, keepdims=True)
    level = rgb * np.clip((peak - threshold) / (peak + 1e-6), 0, 1)
    height, width, _ = rgb.shape
    total = np.zeros_like(rgb)
    for weight in (0.30, 0.30, 0.22, 0.18, 0.12, 0.08):
        level = level[:level.shape[0] // 2 * 2, :level.shape[1] // 2 * 2]
        level = (level[0::2, 0::2] + level[1::2, 0::2] + level[0::2, 1::2] + level[1::2, 1::2]) / 4
        for axis in (0, 1):
            level = (np.roll(level, 1, axis) + 2 * level + np.roll(level, -1, axis)) / 4
        ys = np.clip((np.arange(height) + 0.5) / height * level.shape[0] - 0.5, 0, level.shape[0] - 1)
        xs = np.clip((np.arange(width) + 0.5) / width * level.shape[1] - 0.5, 0, level.shape[1] - 1)
        y0, x0 = ys.astype(int), xs.astype(int)
        y1, x1 = np.minimum(y0 + 1, level.shape[0] - 1), np.minimum(x0 + 1, level.shape[1] - 1)
        fy, fx = (ys - y0)[:, None, None], (xs - x0)[None, :, None]
        up = level[y0] * (1 - fy) + level[y1] * fy
        total += (up[:, x0] * (1 - fx) + up[:, x1] * fx) * weight
    return rgb + total * intensity


def render_pixels(camera, render_dir, location, target, fov_deg, size, day=True, fit='HORIZONTAL'):
    """Render to float, add bloom and a soft highlight knee, and return sRGB pixels (bottom row first)."""
    scene = bpy.context.scene
    camera.location = location
    camera.data.sensor_fit = fit
    camera.data.angle = math.radians(fov_deg)
    camera.rotation_euler = (Vector(target) - Vector(location)).to_track_quat('-Z', 'Y').to_euler()
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.image_settings.file_format = 'OPEN_EXR'
    scene.render.filepath = os.path.join(render_dir, "_frame.exr")
    bpy.ops.render.render(write_still=True)
    image = bpy.data.images.load(scene.render.filepath, check_existing=False)
    buffer = np.empty(size[0] * size[1] * 4, np.float32)
    image.pixels.foreach_get(buffer)
    bpy.data.images.remove(image)
    os.remove(scene.render.filepath)
    rgb = bloom(buffer.reshape(size[1], size[0], 4)[:, :, :3].copy(), 0.85 if day else 0.6, 0.35 if day else 0.6)
    peak = rgb.max(axis=2, keepdims=True)
    mapped = np.where(peak > 0.82, 0.82 + 0.18 * (1 - np.exp(-(peak - 0.82) / 0.18)), peak)
    white = np.clip((peak - 2.2) / 5.0, 0, 0.45)
    rgb = np.clip(rgb * (mapped / np.maximum(peak, 1e-6)) * (1 - white) + mapped * white, 0, 1)
    return np.where(rgb <= 0.0031308, rgb * 12.92, 1.055 * np.power(np.maximum(rgb, 1e-7), 1 / 2.4) - 0.055)


def save_png(render_dir, name, rgb):
    height, width, _ = rgb.shape
    image = bpy.data.images.new(name, width, height, alpha=True)
    image.pixels.foreach_set(np.dstack([rgb, np.ones((height, width))]).astype(np.float32).ravel())
    image.filepath_raw = os.path.join(render_dir, name)
    image.file_format = 'PNG'
    image.save()
    bpy.data.images.remove(image)
    print("RENDERED:", name)


def preview_scene(builder, day=True):
    root = builder()
    camera = setup_scene(day)
    for child in root.children:
        child.hide_render = True
    return root, camera


def render_previews(render_dir, only=None):
    os.makedirs(render_dir, exist_ok=True)
    colors = team_colors()

    def wanted(name):
        return only is None or name in only

    if wanted("hero"):
        root, camera = preview_scene(build_stone, day=False)
        place_stone(root, "Green", colors, (0, 0, 0), "100")
        add_human((-1.5, 0, 0))
        save_png(render_dir, "hero.png", render_pixels(camera, render_dir, (-0.9, -5.9, 1.9), (-0.3, 0, 1.08), 35,
                                                       (1500, 1400), day=False))
    if wanted("stages"):
        root, camera = preview_scene(build_stone)
        for index, stage in enumerate(STAGE_PARTS):
            place_stone(root, "Green", colors, ((index - 2) * 2.2, 0, 0), stage)
        add_human((-6.0, 0, 0))
        save_png(render_dir, "stages.png", render_pixels(camera, render_dir, (-0.6, -15.0, 3.4), (-0.6, 0, 1.0), 47,
                                                         (2100, 800)))
        # Game view: 60 degrees vertical FOV from 25 m, cropped at 1080p and enlarged without filtering.
        frame = render_pixels(camera, render_dir, (-0.6, -25.0, 3.0), (-0.6, 0, 1.0), 60, (1920, 1080), fit='VERTICAL')
        crop = frame[540 - 80:540 + 80, 960 - 290:960 + 310]
        save_png(render_dir, "stages_far.png", np.repeat(np.repeat(crop, 3, 0), 3, 1))
    if wanted("team_colors"):
        root, camera = preview_scene(build_stone)
        for index, team in enumerate(TEAMS):
            place_stone(root, team, colors, ((index - 2) * 2.1, 0, 0), "100")
        save_png(render_dir, "team_colors.png", render_pixels(camera, render_dir, (0, -13.0, 3.2), (0, 0, 1.05), 45,
                                                              (2100, 720)))
    if wanted("side_back"):
        root, camera = preview_scene(build_stone)
        for x, turn in ((-2.2, math.radians(90)), (0.0, math.radians(45)), (2.2, math.pi)):
            place_stone(root, "Green", colors, (x, 0, 0), "100", turn=turn)
        save_png(render_dir, "side_back.png", render_pixels(camera, render_dir, (0, -9.5, 3.2), (0, 0, 1.0), 40,
                                                            (1800, 800)))
    if wanted("colliders"):
        root, camera = preview_scene(build_stone)
        overlay = additive_material("overlay", (1.0, 0.25, 0.02), 0.28)
        wire = glow_material("wire", (1.0, 0.45, 0.05), 1.2)
        for x, turn in ((-1.2, 0.0), (1.2, math.radians(45))):
            place_stone(root, "Green", colors, (x, 0, 0), "100", turn=turn, effects=False)
            for source in [o for o in root.children if o.name.startswith("Collider_")]:
                for mat, thickness in ((overlay, 0.0), (wire, 0.008)):
                    copy = duplicate(source, (x, 0, 0))
                    copy.rotation_euler = (0, 0, turn)
                    copy.data.materials[0] = mat
                    if thickness:
                        copy.modifiers.new("Wire", 'WIREFRAME').thickness = thickness
        save_png(render_dir, "colliders.png", render_pixels(camera, render_dir, (0, -6.6, 2.6), (0, 0, 1.05), 40,
                                                            (1700, 1100)))
    if wanted("shards"):
        root, camera = preview_scene(build_stone, day=False)
        place_stone(root, "Green", colors, (0, 0, 0), "Broken")
        star = glow_material("burst", glow_color(colors["Green"]), 0.9, cosmic=True)
        for source in [o for o in root.children if o.name.startswith("Shard_")]:
            copy = duplicate(source, (0, 0, 0))
            copy.location += (copy.location - STAR_CENTER) * 2.6
            copy.data.materials[0] = star
        save_png(render_dir, "shards.png", render_pixels(camera, render_dir, (0, -6.5, 2.4), (0, 0, 1.2), 40,
                                                         (1400, 1100), day=False))
    if wanted("depot"):
        root, camera = preview_scene(build_depot)
        for x, level in ((-1.7, 1.0), (0.0, 0.5), (1.7, 0.1)):
            for source in [o for o in root.children if o.name in ("Frame", "Tank", "Water")]:
                copy = duplicate(source, (x, 0, 0))
                if source.name == "Water":
                    copy.scale.z = level
                for index, mat in enumerate(copy.data.materials):
                    if mat.name == "M_TeamColor":
                        copy.data.materials[index] = material("M_TeamColor", (*colors["Green"], 1.0), key="Preview_Team")
        add_human((-3.2, 0, 0))
        save_png(render_dir, "depot_levels.png", render_pixels(camera, render_dir, (-1.7, -8.6, 3.0), (-0.6, 0, 0.8),
                                                               39, (1800, 800)))


def main():
    args = parse_args()
    export_if_changed(build_stone, validate_stone, STONE_FBX)
    export_if_changed(build_depot, validate_depot, DEPOT_FBX)
    if args.render_dir:
        render_previews(args.render_dir, args.only)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.exit(1)
