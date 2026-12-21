"""Build the stylized HQ jump takes and export them as FBX (armature + mesh, node tree same as SplashKid.fbx / HQ_Run.fbx).

Run: blender --background --factory-startup --python build_hq_jump.py
Takes (30 fps, frame 1 = first frame): HQ_JumpStart, HQ_JumpAir (loop), HQ_Land, HQ_JumpPreview (loop, look-dev only).
Env HQ_JUMP_RENDER_DIR: also writes a 10-frame side strip of HQ_JumpPreview there (preview only).
"""
import bpy, os, importlib.util, copy
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))


def _load(name, fname):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, fname))
    m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m); return m


run = _load("build_hq_run", "build_hq_run.py")  # reuse rig loading + FBX import/export settings exactly
hq = run.hq
jp = _load("hq_jump_poses", "hq_jump_poses.py")
OUT_DIR = os.path.dirname(run.OUT_FBX)

STAND = dict(hips=(2, 0, 0), spine=(3, 0, 0), chest=(3, 0, 0), neck=(-4, 0, 0), head=(-10, 0, 0),
             LeftUpperLeg=(0, 0, 0), LeftLowerLeg=(0, 0, 0), LeftFoot=0,
             RightUpperLeg=(0, 0, 0), RightLowerLeg=(0, 0, 0), RightFoot=0,
             LeftUpperArm=(0, 34, 0), LeftLowerArm=(-20, 0, 0),
             RightUpperArm=jp.GUN_UPPER, RightLowerArm=jp.GUN_LOWER, hips_lift=None, hips_drop=0.0)
P = dict(jp.POSES); P["0_stand"] = STAND
DRIFT = dict(P["3_apex"], LeftUpperLeg=(-90, 0, 0), LeftLowerLeg=(102, 0, 0), RightUpperLeg=(-104, 0, 0),
             RightLowerLeg=(112, 0, 0), LeftUpperArm=(-14, -18, 0), LeftLowerArm=(-26, 0, 0), spine=(6, 0, 0))
APEX_EXTRA = 0.38  # extra pelvis rise at the apex of the preview (apex pose already carries hips_lift 0.18)

# clip: (keys [(frame, pose, extra_z)], hips_z overrides function or None, last frame)
CLIPS = {
    "HQ_JumpStart": dict(keys=[(1, STAND, 0), (4, P["1_anticipation"], 0), (6, P["1_anticipation"], 0),
                               (9, P["2_takeoff"], 0)]),
    "HQ_JumpAir": dict(keys=[(1, P["3_apex"], 0), (11, DRIFT, 0.02), (21, P["3_apex"], 0)]),
    "HQ_Land": dict(keys=[(1, P["4_land"], 0), (3, P["4_land"], 0), (10, STAND, 0)]),
    "HQ_JumpPreview": dict(keys=[(1, STAND, 0), (5, P["1_anticipation"], 0), (6, P["1_anticipation"], 0),
                                 (8, P["2_takeoff"], 0), (15, P["3_apex"], APEX_EXTRA), (22, P["4_land"], 0),
                                 (24, P["4_land"], 0), (32, STAND, 0), (41, STAND, 0)], parabola=(8, 15, 22)),
}


def set_hips_z(arm, z):
    pb = arm.pose.bones["Hips"]
    pb.location = pb.bone.matrix_local.to_3x3().inverted() @ Vector((0, 0, z))


SOLE_CLEARANCE = 0.01  # shoe sole height above the ground on grounded poses (m)
AIR_LIFT = None  # constant lift for airborne poses, learned from the standing pose


def mesh_min_z():
    """Lowest skinned-mesh vertex (shoe sole) in world space."""
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get(); lo = 9.0
    for o in bpy.data.objects:
        if o.type != 'MESH':
            continue
        e = o.evaluated_get(dg); me = e.to_mesh(); mw = o.matrix_world
        lo = min([lo] + [(mw @ v.co).z for v in me.vertices])
        e.to_mesh_clear()
    return lo


def ground_soles(arm, pose, extra):
    """apply_pose grounds by foot bones, which leaves the shoe sole up to 7 cm below the floor: correct from the mesh."""
    global AIR_LIFT
    if AIR_LIFT is None:
        hq.apply_pose(arm, STAND)
        AIR_LIFT = SOLE_CLEARANCE - mesh_min_z()
    hq.apply_pose(arm, pose)
    if pose.get("hips_lift") is None:
        set_hips_z(arm, hq._hips_dz(arm) + extra + SOLE_CLEARANCE - mesh_min_z())
    else:
        set_hips_z(arm, hq._hips_dz(arm) + extra + AIR_LIFT)


def build(arm, name, spec):
    hq.pose_all(arm)
    arm.animation_data_create()
    act = bpy.data.actions.new(name); arm.animation_data.action = act
    sc = bpy.context.scene
    sc.name = name
    sc.render.fps = run.FPS; sc.frame_start = 1; sc.frame_end = spec["keys"][-1][0]
    prev, zs = {}, {}
    for frame, pose, extra in spec["keys"]:
        ground_soles(arm, pose, extra)
        zs[frame] = hq._hips_dz(arm)
        for pb in arm.pose.bones:
            q = pb.rotation_quaternion
            if pb.name in prev:
                q.make_compatible(prev[pb.name])
            prev[pb.name] = q.copy()
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=frame)
    if "parabola" in spec:  # pelvis path: piecewise parabola with its vertex at the apex
        t0, tm, tl = spec["parabola"]
        z1 = zs[tm]
        for f in range(t0, tl + 1):
            lo, hi = (t0, zs[t0]) if f <= tm else (tl, zs[tl])
            z = z1 - (z1 - hi) * ((f - tm) / (lo - tm)) ** 2
            set_hips_z(arm, z)
            arm.pose.bones["Hips"].keyframe_insert("location", frame=f)
    for fc in run.fcurves(act):
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'; kp.handle_left_type = kp.handle_right_type = 'AUTO_CLAMPED'
    return act


def export(arm, name):
    run.OUT_FBX = os.path.join(OUT_DIR, name + ".fbx")
    run.export(arm)


def render_strip(arm, outdir):
    import numpy as np
    os.makedirs(outdir, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.view_settings.view_transform = 'Standard'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.world = bpy.data.worlds.new('w'); sc.world.color = (0.55, 0.7, 0.85)
    keep = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=run.SRC_FBX)
    new_arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE' and o not in keep)
    for o in list(bpy.data.objects):
        if o not in keep and (o.type in ('CAMERA', 'LIGHT') or (o.type == 'MESH' and o.name == 'Cube')):
            bpy.data.objects.remove(o)
    Wm = new_arm.matrix_world.copy()
    new_arm.animation_data_create(); new_arm.animation_data.action = arm.animation_data.action
    if hasattr(arm.animation_data, 'action_slot'):
        new_arm.animation_data.action_slot = arm.animation_data.action_slot
    for o in list(keep):  # drop the exported scene's meshes, they would render as a ghost
        if o.type == 'MESH':
            bpy.data.objects.remove(o)
    bpy.data.objects.remove(arm); arm = new_arm
    bpy.ops.mesh.primitive_cube_add(size=1); g = bpy.context.object
    gm = bpy.data.materials.new('g'); gm.diffuse_color = (0.1, 0.1, 0.12, 1); g.data.materials.append(gm)
    cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = 2.5
    co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    sc.render.resolution_x, sc.render.resolution_y = 300, 400

    def look(pos, tgt):
        d = (Vector(tgt) - Vector(pos)).normalized(); z = -d; x = Vector((0, 0, 1)).cross(z).normalized(); y = z.cross(x)
        m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = Vector(pos); return Wm @ m

    def place_gun():
        bpy.context.view_layer.update()
        la = arm.pose.bones['RightLowerArm']; h = arm.pose.bones['RightHand']
        d = (la.tail - la.head).normalized(); x = d.cross(Vector((0, 0, 1))).normalized(); z = x.cross(d).normalized()
        m = Matrix((x * 0.05, d * 0.26, z * 0.09)).transposed().to_4x4(); m.translation = h.head + d * 0.11
        g.matrix_world = Wm @ m
    co.matrix_world = look(Vector((8, 0, 1.0)), Vector((0, 0, 1.0)))
    files = []
    for i in range(10):
        f = round(1 + i * 39 / 9)
        sc.frame_set(f); place_gun()
        sc.render.filepath = os.path.join(outdir, f"strip_{i}.png"); bpy.ops.render.render(write_still=True)
        files.append(sc.render.filepath)
    row = []
    for f in files:
        im = bpy.data.images.load(f); w, h = im.size; row.append(np.array(im.pixels[:]).reshape(h, w, 4))
    a = np.concatenate(row, axis=1)
    o = bpy.data.images.new('strip', a.shape[1], a.shape[0]); o.pixels = a.ravel().tolist()
    o.filepath_raw = os.path.join(outdir, "preview_strip.png"); o.file_format = 'PNG'; o.save()


if __name__ == "__main__":
    for name, spec in CLIPS.items():
        arm = run.load_rig()
        build(arm, name, spec)
        export(arm, name)
        d = os.environ.get("HQ_JUMP_RENDER_DIR")
        if d and name == "HQ_JumpPreview":
            render_strip(arm, d)
