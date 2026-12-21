"""Build the stylized HQ run cycle and export the FBX take 'HQ_Run' (armature + mesh, node tree same as SplashKid.fbx).

Run: blender --background --factory-startup --python build_hq_run.py
Optional env HQ_RUN_RENDER_DIR: also writes cycle frames / sheet / mp4 / feet close-ups there (preview only).
Cycle: 14 frames at 30 fps (keys on 1..15, frame 15 == frame 1).
"""
import bpy, os, sys, importlib.util
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SRC_FBX = os.path.join(REPO, "Game/Assets/_Project/Art/LookDev/CharacterHQ/SplashKid.fbx")
OUT_FBX = os.path.join(REPO, "Game/Assets/_Project/Art/LookDev/CharacterHQ/Animations/HQ_Run.fbx")
ACTION = "HQ_Run"
FPS = 30
# (pose, mirrored, frame). Contact/down are held with extra duplicate keys; up is fast after passing.
KEYS = [("1_contact", False, 1), ("2_down", False, 3), ("3_passing", False, 5), ("4_up", False, 6.5),
        ("1_contact", True, 8), ("2_down", True, 10), ("3_passing", True, 12), ("4_up", True, 13.5),
        ("1_contact", False, 15)]
HOLD = {1: 1.5, 8: 8.5, 3: 3.5, 10: 10.5}  # frame -> second key with the same pose (slight hold)

spec = importlib.util.spec_from_file_location("hq_run_poses", os.path.join(HERE, "hq_run_poses.py"))
hq = importlib.util.module_from_spec(spec); spec.loader.exec_module(hq)


def load_rig():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC_FBX)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    # Keep the whole imported hierarchy (SplashKidRoot > Armature + meshes) and the importer axis rotation: the FBX take must have the
    # same node tree as SplashKid.fbx so Unity can use Copy From Other Avatar. Pose maths is bone-local, so the rotation does not matter.
    arm.name = "Armature"; arm.data.name = "Armature"
    # SplashKid.fbx reaches Unity as root > Armature, Body, Tank (Unity folds the single empty root into the file root). Blender imports the
    # empty with only the armature under it, so drop it: otherwise Unity keeps an extra SplashKidRoot node and the avatar copy fails.
    for o in list(bpy.data.objects):
        if o.type == "EMPTY":
            world = arm.matrix_world.copy() if arm.parent == o else None
            if world is not None:
                arm.parent = None; arm.matrix_world = world
            bpy.data.objects.remove(o)
    return arm


def fcurves(act):
    if hasattr(act, "fcurves"):
        return list(act.fcurves)
    return [fc for layer in act.layers for strip in layer.strips for cb in strip.channelbags for fc in cb.fcurves]


def build_action(arm):
    hq.pose_all(arm)
    arm.animation_data_create()
    act = bpy.data.actions.new(ACTION); arm.animation_data.action = act
    sc = bpy.context.scene
    sc.name = ACTION  # the FBX take is named after the scene when baking
    sc.render.fps = FPS; sc.frame_start = 1; sc.frame_end = 15
    prev = {}
    entries = []
    for name, mirrored, frame in KEYS:
        entries.append((name, mirrored, frame))
        if round(frame) in HOLD and frame == round(frame) and frame != 15:
            entries.append((name, mirrored, HOLD[round(frame)]))
    entries.sort(key=lambda e: e[2])
    for name, mirrored, frame in entries:
        p = hq.mirror_pose(hq.POSES[name]) if mirrored else hq.POSES[name]
        hq.apply_pose(arm, p)
        for pb in arm.pose.bones:
            q = pb.rotation_quaternion
            if pb.name in prev:
                q.make_compatible(prev[pb.name])
            prev[pb.name] = q.copy()
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=frame)  # explicit pelvis height curve
    for fc in fcurves(act):
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'; kp.handle_left_type = kp.handle_right_type = 'AUTO_CLAMPED'
    return act


def export(arm):
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX, use_selection=True, object_types={"MESH", "ARMATURE"},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', bake_space_transform=True, add_leaf_bones=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=0.0, path_mode='AUTO')
    print("EXPORTED:", OUT_FBX, os.path.getsize(OUT_FBX))


def render_previews(arm, outdir):
    import numpy as np
    os.makedirs(outdir, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.view_settings.view_transform = 'Standard'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.world = bpy.data.worlds.new('w'); sc.world.color = (0.55, 0.7, 0.85)
    # preview mesh (the exported FBX has none): re-import the full character for skinning
    keep = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=SRC_FBX)
    new_arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE' and o not in keep)
    for o in list(bpy.data.objects):
        if o not in keep and o.type in ('CAMERA', 'LIGHT'):
            bpy.data.objects.remove(o)
        elif o not in keep and o.type == 'MESH' and o.name == 'Cube':
            bpy.data.objects.remove(o)
    Wm = new_arm.matrix_world.copy()  # preview keeps the importer's skinned layout
    new_arm.animation_data_create(); new_arm.animation_data.action = arm.animation_data.action
    if hasattr(arm.animation_data, 'action_slot'):
        new_arm.animation_data.action_slot = arm.animation_data.action_slot
    bpy.data.objects.remove(arm)
    arm = new_arm
    bpy.ops.mesh.primitive_cube_add(size=1); g = bpy.context.object
    gm = bpy.data.materials.new('g'); gm.diffuse_color = (0.1, 0.1, 0.12, 1); g.data.materials.append(gm)
    cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = 2.2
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
    # all objects now live in armature space (arm rotation zeroed, meshes zeroed)
    side = Vector((8, 0, 0))
    cx = 0.0
    frames = []
    for f in range(1, 15):
        sc.frame_set(f); place_gun()
        hips = arm.pose.bones['Hips']
        co.matrix_world = look(Vector((8, 0, 0.74)), Vector((0, 0, 0.74)))
        sc.render.filepath = os.path.join(outdir, f"cycle_{f:02d}.png"); bpy.ops.render.render(write_still=True)
        frames.append(sc.render.filepath)
    rows = []
    for r in range(2):
        row = []
        for f in frames[r * 7:(r + 1) * 7]:
            im = bpy.data.images.load(f); w, h = im.size; row.append(np.array(im.pixels[:]).reshape(h, w, 4))
        rows.append(np.concatenate(row, axis=1))
    a = np.concatenate(rows[::-1], axis=0)
    o = bpy.data.images.new('sheet', a.shape[1], a.shape[0]); o.pixels = a.ravel().tolist()
    o.filepath_raw = os.path.join(outdir, "cycle_sheet.png"); o.file_format = 'PNG'; o.save()
    # feet close-ups (side)
    cam.ortho_scale = 1.0
    sc.render.resolution_x, sc.render.resolution_y = 640, 420
    g.hide_render = True
    for name, frame in (("contact", 1), ("down", 3), ("passing", 5)):
        sc.frame_set(frame); bpy.context.view_layer.update()
        ys = [arm.pose.bones[n].head[1] for n in ('LeftFoot', 'RightFoot')]
        tgt = Vector((0, sum(ys) / 2, sum(arm.pose.bones[n].head[2] for n in ('LeftFoot', 'RightFoot')) / 2 + 0.05))
        co.matrix_world = look(tgt + Vector((8, 0, 0)), tgt)
        sc.render.filepath = os.path.join(outdir, f"feet_{name}.png"); bpy.ops.render.render(write_still=True)
    # looping mp4 (3 cycles)
    g.hide_render = False
    cam.ortho_scale = 2.2; sc.render.resolution_x, sc.render.resolution_y = 420, 560
    for fc in fcurves(arm.animation_data.action):
        fc.modifiers.new('CYCLES')
    co.matrix_world = look(Vector((8, 0, 0.74)), Vector((0, 0, 0.74)))
    sc.frame_start, sc.frame_end = 1, 43
    handler_frames = []
    try:
        bpy.app.handlers.frame_change_post.append(lambda s, d=None: place_gun())
        sc.render.image_settings.file_format = 'FFMPEG'; sc.render.ffmpeg.format = 'MPEG4'; sc.render.ffmpeg.codec = 'H264'
        sc.render.filepath = os.path.join(outdir, "run_side.mp4")
        bpy.ops.render.render(animation=True)
        print("MP4 OK")
    except Exception as e:
        print("MP4 SKIPPED:", e)


if __name__ == "__main__":
    arm = load_rig()
    act = build_action(arm)
    export(arm)
    d = os.environ.get("HQ_RUN_RENDER_DIR")
    if d:
        render_previews(arm, d)
