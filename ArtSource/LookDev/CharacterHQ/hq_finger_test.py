# Finger validation renders for build_character_hq.py (Blender Python; imported, no entry point).
# Poses the finger bones in Blender only; the exported rest pose stays open. Model space: Z up, -Y forward, left = +X.
import math
import os

import bpy
from mathutils import Matrix, Quaternion, Vector

FINGERS = ("Thumb", "Index", "Middle", "Ring", "Little")
SEGMENTS = ("Proximal", "Intermediate", "Distal")
GRIP_CURL = {"Index": (6, 3, 2), "Middle": (50, 55, 30), "Ring": (50, 55, 30), "Little": (50, 55, 30)}  # Index stays on the trigger.
RELAXED_CURL = {"Index": (15, 18, 10), "Middle": (20, 25, 12), "Ring": (25, 28, 14), "Little": (30, 30, 16)}
GRIP_RADIUS = 0.022


def clear_pose(arm):
    for pose_bone in arm.pose.bones:
        pose_bone.location = (0, 0, 0)
        pose_bone.rotation_mode = 'QUATERNION'
        pose_bone.rotation_quaternion = (1, 0, 0, 0)
    bpy.context.view_layer.update()


def aim_bone(arm, name, direction):
    bpy.context.view_layer.update()
    pb = arm.pose.bones[name]
    current = (pb.tail - pb.head).normalized()
    rotation = current.rotation_difference(Vector(direction).normalized()).to_matrix().to_4x4()
    pb.matrix = Matrix.Translation(pb.head) @ rotation @ pb.matrix.to_3x3().to_4x4()


def hand_frame(arm, side):
    """Rest frame of a hand in armature space: f = along the fingers, p = toward the palm, s = from index toward little finger."""
    bones = arm.data.bones
    f = (bones[f"{side}MiddleProximal"].head - bones[f"{side}Hand"].head).normalized()
    s = (bones[f"{side}LittleProximal"].head - bones[f"{side}IndexProximal"].head)
    s = (s - f * s.dot(f)).normalized()
    p = f.cross(s)
    # The thumb root sits on the palm side of the finger plane.
    if (bones[f"{side}ThumbProximal"].head - bones[f"{side}MiddleProximal"].head).dot(p) < 0:
        p = -p
    return f, s, p


def hand_rotation(arm, side):
    hand = arm.pose.bones[f"{side}Hand"]
    return hand.matrix.to_3x3() @ arm.data.bones[f"{side}Hand"].matrix_local.to_3x3().inverted()


def curl_finger(arm, side, finger, angles, hinge):
    """Bend the three segments about the same hinge axis (given in rest space), parents first."""
    rot_hand = hand_rotation(arm, side)
    total = 0.0
    for segment, angle in zip(SEGMENTS, angles):
        name = f"{side}{finger}{segment}"
        total += math.radians(angle)
        bone = arm.data.bones[name]
        pb = arm.pose.bones[name]
        orientation = Quaternion(rot_hand @ hinge, total).to_matrix() @ rot_hand @ bone.matrix_local.to_3x3()
        head = pb.parent.tail if segment != SEGMENTS[0] else arm.pose.bones[f"{side}Hand"].head + rot_hand @ (bone.head_local - arm.data.bones[f"{side}Hand"].head_local)
        pb.matrix = Matrix.Translation(head) @ orientation.to_4x4()
        bpy.context.view_layer.update()


def pose_fingers(arm, side, curls, thumb_targets):
    """curls: {finger: (prox, inter, distal) degrees}; thumb_targets: three directions in rest-hand terms (f, s, p weights)."""
    f, s, p = hand_frame(arm, side)
    rot_hand = hand_rotation(arm, side)
    for finger, angles in curls.items():
        hinge = (f.cross(p)).normalized()  # Positive rotation about f x p moves f toward p.
        # Rotation about axis a by +angle turns f toward a x f; for a = p x f ... use the sign that moves f toward p.
        if Quaternion(hinge, 0.3).to_matrix() @ f @ p <= f @ p:
            hinge = -hinge
        curl_finger(arm, side, finger, angles, hinge)
    for segment, (wf, ws, wp) in zip(SEGMENTS, thumb_targets):
        direction = rot_hand @ (f * wf + s * ws + p * wp)
        aim_bone(arm, f"{side}Thumb{segment}", direction)


def hold_arms(arm):
    aim_bone(arm, "RightUpperArm", (-0.35, -0.2, -1.0))
    aim_bone(arm, "RightLowerArm", (-0.2, -1.0, 0.0))
    aim_bone(arm, "RightHand", (-0.2, -1.0, -0.1))
    aim_bone(arm, "LeftUpperArm", (0.6, 0.0, -0.8))
    aim_bone(arm, "LeftLowerArm", (0.1, -0.5, 0.9))
    aim_bone(arm, "LeftHand", (0.1, -0.5, 0.9))


def solid_material(name, color, alpha=1.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Alpha"].default_value = alpha
    if alpha < 1.0:
        mat.surface_render_method = 'BLENDED'
    return mat


def add_prop(kind, location, axis, size, color):
    """kind 'cyl' (size = (radius, length)) or 'box' (size = x, y, z dimensions); axis is the long direction."""
    if kind == 'cyl':
        bpy.ops.mesh.primitive_cylinder_add(radius=size[0], depth=size[1], vertices=24)
    else:
        bpy.ops.mesh.primitive_cube_add(size=1.0)
    obj = bpy.context.object
    if kind == 'box':
        obj.dimensions = size
    obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(axis).to_euler()
    obj.location = location
    obj.data.materials.append(solid_material("Prop", color))
    return obj


def look_at(cam, location, target, lens=70):
    cam.location = location
    cam.data.type = 'PERSP'
    cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(location)).to_track_quat('-Z', 'Y').to_euler()


def render(cam, path, location, target, lens=70):
    scene = bpy.context.scene
    look_at(cam, location, target, lens)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDER:", path)


def world_point(arm, vec):
    return arm.matrix_world @ vec


def finger_markers(joints, names):
    mat = solid_material("FingerBone", (1.0, 0.1, 0.05, 1.0))
    mat.node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (1.0, 0.25, 0.05, 1.0)
    mat.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 1.0
    import bmesh
    objs = []
    for name in names:
        head, tail = Vector(joints[name][0]), Vector(joints[name][1])
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.005, matrix=Matrix.Translation(head))
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.003, matrix=Matrix.Translation(tail))
        rot = Vector((0, 0, 1)).rotation_difference(tail - head).to_matrix().to_4x4()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.0022, radius2=0.0022, depth=(tail - head).length,
                              matrix=Matrix.Translation((head + tail) / 2) @ rot)
        mesh = bpy.data.meshes.new("dbg_" + name)
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(mat)
        obj = bpy.data.objects.new("dbg_" + name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        objs.append(obj)
    return objs


def render_finger_tests(cam, out_dir, arm, body, tank, joints, finger_bone_names):
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = 900, 900
    os.makedirs(out_dir, exist_ok=True)
    tank.hide_render = True
    weight_stats(body, joints)

    # 1. Overlay of the finger bones on the open hand (A-pose, rest).
    clear_pose(arm)
    ghost = solid_material("Ghost", (0.6, 0.7, 0.9, 1.0), 0.3)
    original = body.material_slots[0].material
    body.material_slots[0].material = ghost
    markers = finger_markers(joints, finger_bone_names("Left"))
    center = Vector(joints["LeftHand"][0]) + Vector((0.04, 0.0, -0.05))
    render(cam, os.path.join(out_dir, "overlay_front.png"), center + Vector((0, -0.55, 0)), center)
    render(cam, os.path.join(out_dir, "overlay_palm.png"), center + Vector((-0.45, -0.1, -0.35)), center)
    for obj in markers:
        bpy.data.objects.remove(obj)
    body.material_slots[0].material = original

    # 2. Right hand grip around a cylinder, index extended onto a trigger; left hand relaxed. The arms stay in the A-pose and the
    # cameras follow the hand frame (f along the fingers, s across them, p out of the palm).
    clear_pose(arm)
    f, s, p = hand_frame(arm, "Right")
    pose_fingers(arm, "Right", GRIP_CURL, [(0.45, 0.75, 0.55), (0.15, 0.95, 0.45), (0.0, 1.0, 0.35)])
    pose_fingers(arm, "Left", RELAXED_CURL, [(0.8, 0.5, 0.45), (0.8, 0.4, 0.55), (0.8, 0.3, 0.55)])
    bpy.context.view_layer.update()
    rot = hand_rotation(arm, "Right")
    pts = [arm.pose.bones[f"RightMiddle{seg}"].head for seg in SEGMENTS] + [arm.pose.bones["RightMiddleDistal"].tail]
    center = sum(pts, Vector()) / 4
    spread = (rot @ s).normalized()
    grip = add_prop("cyl", center, spread, (GRIP_RADIUS, 0.12), (0.2, 0.25, 0.7, 1.0))
    tip = arm.pose.bones["RightIndexDistal"].tail
    trigger = add_prop("box", tip + (rot @ p) * 0.006, rot @ f, (0.008, 0.012, 0.02), (0.9, 0.2, 0.1, 1.0))
    target = arm.pose.bones["RightMiddleProximal"].head + (rot @ f) * 0.02

    def cam_at(a, b, c, dist=0.45):
        return target + (rot @ (f * a + s * b + p * c)).normalized() * dist

    render(cam, os.path.join(out_dir, "grip_side.png"), cam_at(0.0, 1.0, 0.0), target)
    render(cam, os.path.join(out_dir, "grip_34.png"), cam_at(0.3, 0.7, 0.7), target)
    render(cam, os.path.join(out_dir, "grip_closeup.png"), cam_at(0.2, 0.5, 0.85, 0.3), target, lens=85)
    render(cam, os.path.join(out_dir, "grip_palm.png"), cam_at(-0.3, 0.0, 1.0, 0.4), target)
    for obj in (grip, trigger):
        bpy.data.objects.remove(obj)
    rot_left = hand_rotation(arm, "Left")
    fl, sl, pl = hand_frame(arm, "Left")
    target = arm.pose.bones["LeftMiddleProximal"].head + (rot_left @ fl) * 0.02
    render(cam, os.path.join(out_dir, "left_side.png"), target + (rot_left @ sl) * -0.45, target)
    render(cam, os.path.join(out_dir, "left_34.png"), target + (rot_left @ (fl * 0.3 - sl * 0.6 + pl * 0.7)).normalized() * 0.4, target)
    clear_pose(arm)
    tank.hide_render = False


def weight_stats(body, joints, side="Left"):
    """Print how many vertices beyond the knuckles are fully owned by finger bones (the rest would tear when a finger bends)."""
    import numpy as np
    base = np.array(joints[f"{side}Hand"][0])
    d = np.array(joints[f"{side}Hand"][1]) - base
    d /= np.linalg.norm(d)
    groups = {g.index: g.name for g in body.vertex_groups}
    low, partial, full = 0, 0, 0
    for v in body.data.vertices:
        if abs(v.co.x) < 0.4 or (v.co.x > 0) != (side == "Left") or v.co.z > 1.0:
            continue
        if (np.array(v.co[:]) - base) @ d < 0.13:
            continue
        total = sum(g.weight for g in v.groups if "Thumb" in groups[g.group] or any(n in groups[g.group] for n in FINGERS))
        if total > 0.99:
            full += 1
        elif total > 0.01:
            partial += 1
        else:
            low += 1
    print("FINGER_WEIGHT_STATS vertices past 0.13 m along the hand: full", full, "partial", partial, "none", low)
