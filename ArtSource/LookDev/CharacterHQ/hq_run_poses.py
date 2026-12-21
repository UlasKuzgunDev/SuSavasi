"""SplashKid stylized run: 4 key poses (FK), left-leg-lead half of the cycle.

Run inside Blender with the imported SplashKid.fbx armature.
Conventions (armature space: +X = character left, -Y = forward, +Z = up).
Each bone value is Euler degrees (x, y, z), applied as Y first, then X, then Z,
expressed in the parent's rest-aligned frame (converted to bone-local internally).
  UpperLeg/UpperArm x: negative = swing forward.   LowerLeg x: positive = knee bends.
  LowerArm x: negative = elbow bends (forearm forward).  Spine/Chest/Hips x: positive = lean forward.
  z: negative = left side forward (yaw).  UpperArm y: +45 lowers the left arm, -45 the right arm.
Foot is given as 'ft' = world foot pitch vs flat ground (negative = toes up, positive = toes down).
"""
import math
from mathutils import Euler, Vector, Matrix

FOOT_LIMIT = 25.0  # max ankle rotation (deg) from rest; Toes stay at 0
FLAT_FOOT = -29.0  # rest foot bone points 29 deg downward

# hips_lift: extra pelvis height (m) above the grounded height; None = ground the lowest foot.
POSES = {
    "1_contact": dict(
        hips=(6, 0, -9), spine=(10, 0, 5), chest=(10, 0, 10), neck=(-4, 0, -3), head=(-10, 0, -3),
        LeftUpperLeg=(-64, 0, 0), LeftLowerLeg=(4, 0, 0), LeftFoot=-24,
        RightUpperLeg=(32, 0, 0), RightLowerLeg=(30, 0, 0), RightFoot=55,
        LeftUpperArm=(46, 34, 0), LeftLowerArm=(-92, 0, 0),
        RightUpperArm=(-76, -52, 0), RightLowerArm=(-55, 0, 0),
        hips_lift=None, hips_drop=0.0),
    "2_down": dict(
        hips=(8, 0, -4), spine=(14, 0, 3), chest=(14, 0, 5), neck=(-4, 0, -2), head=(-12, 0, -2),
        LeftUpperLeg=(-52, 0, 0), LeftLowerLeg=(84, 0, 0), LeftFoot=0,
        RightUpperLeg=(18, 0, 0), RightLowerLeg=(88, 0, 0), RightFoot=40,
        LeftUpperArm=(26, 34, 0), LeftLowerArm=(-92, 0, 0),
        RightUpperArm=(-88, -52, 0), RightLowerArm=(-55, 0, 0),
        hips_lift=None, hips_drop=0.085),
    "3_passing": dict(
        hips=(6, 0, 0), spine=(9, 0, 0), chest=(10, 0, 0), neck=(-4, 0, 0), head=(-10, 0, 0),
        LeftUpperLeg=(-6, 0, 0), LeftLowerLeg=(6, 0, 0), LeftFoot=0,
        RightUpperLeg=(-88, 0, 0), RightLowerLeg=(100, 0, 0), RightFoot=40,
        LeftUpperArm=(-6, 34, 0), LeftLowerArm=(-95, 0, 0),
        RightUpperArm=(-74, -52, 0), RightLowerArm=(-55, 0, 0),
        hips_lift=None, hips_drop=0.0),
    "4_up": dict(
        hips=(6, 0, 8), spine=(10, 0, -5), chest=(10, 0, -10), neck=(-4, 0, 3), head=(-10, 0, 3),
        LeftUpperLeg=(40, 0, 0), LeftLowerLeg=(110, 0, 0), LeftFoot=30,
        RightUpperLeg=(-96, 0, 0), RightLowerLeg=(60, 0, 0), RightFoot=25,
        LeftUpperArm=(-46, 34, 0), LeftLowerArm=(-92, 0, 0),
        RightUpperArm=(-78, -52, 0), RightLowerArm=(-55, 0, 0),
        hips_lift=0.14, hips_drop=0.0),
}
# Finger curl (deg, about Y; right hand uses the negative). Gun hand = fist with index extended.
FIST_GUN = dict(Thumb=(15, 30, 20), Index=(8, 5, 5), Middle=(80, 90, 60), Ring=(85, 95, 60), Little=(90, 95, 60))
FIST_LOOSE = dict(Thumb=(15, 25, 20), Index=(65, 80, 55), Middle=(70, 85, 55), Ring=(75, 90, 55), Little=(80, 90, 55))


def apply_fingers(arm):
    for side, curls, sign in (("Right", FIST_GUN, -1), ("Left", FIST_LOOSE, 1)):
        for finger, angles in curls.items():
            for seg, a in zip(("Proximal", "Intermediate", "Distal"), angles):
                _set(arm, f"{side}{finger}{seg}", (0, sign * a, 0))
SIDE_BONES = ("UpperLeg", "LowerLeg", "Foot", "UpperArm", "LowerArm")
_CENTER = ("hips", "spine", "chest", "neck", "head")
_BONE_NAME = {"hips": "Hips", "spine": "Spine", "chest": "Chest", "neck": "Neck", "head": "Head"}


def mirror_pose(p):
    """Right-leg-lead version: legs/trunk mirrored; the right arm keeps the gun pose, the left arm swings the other way."""
    out = {}
    for k, v in p.items():
        if k in _CENTER:
            out[k] = (v[0], -v[1], -v[2])
        elif "Leg" in k or "Foot" in k:
            nk = ("Right" + k[4:]) if k.startswith("Left") else ("Left" + k[5:])
            out[nk] = v if isinstance(v, (int, float)) else (v[0], -v[1], -v[2])
        else:
            out[k] = v
    la = p["LeftUpperArm"]
    out["LeftUpperArm"] = (-la[0], la[1], la[2])
    return out


def _euler_q(vals):
    return Euler([math.radians(a) for a in vals], "YXZ").to_quaternion()


def _set(arm, name, vals):
    pb = arm.pose.bones[name]
    rest = pb.bone.matrix_local.to_3x3()
    d = _euler_q(vals).to_matrix()
    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = (rest.inverted() @ d @ rest).to_quaternion()


def apply_pose(arm, p):
    import bpy
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    for k in _CENTER:
        _set(arm, _BONE_NAME[k], p[k])
    for s in ("Left", "Right"):
        _set(arm, s + "UpperLeg", p[s + "UpperLeg"])
        _set(arm, s + "LowerLeg", p[s + "LowerLeg"])
        u, l = p[s + "UpperLeg"][0], p[s + "LowerLeg"][0]
        f = FLAT_FOOT + p[s + "Foot"] - u - l - p["hips"][0]
        _set(arm, s + "Foot", (max(-FOOT_LIMIT, min(FOOT_LIMIT, f)), 0, 0))  # keep the rigid shoe from creasing
        _set(arm, s + "UpperArm", p[s + "UpperArm"])
        _set(arm, s + "LowerArm", p[s + "LowerArm"])
    apply_fingers(arm)
    _ground(arm, p)


def _min_foot_z(arm):
    import bpy
    bpy.context.view_layer.update()
    z = 9.0
    for n in ("LeftFoot", "RightFoot", "LeftToes", "RightToes"):
        pb = arm.pose.bones[n]
        z = min(z, pb.head[2], pb.tail[2])
    return z


def _shift_hips(arm, dz):
    import bpy
    pb = arm.pose.bones["Hips"]
    rest = pb.bone.matrix_local.to_3x3()
    pb.location = rest.inverted() @ Vector((0, 0, dz))
    bpy.context.view_layer.update()


def _ground(arm, p):
    _shift_hips(arm, 0)
    z0 = _min_foot_z(arm)
    # rest toe tip height ~0.03; put lowest foot point on the floor
    base = -(z0 - 0.025)
    if p["hips_lift"] is not None:
        # flight: keep the straight-leg grounded height of the passing pose plus a lift
        base = PASSING_BASE[0] + p["hips_lift"]
    _shift_hips(arm, base - p["hips_drop"])


PASSING_BASE = [0.0]


def pose_all(arm):
    """Ground the passing pose first to learn the highest grounded pelvis height."""
    apply_pose(arm, POSES["3_passing"])
    PASSING_BASE[0] = arm.pose.bones["Hips"].location.length * 0 + _hips_dz(arm)


def _hips_dz(arm):
    pb = arm.pose.bones["Hips"]
    return (pb.bone.matrix_local.to_3x3() @ pb.location)[2]
