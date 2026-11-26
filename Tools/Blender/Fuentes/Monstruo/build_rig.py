"""Rebuild the monster skeleton from the mesh shape.

Usage: blender -b AnimacionMonstruo.blend --python build_rig.py -- <output.blend>
Joint positions are in the mesh's local space (creature faces +X, left = +Y, up = +Z),
measured from cross-section slices of the mesh.
"""
import bpy, sys, math, time
from mathutils import Vector, Matrix

OUT = sys.argv[sys.argv.index("--") + 1]
t0 = time.time()
scene = bpy.context.scene
view_layer = bpy.context.view_layer
mesh_obj = bpy.data.objects['Object_01.001']
old_arm = bpy.data.objects.get('Esqueleto')

# Canonical placement: face -Y, feet on the ground, origin under the hips
R = Matrix.Rotation(math.radians(-90), 4, 'Z')
M = Matrix.Translation((0.015, -0.165, 0.5)) @ R
R3 = R.to_3x3()
P = lambda v: M @ Vector(v)
D = lambda v: (R3 @ Vector(v)).normalized()

# ---------------------------------------------------------------- cleanup
world_delta = M @ mesh_obj.matrix_world.inverted()
for ob in bpy.data.objects:
    if ob.type == 'CAMERA':
        ob.matrix_world = world_delta @ ob.matrix_world

mesh_obj.modifiers.clear()
mesh_obj.parent = None
mesh_obj.vertex_groups.clear()
if old_arm:
    old_data = old_arm.data
    bpy.data.objects.remove(old_arm)
    if old_data.users == 0:
        bpy.data.armatures.remove(old_data)
mesh_obj.data.transform(M)
mesh_obj.matrix_world = Matrix.Identity(4)

# ---------------------------------------------------------------- joints
LEFT = (0, 1, 0)
UP = (0, 0, 1)
BACK = (-1, 0, 0)

J = {
    "hips": (-0.170, -0.010, 0.200), "spine": (-0.130, 0.000, 0.290),
    "chest": (-0.060, 0.025, 0.360), "upper_chest": (0.030, 0.030, 0.400),
    "neck": (0.100, 0.030, 0.405), "head": (0.165, 0.045, 0.400), "head_end": (0.300, 0.065, 0.380),
    "jaw": (0.190, 0.050, 0.340), "jaw_end": (0.265, 0.040, 0.255),
    # left arm
    "clav.L": (0.040, 0.050, 0.420), "shoulder.L": (0.000, 0.120, 0.370),
    "elbow.L": (-0.100, 0.195, 0.120), "wrist.L": (-0.012, 0.230, -0.195), "palm.L": (-0.004, 0.232, -0.235),
    # right arm
    "clav.R": (0.070, -0.010, 0.420), "shoulder.R": (0.090, -0.100, 0.370),
    "elbow.R": (0.055, -0.230, 0.090), "wrist.R": (0.258, -0.218, -0.180), "palm.R": (0.282, -0.222, -0.228),
    # legs
    "hip.L": (-0.180, 0.045, 0.190), "knee.L": (-0.140, 0.120, -0.080),
    "ankle.L": (-0.280, 0.160, -0.440), "ball.L": (-0.200, 0.203, -0.485),
    "hip.R": (-0.150, -0.080, 0.190), "knee.R": (0.100, -0.120, 0.050),
    "ankle.R": (0.005, -0.225, -0.440), "ball.R": (0.080, -0.228, -0.478),
}

# Finger centerlines traced from horizontal slices of each hand (root -> claw tip)
FINGERS = {
    "L": {
        "Thumb":  [(-0.010, 0.195, -0.230), (-0.006, 0.170, -0.260), (-0.004, 0.168, -0.280), (-0.007, 0.170, -0.320), (-0.011, 0.176, -0.350)],
        "Index":  [(0.008, 0.212, -0.235), (0.020, 0.213, -0.260), (0.028, 0.206, -0.300), (0.034, 0.205, -0.340), (0.036, 0.201, -0.380), (0.031, 0.198, -0.400), (0.020, 0.191, -0.425)],
        "Middle": [(0.000, 0.232, -0.235), (0.003, 0.240, -0.280), (0.012, 0.238, -0.330), (0.019, 0.231, -0.360), (0.011, 0.226, -0.380), (0.005, 0.223, -0.400)],
        "Ring":   [(-0.004, 0.245, -0.235), (0.000, 0.252, -0.270), (0.003, 0.254, -0.300), (0.002, 0.253, -0.360), (-0.002, 0.251, -0.400), (-0.006, 0.249, -0.420), (-0.014, 0.245, -0.440)],
        "Little": [(-0.008, 0.255, -0.235), (-0.010, 0.262, -0.270), (-0.024, 0.272, -0.320), (-0.031, 0.267, -0.360), (-0.040, 0.257, -0.380)],
    },
    "R": {
        "Thumb":  [(0.262, -0.180, -0.215), (0.255, -0.163, -0.240), (0.262, -0.152, -0.280), (0.259, -0.157, -0.300), (0.254, -0.163, -0.320), (0.252, -0.165, -0.330)],
        "Index":  [(0.285, -0.200, -0.225), (0.300, -0.194, -0.240), (0.309, -0.187, -0.280), (0.320, -0.180, -0.320), (0.323, -0.184, -0.360), (0.315, -0.188, -0.400), (0.310, -0.190, -0.410)],
        "Middle": [(0.285, -0.220, -0.228), (0.299, -0.220, -0.240), (0.308, -0.218, -0.280), (0.313, -0.215, -0.320), (0.301, -0.210, -0.360), (0.295, -0.208, -0.370)],
        "Ring":   [(0.282, -0.238, -0.228), (0.288, -0.243, -0.240), (0.292, -0.245, -0.280), (0.294, -0.240, -0.320), (0.279, -0.233, -0.360), (0.272, -0.230, -0.370)],
        "Little": [(0.276, -0.255, -0.225), (0.276, -0.269, -0.240), (0.275, -0.273, -0.280), (0.269, -0.270, -0.320), (0.262, -0.263, -0.340), (0.258, -0.260, -0.350)],
    },
}
TOES = {
    "L": [((-0.205, 0.192, -0.485), (-0.150, 0.190, -0.495)),
          ((-0.200, 0.205, -0.486), (-0.145, 0.212, -0.497)),
          ((-0.200, 0.218, -0.486), (-0.155, 0.232, -0.495))],
    "R": [((0.082, -0.205, -0.480), (0.145, -0.196, -0.495)),
          ((0.082, -0.230, -0.480), (0.140, -0.240, -0.494)),
          ((0.082, -0.252, -0.482), (0.130, -0.265, -0.490))],
}

def resample(points, n_segments):
    pts = [Vector(p) for p in points]
    seg = [(pts[i + 1] - pts[i]).length for i in range(len(pts) - 1)]
    total = sum(seg)
    out = [pts[0]]
    for k in range(1, n_segments):
        target = total * k / n_segments
        acc = 0.0
        for i, s in enumerate(seg):
            if acc + s >= target:
                out.append(pts[i].lerp(pts[i + 1], (target - acc) / s))
                break
            acc += s
    out.append(pts[-1])
    return out

def pole_dir(a, b, c):
    """Direction from the a-c line toward joint b (where the knee/elbow points)."""
    a, b, c = Vector(a), Vector(b), Vector(c)
    ac = (c - a).normalized()
    return (b - (a + ac * (b - a).dot(ac)))

# ---------------------------------------------------------------- armature
arm_data = bpy.data.armatures.new("Rig")
rig = bpy.data.objects.new("Rig", arm_data)
mesh_obj.users_collection[0].objects.link(rig)
rig.show_in_front = True
for ob in bpy.data.objects:
    ob.select_set(False)
rig.select_set(True)
view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')

col_def = arm_data.collections.new("Deform")
col_ctl = arm_data.collections.new("Controles")
eb = arm_data.edit_bones

def bone(name, head, tail, parent=None, connect=False, z=None, deform=True, local=True):
    b = eb.new(name)
    b.head = P(head) if local else Vector(head)
    b.tail = P(tail) if local else Vector(tail)
    if parent:
        b.parent = eb[parent]
        b.use_connect = connect
    if z is not None:
        b.align_roll(z)
    b.use_deform = deform
    (col_def if deform else col_ctl).assign(b)
    return b

def sagittal_z(head, tail):
    d = Vector(tail) - Vector(head)
    return D(Vector(LEFT).cross(d))

bone("Root", (0, 0, 0), (0, 0.2, 0), z=Vector(UP), deform=False, local=False)
bone("Hips", J["hips"], J["spine"], "Root", z=sagittal_z(J["hips"], J["spine"]))
bone("Spine", J["spine"], J["chest"], "Hips", True, sagittal_z(J["spine"], J["chest"]))
bone("Chest", J["chest"], J["upper_chest"], "Spine", True, sagittal_z(J["chest"], J["upper_chest"]))
bone("UpperChest", J["upper_chest"], J["neck"], "Chest", True, sagittal_z(J["upper_chest"], J["neck"]))
bone("Neck", J["neck"], J["head"], "UpperChest", True, sagittal_z(J["neck"], J["head"]))
bone("Head", J["head"], J["head_end"], "Neck", True, sagittal_z(J["head"], J["head_end"]))
bone("Jaw", J["jaw"], J["jaw_end"], "Head", False, sagittal_z(J["jaw"], J["jaw_end"]))

for s in ("L", "R"):
    elbow_pole = pole_dir(J[f"shoulder.{s}"], J[f"elbow.{s}"], J[f"wrist.{s}"])
    knee_pole = pole_dir(J[f"hip.{s}"], J[f"knee.{s}"], J[f"ankle.{s}"])
    bone(f"Shoulder.{s}", J[f"clav.{s}"], J[f"shoulder.{s}"], "UpperChest", z=D(UP))
    bone(f"UpperArm.{s}", J[f"shoulder.{s}"], J[f"elbow.{s}"], f"Shoulder.{s}", True, D(elbow_pole))
    bone(f"LowerArm.{s}", J[f"elbow.{s}"], J[f"wrist.{s}"], f"UpperArm.{s}", True, D(elbow_pole))
    bone(f"Hand.{s}", J[f"wrist.{s}"], J[f"palm.{s}"], f"LowerArm.{s}", True, D(BACK))
    for finger, pts in FINGERS[s].items():
        joints = resample(pts, 3)
        parent = f"Hand.{s}"
        for i in range(3):
            name = f"{finger}{i + 1}.{s}"
            bone(name, joints[i], joints[i + 1], parent, i > 0, D(BACK))
            parent = name

    bone(f"UpperLeg.{s}", J[f"hip.{s}"], J[f"knee.{s}"], "Hips", False, D(knee_pole))
    bone(f"LowerLeg.{s}", J[f"knee.{s}"], J[f"ankle.{s}"], f"UpperLeg.{s}", True, D(knee_pole))
    bone(f"Foot.{s}", J[f"ankle.{s}"], J[f"ball.{s}"], f"LowerLeg.{s}", True, D(UP))
    for i, (h, t) in enumerate(TOES[s]):
        bone(f"Toe{'ABC'[i]}.{s}", h, t, f"Foot.{s}", False, D(UP))

    # IK controls (non-deforming)
    foot = eb[f"Foot.{s}"]
    ik = bone(f"IK_Foot.{s}", foot.head, foot.tail, "Root", deform=False, local=False)
    ik.roll = foot.roll
    knee = P(J[f"knee.{s}"])
    bone(f"Pole_Knee.{s}", knee + D(knee_pole) * 0.3, knee + D(knee_pole) * 0.35, "Root", deform=False, local=False)
    hand = eb[f"Hand.{s}"]
    ik = bone(f"IK_Hand.{s}", hand.head, hand.tail, "Root", deform=False, local=False)
    ik.roll = hand.roll
    elbow = P(J[f"elbow.{s}"])
    bone(f"Pole_Elbow.{s}", elbow + D(elbow_pole) * 0.3, elbow + D(elbow_pole) * 0.35, "Root", deform=False, local=False)

bpy.ops.object.mode_set(mode='POSE')

# ---------------------------------------------------------------- IK setup
def rest_error(names):
    view_layer.update()
    err = 0.0
    for n in names:
        pb = rig.pose.bones[n]
        diff = pb.matrix - pb.bone.matrix_local
        err += sum(abs(diff[r][c]) for r in range(4) for c in range(4))
    return err

def setup_ik(lower, upper, end, target, pole):
    pb = rig.pose.bones[lower]
    c = pb.constraints.new('IK')
    c.target = rig; c.subtarget = target
    c.pole_target = rig; c.pole_subtarget = pole
    c.chain_count = 2
    best = min(range(-180, 180, 2), key=lambda a: (setattr(c, "pole_angle", math.radians(a)), rest_error([upper, lower]))[1])
    fine = [best + d * 0.1 for d in range(-20, 21)]
    best = min(fine, key=lambda a: (setattr(c, "pole_angle", math.radians(a)), rest_error([upper, lower]))[1])
    c.pole_angle = math.radians(best)
    cr = rig.pose.bones[end].constraints.new('COPY_ROTATION')
    cr.target = rig; cr.subtarget = target
    print(f"IK {lower}: pole_angle={best:.1f} rest_error={rest_error([upper, lower, end]):.5f}")

for s in ("L", "R"):
    setup_ik(f"LowerLeg.{s}", f"UpperLeg.{s}", f"Foot.{s}", f"IK_Foot.{s}", f"Pole_Knee.{s}")
    setup_ik(f"LowerArm.{s}", f"UpperArm.{s}", f"Hand.{s}", f"IK_Hand.{s}", f"Pole_Elbow.{s}")

bpy.ops.object.mode_set(mode='OBJECT')
print(f"bones={len(arm_data.bones)} deform={sum(b.use_deform for b in arm_data.bones)}  t={time.time() - t0:.0f}s")

# ---------------------------------------------------------------- weights via watertight proxy
proxy = mesh_obj.copy()
proxy.data = mesh_obj.data.copy()
proxy.name = "WeightProxy"
mesh_obj.users_collection[0].objects.link(proxy)
rem = proxy.modifiers.new("Remesh", 'REMESH')
rem.mode = 'VOXEL'
rem.voxel_size = 0.0035
with bpy.context.temp_override(object=proxy, active_object=proxy):
    bpy.ops.object.modifier_apply(modifier="Remesh")
print(f"proxy verts after remesh={len(proxy.data.vertices)}  t={time.time() - t0:.0f}s")
if len(proxy.data.vertices) > 150000:
    dec = proxy.modifiers.new("Dec", 'DECIMATE')
    dec.ratio = 150000 / len(proxy.data.vertices)
    with bpy.context.temp_override(object=proxy, active_object=proxy):
        bpy.ops.object.modifier_apply(modifier="Dec")
    print(f"proxy verts after decimate={len(proxy.data.vertices)}")

# Keep only the main body island; stray voxel blobs break the heat solver
import bmesh
bm = bmesh.new(); bm.from_mesh(proxy.data); bm.verts.ensure_lookup_table()
seen = set(); islands = []
for v in bm.verts:
    if v.index in seen: continue
    stack = [v]; seen.add(v.index); isl = []
    while stack:
        c = stack.pop(); isl.append(c)
        for e in c.link_edges:
            o = e.other_vert(c)
            if o.index not in seen:
                seen.add(o.index); stack.append(o)
    islands.append(isl)
islands.sort(key=len, reverse=True)
print("proxy islands:", len(islands), [len(i) for i in islands[:6]])
bmesh.ops.delete(bm, geom=[v for isl in islands[1:] for v in isl], context='VERTS')
bm.to_mesh(proxy.data); bm.free()

# Heat weighting fails on small-scale models; solve at 10x and scale back
SCALE = 10.0
proxy.scale = rig.scale = (SCALE, SCALE, SCALE)
view_layer.update()
for ob in bpy.data.objects:
    ob.select_set(False)
proxy.select_set(True)
rig.select_set(True)
view_layer.objects.active = rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
proxy.parent = None
proxy.scale = rig.scale = (1, 1, 1)
view_layer.update()
empty = [vg.name for vg in proxy.vertex_groups
         if not any(g.group == vg.index and g.weight > 0 for v in proxy.data.vertices for g in v.groups)]
print(f"heat weights done  groups={len(proxy.vertex_groups)} empty={empty}  t={time.time() - t0:.0f}s")

for vg in proxy.vertex_groups:
    mesh_obj.vertex_groups.new(name=vg.name)
dt = mesh_obj.modifiers.new("WT", 'DATA_TRANSFER')
dt.object = proxy
dt.use_vert_data = True
dt.data_types_verts = {'VGROUP_WEIGHTS'}
dt.vert_mapping = 'POLYINTERP_NEAREST'
dt.layers_vgroup_select_src = 'ALL'
dt.layers_vgroup_select_dst = 'NAME'
with bpy.context.temp_override(object=mesh_obj, active_object=mesh_obj):
    bpy.ops.object.modifier_apply(modifier="WT")
    bpy.ops.object.vertex_group_clean(group_select_mode='ALL', limit=0.01)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
print(f"weights transferred  t={time.time() - t0:.0f}s")

proxy_data = proxy.data
bpy.data.objects.remove(proxy)
bpy.data.meshes.remove(proxy_data)

mesh_obj.parent = rig
mesh_obj.matrix_parent_inverse = Matrix.Identity(4)
mod = mesh_obj.modifiers.new("Armature", 'ARMATURE')
mod.object = rig

unweighted = sum(1 for v in mesh_obj.data.vertices if not any(g.weight > 0 for g in v.groups))
print(f"unweighted verts={unweighted}/{len(mesh_obj.data.vertices)}")

bpy.ops.wm.save_as_mainfile(filepath=OUT)
print(f"SAVED {OUT}  t={time.time() - t0:.0f}s")
