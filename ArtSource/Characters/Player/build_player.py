# Builds the stylized low-poly mannequin player character and exports it as FBX for Unity.
# Written for Blender 5.3.1 (Steam build auto-updates; re-check the version if it breaks).
#
# Run (paths default to repo-relative locations derived from this script):
#   blender.exe --background --factory-startup --python build_player.py
#   blender.exe --background --factory-startup --python build_player.py -- --render-dir <dir> --fbx <path>
#
# Model space: Blender Z up, -Y forward (the face looks toward -Y, which Unity imports as +Z), 1 unit = 1 m,
# height 1.8 m. The parts below are authored facing +Y and turned around in build_player.
# Root origin = ground level between the feet. The body is one mesh ("Player") under "PlayerRoot".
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
    REPO_ROOT, "Game", "Assets", "_Project", "Art", "Characters", "Player", "Player.fbx"
)

# Slot order matters: the index is the face material index.
SLOTS = ["M_TeamColor", "M_Skin", "M_Clothing", "M_Eyes", "M_BackpackTank"]
TEAM, SKIN, CLOTHING, EYES, TANK = range(len(SLOTS))
COLORS = {
    "M_TeamColor": (0.78, 0.78, 0.78, 1.0),     # light gray, Unity replaces it per team
    "M_Skin": (0.78, 0.64, 0.52, 1.0),          # muted warm beige placeholder
    "M_Clothing": (0.20, 0.21, 0.24, 1.0),      # dark charcoal
    "M_Eyes": (0.02, 0.02, 0.02, 1.0),          # black
    "M_BackpackTank": (0.45, 0.85, 0.93, 1.0),  # light cyan, translucency is set in Unity
}
PREVIEW_TEAM_COLOR = (0.95, 0.45, 0.65, 1.0)    # render-only pink, never exported

SEGMENTS = 12
ARM_ANGLE = math.radians(45)
SHOULDER_X, SHOULDER_Z = 0.215, 1.04
HIP_X, ANKLE_Z = 0.115, 0.10
FOOT_X = 0.14


def is_inside_repo(path):
    try:
        return os.path.commonpath([path, REPO_ROOT]) == REPO_ROOT
    except ValueError:
        return False  # Different drive: cannot be inside the repo.


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="build_player.py")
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


def frame(direction):
    """Return two unit vectors perpendicular to direction and to each other."""
    ref = Vector((0, 0, 1)) if abs(direction.z) < 0.9 else Vector((0, 1, 0))
    u = direction.cross(ref).normalized()
    return u, direction.cross(u)


def loft(bm, rings, mat, start_cap='ngon', end_cap='ngon'):
    """Skin elliptical rings into a tube.

    rings: list of (center, direction, radius_u, radius_v). A cap is None (open),
    'ngon', or a Vector apex that closes the end with a triangle fan.
    """
    grid = []
    for center, direction, rx, rv in rings:
        u, v = frame(direction.normalized())
        grid.append([
            bm.verts.new(center + u * (rx * math.cos(a)) + v * (rv * math.sin(a)))
            for a in (2 * math.pi * k / SEGMENTS for k in range(SEGMENTS))
        ])

    def add_face(verts):
        bm.faces.new(verts).material_index = mat

    for ring, nxt in zip(grid, grid[1:]):
        for k in range(SEGMENTS):
            k2 = (k + 1) % SEGMENTS
            add_face([ring[k], ring[k2], nxt[k2], nxt[k]])
    for ring, cap, outward in ((grid[0], start_cap, False), (grid[-1], end_cap, True)):
        if cap is None:
            continue
        if cap == 'ngon':
            add_face(ring if outward else ring[::-1])
            continue
        apex = bm.verts.new(cap)
        for k in range(SEGMENTS):
            a, b = ring[k], ring[(k + 1) % SEGMENTS]
            add_face([apex, a, b] if outward else [apex, b, a])


def straight(bm, start, end, profile, mat, start_cap='ngon', end_cap='ngon'):
    """Loft along a line. profile: list of (t, radius_u, radius_v), t in 0..1."""
    direction = end - start
    rings = [(start + direction * t, direction, rx, rv) for t, rx, rv in profile]
    loft(bm, rings, mat, start_cap, end_cap)


def ellipsoid(bm, center, radii, mat, rows=6):
    """Add a UV ellipsoid with its poles on the Z axis."""
    rx, ry, rz = radii
    up = Vector((0, 0, 1))
    rings = []
    for i in range(1, rows):
        phi = math.pi * (rows - i) / rows
        rings.append((center + Vector((0, 0, rz * math.cos(phi))), up,
                      rx * math.sin(phi), ry * math.sin(phi)))
    loft(bm, rings, mat, center - Vector((0, 0, rz)), center + Vector((0, 0, rz)))


def build_head(bm):
    ellipsoid(bm, Vector((0, 0, 1.46)), (0.25, 0.235, 0.24), SKIN, rows=9)


def build_neck(bm):
    straight(bm, Vector((0, 0, 1.12)), Vector((0, 0, 1.27)), [(0, 0.072, 0.072), (1, 0.066, 0.066)], SKIN)


def build_eyes(bm):
    for sx in (1, -1):
        ellipsoid(bm, Vector((sx * 0.09, 0.212, 1.43)), (0.026, 0.016, 0.03), EYES, rows=4)


def build_cap(bm):
    up = Vector((0, 0, 1))
    base_z, height, radius = 1.50, 0.30, 0.265
    rings = [(Vector((0, 0, base_z - 0.02)), up, radius, radius * 0.97)]
    for deg in (0, 28, 52, 72, 84):
        theta = math.radians(deg)
        rings.append((Vector((0, 0, base_z + height * math.sin(theta))), up,
                      radius * math.cos(theta), radius * 0.97 * math.cos(theta)))
    loft(bm, rings, TEAM, None, Vector((0, 0, base_z + height)))
    # Add the visor as a flat oval plate sloping slightly down.
    straight(bm, Vector((0, 0.20, 1.54)), Vector((0, 0.43, 1.51)),
             [(0, 0.17, 0.014), (0.45, 0.165, 0.012), (0.85, 0.125, 0.010), (1, 0.08, 0.008)], TEAM)


def build_tank_top(bm):
    up = Vector((0, 0, 1))
    profile = [(0.64, 0.21, 0.14), (0.70, 0.215, 0.145), (0.85, 0.22, 0.148), (0.98, 0.225, 0.15),
               (1.06, 0.205, 0.135), (1.10, 0.155, 0.11), (1.14, 0.085, 0.085)]
    loft(bm, [(Vector((0, 0, z)), up, rx, ry) for z, rx, ry in profile], TEAM, None, 'ngon')


def build_shorts(bm):
    up = Vector((0, 0, 1))
    pelvis = [(0.72, 0.205, 0.13), (0.64, 0.215, 0.14), (0.57, 0.205, 0.135)]
    loft(bm, [(Vector((0, 0, z)), up, rx, ry) for z, rx, ry in pelvis], CLOTHING, None, 'ngon')
    for sx in (1, -1):
        # Add four loops down the shorts leg so the hip bends cleanly.
        profile = [(0.64, 0.108), (0.60, 0.11), (0.54, 0.112), (0.47, 0.112)]
        loft(bm, [(Vector((sx * HIP_X, 0, z)), -up, r, r) for z, r in profile], CLOTHING, 'ngon', None)


def build_legs(bm):
    for sx in (1, -1):
        hip = Vector((sx * HIP_X, 0, 0.50))
        ankle = Vector((sx * FOOT_X, 0, ANKLE_Z))
        # Keep three loops around the knee (z 0.30) and around the ankle for clean bending.
        profile = [(0, 0.088, 0.088), (0.2, 0.086, 0.086), (0.42, 0.082, 0.082), (0.5, 0.08, 0.08),
                   (0.58, 0.082, 0.082), (0.75, 0.076, 0.076), (0.86, 0.07, 0.07),
                   (0.93, 0.068, 0.068), (1, 0.068, 0.068)]
        straight(bm, hip, ankle, profile, SKIN)


def build_shoes(bm):
    for sx in (1, -1):
        forward = Vector((0, 1, 0))
        profile = [(-0.10, 0.05, 0.04), (-0.08, 0.078, 0.058), (0.0, 0.088, 0.062), (0.09, 0.088, 0.056),
                   (0.17, 0.078, 0.044), (0.22, 0.05, 0.03)]
        rings = [(Vector((sx * FOOT_X, y, rv)), forward, rx, rv) for y, rx, rv in profile]
        loft(bm, rings, CLOTHING, Vector((sx * FOOT_X, -0.115, 0.035)), Vector((sx * FOOT_X, 0.235, 0.03)))
        up = Vector((0, 0, 1))
        collar = [(0.06, 0.08), (0.125, 0.074)]
        loft(bm, [(Vector((sx * FOOT_X, 0, z)), up, r, r) for z, r in collar], CLOTHING, None, None)


def arm_direction(sx):
    return Vector((sx * math.sin(ARM_ANGLE), 0, -math.cos(ARM_ANGLE)))


def build_arms(bm):
    for sx in (1, -1):
        shoulder = Vector((sx * SHOULDER_X, 0, SHOULDER_Z))
        direction = arm_direction(sx)
        # Keep three loops around each joint: shoulder (0 m), elbow (0.21 m), wrist (0.40 m).
        profile = [(0.0, 0.055), (0.04, 0.078), (0.10, 0.076), (0.16, 0.07), (0.185, 0.066), (0.21, 0.065),
                   (0.235, 0.065), (0.30, 0.06), (0.36, 0.056), (0.38, 0.055), (0.40, 0.054)]
        loft(bm, [(shoulder + direction * s, direction, r, r) for s, r in profile], SKIN, 'ngon', None)


def build_hands(bm):
    for sx in (1, -1):
        shoulder = Vector((sx * SHOULDER_X, 0, SHOULDER_Z))
        direction = arm_direction(sx)
        # Flatten the mitten so its palm faces the body.
        profile = [(0.40, 0.054, 0.054), (0.43, 0.07, 0.042), (0.49, 0.075, 0.042), (0.53, 0.062, 0.036),
                   (0.55, 0.04, 0.024)]
        rings = [(shoulder + direction * s, direction, rx, rv) for s, rx, rv in profile]
        loft(bm, rings, SKIN, None, shoulder + direction * 0.565)
        # Add the thumb on the front edge of the palm.
        thumb_dir = (direction * 0.55 + Vector((0, 0.85, 0))).normalized()
        thumb_start = shoulder + direction * 0.44 + Vector((0, 0.05, 0))
        thumb = [(thumb_start + thumb_dir * s, thumb_dir, r, r) for s, r in ((0, 0.028), (0.035, 0.028), (0.08, 0.021))]
        loft(bm, thumb, SKIN, 'ngon', thumb_start + thumb_dir * 0.1)


def build_backpack_tank(bm):
    up = Vector((0, 0, 1))
    profile = [(0.72, 0.09), (0.76, 0.118), (0.9, 0.125), (1.08, 0.125), (1.12, 0.105)]
    center_y = -0.245
    rings = [(Vector((0, center_y, z)), up, r, r) for z, r in profile]
    loft(bm, rings, TANK, Vector((0, center_y, 0.70)), Vector((0, center_y, 1.145)))


def build_straps(bm):
    path = [(-0.165, 0.80), (-0.15, 0.85), (-0.145, 0.95), (-0.138, 1.03), (-0.118, 1.08), (-0.075, 1.118),
            (-0.03, 1.147), (0.03, 1.147), (0.075, 1.118), (0.118, 1.08), (0.135, 1.03), (0.148, 0.95),
            (0.15, 0.88)]
    for sx in (1, -1):
        pts = [Vector((sx * 0.09, y, z)) for y, z in path]
        rings = []
        for i, p in enumerate(pts):
            tangent = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
            rings.append((p, tangent, 0.03, 0.009))
        loft(bm, rings, TEAM)


def build_player():
    bm = bmesh.new()
    for part in (build_head, build_neck, build_eyes, build_cap, build_tank_top, build_shorts, build_legs,
                 build_shoes, build_arms, build_hands, build_backpack_tank, build_straps):
        part(bm)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi, 3, 'Z'))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    mesh = bpy.data.meshes.new("Player")
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = False
    for name in SLOTS:
        mesh.materials.append(make_material(name))

    root = bpy.data.objects.new("PlayerRoot", None)
    root.empty_display_type = 'PLAIN_AXES'
    bpy.context.scene.collection.objects.link(root)
    body = bpy.data.objects.new("Player", mesh)
    bpy.context.scene.collection.objects.link(body)
    body.parent = root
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
    scene.render.resolution_x = 600
    scene.render.resolution_y = 900
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.86, 0.88, 0.90, 1.0)
    bg.inputs["Strength"].default_value = 0.45
    scene.world = world
    lights = (("KeyLight", (3, -4, 5), 1.7), ("FillLight", (-4, -2, 2), 0.6), ("BackLight", (0, 4, 3), 0.6))
    for name, loc, energy in lights:
        light = bpy.data.lights.new(name, 'SUN')
        light.energy = energy
        obj = bpy.data.objects.new(name, light)
        bpy.context.scene.collection.objects.link(obj)
        obj.location = loc
        obj.rotation_euler = (Vector((0, 0, 0.9)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    bpy.context.scene.collection.objects.link(cam)
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 2.1
    scene.camera = cam
    return cam


def render_views(cam, render_dir, suffix, views):
    target = Vector((0.0, 0.0, 0.9))
    for name, loc in views.items():
        cam.location = loc
        cam.rotation_euler = (target - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        bpy.context.scene.render.filepath = os.path.join(render_dir, f"player_{name}{suffix}.png")
        bpy.ops.render.render(write_still=True)


def render_previews(render_dir):
    os.makedirs(render_dir, exist_ok=True)
    cam = setup_render_scene()
    views = {
        "front": (0, -6, 0.9),
        "side": (6, 0, 0.9),
        "back": (0, 6, 0.9),
        "three_quarter": (4.2, -4.2, 2.2),
    }
    render_views(cam, render_dir, "", views)
    # Recolor the team slot to pink for a render-only team color check.
    team = bpy.data.materials["M_TeamColor"]
    team.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = PREVIEW_TEAM_COLOR
    render_views(cam, render_dir, "_pink", {"three_quarter": views["three_quarter"]})


def main():
    args = parse_args()
    reset_scene()
    root = build_player()
    print("TRIANGLES:", triangle_count(root))
    export_fbx(root, args.fbx)
    print("EXPORTED:", args.fbx)
    if args.render_dir:
        render_previews(args.render_dir)


main()
