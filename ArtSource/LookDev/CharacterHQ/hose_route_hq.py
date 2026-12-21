"""Plan and verify the water hose route (variant A) for the HQ character SplashKid.

Route: back tank bottom -> lower back -> right hip -> grip butt (quick connector, straight out of the butt).
Replicates WaterHose.cs / HoseGeometry.SampleSpline (centripetal Catmull-Rom, mirrored phantom end points).

Run: blender --background --factory-startup --python hose_route_hq.py -- [--out <dir>]
Prints the anchors as bone + Unity-local offset (Unity local = (-x, z, -y) of the Blender bone-local offset, see
LookDevCharacterHQCreator.HeldPistolOffset), per-pose clearance and bend radius, and writes route_sheet.png.
Preview/measurement only: nothing is exported.
"""
import bpy, os, sys, math, json, importlib.util
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
LOOKDEV = os.path.join(REPO, "Game/Assets/_Project/Art/LookDev")
SRC_FBX = os.path.join(LOOKDEV, "CharacterHQ/SplashKid.fbx")
PISTOL_FBX = os.path.join(LOOKDEV, "WaterPistolHQ/WaterPistolHQ.fbx")
OUT = os.path.join(os.environ.get("TEMP", HERE), "hoseA")
if "--" in sys.argv:
    a = sys.argv[sys.argv.index("--") + 1:]
    if "--out" in a:
        OUT = a[a.index("--out") + 1]

HOSE_RADIUS = 0.012
FIT_RADIUS = 0.022
FIT_LENGTH = 0.04
HELD_OFFSET_UNITY = (-0.008, 0.052, 0.019)  # LookDevCharacterHQCreator.HeldPistolOffset
HELD_SCALE = 1.3
SAMPLES_PER_SEGMENT = 24
# Design knobs (metres, stand pose, world axes: +X = character left, -Y = forward, +Z = up).
TANK_DROP = 0.13      # straight-down run below the tank outlet
GRIP_OUT = 0.10       # straight run out of the grip butt
BACK_MARGIN = 0.07   # lower-back anchor distance behind the body
SIDE_MARGIN = 0.06   # hip anchor distance outside the body


def load_module(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, name + ".py"))
    m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m)
    return m


hq = load_module("hq_run_poses")
jump = load_module("hq_jump_poses")


def unity_from_blender(b):
    return (-b[0], b[2], -b[1])


def blender_from_unity(u):
    return Vector((-u[0], -u[2], u[1]))


# ---------------------------------------------------------------- scene
def load_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC_FBX)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    for o in list(bpy.data.objects):
        if o.type == "EMPTY":
            if arm.parent == o:
                w = arm.matrix_world.copy(); arm.parent = None; arm.matrix_world = w
            bpy.data.objects.remove(o)
    body = bpy.data.objects["Body"]; tank = bpy.data.objects["Tank"]
    keep = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=PISTOL_FBX)
    gun = bpy.data.objects.new("gun", None); bpy.context.scene.collection.objects.link(gun)
    parts = {}
    for o in list(bpy.data.objects):
        if o in keep or o == gun:
            continue
        if o.type == 'MESH':
            w = o.matrix_world.copy(); o.parent = None; o.matrix_world = w
            o.parent = gun; o.matrix_parent_inverse = Matrix.Identity(4)
            parts[o.name] = o
        else:
            bpy.data.objects.remove(o)
    return arm, body, tank, gun, parts


def update():
    bpy.context.view_layer.update()


def place_gun(arm, gun):
    pb = arm.pose.bones["WeaponSocket"]
    off = blender_from_unity(HELD_OFFSET_UNITY)
    gun.matrix_world = arm.matrix_world @ pb.matrix @ Matrix.Translation(off) @ Matrix.Scale(HELD_SCALE, 4)
    update()


def hold_hand(arm):
    """Rotate RightHand so the socket world rotation is identity (barrel forward). The run and jump pose tables never pose the hand."""
    hand = arm.pose.bones["RightHand"]; sock = arm.data.bones["WeaponSocket"]
    q = (hand.bone.matrix_local.to_3x3().inverted() @ sock.matrix_local.to_3x3())
    target = (arm.matrix_world.to_3x3().inverted() @ q.inverted()).to_4x4()
    hand.matrix = Matrix.Translation(hand.head) @ target
    update()


def set_pose(arm, gun, p):
    hq.apply_pose(arm, p)
    update()
    hold_hand(arm)
    update()
    place_gun(arm, gun)


def stand_pose():
    return jump._pose(hips=(0, 0, 0), spine=(0, 0, 0), chest=(0, 0, 0),
                      LeftUpperLeg=(0, 0, 0), LeftLowerLeg=(0, 0, 0), LeftFoot=0,
                      RightUpperLeg=(0, 0, 0), RightLowerLeg=(0, 0, 0), RightFoot=0,
                      LeftUpperArm=(0, 34, 0), LeftLowerArm=(-20, 0, 0))


def pose_list():
    return [("stand", stand_pose()), ("run_contact", hq.POSES["1_contact"]), ("run_passing", hq.POSES["3_passing"]),
            ("jump_apex", jump.POSES["3_apex"]), ("jump_land", jump.POSES["4_land"])]


def world_verts(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    eo = obj.evaluated_get(dg)
    me = eo.to_mesh()
    w = eo.matrix_world
    v = np.array([(w @ x.co)[:] for x in me.vertices])
    eo.to_mesh_clear()
    return v


def body_bvh(body):
    dg = bpy.context.evaluated_depsgraph_get()
    eo = body.evaluated_get(dg)
    me = eo.to_mesh()
    w = eo.matrix_world
    verts = [w @ v.co for v in me.vertices]
    polys = [tuple(p.vertices) for p in me.polygons]
    eo.to_mesh_clear()
    return BVHTree.FromPolygons(verts, polys)


# ---------------------------------------------------------------- measurements and anchors
def measure_and_design(arm, body, tank, gun, parts):
    update()
    tv = world_verts(tank)
    zmin = tv[:, 2].min()
    ring = tv[tv[:, 2] < zmin + 0.012]
    T = Vector(ring.mean(0))
    ring_r = float(np.linalg.norm(ring[:, [0, 1]] - ring[:, [0, 1]].mean(0), axis=1).max())
    print("TANK bottom z=%.3f ring centre=%s ring radius=%.3f tank bbox min=%s max=%s" % (
        zmin, T[:].__repr__(), ring_r, tv.min(0).round(3), tv.max(0).round(3)))

    gv = np.array([(parts["Grip"].matrix_local @ v.co)[:] for v in parts["Grip"].data.vertices])  # pistol frame
    centre = gv.mean(0)
    u, s, vt = np.linalg.svd(gv - centre, full_matrices=False)
    axis = vt[0]
    if axis[2] > 0:
        axis = -axis
    proj = (gv - centre) @ axis
    butt_pts = gv[proj > proj.max() - 0.012]
    B_gun = Vector(butt_pts.mean(0))
    axis_gun = Vector(axis).normalized()
    tilt = math.degrees(math.acos(max(-1, min(1, axis_gun.dot(Vector((0, 0, -1)))))))
    print("GRIP (pistol frame, gun at identity->world): butt centre=%s axis_out=%s tilt from straight down=%.1f deg grip bbox=%s %s" % (
        B_gun[:].__repr__(), axis_gun[:].__repr__(), tilt, gv.min(0).round(3), gv.max(0).round(3)))

    # socket frame sanity
    pbs = arm.pose.bones["WeaponSocket"]
    print("SOCKET rest rotation (should be ~identity for the pistol frame to equal the bone frame):")
    print(pbs.bone.matrix_local.to_3x3())

    bv = world_verts(body)
    band = bv[(bv[:, 2] > 0.62) & (bv[:, 2] < 0.80) & (np.abs(bv[:, 0]) < 0.36)]
    x_min = band[:, 0].min(); y_back = band[:, 1].max(); y_front = band[:, 1].min()
    print("BODY hip band z .62-.80: x_min(right)=%.3f x_max=%.3f y_back=%.3f y_front=%.3f" % (x_min, band[:, 0].max(), y_back, y_front))

    # Anchors in stand-pose world space; bone-local offsets are derived from the stand pose.
    off = blender_from_unity(HELD_OFFSET_UNITY)
    to_local_gun = lambda p: off + HELD_SCALE * Vector(p)  # pistol frame -> socket bone-local (identity rotation)
    B_loc = to_local_gun(B_gun)
    exit_dir = Vector((0.0, -0.15, -1.0)).normalized()  # straight down in the pistol frame, a touch forward away from the palm heel
    Bout_loc = B_loc + GRIP_OUT * exit_dir
    world_pts = [
        ("Chest", T),
        ("Chest", T + Vector((0, 0, -TANK_DROP))),
        ("Hips", Vector((-0.13, y_back + BACK_MARGIN, 0.585))),
        ("Hips", Vector((x_min - SIDE_MARGIN, 0.03, 0.62))),
    ]
    anchors = []
    for bone, w in world_pts:
        pb = arm.pose.bones[bone]
        loc = (arm.matrix_world @ pb.matrix).inverted() @ w
        anchors.append((bone, loc))
    anchors.append(("WeaponSocket", Bout_loc))
    anchors.append(("WeaponSocket", B_loc))
    return anchors, T, B_loc, axis_gun


def apply_overrides(anchors, path):
    if os.path.exists(path):
        ov = json.load(open(path))
        for i, (bone, loc) in enumerate(anchors):
            if str(i) in ov:
                anchors[i] = (bone, Vector(ov[str(i)]))
    return anchors


def anchor_world(arm, anchors):
    return [(arm.matrix_world @ arm.pose.bones[b].matrix @ l) for b, l in anchors]


# ---------------------------------------------------------------- spline (WaterHose.cs)
def knot(a, b):
    return max(math.sqrt(np.linalg.norm(b - a)), 1e-3)


def cr_point(p0, p1, p2, p3, t):
    t1 = knot(p0, p1); t2 = t1 + knot(p1, p2); t3 = t2 + knot(p2, p3)
    u = t1 + (t2 - t1) * t
    a1 = (t1 - u) / t1 * p0 + u / t1 * p1
    a2 = (t2 - u) / (t2 - t1) * p1 + (u - t1) / (t2 - t1) * p2
    a3 = (t3 - u) / (t3 - t2) * p2 + (u - t2) / (t3 - t2) * p3
    b1 = (t2 - u) / t2 * a1 + u / t2 * a2
    b2 = (t3 - u) / (t3 - t1) * a2 + (u - t1) / (t3 - t1) * a3
    return (t2 - u) / (t2 - t1) * b1 + (u - t1) / (t2 - t1) * b2


def sample_spline(ctrl, per_seg):
    ctrl = [np.array(c, dtype=float) for c in ctrl]
    n = len(ctrl); segs = n - 1; pts = []
    for s in range(segs):
        p1, p2 = ctrl[s], ctrl[s + 1]
        p0 = ctrl[s - 1] if s > 0 else 2 * p1 - p2
        p3 = ctrl[s + 2] if s + 2 < n else 2 * p2 - p1
        for k in range(per_seg):
            pts.append(cr_point(p0, p1, p2, p3, k / per_seg))
    pts.append(ctrl[-1])
    return np.array(pts)


def arclen(pts):
    d = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    return np.concatenate([[0], np.cumsum(d)])


def resample(pts, step):
    s = arclen(pts)
    t = np.arange(0, s[-1], step)
    return np.stack([np.interp(t, s, pts[:, i]) for i in range(3)], axis=1), t


def min_bend_radius(pts, end_skip=0.03):
    r, t = resample(pts, 0.01)
    best = 1e9
    k = 3
    for i in range(k, len(r) - k):
        if t[i] < end_skip or t[i] > t[-1] - end_skip:
            continue
        a, b, c = r[i - k], r[i], r[i + k]
        ab, bc, ca = np.linalg.norm(b - a), np.linalg.norm(c - b), np.linalg.norm(a - c)
        area2 = np.linalg.norm(np.cross(b - a, c - a))
        if area2 < 1e-9:
            continue
        best = min(best, ab * bc * ca / (2 * area2))
    return best


def clearance(pts, bvh, skip_start=0.05, skip_end=0.07):
    r, t = resample(pts, 0.005)
    total = t[-1]
    best = (1e9, None); best_end = (1e9, None)
    for p, s in zip(r, t):
        loc, n, idx, d = bvh.find_nearest(Vector(p))
        if d is None:
            continue
        c = d - HOSE_RADIUS
        if skip_start <= s <= total - skip_end:
            if c < best[0]:
                best = (c, (s, p))
        elif c < best_end[0]:
            best_end = (c, (s, p))
    return best, best_end, arclen(pts)[-1]


# ---------------------------------------------------------------- mesh building
def tube_mesh(name, pts, radius, sides, mat, cap=False):
    tang = np.gradient(pts, axis=0)
    tang /= np.linalg.norm(tang, axis=1)[:, None] + 1e-12
    ref = np.array([0, 0, 1.0]) if abs(tang[0][2]) < 0.9 else np.array([1.0, 0, 0])
    n = np.cross(tang[0], ref); n /= np.linalg.norm(n)
    verts = []; faces = []
    for i, p in enumerate(pts):
        if i > 0:
            n = n - tang[i] * np.dot(n, tang[i]); n /= np.linalg.norm(n)
        b = np.cross(tang[i], n)
        for j in range(sides):
            a = 2 * math.pi * j / sides
            verts.append(tuple(p + radius * (n * math.cos(a) + b * math.sin(a))))
    for i in range(len(pts) - 1):
        for j in range(sides):
            j2 = (j + 1) % sides
            faces.append((i * sides + j, i * sides + j2, (i + 1) * sides + j2, (i + 1) * sides + j))
    if cap:
        faces.append(tuple(range(sides))[::-1]); faces.append(tuple(range((len(pts) - 1) * sides, len(pts) * sides)))
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    for p in me.polygons:
        p.use_smooth = True
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(mat)
    return o


def fitting_objects(ctrl, mats):
    objs = []
    for end in (0, -1):
        o0 = np.array(ctrl[end][:], dtype=float)
        o1 = np.array(ctrl[1 if end == 0 else -2][:], dtype=float)
        a = (o1 - o0); a /= np.linalg.norm(a)
        path = np.array([o0, o0 + a * FIT_LENGTH * 0.55, o0 + a * FIT_LENGTH])
        objs.append(tube_mesh("fit%d" % end, path, FIT_RADIUS, 12, mats, cap=True))
        # thin collar ring
        path2 = np.array([o0 + a * FIT_LENGTH * 0.45, o0 + a * FIT_LENGTH * 0.62])
        objs.append(tube_mesh("collar%d" % end, path2, FIT_RADIUS * 1.25, 12, mats, cap=True))
    return objs


def make_mat(name, rgb):
    m = bpy.data.materials.new(name); m.diffuse_color = (*rgb, 1)
    return m


# ---------------------------------------------------------------- render
def setup_render():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.view_settings.view_transform = 'Standard'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.world = bpy.data.worlds.new('w'); sc.world.color = (0.62, 0.74, 0.86)
    cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = 1.7
    co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
    sc.render.resolution_x, sc.render.resolution_y = 360, 480
    return sc, co


def shoot(sc, co, tgt, direction, path):
    pos = Vector(tgt) + Vector(direction).normalized() * 8
    co.location = pos
    co.rotation_euler = (Vector(tgt) - pos).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def load_png(path):
    im = bpy.data.images.load(path); w, h = im.size
    a = np.array(im.pixels[:]).reshape(h, w, 4)
    return a


def main():
    os.makedirs(OUT, exist_ok=True)
    arm, body, tank, gun, parts = load_scene()
    hq.pose_all(arm)
    set_pose(arm, gun, stand_pose())
    anchors, T, B_loc, axis = measure_and_design(arm, body, tank, gun, parts)
    anchors = apply_overrides(anchors, os.path.join(OUT, "overrides.json"))
    print("ANCHORS (bone, Blender-local, Unity-local):")
    for i, (b, l) in enumerate(anchors):
        u = unity_from_blender(l)
        print("  #%d %-13s blender(%.3f, %.3f, %.3f)  unity(%.3f, %.3f, %.3f)" % (i, b, l[0], l[1], l[2], *u))

    sc, co = setup_render()
    hose_mat = make_mat("hose", (0.95, 0.45, 0.05)); metal = make_mat("metal", (0.85, 0.85, 0.9))
    for o in parts.values():
        pass
    images = {}
    results = {}
    for name, pose in pose_list():
        set_pose(arm, gun, pose)
        ctrl = anchor_world(arm, anchors)
        pts = sample_spline([c[:] for c in ctrl], SAMPLES_PER_SEGMENT)
        bvh = body_bvh(body)
        (cmin, where), (cend, where_end), length = clearance(pts, bvh)
        bend = min_bend_radius(pts)
        results[name] = (cmin, cend, bend, length)
        print("POSE %-12s length=%.3f m  clearance(min, body)=%.1f mm at s=%.2f  | end zones min=%.1f mm  | min bend radius=%.1f cm" % (
            name, length, cmin * 1000, where[0] if where else -1, cend * 1000, bend * 100))
        hose = tube_mesh("hose", pts, HOSE_RADIUS, 8, hose_mat)
        fits = fitting_objects(ctrl, metal)
        hz = arm.pose.bones["Hips"].head[2]
        tgt = (-0.12, -0.12, hz + 0.30)
        sk = (arm.matrix_world @ arm.pose.bones["WeaponSocket"].matrix).to_3x3()
        print("   barrel dir (world) %s, butt-out dir %s" % ((sk @ Vector((0, -1, 0)))[:].__repr__(), (sk @ axis)[:].__repr__()))
        p1 = os.path.join(OUT, "r_%s_side.png" % name); p2 = os.path.join(OUT, "r_%s_back.png" % name)
        shoot(sc, co, tgt, (-1, 0, 0), p1)
        shoot(sc, co, tgt, (-0.6, 0.8, 0.12), p2)
        images[name] = (p1, p2)
        for o in [hose] + fits:
            bpy.data.objects.remove(o)
    rows = []
    for k in (1, 0):
        rows.append(np.concatenate([load_png(images[n][k]) for n, _ in pose_list()], axis=1))
    a = np.concatenate(rows, axis=0)
    o = bpy.data.images.new('sheet', a.shape[1], a.shape[0]); o.pixels = a.ravel().tolist()
    o.filepath_raw = os.path.join(OUT, "route_sheet.png"); o.file_format = 'PNG'; o.save()
    print("SHEET:", o.filepath_raw)
    print("SUMMARY (clearance mm / bend cm):", {k: (round(v[0] * 1000, 1), round(v[2] * 100, 1)) for k, v in results.items()})


main()
