# Builds the stylized low-poly mannequin player character and exports it as FBX for Unity.
# Written for Blender 5.3.1 (Steam build auto-updates; re-check the version if it breaks).
#
# Run (paths default to repo-relative locations derived from this script):
#   blender.exe --background --factory-startup --python build_player.py
#   blender.exe --background --factory-startup --python build_player.py -- --render-dir <dir> --fbx <path>
#
# Model space: Blender Z up, -Y forward (the face looks toward -Y, which Unity imports as +Z), 1 unit = 1 m,
# height 1.8 m. The parts below are authored facing +Y and turned around in build_player.
# Root origin = ground level between the feet. "PlayerRoot" holds the "Armature" (21 humanoid bones, see
# bone_table) plus the non-deforming "WeaponSocket" bone under RightHand, and one mesh "Player" skinned to it,
# plus the three animation takes "Idle", "Run" and "Aim". The right hand holds the pistol at the same place in Idle
# and Run (solved per frame with a two-bone IK); Aim raises it one-handed to shoulder height. A pistol parented to
# WeaponSocket at local identity points barrel-forward (Unity +Z of the root, up +Y).
import argparse
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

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


def build_pelvis(bm):
    up = Vector((0, 0, 1))
    pelvis = [(0.72, 0.205, 0.13), (0.64, 0.215, 0.14), (0.57, 0.205, 0.135)]
    loft(bm, [(Vector((0, 0, z)), up, rx, ry) for z, rx, ry in pelvis], CLOTHING, None, 'ngon')


def build_shorts_legs(bm):
    up = Vector((0, 0, 1))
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


PARTS = ("head", "neck", "eyes", "cap", "tank_top", "pelvis", "shorts_legs", "legs", "shoes", "arms",
         "hands", "backpack", "straps")
PART_BUILDERS = (build_head, build_neck, build_eyes, build_cap, build_tank_top, build_pelvis,
                 build_shorts_legs, build_legs, build_shoes, build_arms, build_hands,
                 build_backpack_tank, build_straps)

# Place rig joints in final model space (Left = +X), on the arm and leg edge loops.
HIP_Z, KNEE_Z, BALL_Y = 0.58, 0.30, -0.10
ELBOW_S, WRIST_S, HAND_END_S = 0.21, 0.40, 0.565
CLAVICLE_ROOT = (0.05, 0, 1.07)
# Keep these bone heights: Unity's humanoid auto-mapper drops Chest or Neck with other spacings.
HIPS_BONE_Z, SPINE_BONE_Z, CHEST_BONE_Z, NECK_BONE_Z, HEAD_BONE_Z, HEAD_TOP_Z = 0.60, 0.66, 0.80, 1.02, 1.22, 1.75
# Keep the visible neck tube at these heights; the Neck bone sits lower than the tube (see above).
NECK_MESH_Z = (1.12, 1.27)
# Blend widths of the weight ramps around each joint, in meters.
TORSO_RAMP, HIP_RAMP, KNEE_RAMP, ANKLE_RAMP, TOE_RAMP = 0.14, 0.07, 0.05, 0.05, 0.05
SHOULDER_RAMP, ELBOW_RAMP, WRIST_RAMP = 0.10, 0.025, (0.04, 0.03)
MAX_INFLUENCES = 4
FPS = 30
RUN_FRAMES, IDLE_FRAMES, AIM_FRAMES = 20, 60, 30
RUN_ARM_DROP, RUN_ELBOW_BEND = 28, 75  # degrees
# Right-arm pistol hold, in root space (Blender: -Y is forward). The wrist target keeps the hand at chest height.
SOCKET_BONE = "WeaponSocket"
HOLD_WRIST = Vector((-0.18, -0.27, 0.88))
RUN_HOLD_OFFSET = Vector((0, -0.028, 0.034))  # Unity Humanoid lowers the run stance; lift the hold to match Idle.
AIM_WRIST = Vector((-0.14, -0.345, 1.02))   # Aim: right arm nearly straight, wrist at shoulder height, pistol well away from the body.
MIN_REACH_MARGIN = 0.03                         # Required slack in meters on every IK target.
HOLD_ELBOW_POLE = Vector((0.3, 0.1, -1.0))    # Mirrored per side: the elbow bends down and slightly outward/back.
HOLD_HAND_DIR = Vector((0, -1, 0))            # Hand points straight forward, thumb up, palm toward the body.
HOLD_SOCKET_FORWARD, HOLD_SOCKET_UP = 0.07, 0.04  # Socket offset from the wrist along the hand / up, meters.
SOCKET_BONE_LENGTH = 0.04
# World orientation of the socket bone frame in the hold pose. Tuned so the Unity transform comes out
# aligned with the character root (verified by measuring the imported FBX in Unity).
SOCKET_WORLD_ROT = Quaternion((1, 0, 0), math.radians(90))
# Left arm hangs relaxed (idle): direction of the upper arm, forearm and hand in root space.
RELAXED_LEFT_ARM_DIRS = (Vector((0.14, -0.04, -1.0)), Vector((0.10, -0.30, -1.0)), Vector((0.08, -0.40, -1.0)))


def side_name(x):
    return "Left" if x > 0 else "Right"


def bone_table():
    """Return (name, parent, head, tail) for every bone, parents before children."""
    hips, spine, chest, neck, head, top = (HIPS_BONE_Z, SPINE_BONE_Z, CHEST_BONE_Z, NECK_BONE_Z, HEAD_BONE_Z, HEAD_TOP_Z)
    table = [("Hips", None, (0, 0, hips), (0, 0, spine)),
             ("Spine", "Hips", (0, 0, spine), (0, 0, chest)),
             ("Chest", "Spine", (0, 0, chest), (0, 0, neck)),
             ("Neck", "Chest", (0, 0, neck), (0, 0, head)),
             ("Head", "Neck", (0, 0, head), (0, 0, top))]
    for side, sx in (("Left", 1), ("Right", -1)):
        shoulder = Vector((sx * SHOULDER_X, 0, SHOULDER_Z))
        direction = arm_direction(sx)
        elbow, wrist = shoulder + direction * ELBOW_S, shoulder + direction * WRIST_S
        hand_end = shoulder + direction * HAND_END_S
        knee_x = HIP_X + (FOOT_X - HIP_X) * (HIP_Z - KNEE_Z) / (HIP_Z - ANKLE_Z)
        table += [
            (f"{side}Shoulder", "Chest", (sx * CLAVICLE_ROOT[0], 0, CLAVICLE_ROOT[2]), tuple(shoulder)),
            (f"{side}UpperArm", f"{side}Shoulder", tuple(shoulder), tuple(elbow)),
            (f"{side}LowerArm", f"{side}UpperArm", tuple(elbow), tuple(wrist)),
            (f"{side}Hand", f"{side}LowerArm", tuple(wrist), tuple(hand_end)),
            (f"{side}UpperLeg", "Hips", (sx * HIP_X, 0, HIP_Z), (sx * knee_x, 0, KNEE_Z)),
            (f"{side}LowerLeg", f"{side}UpperLeg", (sx * knee_x, 0, KNEE_Z), (sx * FOOT_X, 0, ANKLE_Z)),
            (f"{side}Foot", f"{side}LowerLeg", (sx * FOOT_X, 0, ANKLE_Z), (sx * FOOT_X, BALL_Y, 0.04)),
            (f"{side}Toes", f"{side}Foot", (sx * FOOT_X, BALL_Y, 0.04), (sx * FOOT_X, -0.23, 0.03)),
        ]
    return table


def smooth(edge0, edge1, x):
    """Smoothstep that also accepts edge0 > edge1 (falling ramp)."""
    t = min(1.0, max(0.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3 - 2 * t)


def vertex_weights(part, co):
    """Return {bone: weight} for one vertex. Rigid parts get one bone; joints blend over the loops."""
    side = side_name(co.x)
    if part in ("head", "eyes", "cap"):
        return {"Head": 1.0}
    if part in ("backpack", "straps"):
        return {"Chest": 1.0}
    if part == "pelvis":
        return {"Hips": 1.0}
    if part == "neck":
        t = min(1.0, max(0.0, (co.z - NECK_MESH_Z[0]) / (NECK_MESH_Z[1] - NECK_MESH_Z[0])))
        # Give Neck half of each ring: the tube has only two rings and Unity ignores unweighted bones.
        return {"Head": 0.5 * t, "Chest": 0.5 * (1 - t), "Neck": 0.5}
    if part == "tank_top":
        hips = 1 - smooth(HIPS_BONE_Z, HIPS_BONE_Z + TORSO_RAMP, co.z)
        chest = smooth(CHEST_BONE_Z, CHEST_BONE_Z + TORSO_RAMP, co.z)
        return {"Hips": hips, "Chest": chest, "Spine": 1 - hips - chest}
    if part == "shorts_legs":
        upper = smooth(HIP_Z + HIP_RAMP, HIP_Z - HIP_RAMP, co.z)
        return {f"{side}UpperLeg": upper, "Hips": 1 - upper}
    if part == "legs":
        upper = 1 - smooth(KNEE_Z + KNEE_RAMP, KNEE_Z - KNEE_RAMP, co.z)
        foot = smooth(ANKLE_Z + ANKLE_RAMP, ANKLE_Z, co.z)
        return {f"{side}UpperLeg": upper, f"{side}Foot": foot, f"{side}LowerLeg": 1 - upper - foot}
    if part == "shoes":
        toes = smooth(BALL_Y, BALL_Y - TOE_RAMP, co.y)
        return {f"{side}Toes": toes, f"{side}Foot": 1 - toes}
    # Weight arms and hands along one chain so the wrist stays continuous across the weld.
    shoulder = Vector((SHOULDER_X if co.x > 0 else -SHOULDER_X, 0, SHOULDER_Z))
    s = (co - shoulder).dot(arm_direction(1 if co.x > 0 else -1))
    clavicle = 1 - smooth(0.0, SHOULDER_RAMP, s)
    lower = smooth(ELBOW_S - ELBOW_RAMP, ELBOW_S + ELBOW_RAMP, s)
    hand = smooth(WRIST_S - WRIST_RAMP[0], WRIST_S + WRIST_RAMP[1], s)
    return {f"{side}Shoulder": clavicle, f"{side}UpperArm": (1 - clavicle) * (1 - lower),
            f"{side}LowerArm": (1 - clavicle) * lower * (1 - hand), f"{side}Hand": (1 - clavicle) * lower * hand}


def assign_weights(bm, part_layer, bone_names):
    """Write normalized weights, keeping at most MAX_INFLUENCES bones per vertex."""
    deform = bm.verts.layers.deform.verify()
    for v in bm.verts:
        weights = vertex_weights(PARTS[v[part_layer]], v.co)
        top = sorted(((n, w) for n, w in weights.items() if w > 1e-4), key=lambda item: -item[1])
        top = top[:MAX_INFLUENCES]
        total = sum(w for _, w in top)
        for name, w in top:
            v[deform][bone_names.index(name)] = w / total


def hold_hand_rotation():
    """World rotation of the right hand in the pistol hold: pointing forward, thumb up."""
    point = arm_direction(-1).rotation_difference(HOLD_HAND_DIR)
    rest_thumb = Vector((0, -1, 0))  # The thumb sits on the front edge of the palm.
    roll = (point @ rest_thumb).rotation_difference(Vector((0, 0, 1)))
    return roll @ point


def add_socket_bone(arm_data):
    """Add the non-deforming socket in the palm; its rest frame is chosen so the hold pose gives SOCKET_WORLD_ROT."""
    hand = arm_data.edit_bones["RightHand"]
    delta = hold_hand_rotation()
    hold_offset = HOLD_HAND_DIR * HOLD_SOCKET_FORWARD + Vector((0, 0, HOLD_SOCKET_UP))
    head = hand.head + delta.inverted() @ hold_offset
    rest_rot = (delta.inverted() @ SOCKET_WORLD_ROT).to_matrix().to_4x4()
    bone = arm_data.edit_bones.new(SOCKET_BONE)
    bone.head = head
    bone.tail = head + Vector((0, SOCKET_BONE_LENGTH, 0))
    bone.matrix = Matrix.Translation(head) @ rest_rot
    bone.parent = hand
    bone.use_deform = False


def build_armature(root, mesh_obj):
    arm_data = bpy.data.armatures.new("Armature")
    arm = bpy.data.objects.new("Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    arm.parent = root
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for name, parent, head, tail in bone_table():
        bone = arm_data.edit_bones.new(name)
        bone.head, bone.tail = head, tail
        if parent:
            bone.parent = arm_data.edit_bones[parent]
    add_socket_bone(arm_data)
    bpy.ops.object.mode_set(mode='OBJECT')
    for name in (b[0] for b in bone_table()):
        mesh_obj.vertex_groups.new(name=name)
    mesh_obj.parent = root
    mesh_obj.modifiers.new("Armature", 'ARMATURE').object = arm
    return arm


def build_player():
    bm = bmesh.new()
    part_layer = bm.verts.layers.int.new("part")
    for index, builder in enumerate(PART_BUILDERS):
        count = len(bm.verts)
        builder(bm)
        for v in list(bm.verts)[count:]:
            v[part_layer] = index
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi, 3, 'Z'))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    assign_weights(bm, part_layer, [b[0] for b in bone_table()])
    bm.verts.layers.int.remove(part_layer)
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
    arm = build_armature(root, body)
    if SOCKET_BONE in body.vertex_groups:
        raise RuntimeError(f"{SOCKET_BONE} must not deform the mesh but has a vertex group")
    return root, arm


def rot(axis, degrees):
    return Quaternion(axis, math.radians(degrees))


def rot_x(degrees):
    return rot((1, 0, 0), degrees)


def rot_y(degrees):
    return rot((0, 1, 0), degrees)


def rot_z(degrees):
    return rot((0, 0, 1), degrees)


def rest_direction(arm, name):
    bone = arm.data.bones[name]
    return (bone.tail_local - bone.head_local).normalized()


def point_bone(arm, name, direction):
    """World rotation that turns a bone from its rest direction to the given direction."""
    return rest_direction(arm, name).rotation_difference(direction.normalized())


def two_bone_elbow(shoulder, target, pole):
    """Return the elbow position for a two-bone arm that reaches target, bending toward pole."""
    upper, lower = ELBOW_S, WRIST_S - ELBOW_S
    reach = target - shoulder
    dist = reach.length
    if dist < 1e-6:
        raise RuntimeError("IK target coincides with the shoulder")
    if dist > upper + lower - MIN_REACH_MARGIN:
        raise RuntimeError(f"IK target needs {dist:.3f} m, more than {upper + lower - MIN_REACH_MARGIN:.3f} m allowed")
    if dist < abs(upper - lower) + 1e-3:
        raise RuntimeError(f"IK target too close to the shoulder: {dist:.3f} m")
    axis = reach / dist
    bend = pole - axis * pole.dot(axis)
    if bend.length < 1e-6:
        raise RuntimeError("Elbow pole is parallel to the shoulder-to-target axis")
    along = (upper ** 2 - lower ** 2 + dist ** 2) / (2 * dist)
    return shoulder + axis * along + bend.normalized() * math.sqrt(upper ** 2 - along ** 2)


def hold_arm(arm, deltas, side, wrist):
    """Solve one arm so the wrist stays at the target in root space whatever the body does."""
    apply_pose(arm, deltas, Vector())  # Solve without the hips bob.
    bpy.context.view_layer.update()
    shoulder = arm.pose.bones[f"{side}UpperArm"].head.copy()
    pole = Vector((HOLD_ELBOW_POLE.x * (1 if side == "Left" else -1), HOLD_ELBOW_POLE.y, HOLD_ELBOW_POLE.z))
    elbow = two_bone_elbow(shoulder, wrist, pole)
    deltas[f"{side}UpperArm"] = point_bone(arm, f"{side}UpperArm", elbow - shoulder)
    deltas[f"{side}LowerArm"] = point_bone(arm, f"{side}LowerArm", wrist - elbow)
    deltas[f"{side}Hand"] = hold_hand_rotation()


def relax_left_arm(arm, deltas, sway=Quaternion()):
    for bone, direction in zip(("UpperArm", "LowerArm", "Hand"), RELAXED_LEFT_ARM_DIRS):
        deltas[f"Left{bone}"] = sway @ point_bone(arm, f"Left{bone}", direction)


def run_pose(arm, frame):
    """Return (world-space rotation per bone, hips offset) for a run frame; X rotation tilts forward."""
    phi = 2 * math.pi * frame / RUN_FRAMES
    deltas = {
        "Hips": rot_z(-4 * math.sin(phi)) @ rot_x(5),
        "Spine": rot_z(4 * math.sin(phi)) @ rot_x(10),
        "Chest": rot_z(8 * math.sin(phi)) @ rot_x(12),
        "Neck": rot_x(5),
        "Head": rot_x(0),
    }
    for side, sign, phase in (("Left", 1, 0.0), ("Right", -1, math.pi)):
        swing = 32 * math.sin(phi + phase)
        flex = 10 + 55 * max(0.0, math.cos(phi + phase)) ** 1.5
        shin = -swing + flex
        deltas[f"{side}UpperLeg"] = rot_x(-swing)
        deltas[f"{side}LowerLeg"] = rot_x(shin)
        deltas[f"{side}Foot"] = rot_x(-0.5 * shin)
        deltas[f"{side}Toes"] = rot_x(-0.5 * shin)
        if side == "Left":
            arm_forward = -0.9 * swing
            adduct = rot_y(sign * RUN_ARM_DROP)
            deltas["LeftUpperArm"] = rot_x(-arm_forward) @ adduct
            deltas["LeftLowerArm"] = rot_x(-(arm_forward + RUN_ELBOW_BEND)) @ adduct
            deltas["LeftHand"] = deltas["LeftLowerArm"]
    hips_offset = Vector((0, 0, -0.03 * math.cos(2 * phi)))
    # Exclude the hips bob from the IK: in Unity the hips height moved 8 mm instead of the authored 60 mm,
    # so compensating for it swung the hand 7 cm.
    hold_arm(arm, deltas, "Right", HOLD_WRIST + RUN_HOLD_OFFSET)
    return deltas, hips_offset


def idle_pose(arm, frame):
    """Return (world-space rotation per bone, hips offset) for an idle frame."""
    phi = 2 * math.pi * frame / IDLE_FRAMES
    deltas = {
        "Spine": rot_x(0.8 * math.sin(phi)),
        "Chest": rot_x(1.6 * math.sin(phi)),
        "Neck": rot_x(1.6 * math.sin(phi)),
        "Head": rot_x(1.2 * math.sin(phi - 0.5)),
    }
    relax_left_arm(arm, deltas, rot_x(2.5 * math.sin(phi + 0.6)))
    hips_offset = Vector((0, 0, 0.006 * math.sin(phi)))
    hold_arm(arm, deltas, "Right", HOLD_WRIST)  # The hold target excludes the hips bob.
    return deltas, hips_offset


def aim_pose(arm, frame):
    """Return (world-space rotation per bone, hips offset) for an aim frame: upper body only, legs at rest."""
    phi = 2 * math.pi * frame / AIM_FRAMES
    deltas = {
        "Spine": rot_x(0.4 * math.sin(phi)),
        "Chest": rot_x(0.8 * math.sin(phi)),
        "Neck": rot_x(0.8 * math.sin(phi)),
        "Head": rot_x(0.6 * math.sin(phi - 0.5)),
    }
    hips_offset = Vector()
    relax_left_arm(arm, deltas)
    hold_arm(arm, deltas, "Right", AIM_WRIST)
    return deltas, hips_offset


def apply_pose(arm, deltas, hips_offset):
    """Pose every bone so its world rotation is the given delta composed with its rest rotation."""
    identity = Quaternion()
    for bone in arm.data.bones:
        if bone.name == SOCKET_BONE:
            continue  # The socket rides on the hand with an identity local pose.
        pose_bone = arm.pose.bones[bone.name]
        rest = bone.matrix_local.to_3x3()
        own = deltas.get(bone.name, identity)
        parent = deltas.get(bone.parent.name, identity) if bone.parent else identity
        local = rest.inverted() @ (parent.inverted() @ own).to_matrix() @ rest
        pose_bone.rotation_mode = 'QUATERNION'
        pose_bone.rotation_quaternion = local.to_quaternion()
        if bone.name == "Hips":
            pose_bone.location = rest.inverted() @ hips_offset


def require_loop(name, first, last, eps=1e-4):  # eps in meters for the hips offset
    """Fail the build if a take does not end where it starts."""
    (first_deltas, first_hips), (last_deltas, last_hips) = first, last
    if (first_hips - last_hips).length > eps:
        raise RuntimeError(f"{name}: hips offset differs between first and last frame")
    for bone in set(first_deltas) | set(last_deltas):
        a, b = first_deltas.get(bone, Quaternion()), last_deltas.get(bone, Quaternion())
        angle = a.rotation_difference(b).angle
        if min(angle, 2 * math.pi - angle) > math.radians(0.05):
            raise RuntimeError(f"{name}: {bone} differs between first and last frame")


def create_action(arm, name, last_frame, pose_fn):
    anim = arm.animation_data_create()
    # Solve every frame with no animation attached: the IK reads the evaluated pose, and an attached action or
    # NLA strip would overwrite the pose with its own frame-0 values on each update.
    anim.use_nla = False
    anim.action = None
    poses = [pose_fn(arm, frame) for frame in range(last_frame + 1)]
    require_loop(name, poses[0], poses[-1])
    action = bpy.data.actions.new(name)
    anim.action = action
    for frame, pose in enumerate(poses):
        apply_pose(arm, *pose)
        for pose_bone in (b for b in arm.pose.bones if b.name != SOCKET_BONE):
            pose_bone.keyframe_insert("rotation_quaternion", frame=frame)
            if pose_bone.name == "Hips":
                pose_bone.keyframe_insert("location", frame=frame)
    # Push the action into its own NLA track: strip names become the FBX take names ("Idle", "Run", "Aim").
    anim.action = None
    strip = anim.nla_tracks.new().strips.new(name, 0, action)
    strip.extrapolation = 'NOTHING'  # Leave the rig at rest outside the clip.
    return action


def build_animations(arm):
    bpy.context.scene.render.fps = FPS
    actions = [create_action(arm, "Idle", IDLE_FRAMES, idle_pose), create_action(arm, "Run", RUN_FRAMES, run_pose),
               create_action(arm, "Aim", AIM_FRAMES, aim_pose)]
    arm.animation_data.use_nla = True
    apply_pose(arm, {}, Vector())
    return actions


def triangle_count(root):
    total = 0
    for obj in root.children_recursive:
        if obj.type == 'MESH':
            total += sum(len(p.vertices) - 2 for p in obj.data.polygons)
    return total


def export_fbx(root, path):
    bpy.context.scene.frame_set(-10)  # Park the timeline outside all strips so the bind pose is the rest pose.
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for child in root.children_recursive:
        child.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={'EMPTY', 'MESH', 'ARMATURE'},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=True,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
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


def render_pose(cam, render_dir, name, arm, action, frame, views=None):
    arm.animation_data.action = action
    bpy.context.scene.frame_set(frame)
    render_views(cam, render_dir, f"_{name}", views or {"side": (6, 0, 0.9)})
    arm.animation_data.action = None
    apply_pose(arm, {}, Vector())


def render_previews(render_dir, arm, actions):
    os.makedirs(render_dir, exist_ok=True)
    for track in arm.animation_data.nla_tracks:
        track.mute = True  # Mute tracks so only the active action poses the rig.
    cam = setup_render_scene()
    views = {
        "front": (0, -6, 0.9),
        "side": (6, 0, 0.9),
        "back": (0, 6, 0.9),
        "three_quarter": (4.2, -4.2, 2.2),
    }
    render_views(cam, render_dir, "", views)
    by_name = {a.name: a for a in actions}
    for frame in (0, 5, 10, 15):
        render_pose(cam, render_dir, f"run_{frame:02d}", arm, by_name["Run"], frame)
    render_pose(cam, render_dir, "idle_30", arm, by_name["Idle"], 30)
    render_pose(cam, render_dir, "aim_15", arm, by_name["Aim"], 15,
                {"side": (6, 0, 0.9), "front": (0, -6, 0.9), "three_quarter": (4.2, -4.2, 2.2)})
    # Recolor the team slot to pink for a render-only team color check.
    team = bpy.data.materials["M_TeamColor"]
    team.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = PREVIEW_TEAM_COLOR
    render_views(cam, render_dir, "_pink", {"three_quarter": views["three_quarter"]})


def main():
    args = parse_args()
    reset_scene()
    root, arm = build_player()
    actions = build_animations(arm)
    print("TRIANGLES:", triangle_count(root))
    export_fbx(root, args.fbx)
    print("EXPORTED:", args.fbx)
    if args.render_dir:
        render_previews(args.render_dir, arm, actions)


main()
