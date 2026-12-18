# Rigs the GPT Astra character (SplashKid.glb) with the same 21-bone humanoid skeleton as the current player
# (look-dev experiment) and exports it as FBX for Unity.
# Written for Blender 5.3.1 (Steam build auto-updates; re-check the version if it breaks).
#
# Run (paths default to repo-relative locations derived from this script):
#   blender.exe --background --factory-startup --python build_character_hq.py
#   blender.exe --background --factory-startup --python build_character_hq.py -- --render-dir <dir>
#
# Source space (glTF imported by Blender): Z up, faces -Y (glTF +Z), 1 unit = 1 m, feet at z=0, tank on the back (+Y).
# Output space is the same (Blender -Y forward becomes Unity +Z with the FBX settings below), exactly like
# ArtSource/Characters/Player/build_player.py. Character left = +X, right = -X.
# Hierarchy: SplashKidRoot (empty) > Armature (21 bones + WeaponSocket) and the meshes Body and Tank. Body is skinned with
# automatic weights (heat map); Tank is skinned 100% to Chest. Joints are measured from the Body mesh (A-pose, 45 degree arms),
# so the script only works for this character layout; validation fails loudly when the layout does not match.
# Textures are written as PNGs next to the Unity assets and are NOT embedded in the FBX; the FBX keeps only material names.
import argparse
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.kdtree import KDTree

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, SCRIPT_DIR)  # Blender does not put the script folder on the import path.
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
DEFAULT_SOURCE = os.path.join(SCRIPT_DIR, "SplashKid.glb")
OUTPUT_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "_Project", "Art", "LookDev", "CharacterHQ")
DEFAULT_FBX = os.path.join(OUTPUT_DIR, "SplashKid.fbx")
DEFAULT_TEX_DIR = os.path.join(OUTPUT_DIR, "Textures")

TARGET_HEIGHT = 1.8
HEIGHT_TOLERANCE = 0.05
MAX_INFLUENCES = 4
MATERIAL_PREFIX = "M_HQChar_"
# Source image name -> output PNG name. MetallicSmoothness is derived from the packed mask image.
TEXTURE_OUTPUTS = {
    "BaseColor_Alpha": "HQChar_BaseColor.png",
    "Normal": "HQChar_Normal.png",
    "TeamMask_Roughness_Metallic": "HQChar_TeamMask_Roughness_Metallic.png",
}
PACKED_IMAGE = "TeamMask_Roughness_Metallic"
SMOOTHNESS_OUTPUT = "HQChar_MetallicSmoothness.png"

# Rig layout offsets that are conventions, not measurements (meters).
CROTCH_TO_HIP = 0.11            # Hip joint above the crotch.
SPINE_ABOVE_HIPS = 0.08
KNEE_FRACTION = 0.46            # Knee height between ankle (0) and hip (1).
ANKLE_FRACTION_OF_SHOE = 0.70   # Ankle joint height as a fraction of the shoe top height.
CLAVICLE_X, CLAVICLE_ABOVE_SHOULDER = 0.04, 0.03
SHOULDER_OUTSIDE_TORSO = 0.045  # Shoulder joint this far outside the torso half width.
BALL_FROM_TOE = 0.10
HAND_LENGTH = 0.17              # Hand bone length along the arm line.
HEAD_ABOVE_NECK_MIN = 0.02      # Head bone starts this far above the narrowest neck height.
# Pistol hold (copied from build_player.py; the clips keep the hand at the same pose, so the socket stays the same).
SOCKET_BONE = "WeaponSocket"
HOLD_HAND_DIR = Vector((0, -1, 0))
HOLD_SOCKET_FORWARD, HOLD_SOCKET_UP = 0.055, 0.025  # Tuned in Unity for the big hands (build_player.py uses 0.07, 0.04).
SOCKET_BONE_LENGTH = 0.04
SOCKET_WORLD_ROT = Quaternion((1, 0, 0), math.radians(90))


def is_inside_repo(path):
    try:
        return os.path.commonpath([path, REPO_ROOT]) == REPO_ROOT
    except ValueError:
        return False


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="build_character_hq.py")
    parser.add_argument("--source", default=DEFAULT_SOURCE, help="input GLB path")
    parser.add_argument("--fbx", default=DEFAULT_FBX, help="FBX output path")
    parser.add_argument("--tex-dir", default=DEFAULT_TEX_DIR, help="texture PNG output folder")
    parser.add_argument("--finger-render-dir", default=None, help="write finger test renders here (outside the repo)")
    parser.add_argument("--render-dir", default=None, help="write preview PNGs here (outside the repo)")
    args = parser.parse_args(argv)
    args.source = os.path.abspath(args.source)
    args.fbx = os.path.abspath(args.fbx)
    args.tex_dir = os.path.abspath(args.tex_dir)
    if args.finger_render_dir:
        args.finger_render_dir = os.path.abspath(args.finger_render_dir)
        if is_inside_repo(args.finger_render_dir):
            parser.error("--finger-render-dir must be outside the repository")
    if args.render_dir:
        args.render_dir = os.path.abspath(args.render_dir)
        if is_inside_repo(args.render_dir):
            parser.error("--render-dir must be outside the repository")
    return args


def require(condition, message):
    if not condition:
        raise RuntimeError(f"SplashKid.glb does not match the expected layout: {message}")


# ---------------------------------------------------------------- import and validation

def import_source(path):
    if not os.path.isfile(path):
        raise RuntimeError(f"Source model not found: {path}")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    require(sorted(o.name for o in meshes) == ["Body", "Tank"], f"expected meshes Body+Tank, got {[o.name for o in meshes]}")
    require(not [o for o in bpy.data.objects if o.type == 'ARMATURE'], "source already has a skeleton")
    for obj in meshes:
        obj.parent = None
        obj.data.transform(obj.matrix_world)
        obj.matrix_world = Matrix.Identity(4)
    for obj in list(bpy.data.objects):
        if obj.type != 'MESH':
            bpy.data.objects.remove(obj)
    return bpy.data.objects["Body"], bpy.data.objects["Tank"]


def mesh_array(obj):
    return np.array([v.co[:] for v in obj.data.vertices])


def triangle_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def validate(body, tank):
    vs = mesh_array(body)
    lo, hi = vs.min(0), vs.max(0)
    height = hi[2] - lo[2]
    require(abs(height - TARGET_HEIGHT) <= TARGET_HEIGHT * HEIGHT_TOLERANCE, f"height {height:.3f} m, expected ~{TARGET_HEIGHT}")
    require(abs(lo[2]) < 0.02, f"feet are not on z=0 (min z {lo[2]:.3f})")
    require(abs(vs[:, 0].mean()) < 0.01, "Body is not symmetric around x=0")
    feet = vs[vs[:, 2] < 0.08]
    require(feet[:, 1].min() < -0.10 and feet[:, 1].min() < feet[:, 1].max() - 0.2, "cannot determine the facing from the feet")
    tvs = mesh_array(tank)
    require(tvs[:, 1].mean() > vs[:, 1].mean(), "tank is not behind the body (facing is not -Y)")
    print("HEIGHT:", round(float(height), 4), "BODY_MIN:", np.round(lo, 4), "BODY_MAX:", np.round(hi, 4))
    print("TRIS Body:", triangle_count(body), "Tank:", triangle_count(tank))
    print("MATERIALS Body:", [s.material.name for s in body.material_slots], "Tank:", [s.material.name for s in tank.material_slots])
    return vs, height


def mesh_health(body):
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)  # Weld UV-seam splits so islands are geometric.
    bm.verts.ensure_lookup_table()
    seen, islands = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, count = [v], 0
        seen.add(v.index)
        while stack:
            cur = stack.pop()
            count += 1
            for e in cur.link_edges:
                other = e.other_vert(cur)
                if other.index not in seen:
                    seen.add(other.index)
                    stack.append(other)
        islands.append(count)
    nonmanifold = sum(1 for e in bm.edges if not e.is_manifold)
    bm.free()
    print("ISLANDS:", len(islands), "sizes(verts):", sorted(islands, reverse=True)[:10], "NON_MANIFOLD_EDGES:", nonmanifold)


# ---------------------------------------------------------------- joint measurement

def cluster_extent(values, gap=0.07):
    """Split sorted 1D values at gaps; return the list of (min, max) groups."""
    values = np.sort(values)
    groups, start = [], values[0]
    for prev, cur in zip(values[:-1], values[1:]):
        if cur - prev > gap:
            groups.append((start, prev))
            start = cur
    groups.append((start, values[-1]))
    return groups


def slab(vs, z, half=0.015):
    return vs[np.abs(vs[:, 2] - z) < half]


FINGER_NAMES = ("Thumb", "Index", "Middle", "Ring", "Little")
FINGER_SEGMENTS = ("Proximal", "Intermediate", "Distal")
FINGER_RATIOS = {"Thumb": (0.40, 0.33, 0.27), "default": (0.45, 0.30, 0.25)}
FINGER_BASE_S = 0.09       # Finger knuckles (MCP) sit this far past the wrist along the arm line.
FINGER_START_S = 0.105     # Mesh beyond this distance is finger only (the palm ends before it).
THUMB_BACK = 0.035         # The thumb joint (CMC) sits this far behind the visible thumb root, inside the palm.
HAND_FRAME = {}            # Filled by measure_fingers: hand direction, palm normal and thumb side (left hand, model space).


def finger_bone_names(side):
    return [f"{side}{finger}{segment}" for finger in FINGER_NAMES for segment in FINGER_SEGMENTS]


def kmeans(points, k, seed=3, trials=30):
    rng = np.random.default_rng(seed)
    best = None
    for _ in range(trials):
        centers = points[rng.choice(len(points), k, replace=False)]
        for _ in range(60):
            labels = np.argmin(((points[:, None] - centers[None]) ** 2).sum(2), 1)
            centers = np.array([points[labels == i].mean(0) if (labels == i).any() else centers[i] for i in range(k)])
        cost = ((points - centers[labels]) ** 2).sum()
        if best is None or cost < best[0]:
            best = (cost, centers.copy(), labels.copy())
    return best[1], best[2]


def finger_points(base, tip, ratios):
    """Joint positions base, after proximal, after intermediate, tip along a straight line."""
    base, tip = np.array(base), np.array(tip)
    cuts = np.cumsum((0.0,) + tuple(ratios))
    return [base + (tip - base) * c for c in cuts]


def measure_fingers(vs, wrist, direction):
    """Fingers of the left hand from the mesh: four finger clusters plus the thumb; right hand is the mirror image."""
    wrist_np, d = np.array(wrist[:]), np.array(direction[:])
    n1 = np.array([0.0, 1.0, 0.0])
    n2 = np.cross(d, n1)
    hand = vs[(vs[:, 0] > wrist_np[0] - 0.05) & (vs[:, 2] < 1.0)]
    rel = hand - wrist_np
    s, y, w = rel @ d, rel @ n1, rel @ n2
    thumb_mask = (w < -0.055) & (s > -0.02) & (s < FINGER_START_S)
    require(40 <= thumb_mask.sum() <= 140, f"thumb vertex count {thumb_mask.sum()} is not plausible")
    finger_mask = (s > FINGER_START_S) & ~thumb_mask
    centers, labels = kmeans(np.stack([y[finger_mask], w[finger_mask]], 1), 4)
    order = np.argsort(centers[:, 1])  # By w: index (next to the thumb) to little.
    finger_verts = hand[finger_mask]

    lines = {}
    for rank, cluster in enumerate(order):
        pts = finger_verts[labels == cluster]
        c = pts.mean(0)
        axis = np.linalg.svd(pts - c)[2][0]
        axis = axis if axis @ d > 0 else -axis
        tip = c + axis * ((pts - c) @ axis).max()
        t = (FINGER_BASE_S - (c - wrist_np) @ d) / (axis @ d)
        lines[FINGER_NAMES[1 + rank]] = (c + axis * t, tip)
    thumb_pts = hand[thumb_mask]
    c = thumb_pts.mean(0)
    axis = np.linalg.svd(thumb_pts - c)[2][0]
    axis = axis if axis @ d > 0 else -axis
    proj = (thumb_pts - c) @ axis
    base_visible = c + axis * proj.min()
    lines["Thumb"] = (base_visible - axis * THUMB_BACK, c + axis * proj.max())

    joints = {}
    for name, (base, tip) in lines.items():
        length = np.linalg.norm(tip - base)
        require(0.05 < length < 0.14, f"{name} length {length:.3f} m is not plausible")
        ratios = FINGER_RATIOS.get(name, FINGER_RATIOS["default"])
        pts = finger_points(base, tip, ratios)
        for i, segment in enumerate(FINGER_SEGMENTS):
            for side, sx in (("Left", 1), ("Right", -1)):
                head, tail = pts[i], pts[i + 1]
                joints[f"{side}{name}{segment}"] = ((sx * head[0], head[1], head[2]), (sx * tail[0], tail[1], tail[2]))
    side_vec = (lines["Thumb"][0] - wrist_np) - d * ((lines["Thumb"][0] - wrist_np) @ d)
    side_vec -= n1 * (side_vec @ n1)
    HAND_FRAME.update({"direction": Vector(d), "palm_normal": Vector(n1), "thumb_side": Vector(side_vec / np.linalg.norm(side_vec))})
    print("FINGER_LINES (left, base -> tip):", {k: (tuple(np.round(b, 3)), tuple(np.round(t, 3))) for k, (b, t) in lines.items()})
    print("HAND_FRAME thumb_side:", tuple(round(c, 3) for c in HAND_FRAME["thumb_side"]), "palm_normal:", tuple(HAND_FRAME["palm_normal"]))
    return joints


def measure_joints(vs, height):
    """Return {name: (head, tail)} in model space; fail if a landmark is not where the A-pose layout says."""
    left = vs[vs[:, 0] > 0.04]
    # Torso half width: the central x-cluster at chest height (arms hang outside it at this height).
    chest_slab = slab(vs, 0.95, 0.03)
    central = [g for g in cluster_extent(chest_slab[:, 0]) if g[0] < 0 < g[1]]
    require(central, "no central torso cluster at z=0.95")
    torso_hw = max(-central[0][0], central[0][1])

    # Arm centerline: mid height of the arm vertices per x slab (arm only: x beyond the torso, above the legs).
    arm = vs[(vs[:, 0] > torso_hw + 0.05) & (vs[:, 2] > 0.65)]
    xs = np.arange(torso_hw + 0.08, arm[:, 0].max(), 0.01)
    mids, spans = [], []
    for x in xs:
        m = arm[(arm[:, 0] >= x) & (arm[:, 0] < x + 0.01)]
        mids.append((m[:, 2].min() + m[:, 2].max()) / 2 if len(m) else np.nan)
        spans.append(m[:, 2].max() - m[:, 2].min() if len(m) else np.nan)
    xs, mids, spans = xs + 0.005, np.array(mids), np.array(spans)
    fit_mask = (xs >= 0.26) & (xs <= 0.38) & ~np.isnan(mids)
    slope, offset = np.polyfit(xs[fit_mask], mids[fit_mask], 1)
    forearm_span = np.nanmedian(spans[(xs >= 0.30) & (xs <= 0.38)])
    hand_start = next(x for x, s in zip(xs, spans) if x > 0.38 and s > 1.4 * forearm_span)
    wrist_x = hand_start + 0.01
    shoulder = Vector((torso_hw + SHOULDER_OUTSIDE_TORSO, 0, slope * (torso_hw + SHOULDER_OUTSIDE_TORSO) + offset))
    wrist = Vector((wrist_x, 0, slope * wrist_x + offset))
    direction = (wrist - shoulder).normalized()
    elbow = shoulder + (wrist - shoulder) * 0.5
    hand_end = wrist + direction * HAND_LENGTH
    arm_angle = math.degrees(math.acos(-direction.z))
    print("TORSO_HALF_WIDTH:", round(float(torso_hw), 3), "ARM_FIT slope/offset:", round(float(slope), 3), round(float(offset), 3),
          "ARM_ANGLE_FROM_DOWN_DEG:", round(arm_angle, 1), "FOREARM_SPAN:", round(float(forearm_span), 3), "HAND_STARTS_X:", round(float(hand_start), 3))

    # Legs.
    leg_slab = left[(left[:, 2] > 0.2) & (left[:, 2] < 0.42)]
    leg_x = (leg_slab[:, 0].min() + leg_slab[:, 0].max()) / 2
    z = 0.30
    while z < 0.8 and not np.any(np.abs(slab(vs, z)[:, 0]) < 0.03):
        z += 0.005
    crotch_z = z
    require(0.35 < crotch_z < 0.65, f"crotch height {crotch_z:.3f} is not plausible")
    foot = left[left[:, 2] < 0.3]
    shoe_top = next(zz for zz in np.arange(0.0, 0.3, 0.005) if np.ptp(slab(left, zz, 0.01)[:, 1]) < 0.2)
    ankle_z = ANKLE_FRACTION_OF_SHOE * shoe_top
    hip_z = crotch_z + CROTCH_TO_HIP
    knee_z = ankle_z + KNEE_FRACTION * (hip_z - ankle_z)
    toe_y = foot[:, 1].min()
    ball_y = toe_y + BALL_FROM_TOE
    print("CROTCH_Z:", round(crotch_z, 3), "SHOE_TOP_Z:", round(shoe_top, 3), "LEG_X:", round(float(leg_x), 3), "TOE_Y:", round(float(toe_y), 3))

    # Neck and head: the narrowest horizontal cross-section between the shoulders and the cheeks.
    shoulder_z = shoulder.z
    widths = [(np.ptp(slab(vs, zz, 0.012)[:, 0]), zz) for zz in np.arange(shoulder_z + 0.05, 1.45, 0.01)]
    neck_width, neck_min_z = min(widths)
    head_z = neck_min_z + HEAD_ABOVE_NECK_MIN
    neck_z = shoulder_z
    print("NECK_NARROWEST: width", round(float(neck_width), 3), "at z", round(float(neck_min_z), 3))
    require(shoulder_z + 0.05 < head_z < 1.45 and neck_width < 0.2, "neck landmark is not plausible")
    spine_z = hip_z + SPINE_ABOVE_HIPS
    chest_z = (hip_z + neck_z) / 2

    joints = {
        "Hips": ((0, 0, hip_z), (0, 0, spine_z)),
        "Spine": ((0, 0, spine_z), (0, 0, chest_z)),
        "Chest": ((0, 0, chest_z), (0, 0, neck_z)),
        "Neck": ((0, 0, neck_z), (0, 0, head_z)),
        "Head": ((0, 0, head_z), (0, 0, float(vs[:, 2].max()))),
    }
    for side, sx in (("Left", 1), ("Right", -1)):
        def mx(v, sx=sx):
            return Vector((sx * v.x, v.y, v.z))
        joints.update({
            f"{side}Shoulder": ((sx * CLAVICLE_X, 0, shoulder.z + CLAVICLE_ABOVE_SHOULDER), tuple(mx(shoulder))),
            f"{side}UpperArm": (tuple(mx(shoulder)), tuple(mx(elbow))),
            f"{side}LowerArm": (tuple(mx(elbow)), tuple(mx(wrist))),
            f"{side}Hand": (tuple(mx(wrist)), tuple(mx(hand_end))),
            f"{side}UpperLeg": ((sx * leg_x, 0, hip_z), (sx * leg_x, 0, knee_z)),
            f"{side}LowerLeg": ((sx * leg_x, 0, knee_z), (sx * leg_x, 0, ankle_z)),
            f"{side}Foot": ((sx * leg_x, 0, ankle_z), (sx * leg_x, ball_y, 0.04)),
            f"{side}Toes": ((sx * leg_x, ball_y, 0.04), (sx * leg_x, toe_y + 0.01, 0.03)),
        })
    joints.update(measure_fingers(vs, wrist, direction))
    # Every joint must lie inside the Body bounding box (catches a mirrored or mis-scaled measurement).
    lo, hi = vs.min(0), vs.max(0)
    for name, (head, tail) in joints.items():
        for p in (head, tail):
            require(all(lo[i] - 1e-3 <= p[i] <= hi[i] + 1e-3 for i in range(3)), f"joint of {name} outside the body: {tuple(p)}")
    return joints


def print_joint_table(joints):
    print("JOINTS (name: head -> tail, Blender x/y/z in m; left = +X, forward = -Y)")
    for name, (head, tail) in joints.items():
        print(f"  {name:14s} {tuple(round(float(c), 3) for c in head)} -> {tuple(round(float(c), 3) for c in tail)}")


# ---------------------------------------------------------------- armature and weights

HIERARCHY = [
    ("Hips", None), ("Spine", "Hips"), ("Chest", "Spine"), ("Neck", "Chest"), ("Head", "Neck"),
    ("LeftShoulder", "Chest"), ("LeftUpperArm", "LeftShoulder"), ("LeftLowerArm", "LeftUpperArm"), ("LeftHand", "LeftLowerArm"),
    ("LeftUpperLeg", "Hips"), ("LeftLowerLeg", "LeftUpperLeg"), ("LeftFoot", "LeftLowerLeg"), ("LeftToes", "LeftFoot"),
    ("RightShoulder", "Chest"), ("RightUpperArm", "RightShoulder"), ("RightLowerArm", "RightUpperArm"), ("RightHand", "RightLowerArm"),
    ("RightUpperLeg", "Hips"), ("RightLowerLeg", "RightUpperLeg"), ("RightFoot", "RightLowerLeg"), ("RightToes", "RightFoot"),
]


for _side in ("Left", "Right"):
    for _finger in FINGER_NAMES:
        _parent = f"{_side}Hand"
        for _segment in FINGER_SEGMENTS:
            HIERARCHY.append((f"{_side}{_finger}{_segment}", _parent))
            _parent = f"{_side}{_finger}{_segment}"


def add_socket_bone(arm_data, hand):
    """Add the non-deforming socket in the palm; its rest frame is chosen so the hold pose gives SOCKET_WORLD_ROT."""
    rest_dir = (hand.tail - hand.head).normalized()
    point = rest_dir.rotation_difference(HOLD_HAND_DIR)
    rest_thumb = Vector((0, -1, 0))  # Same assumption as build_player.py: the thumb sits on the front edge of the palm.
    roll = (point @ rest_thumb).rotation_difference(Vector((0, 0, 1)))
    delta = roll @ point
    hold_offset = HOLD_HAND_DIR * HOLD_SOCKET_FORWARD + Vector((0, 0, HOLD_SOCKET_UP))
    head = hand.head + delta.inverted() @ hold_offset
    rest_rot = (delta.inverted() @ SOCKET_WORLD_ROT).to_matrix().to_4x4()
    bone = arm_data.edit_bones.new(SOCKET_BONE)
    bone.head = head
    bone.tail = head + Vector((0, SOCKET_BONE_LENGTH, 0))
    bone.matrix = Matrix.Translation(head) @ rest_rot
    bone.parent = hand
    bone.use_deform = False


def build_armature(root, joints):
    arm_data = bpy.data.armatures.new("Armature")
    arm = bpy.data.objects.new("Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    arm.parent = root
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for name, parent in HIERARCHY:
        bone = arm_data.edit_bones.new(name)
        bone.head, bone.tail = joints[name]
        if parent:
            bone.parent = arm_data.edit_bones[parent]
    add_socket_bone(arm_data, arm_data.edit_bones["RightHand"])
    bpy.ops.object.mode_set(mode='OBJECT')
    return arm


def weight_report(body):
    groups = {g.index: g.name for g in body.vertex_groups}
    counts = {name: 0 for name in groups.values()}
    unweighted, max_inf = 0, 0
    for v in body.data.vertices:
        ws = [g for g in v.groups if g.weight > 1e-4]
        if not ws:
            unweighted += 1
        max_inf = max(max_inf, len(ws))
        for g in ws:
            counts[groups[g.group]] += 1
    return unweighted, max_inf, counts


def smoothstep(x, edge0, edge1):
    t = min(1.0, max(0.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3 - 2 * t)


def nearest_on_polyline(point, pts, start_extension=0.03):
    """Return (distance, arc position) of the closest point on the polyline; the first segment may extend backwards."""
    best = (1e9, 0.0)
    arc = 0.0
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        seg = b - a
        length = np.linalg.norm(seg)
        t = float(((point - a) @ seg) / (length * length))
        lo = -start_extension / length if i == 0 else 0.0
        t = min(1.0, max(lo, t))
        dist = float(np.linalg.norm(point - (a + seg * t)))
        if dist < best[0]:
            best = (dist, arc + t * length)
        arc += length
    return best


def apply_finger_weights(body, joints, radius=0.026, thumb_radius=0.032, blend=0.010):
    """Give each finger vertex weights on its own three bones (blended into the hand weights near the knuckle)."""
    groups = body.vertex_groups
    for side, sx in (("Left", 1), ("Right", -1)):
        lines = {}
        for finger in FINGER_NAMES:
            pts = [np.array(joints[f"{side}{finger}{FINGER_SEGMENTS[0]}"][0])]
            for segment in FINGER_SEGMENTS:
                pts.append(np.array(joints[f"{side}{finger}{segment}"][1]))
            lines[finger] = pts
        for v in body.data.vertices:
            if sx * v.co.x < 0.40 or v.co.z > 1.0:
                continue
            point = np.array(v.co[:])
            finger, (dist, arc) = min(((f, nearest_on_polyline(point, p)) for f, p in lines.items()), key=lambda item: item[1][0])
            if dist > (thumb_radius if finger == "Thumb" else radius):
                continue
            pts = lines[finger]
            a1 = np.linalg.norm(pts[1] - pts[0])
            a2 = a1 + np.linalg.norm(pts[2] - pts[1])
            prox = 1 - smoothstep(arc, a1 - blend, a1 + blend)
            dist_w = smoothstep(arc, a2 - blend, a2 + blend)
            mix = smoothstep(arc, 0.0, 0.03) if finger == "Thumb" else smoothstep(arc, -0.012, 0.010)
            new = {f"{side}{finger}{FINGER_SEGMENTS[0]}": prox, f"{side}{finger}{FINGER_SEGMENTS[1]}": 1 - prox - dist_w,
                   f"{side}{finger}{FINGER_SEGMENTS[2]}": dist_w}
            old = {groups[g.group].name: g.weight for g in v.groups}
            for name in old:
                groups[name].remove([v.index])
            for name, weight in old.items():
                if weight * (1 - mix) > 1e-4:
                    groups[name].add([v.index], weight * (1 - mix), 'REPLACE')
            for name, weight in new.items():
                if weight * mix > 1e-4:
                    groups[name].add([v.index], weight * mix, 'REPLACE')


def skin_body(body, arm, root, joints):
    finger_bones = [b for side in ("Left", "Right") for b in finger_bone_names(side)]
    for name in finger_bones:
        arm.data.bones[name].use_deform = False  # Heat weights are solved for the body without fingers; fingers follow.
    bpy.ops.object.select_all(action='DESELECT')
    body.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    method = "ARMATURE_AUTO (heat map)"
    try:
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    except RuntimeError as error:
        print("HEAT WEIGHTING FAILED:", error)
        method = "ARMATURE_ENVELOPE (heat map failed)"
        bpy.ops.object.parent_set(type='ARMATURE_ENVELOPE')
    body.parent = root
    body.matrix_parent_inverse = Matrix.Identity(4)
    unweighted, _, _ = weight_report(body)
    if unweighted:
        # Heat weighting leaves vertices empty when it cannot solve for them; copy the nearest weighted vertex.
        tree = KDTree(len(body.data.vertices))
        weighted = []
        for v in body.data.vertices:
            if any(g.weight > 1e-4 for g in v.groups):
                tree.insert(v.co, v.index)
                weighted.append(v.index)
        tree.balance()
        for v in body.data.vertices:
            if any(g.weight > 1e-4 for g in v.groups):
                continue
            _, src_index, _ = tree.find(v.co)
            for g in body.data.vertices[src_index].groups:
                body.vertex_groups[g.group].add([v.index], g.weight, 'REPLACE')
        method += f"; {unweighted} unweighted vertices filled from the nearest weighted vertex"
    for name in finger_bones:
        arm.data.bones[name].use_deform = True
        body.vertex_groups.new(name=name)
    apply_finger_weights(body, joints)
    method += "; fingers weighted per segment by distance to the finger lines"
    bpy.ops.object.select_all(action='DESELECT')
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=MAX_INFLUENCES)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    return method


def skin_tank(tank, arm, root):
    group = tank.vertex_groups.new(name="Chest")
    group.add(list(range(len(tank.data.vertices))), 1.0, 'REPLACE')
    tank.parent = root
    tank.matrix_parent_inverse = Matrix.Identity(4)
    tank.modifiers.new("Armature", 'ARMATURE').object = arm


# ---------------------------------------------------------------- textures and materials

def export_textures(tex_dir):
    os.makedirs(tex_dir, exist_ok=True)
    for name, out_name in TEXTURE_OUTPUTS.items():
        image = bpy.data.images.get(name)
        if image is None:
            raise RuntimeError(f"Source image missing: {name}")
        image.filepath_raw = os.path.join(tex_dir, out_name)
        image.file_format = 'PNG'
        image.save()
    packed = bpy.data.images[PACKED_IMAGE]
    w, h = packed.size
    px = np.array(packed.pixels[:], dtype=np.float32).reshape(-1, 4)
    out = np.zeros_like(px)
    out[:, 0] = px[:, 2]          # Metallic from blue (glTF packing: green roughness, blue metallic; red is the team mask).
    out[:, 1] = out[:, 0]
    out[:, 2] = out[:, 0]
    out[:, 3] = 1.0 - px[:, 1]    # Unity smoothness (alpha) = 1 - roughness (green channel).
    smooth = bpy.data.images.new("HQChar_MetallicSmoothness", w, h, alpha=True, float_buffer=False)
    smooth.alpha_mode = 'CHANNEL_PACKED'
    smooth.colorspace_settings.name = 'Non-Color'
    smooth.pixels.foreach_set(out.ravel())
    smooth.filepath_raw = os.path.join(tex_dir, SMOOTHNESS_OUTPUT)
    smooth.file_format = 'PNG'
    smooth.save()
    print("TEXTURES:", tex_dir, "size", (w, h))


def rename_materials():
    seen = {slot.material for obj in bpy.data.objects if obj.type == 'MESH' for slot in obj.material_slots}
    for mat in seen:
        if mat is None:
            raise RuntimeError("Empty material slot")
        mat.name = MATERIAL_PREFIX + mat.name.replace(" ", "")
    print("MATERIALS:", sorted(m.name for m in seen))


def strip_material_nodes():
    for mat in bpy.data.materials:
        mat.node_tree.nodes.clear()
        out = mat.node_tree.nodes.new("ShaderNodeOutputMaterial")
        bsdf = mat.node_tree.nodes.new("ShaderNodeBsdfPrincipled")
        mat.node_tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])


# ---------------------------------------------------------------- export

def export_fbx(root, path):
    bpy.context.scene.frame_set(1)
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
        bake_anim=False,
        path_mode='AUTO',
    )
    print("EXPORTED:", path, f"{os.path.getsize(path) / (1024 * 1024):.1f} MB")


# ---------------------------------------------------------------- previews

def setup_render_scene():
    scene = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "BLENDER_WORKBENCH"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.86, 0.88, 0.90, 1.0)
    bg.inputs["Strength"].default_value = 0.8
    scene.world = world
    for name, loc, energy in (("Key", (1.5, -2.0, 2.5), 3.0), ("Fill", (-2.0, 1.0, 1.5), 1.5), ("Back", (0.5, 2.5, 2.0), 1.5)):
        light = bpy.data.lights.new(name, 'SUN')
        light.energy = energy
        obj = bpy.data.objects.new(name, light)
        scene.collection.objects.link(obj)
        obj.rotation_euler = (Vector((0, 0, 0.9)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


VIEWS = {
    "front": ((0, -6, 0.9), (0, 0, 0.9), 2.1),
    "side": ((-6, 0, 0.9), (0, 0, 0.9), 2.1),
    "three_quarter": ((-2.2, -2.8, 1.2), (0, 0, 0.9), 0.0),
}


def render_views(cam, render_dir, prefix, view_names):
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = 700, 900
    for name in view_names:
        loc, target, ortho = VIEWS[name]
        cam.location = loc
        cam.data.type = 'ORTHO' if ortho else 'PERSP'
        if ortho:
            cam.data.ortho_scale = ortho
        else:
            cam.data.lens = 55
        cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(render_dir, f"{prefix}_{name}.png")
        bpy.ops.render.render(write_still=True)
        print("RENDER:", scene.render.filepath)


def debug_marker_objects(joints):
    """Spheres at joints and thin bars along bones, for the bone overlay preview."""
    mat = bpy.data.materials.new("DebugBone")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (1.0, 0.1, 0.05, 1.0)
    bsdf.inputs["Emission Color"].default_value = (1.0, 0.25, 0.05, 1.0)
    bsdf.inputs["Emission Strength"].default_value = 1.0
    objs = []
    for name, (head, tail) in joints.items():
        head, tail = Vector(head), Vector(tail)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.014, matrix=Matrix.Translation(head))
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.008, matrix=Matrix.Translation(tail))
        length = (tail - head).length
        rot = Vector((0, 0, 1)).rotation_difference(tail - head).to_matrix().to_4x4()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.006, radius2=0.006, depth=length,
                              matrix=Matrix.Translation((head + tail) / 2) @ rot)
        mesh = bpy.data.meshes.new("dbg_" + name)
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(mat)
        obj = bpy.data.objects.new("dbg_" + name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        objs.append(obj)
    return objs


def render_bone_overlay(cam, render_dir, body, tank, joints):
    ghost = bpy.data.materials.new("Ghost")
    ghost.use_nodes = True
    ghost.surface_render_method = 'BLENDED'
    bsdf = ghost.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.6, 0.7, 0.9, 1.0)
    bsdf.inputs["Alpha"].default_value = 0.28
    original = body.material_slots[0].material
    body.material_slots[0].material = ghost
    tank.hide_render = True
    markers = debug_marker_objects(joints)
    render_views(cam, render_dir, "overlay", ("front", "side"))
    for obj in markers:
        bpy.data.objects.remove(obj)
    body.material_slots[0].material = original
    tank.hide_render = False


def aim_bone(arm, name, direction):
    """Pose a bone so it points along the given armature-space direction (parents must be posed first)."""
    bpy.context.view_layer.update()
    pose_bone = arm.pose.bones[name]
    current = (pose_bone.tail - pose_bone.head).normalized()
    rotation = current.rotation_difference(Vector(direction).normalized()).to_matrix().to_4x4()
    matrix = pose_bone.matrix
    pose_bone.matrix = Matrix.Translation(pose_bone.head) @ rotation @ matrix.to_3x3().to_4x4()


def clear_pose(arm):
    for pose_bone in arm.pose.bones:
        pose_bone.location = (0, 0, 0)
        pose_bone.rotation_mode = 'QUATERNION'
        pose_bone.rotation_quaternion = (1, 0, 0, 0)
    bpy.context.view_layer.update()


def deformation_poses(arm):
    """Return {name: callable that poses the rig}; directions are Blender model space (forward = -Y, left = +X)."""
    def aim():
        for bone in ("RightUpperArm", "RightLowerArm", "RightHand"):
            aim_bone(arm, bone, (-0.15, -1.0, 0.15))

    def hold():  # Right arm: elbow bent, forearm forward like the idle pistol hold; left arm: elbow bent a lot.
        aim_bone(arm, "RightUpperArm", (-0.35, -0.2, -1.0))
        aim_bone(arm, "RightLowerArm", (-0.2, -1.0, 0.0))
        aim_bone(arm, "RightHand", (-0.2, -1.0, -0.1))
        aim_bone(arm, "LeftUpperArm", (0.6, 0.0, -0.8))
        aim_bone(arm, "LeftLowerArm", (0.1, -0.5, 0.9))
        aim_bone(arm, "LeftHand", (0.1, -0.5, 0.9))

    def run():  # Knee up right, stride back left, forward lean, arms swinging.
        aim_bone(arm, "Spine", (0.0, -0.25, 1.0))
        aim_bone(arm, "RightUpperLeg", (0.0, -0.85, -0.55))
        aim_bone(arm, "RightLowerLeg", (0.0, 0.15, -1.0))
        aim_bone(arm, "RightFoot", (0.0, -0.2, -0.3))
        aim_bone(arm, "LeftUpperLeg", (0.0, 0.45, -0.9))
        aim_bone(arm, "LeftLowerLeg", (0.0, 0.8, -0.6))
        aim_bone(arm, "LeftFoot", (0.0, 0.3, -0.5))
        aim_bone(arm, "RightUpperArm", (-0.35, 0.45, -0.85))
        aim_bone(arm, "RightLowerArm", (-0.3, -0.6, -0.75))
        aim_bone(arm, "LeftUpperArm", (0.35, -0.5, -0.8))
        aim_bone(arm, "LeftLowerArm", (0.25, -0.9, -0.4))

    def head_turn():  # Neck and head twist plus tilt, shoulders shrug.
        aim_bone(arm, "Head", (-0.35, -0.9, 0.3))
        aim_bone(arm, "LeftShoulder", (0.9, 0.0, 0.35))
        aim_bone(arm, "RightShoulder", (-0.9, 0.0, 0.35))

    return {"aim": aim, "hold": hold, "run": run, "headtilt": head_turn}


def render_deformation(cam, render_dir, arm):
    for name, pose_fn in deformation_poses(arm).items():
        clear_pose(arm)
        pose_fn()
        bpy.context.view_layer.update()
        render_views(cam, render_dir, f"pose_{name}", ("front", "three_quarter", "side"))
    clear_pose(arm)


def main():
    args = parse_args()
    body, tank = import_source(args.source)
    vs, height = validate(body, tank)
    mesh_health(body)
    joints = measure_joints(vs, height)
    print_joint_table(joints)
    export_textures(args.tex_dir)
    rename_materials()

    root = bpy.data.objects.new("SplashKidRoot", None)
    root.empty_display_type = 'PLAIN_AXES'
    bpy.context.scene.collection.objects.link(root)
    arm = build_armature(root, joints)
    method = skin_body(body, arm, root, joints)
    skin_tank(tank, arm, root)
    unweighted, max_inf, counts = weight_report(body)
    print("WEIGHTING:", method)
    print("UNWEIGHTED_VERTS:", unweighted, "MAX_INFLUENCES:", max_inf, "VERTS_PER_BONE:", counts)
    require(unweighted == 0 and max_inf <= MAX_INFLUENCES, "weights are incomplete")
    require(SOCKET_BONE not in body.vertex_groups, "WeaponSocket must not deform the mesh")
    print("BONES:", [b.name for b in arm.data.bones])

    if args.finger_render_dir:
        import hq_finger_test
        hq_finger_test.render_finger_tests(setup_render_scene(), args.finger_render_dir, arm, body, tank, joints, finger_bone_names)
    if args.render_dir:
        os.makedirs(args.render_dir, exist_ok=True)
        cam = setup_render_scene()
        render_bone_overlay(cam, args.render_dir, body, tank, joints)
        render_deformation(cam, args.render_dir, arm)
    strip_material_nodes()
    export_fbx(root, args.fbx)


main()
