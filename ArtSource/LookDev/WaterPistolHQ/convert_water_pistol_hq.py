# Converts the GPT Astra high-quality water pistol (SplashRush.glb) to the game's pistol contract (look-dev experiment).
# Written for Blender 5.3.1 (Steam build auto-updates; re-check the version if it breaks).
#
# Run (paths default to repo-relative locations derived from this script):
#   blender.exe --background --factory-startup --python convert_water_pistol_hq.py
#   blender.exe --background --factory-startup --python convert_water_pistol_hq.py -- --render-dir <dir>
#
# Source model space (glTF imported by Blender): Z up, muzzle toward +X, grip at -X, textured (shared atlas).
# Output model space: Blender Z up, -Y forward (muzzle direction, which Unity imports as +Z), 1 unit = 1 m.
# Root origin = top of the grip (where the hand holds). Textures are written as PNGs next to the Unity assets
# (BaseColor, Normal, MetallicSmoothness) and are NOT embedded in the FBX; Unity materials are built by
# LookDevPistolHQCreator.cs. The FBX keeps only material names (M_HQ_*).
import argparse
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
DEFAULT_SOURCE = os.path.join(SCRIPT_DIR, "SplashRush.glb")
OUTPUT_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "_Project", "Art", "LookDev", "WaterPistolHQ")
DEFAULT_FBX = os.path.join(OUTPUT_DIR, "WaterPistolHQ.fbx")
DEFAULT_TEX_DIR = os.path.join(OUTPUT_DIR, "Textures")

TARGET_LENGTH = 0.30         # Overall length in meters (the source is already about this long).
LENGTH_TOLERANCE = 0.10      # Allowed relative deviation of the source length from TARGET_LENGTH.
MUZZLE_TIP_FRACTION = 0.01   # Vertices within this fraction of the length from the nose define the muzzle point.
SYMMETRY_TOLERANCE = 0.02    # Allowed Body offset from y=0, as a fraction of the Body length.

# Ergonomic reshape for the small kid hand (look-dev). Distances in meters; pass 0 on the command line to get the original shape.
TRIGGER_BACK = 0.0           # Move the trigger (and the guard around it) toward the grip. Off: measured, it moves the trigger away from the index finger.
GRIP_SHORTEN = 0.015         # Shorten the grip from below, along the grip axis (the butt moves up).
GRIP_AXIS_DOWN = (0.339, -0.941)   # Grip axis pointing toward the butt in (y, z) of the normalized space.
GRIP_BAND_TOP = 0.02         # Depth along the grip axis where the compressed band starts.
GRIP_BAND_BOTTOM = 0.09      # Depth where the rigidly moved butt block starts.
GUARD_HALF_WIDTH = 0.0095    # Body vertices narrower than this and below the shell belong to the trigger guard.
GUARD_BLEND_Z = (-0.014, -0.020)   # Guard weight 0 -> 1 over this z range (shell underside to guard post).
GUARD_BLEND_Y = (-0.020, -0.045)   # Guard weight 0 -> 1 over this y range (the rear end stays on the grip).

PART_NAMES = ("Body", "TeamColor", "Grip", "Trigger", "Tank", "Cap")
MATERIAL_PREFIX = "M_HQ_"
# Source image name -> output PNG name. MetallicSmoothness is derived from the Roughness image.
TEXTURE_OUTPUTS = {"BaseColor": "HQ_BaseColor.png", "Normal": "HQ_Normal.png"}
SMOOTHNESS_OUTPUT = "HQ_MetallicSmoothness.png"


def is_inside_repo(path):
    try:
        return os.path.commonpath([path, REPO_ROOT]) == REPO_ROOT
    except ValueError:
        return False


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="convert_water_pistol_hq.py")
    parser.add_argument("--source", default=DEFAULT_SOURCE, help="input GLB path")
    parser.add_argument("--fbx", default=DEFAULT_FBX, help="FBX output path")
    parser.add_argument("--tex-dir", default=DEFAULT_TEX_DIR, help="texture PNG output folder")
    parser.add_argument("--trigger-back", type=float, default=TRIGGER_BACK, help="trigger and guard shift toward the grip, meters (0 = original)")
    parser.add_argument("--grip-shorten", type=float, default=GRIP_SHORTEN, help="grip shortening, meters (0 = original)")
    parser.add_argument("--render-dir", default=None, help="write preview PNGs here (outside the repo)")
    args = parser.parse_args(argv)
    args.source = os.path.abspath(args.source)
    args.fbx = os.path.abspath(args.fbx)
    args.tex_dir = os.path.abspath(args.tex_dir)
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
            bpy.data.objects.remove(obj)
    missing = [name for name in PART_NAMES if name not in parts]
    if missing:
        raise RuntimeError(f"Source is missing parts: {missing}")
    for obj in parts.values():
        obj.parent = None
        obj.data.transform(obj.matrix_world)
        obj.matrix_world = Matrix.Identity(4)
    return parts


def mesh_verts(obj):
    return [v.co.copy() for v in obj.data.vertices]


def require(condition, message):
    if not condition:
        raise RuntimeError(f"SplashRush.glb does not match the expected pistol layout: {message}")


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
    body_center_x = (body_min.x + body_max.x) / 2.0
    require(abs(body_min.y + body_max.y) <= SYMMETRY_TOLERANCE * body_length, "Body is not symmetric around y=0")

    grip = mesh_verts(parts["Grip"])
    grip_min = Vector((min(c.x for c in grip), min(c.y for c in grip), min(c.z for c in grip)))
    grip_max = Vector((max(c.x for c in grip), max(c.y for c in grip), max(c.z for c in grip)))
    grip_center_x = (grip_min.x + grip_max.x) / 2.0
    require(grip_center_x < body_center_x, "grip is not toward the rear (-X) half of the body (reversed export?)")
    require(grip_min.z < body_min.z, "grip does not hang below the body (upside-down export?)")
    require(parts["Cap"].location.z == 0 and min(c.z for c in mesh_verts(parts["Cap"])) > grip_max.z,
            "cap is not above the grip (upside-down export?)")
    pivot = Vector((grip_center_x, 0.0, grip_max.z))  # Top of the grip.

    nose = [co for co in body if co.x > body_max.x - MUZZLE_TIP_FRACTION * length]
    require(nose, "no nose vertices found")
    nose_z = (min(c.z for c in nose) + max(c.z for c in nose)) / 2.0
    muzzle = Vector((body_max.x, 0.0, nose_z))
    require(abs(body_max.x - max_x) < 1e-6, "muzzle is not at the +X end of the Body (reversed export?)")
    return TARGET_LENGTH / length, pivot, muzzle


def normalize(parts):
    scale, pivot, muzzle = measure(parts)
    # Move the grip top to the origin, scale to meters, then turn +X (muzzle) toward -Y.
    xform = Matrix.Rotation(-math.pi / 2, 4, 'Z') @ Matrix.Scale(scale, 4) @ Matrix.Translation(-pivot)
    for obj in parts.values():
        obj.data.transform(xform)
        obj.data.update()
    print("SCALE_FACTOR:", scale)
    print("PIVOT_SOURCE:", tuple(pivot))
    return xform @ muzzle


def ramp(value, start, end):
    """0 at start, 1 at end (either direction), clamped."""
    return min(1.0, max(0.0, (value - start) / (end - start)))


def reshape_for_small_hand(parts, trigger_back, grip_shorten):
    """Move the trigger and guard back, shorten the grip. Works in normalized space (muzzle -Y, grip top at origin)."""
    if trigger_back:
        for v in parts["Trigger"].data.vertices:
            v.co.y += trigger_back
        for v in parts["Body"].data.vertices:
            co = v.co
            if abs(co.x) > GUARD_HALF_WIDTH:
                continue
            co.y += trigger_back * ramp(co.z, *GUARD_BLEND_Z) * ramp(co.y, *GUARD_BLEND_Y)
    if grip_shorten:
        ay, az = GRIP_AXIS_DOWN
        for v in parts["Grip"].data.vertices:
            co = v.co
            depth = co.y * ay + co.z * az
            shift = grip_shorten * ramp(depth, GRIP_BAND_TOP, GRIP_BAND_BOTTOM)
            co.y -= ay * shift
            co.z -= az * shift
    for obj in parts.values():
        obj.data.update()
    grip = [v.co for v in parts["Grip"].data.vertices]
    low = min(c.z for c in grip)
    butt = [c for c in grip if c.z < low + 0.004]
    center = tuple(round(sum(c[i] for c in butt) / len(butt), 4) for i in range(3))
    print("GRIP_BUTT_BLENDER:", center, "UNITY(right,up,fwd):", (center[0], center[2], -center[1]))


def to_unity(v):
    """Blender (x, y, z) after normalize -> Unity (right, up, forward)."""
    return (v.x, v.z, -v.y)


def export_textures(tex_dir):
    os.makedirs(tex_dir, exist_ok=True)
    for name, out_name in TEXTURE_OUTPUTS.items():
        image = bpy.data.images.get(name)
        if image is None:
            raise RuntimeError(f"Source image missing: {name}")
        image.filepath_raw = os.path.join(tex_dir, out_name)
        image.file_format = 'PNG'
        image.save()
    rough = bpy.data.images.get("Roughness")
    if rough is None:
        raise RuntimeError("Source image missing: Roughness")
    w, h = rough.size
    px = np.array(rough.pixels[:], dtype=np.float32).reshape(-1, 4)
    out = np.zeros_like(px)
    out[:, 0] = px[:, 2]          # Metallic from the blue channel (glTF metallic-roughness packing); all zero here.
    out[:, 1] = out[:, 0]
    out[:, 2] = out[:, 0]
    out[:, 3] = 1.0 - px[:, 1]    # Unity smoothness (alpha) = 1 - roughness (green channel).
    smooth = bpy.data.images.new("HQ_MetallicSmoothness", w, h, alpha=True, float_buffer=False)
    smooth.alpha_mode = 'CHANNEL_PACKED'
    smooth.colorspace_settings.name = 'Non-Color'
    smooth.pixels.foreach_set(out.ravel())
    smooth.filepath_raw = os.path.join(tex_dir, SMOOTHNESS_OUTPUT)
    smooth.file_format = 'PNG'
    smooth.save()
    print("TEXTURES:", tex_dir)


def rename_and_strip_materials(parts):
    """Rename materials to M_HQ_*; drop the node trees so the FBX carries only names."""
    seen = set()
    for obj in parts.values():
        for slot in obj.material_slots:
            if slot.material is None:
                raise RuntimeError(f"Empty material slot on {obj.name}")
            seen.add(slot.material)
    for mat in seen:
        mat.name = MATERIAL_PREFIX + "".join(w[:1].upper() + w[1:] for w in mat.name.split(" "))
    return sorted(m.name for m in seen)


def strip_material_nodes():
    for mat in bpy.data.materials:
        mat.node_tree.nodes.clear()
        out = mat.node_tree.nodes.new("ShaderNodeOutputMaterial")
        bsdf = mat.node_tree.nodes.new("ShaderNodeBsdfPrincipled")
        mat.node_tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])


def build_hierarchy(parts, muzzle_point):
    root = bpy.data.objects.new("WaterPistolHQ", None)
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
        scene.collection.objects.link(obj)
        obj.location = loc
        obj.rotation_euler = (Vector((0, 0, 0.05)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


def render_previews(render_dir):
    os.makedirs(render_dir, exist_ok=True)
    cam = setup_render_scene()
    target = Vector((0.0, -0.10, 0.06))
    views = {
        "side": ((0.9, -0.10, 0.06), True, 0.56),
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
        cam.rotation_euler = (target - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        bpy.context.scene.render.filepath = os.path.join(render_dir, f"pistolhq_{name}.png")
        bpy.ops.render.render(write_still=True)


def main():
    args = parse_args()
    parts = import_source(args.source)
    muzzle_point = normalize(parts)
    reshape_for_small_hand(parts, args.trigger_back, args.grip_shorten)
    export_textures(args.tex_dir)
    materials = rename_and_strip_materials(parts)
    root = build_hierarchy(parts, muzzle_point)
    cap_cos = [v.co for v in parts["Cap"].data.vertices]
    cap_center = Vector((0.0, (min(c.y for c in cap_cos) + max(c.y for c in cap_cos)) / 2.0,
                         max(c.z for c in cap_cos)))  # Already in normalized space (muzzle toward -Y).
    print("MATERIALS:", materials)
    print("TRIANGLES:", triangle_count(root))
    print("MUZZLE_BLENDER:", tuple(muzzle_point))
    print("MUZZLE_UNITY(right,up,fwd) rel. pivot:", tuple(round(x, 4) for x in to_unity(muzzle_point)))
    print("CAP_TOP_UNITY(right,up,fwd) rel. pivot:", tuple(round(x, 4) for x in to_unity(cap_center)))
    xs = [v.co.x for p in parts.values() for v in p.data.vertices]
    ys = [v.co.y for p in parts.values() for v in p.data.vertices]
    print("LENGTH_ALONG_-Y:", round(max(ys) - min(ys), 4), "WIDTH_X:", round(max(xs) - min(xs), 4))
    if args.render_dir:
        render_previews(args.render_dir)
    strip_material_nodes()
    export_fbx(root, args.fbx)
    print("EXPORTED:", args.fbx)


main()
