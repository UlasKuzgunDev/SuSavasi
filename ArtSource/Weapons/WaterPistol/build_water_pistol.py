# Builds the stylized low-poly toy water pistol and exports it as FBX for Unity.
# Written for Blender 5.3.1 (Steam build auto-updates; re-check the version if it breaks).
#
# Run (paths default to repo-relative locations derived from this script):
#   blender.exe --background --factory-startup --python build_water_pistol.py
#   blender.exe --background --factory-startup --python build_water_pistol.py -- --render-dir <dir> --fbx <path>
#
# Model space: Blender Z up, -Y forward (muzzle direction, which Unity imports as +Z), 1 unit = 1 m.
# Parts are authored facing +Y and turned around in mesh_object, like the player script.
# Root origin = the point where the hand holds the grip.
import argparse
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
DEFAULT_FBX = os.path.join(
    REPO_ROOT, "Game", "Assets", "_Project", "Art", "Weapons", "WaterPistol", "WaterPistol.fbx"
)

COLORS = {
    "M_TeamColor": (0.78, 0.78, 0.78, 1.0),    # light gray, Unity replaces it per team
    "M_PistolTank": (0.42, 0.84, 0.92, 1.0),    # light cyan
    "M_PistolCap": (0.93, 0.90, 0.82, 1.0),     # warm off-white
    "M_PistolDetail": (0.16, 0.17, 0.22, 1.0),  # dark charcoal
}


def is_inside_repo(path):
    try:
        return os.path.commonpath([path, REPO_ROOT]) == REPO_ROOT
    except ValueError:
        return False  # Different drive: cannot be inside the repo.


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="build_water_pistol.py")
    parser.add_argument("--fbx", default=DEFAULT_FBX, help="FBX output path")
    parser.add_argument("--render-dir", default=None, help="write preview PNGs here (outside the repo)")
    args = parser.parse_args(argv)
    args.fbx = os.path.abspath(args.fbx)
    if args.render_dir:
        args.render_dir = os.path.abspath(args.render_dir)
        if is_inside_repo(args.render_dir):
            parser.error("--render-dir must be outside the repository")
    return args


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = COLORS[name]
    bsdf.inputs["Roughness"].default_value = 0.9
    bsdf.inputs["Metallic"].default_value = 0.0
    return mat


def mesh_object(name, bm, material, parent):
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi, 3, 'Z'))
    bm.normal_update()
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = False
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    return obj


def add_box(bm, size, center, rot_x=0.0, bevel=0.004, material_index=0):
    """Add a beveled box. rot_x (degrees) rotates around the box center."""
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res["verts"]
    xform = Matrix.Translation(center) @ Matrix.Rotation(math.radians(rot_x), 4, 'X') \
        @ Matrix.Diagonal(Vector((size[0], size[1], size[2], 1.0)))
    bmesh.ops.transform(bm, matrix=xform, verts=verts)
    bevel_geom(bm, verts, bevel)
    set_material_index(verts, material_index)
    return verts


def add_cylinder(bm, radius, depth, center, axis='Z', segments=10, bevel=0.003, material_index=0):
    """Add a beveled cylinder aligned to the given axis ('Z' up, 'Y' forward)."""
    res = bmesh.ops.create_cone(
        bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=depth
    )
    verts = res["verts"]
    rot = Matrix.Rotation(math.radians(-90), 4, 'X') if axis == 'Y' else Matrix.Identity(4)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ rot, verts=verts)
    bevel_geom(bm, verts, bevel)
    set_material_index(verts, material_index)
    return verts


def bevel_geom(bm, verts, width):
    if width <= 0:
        return
    edges = list({e for v in verts for e in v.link_edges})
    bmesh.ops.bevel(bm, geom=edges, offset=width, segments=1, affect='EDGES')


def set_material_index(verts, index):
    faces = {f for v in verts if v.is_valid for f in v.link_faces}
    for f in faces:
        f.material_index = index


def build_tank(mats, root):
    bm = bmesh.new()
    add_cylinder(bm, 0.054, 0.180, Vector((0, -0.005, 0.112)), axis='Y', segments=8, bevel=0.006)
    return mesh_object("Tank", bm, mats["M_PistolTank"], root)


def build_cap(mats, root):
    bm = bmesh.new()
    add_cylinder(bm, 0.028, 0.026, Vector((0, -0.030, 0.175)), segments=8, bevel=0.003)
    # Add a grab knob on top of the cap.
    add_box(bm, (0.036, 0.009, 0.009), Vector((0, -0.030, 0.193)), bevel=0.001)
    return mesh_object("Cap", bm, mats["M_PistolCap"], root)


def build_body(mats, root):
    bm = bmesh.new()
    add_box(bm, (0.058, 0.220, 0.058), Vector((0, 0.020, 0.040)), bevel=0.007)
    add_cylinder(bm, 0.022, 0.060, Vector((0, 0.150, 0.045)), axis='Y', segments=8, bevel=0.002)
    add_cylinder(bm, 0.026, 0.012, Vector((0, 0.176, 0.045)), axis='Y', segments=8, bevel=0.0,
                 material_index=1)
    add_box(bm, (0.014, 0.014, 0.034), Vector((0, 0.040, -0.003)), rot_x=-15, bevel=0.002,
            material_index=1)
    return mesh_object("Body", bm, mats["M_TeamColor"], root)


def build_grip(mats, root):
    bm = bmesh.new()
    add_box(bm, (0.058, 0.074, 0.118), Vector((0, -0.075, -0.034)), rot_x=-14, bevel=0.007)
    add_box(bm, (0.060, 0.078, 0.014), Vector((0, -0.0925, -0.0885)), rot_x=-14, bevel=0.002,
            material_index=1)
    return mesh_object("Grip", bm, mats["M_TeamColor"], root)


def build_pistol():
    mats = {name: make_material(name) for name in COLORS}
    root = bpy.data.objects.new("WaterPistol", None)
    root.empty_display_type = 'PLAIN_AXES'
    bpy.context.scene.collection.objects.link(root)

    parts = [build_body(mats, root), build_grip(mats, root), build_tank(mats, root), build_cap(mats, root)]
    # Add the detail material as second slot on Body and Grip.
    for obj in parts[:2]:
        obj.data.materials.append(mats["M_PistolDetail"])

    muzzle = bpy.data.objects.new("Muzzle", None)
    muzzle.empty_display_type = 'ARROWS'
    muzzle.empty_display_size = 0.03
    bpy.context.scene.collection.objects.link(muzzle)
    muzzle.parent = root
    muzzle.location = (0, -0.182, 0.045)
    return root


def triangle_count(root):
    total = 0
    for obj in root.children_recursive:
        if obj.type == 'MESH':
            total += sum(len(p.vertices) - 2 for p in obj.data.polygons)
    return total


def export_fbx(root, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for child in root.children_recursive:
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


def setup_render_scene():
    scene = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "BLENDER_WORKBENCH"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    else:
        raise RuntimeError("No supported render engine (EEVEE/Workbench) found in this Blender build")
    scene.render.resolution_x = 900
    scene.render.resolution_y = 600
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.86, 0.88, 0.90, 1.0)
    bg.inputs["Strength"].default_value = 0.6
    scene.world = world
    for name, loc, energy in (("KeyLight", (0.5, -0.6, 0.8), 2.6), ("FillLight", (-0.6, 0.4, 0.5), 1.0)):
        light = bpy.data.lights.new(name, 'SUN')
        light.energy = energy
        obj = bpy.data.objects.new(name, light)
        bpy.context.scene.collection.objects.link(obj)
        obj.location = loc
        direction = Vector((0, 0, 0.05)) - Vector(loc)
        obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


def render_previews(render_dir):
    os.makedirs(render_dir, exist_ok=True)
    cam = setup_render_scene()
    target = Vector((0.0, -0.03, 0.045))
    views = {
        "side": ((0.9, -0.03, 0.04), True, 0.56),
        "three_quarter": ((-0.55, -0.75, 0.38), False, 0.0),
        "top": ((0.0, -0.03, 0.9), True, 0.56),
    }
    for name, (loc, ortho, ortho_scale) in views.items():
        cam.location = loc
        cam.data.type = 'ORTHO' if ortho else 'PERSP'
        if ortho:
            cam.data.ortho_scale = ortho_scale
        else:
            cam.data.lens = 70
        direction = target - Vector(loc)
        cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
        bpy.context.scene.render.filepath = os.path.join(render_dir, f"pistol_{name}.png")
        bpy.ops.render.render(write_still=True)


def main():
    args = parse_args()
    reset_scene()
    root = build_pistol()
    print("TRIANGLES:", triangle_count(root))
    export_fbx(root, args.fbx)
    print("EXPORTED:", args.fbx)
    if args.render_dir:
        render_previews(args.render_dir)


main()
