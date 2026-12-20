"""SplashKid stylized jump: 4 key poses (FK). Same conventions and helpers as hq_run_poses.py.

Use hq_run_poses.apply_pose (call hq_run_poses.pose_all(arm) once first so hips_lift is valid).
Gun arm (Right) stays at chest height pointing forward; its upper-arm pitch compensates trunk tilt.
"""
GUN_UPPER = (-76, -52, 0)
GUN_LOWER = (-55, 0, 0)


def _pose(**k):
    base = dict(neck=(-4, 0, 0), head=(-10, 0, 0), hips_lift=None, hips_drop=0.0,
                RightUpperArm=GUN_UPPER, RightLowerArm=GUN_LOWER)
    base.update(k)
    return base


POSES = {
    "1_anticipation": _pose(
        hips=(6, 0, 0), spine=(8, 0, 0), chest=(6, 0, 0), head=(-22, 0, 0),
        LeftUpperLeg=(-48, 0, 0), LeftLowerLeg=(44, 0, 0), LeftFoot=0,
        RightUpperLeg=(-48, 0, 0), RightLowerLeg=(44, 0, 0), RightFoot=0,
        LeftUpperArm=(28, 34, 0), LeftLowerArm=(-40, 0, 0)),
    "2_takeoff": _pose(
        hips=(0, 0, 0), spine=(-3, 0, 0), chest=(-7, 0, 0), head=(-4, 0, 0),
        LeftUpperLeg=(2, 0, 0), LeftLowerLeg=(0, 0, 0), LeftFoot=60,
        RightUpperLeg=(8, 0, 0), RightLowerLeg=(0, 0, 0), RightFoot=60,
        LeftUpperArm=(-130, 20, 0), LeftLowerArm=(-20, 0, 0),
        RightUpperArm=(-62, -52, 0), hips_lift=0.06),
    "3_apex": _pose(
        hips=(10, 0, 0), spine=(8, 0, 0), chest=(6, 0, 0),
        LeftUpperLeg=(-100, 0, 0), LeftLowerLeg=(110, 0, 0), LeftFoot=25,
        RightUpperLeg=(-88, 0, 0), RightLowerLeg=(105, 0, 0), RightFoot=25,
        LeftUpperArm=(-8, -22, 0), LeftLowerArm=(-20, 0, 0), hips_lift=0.18),
    "4_land": _pose(
        hips=(12, 0, 0), spine=(7, 0, 0), chest=(6, 0, 0), head=(-24, 0, 0),
        LeftUpperLeg=(-100, 0, 0), LeftLowerLeg=(95, 0, 0), LeftFoot=0,
        RightUpperLeg=(-100, 0, 0), RightLowerLeg=(95, 0, 0), RightFoot=0,
        LeftUpperArm=(-8, 22, 0), LeftLowerArm=(-25, 0, 0)),
}
