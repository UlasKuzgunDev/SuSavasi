# Converts the GPT Astra water pistol (AquaPop.glb) to the game's pistol contract and exports FBX for Unity.
# Written for Blender 5.3.1 (Steam build auto-updates; re-check the version if it breaks).
#
# Run (paths default to repo-relative locations derived from this script):
#   blender.exe --background --factory-startup --python convert_water_pistol.py
#   blender.exe --background --factory-startup --python convert_water_pistol.py -- --render-dir <dir> --fbx <path>
#
# Source model space (glTF imported by Blender): Z up, muzzle toward +X, Body/Tank/Cap objects, flat colors.
# Output model space: Blender Z up, -Y forward (muzzle direction, which Unity imports as +Z), 1 unit = 1 m.
# Root origin = the point where the hand holds the grip (top-center of the grip).
import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
DEFAULT_SOURCE = os.path.join(SCRIPT_DIR, "AquaPop.glb")
DEFAULT_FBX = os.path.join(
    REPO_ROOT, "Game", "Assets", "_Project", "Art", "Weapons", "WaterPistol", "WaterPistol.fbx"
)

TARGET_LENGTH = 0.31  # Same overall length as the previous pistol, in meters.
LENGTH_TOLERANCE = 0.10      # Allowed relative deviation of the source length from TARGET_LENGTH.
GRIP_SPLIT_FRACTION = 0.3    # Body vertices below this fraction of the Body height belong to the grip.
MUZZLE_TIP_FRACTION = 0.01   # Vertices within this fraction of the length from the nose define the muzzle point.
SYMMETRY_TOLERANCE = 0.02    # Allowed Body offset from y=0, as a fraction of the Body length.

PART_NAMES = ("Body", "Tank", "Cap")
# Source material name -> game material name (the Unity material is picked by this slot name).
MATERIAL_RENAMES = {
    "Team Gray": "M_TeamColor",
    "Clear Cyan": "M_PistolTank",
    "Ivory": "M_PistolCap",
    "Charcoal": "M_PistolDetail",
}


def is_inside_repo(path):
    try:
        return os.path.commonpath([path, REPO_ROOT]) == REPO_ROOT
    except ValueError:
        return False  # Different drive: cannot be inside the repo.


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="convert_water_pistol.py")
    parser.add_argument("--source", default=DEFAULT_SOURCE, help="input GLB path")
    parser.add_argument("--fbx", default=DEFAULT_FBX, help="FBX output path")
    parser.add_argument("--render-dir", default=None, help="write preview PNGs here (outside the repo)")
    args = parser.parse_args(argv)
    args.source = os.path.abspath(args.source)
    args.fbx = os.path.abspath(args.fbx)
    if args.render_dir:
        args.render_dir = os.path.abspath(args.render_dir)
        if is_inside_repo(args.render_dir):
            parser.error("--render-dir must be outside the repository")
    return args


def import_source(path):
    if not os.path.isfile(path):
        raise RuntimeError(f"Source model not found: {path}")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    parts = {}
    for obj in list(bpy.data.objects):
        if obj.type == 'MESH' and obj.name in PART_NAMES:
            parts[obj.name] = obj
        else:
            bpy.data.objects.remove(obj)  # Drop stray empties, cameras and lights.
    missing = [name for name in PART_NAMES if name not in parts]
    if missing:
        raise RuntimeError(f"Source is missing parts: {missing}")
    for obj in parts.values():
        obj.parent = None
        obj.data.transform(obj.matrix_world)  # Bake any object transform into the mesh.
        obj.matrix_world = Matrix.Identity(4)
    return parts


def mesh_verts(obj):
    # Object transforms are baked into the mesh in import_source, so local coordinates equal world coordinates.
    return [v.co.copy() for v in obj.data.vertices]


def require(condition, message):
    if not condition:
        raise RuntimeError(f"AquaPop.glb does not match the expected pistol layout: {message}")


def measure(parts):
    """Return (scale, grip_pivot, muzzle_point) in source space; fail if the layout looks wrong."""
    all_verts = [co for obj in parts.values() for co in mesh_verts(obj)]
    min_x = min(co.x for co in all_verts)
    max_x = max(co.x for co in all_verts)
    length = max_x - min_x
    require(abs(length - TARGET_LENGTH) <= TARGET_LENGTH * LENGTH_TOLERANCE,
            f"length along X is {length:.4f} m, expected about {TARGET_LENGTH} m (wrong export unit or axis?)")

    body = mesh_verts(parts["Body"])
    body_min = Vector((min(c.x for c in body), min(c.y for c in body), min(c.z for c in body)))
    body_max = Vector((max(c.x for c in body), max(c.y for c in body), max(c.z for c in body)))
    body_length = body_max.x - body_min.x
    body_height = body_max.z - body_min.z
    body_center_x = (body_min.x + body_max.x) / 2.0
    require(abs(body_min.y + body_max.y) <= SYMMETRY_TOLERANCE * body_length,
            "Body is not symmetric around y=0")

    split_z = body_min.z + GRIP_SPLIT_FRACTION * body_height
    grip = [co for co in body if co.z < split_z]
    above_grip = [co for co in body if co.z >= split_z]
    require(grip and above_grip, "no grip vertices found below the tube")
    grip_center_x = (min(c.x for c in grip) + max(c.x for c in grip)) / 2.0
    require(grip_center_x < body_center_x, "grip is not toward the rear (-X) half of the body (reversed export?)")
    pivot = Vector((grip_center_x, 0.0, min(c.z for c in above_grip)))
    require(all(body_min[i] <= pivot[i] <= body_max[i] for i in range(3)), "grip pivot is outside the Body")

    nose = [co for co in all_verts if co.x > max_x - MUZZLE_TIP_FRACTION * length]
    require(nose, "no nose vertices found")
    nose_z = (min(c.z for c in nose) + max(c.z for c in nose)) / 2.0
    muzzle = Vector((max_x, 0.0, nose_z))
    require(max_x > body_center_x and abs(max(c.x for c in body) - max_x) < 1e-6,
            "muzzle is not at the +X end of the Body (reversed export?)")
    return TARGET_LENGTH / length, pivot, muzzle


def normalize(parts):
    scale, pivot, muzzle = measure(parts)
    # Move the grip point to the origin, scale to meters, then turn +X (muzzle) toward -Y.
    xform = Matrix.Rotation(-math.pi / 2, 4, 'Z') @ Matrix.Scale(scale, 4) @ Matrix.Translation(-pivot)
    for obj in parts.values():
        obj.data.transform(xform)
        obj.data.update()
    print("SCALE_FACTOR:", scale)
    print("PIVOT_SOURCE:", tuple(pivot))
    return xform @ muzzle


def rename_materials(parts):
    used = set()
    for obj in parts.values():
        for slot in obj.material_slots:
            if slot.material is None or slot.material.name not in MATERIAL_RENAMES:
                raise RuntimeError(f"Unexpected material on {obj.name}: {slot.material}")
            used.add(slot.material.name)
    unused = set(MATERIAL_RENAMES) - used
    if unused:
        raise RuntimeError(f"Expected source materials are not used by any part: {sorted(unused)}")
    # The source has exactly one material per role, so a plain rename is enough.
    for mat in bpy.data.materials:
        if mat.name in MATERIAL_RENAMES:
            mat.name = MATERIAL_RENAMES[mat.name]


def build_hierarchy(parts, muzzle_point):
    root = bpy.data.objects.new("WaterPistol", None)
    root.empty_display_type = 'PLAIN_AXES'
    bpy.context.scene.collection.objects.link(root)
    for name in PART_NAMES:
        parts[name].parent = root
    muzzle = bpy.data.objects.new("Muzzle", None)
    muzzle.empty_display_type = 'ARROWS'
    muzzle.empty_display_size = 0.03
    bpy.context.scene.collection.objects.link(muzzle)
    muzzle.parent = root
    muzzle.location = muzzle_point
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
    target = Vector((0.0, -0.10, 0.04))
    views = {
        "side": ((0.9, -0.10, 0.04), True, 0.56),
        "three_quarter": ((-0.55, -0.85, 0.38), False, 0.0),
        "top": ((0.0, -0.10, 0.9), True, 0.56),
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
    parts = import_source(args.source)
    muzzle_point = normalize(parts)
    rename_materials(parts)
    root = build_hierarchy(parts, muzzle_point)
    print("TRIANGLES:", triangle_count(root))
    print("MUZZLE:", tuple(muzzle_point))
    export_fbx(root, args.fbx)
    print("EXPORTED:", args.fbx)
    if args.render_dir:
        render_previews(args.render_dir)


main()
