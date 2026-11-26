"""Quadruped locomotion actions for the monster rig.

Usage: blender -b AnimacionMonstruo_rig.blend --python quad_anim.py -- <out.blend> <render_dir> [preview-only]
Canonical space: creature faces -Y, left = +X, up = +Z. All cycles are in place.
"""
import bpy, sys, math, os
import numpy as np
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index("--") + 1:]
OUT, RDIR = args[0], args[1]
PREVIEW_ONLY = len(args) > 2

scene = bpy.context.scene
view_layer = bpy.context.view_layer
rig = bpy.data.objects["Rig"]
assert rig.matrix_world == Matrix.Identity(4), "Rig object must have identity transform"
PB = rig.pose.bones
SIDES = ("L", "R")
FINGERS = ("Thumb", "Index", "Middle", "Ring", "Little")

def Rx(d): return Matrix.Rotation(math.radians(d), 3, 'X')   # + pitches forward/down
def Ry(d): return Matrix.Rotation(math.radians(d), 3, 'Y')   # roll
def Rz(d): return Matrix.Rotation(math.radians(d), 3, 'Z')   # yaw
I3 = Matrix.Identity(3)

def rest3(n): return PB[n].bone.matrix_local.to_3x3()

def set_rot(n, Rw):
    """Rotate bone n by world-space rotation Rw about its head (relative to rest)."""
    r = rest3(n)
    PB[n].rotation_quaternion = (r.inverted() @ Rw @ r).to_quaternion()

def set_loc(n, d):
    PB[n].location = rest3(n).inverted() @ Vector(d)

def set_ik(n, pos, Rw=I3):
    set_loc(n, Vector(pos) - PB[n].bone.head_local)
    set_rot(n, Rw)

def reset():
    for pb in PB:
        pb.rotation_mode = 'QUATERNION'
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)

# ------------------------------------------------------------------ base stance
BASE = dict(hips_dz=-0.12, hips_pitch=22, spine=10, chest=10, upper=4, neck=-22, head=-22)
HAND_PITCH = -55          # fingers point forward/down when planted
HAND_FWD, HAND_OUT = 0.10, 0.03
FOOT_OUT, FOOT_FWD = 0.07, 0.02

def pose_body(hips_dz=0.0, hips_pitch=0.0, spine=0.0, chest=0.0, upper=0.0, neck=0.0, head=0.0,
              hips_dx=0.0, hips_dy=0.0, roll=0.0, yaw=0.0, head_yaw=0.0, jaw=0.0):
    set_loc("Hips", (hips_dx, hips_dy, hips_dz))
    set_rot("Hips", Rz(yaw * 0.5) @ Ry(roll) @ Rx(hips_pitch))
    set_rot("Spine", Rz(-yaw * 0.5) @ Rx(spine))
    set_rot("Chest", Rz(-yaw * 0.5) @ Rx(chest))
    set_rot("UpperChest", Rx(upper))
    set_rot("Neck", Rz(head_yaw * 0.4) @ Rx(neck))
    set_rot("Head", Rz(head_yaw * 0.6) @ Rx(head))
    set_rot("Jaw", Rx(-jaw))
    for s in SIDES:
        for n in (f"Pole_Knee.{s}", f"Pole_Elbow.{s}"):
            set_loc(n, (hips_dx, hips_dy, hips_dz))

def measure(body):
    """Shoulder and hip joint positions for a given body pose."""
    reset(); pose_body(**body); view_layer.update()
    return ({s: PB[f"UpperArm.{s}"].head.copy() for s in SIDES},
            {s: PB[f"UpperLeg.{s}"].head.copy() for s in SIDES})

shoulder, hipj = measure(BASE)
arm_len = {s: PB[f"UpperArm.{s}"].bone.length + PB[f"LowerArm.{s}"].bone.length for s in SIDES}
leg_len = {s: PB[f"UpperLeg.{s}"].bone.length + PB[f"LowerLeg.{s}"].bone.length for s in SIDES}

def wrist_height(pitch):
    """Wrist height that puts the lowest claw tip just above the ground for a given hand pitch."""
    lows = []
    for s in SIDES:
        w = PB[f"Hand.{s}"].bone.head_local
        tips = [PB[f"{f}3.{s}"].bone.tail_local - w for f in FINGERS]
        lows.append(min((Rx(pitch) @ t).z for t in tips))
    return -min(lows) + 0.004

ANKLE_Z = {s: PB[f"Foot.{s}"].bone.head_local.z for s in SIDES}
WRIST_Z = wrist_height(HAND_PITCH)
sign = {"L": 1, "R": -1}
hand_home = {s: Vector((shoulder[s].x + sign[s] * HAND_OUT, shoulder[s].y - HAND_FWD, WRIST_Z)) for s in SIDES}
# The mesh's legs differ in length (R is longer), so each foot is placed at a fixed fraction
# of its own leg length; the extra horizontal distance is split outward and backward.
LEG_REACH = {"L": 0.84, "R": 0.76}

def foot_homes(hips):
    homes = {}
    for s in SIDES:
        dz = hips[s].z - ANKLE_Z[s]
        h = math.sqrt(max((leg_len[s] * LEG_REACH[s]) ** 2 - dz * dz, 0.0))
        out = min(h, 0.10 + 0.4 * max(h - 0.10, 0.0))
        back = math.sqrt(max(h * h - out * out, 0.0))
        homes[s] = Vector((hips[s].x + sign[s] * out, hips[s].y + back, ANKLE_Z[s]))
    return homes

foot_home = foot_homes(hipj)
for s in SIDES:
    print(f"STANCE {s}: arm reach {(hand_home[s] - shoulder[s]).length:.3f}/{arm_len[s]:.3f}  "
          f"leg reach {(foot_home[s] - hipj[s]).length:.3f}/{leg_len[s]:.3f}  wrist_z={WRIST_Z:.3f}")

# ------------------------------------------------------------------ limb helpers
def fingers(s, curl):
    """Curl every finger joint about its local X axis (toward the palm)."""
    for f in FINGERS:
        q = Matrix.Rotation(math.radians(curl * (0.6 if f == "Thumb" else 1.0)), 3, 'X').to_quaternion()
        for i in (1, 2, 3):
            PB[f"{f}{i}.{s}"].rotation_quaternion = q

def place_hand(s, off=Vector(), pitch=HAND_PITCH, curl=8.0):
    set_ik(f"IK_Hand.{s}", hand_home[s] + off, Rx(pitch))
    fingers(s, curl)

def place_foot(s, off=Vector(), pitch=0.0):
    set_ik(f"IK_Foot.{s}", foot_home[s] + off, Rx(pitch))

def step(phase, duty, stride, lift):
    """In-place step cycle. Returns (offset, swing_t or None)."""
    phase %= 1.0
    if phase < duty:
        t = phase / duty
        return Vector((0, -stride / 2 + stride * t, 0)), None
    t = (phase - duty) / (1 - duty)
    s = 0.5 - 0.5 * math.cos(math.pi * t)
    return Vector((0, stride / 2 - stride * s, lift * math.sin(math.pi * t))), t

# ------------------------------------------------------------------ keying
KEYED = ["Hips", "Spine", "Chest", "UpperChest", "Neck", "Head", "Jaw"] + \
    [f"{n}.{s}" for s in SIDES for n in ("IK_Hand", "IK_Foot", "Pole_Knee", "Pole_Elbow")] + \
    [f"{f}{i}.{s}" for s in SIDES for f in FINGERS for i in (1, 2, 3)]

def new_action(name):
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    return act

def key_frame(f):
    for n in KEYED:
        PB[n].keyframe_insert("location", frame=f, group=n)
        PB[n].keyframe_insert("rotation_quaternion", frame=f, group=n)

def finish(act, start, end, cyclic):
    act.use_frame_range = True
    act.frame_start, act.frame_end = start, end
    act.use_cyclic = cyclic
    for fc in iter_fcurves(act):
        for kp in fc.keyframe_points:
            kp.interpolation = 'LINEAR'

def iter_fcurves(act):
    if hasattr(act, "fcurves") and len(getattr(act, "fcurves", [])):
        yield from act.fcurves
        return
    for layer in act.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                yield from bag.fcurves

# ------------------------------------------------------------------ gaits
def make_cycle(name, frames, duty, stride, lift_f, lift_h, phases, body_fn):
    act = new_action(name)
    for f in range(frames + 1):
        ph = f / frames
        reset()
        pose_body(**body_fn(ph))
        for s in SIDES:
            off, sw = step(ph + phases[f"H{s}"], duty, stride, lift_h)
            place_foot(s, off, pitch=0 if sw is None else 25 * math.sin(math.pi * sw))
            off, sw = step(ph + phases[f"F{s}"], duty, stride, lift_f)
            if sw is None:
                place_hand(s, off)
            else:
                k = math.sin(math.pi * sw)
                place_hand(s, off, pitch=HAND_PITCH + 45 * k, curl=8 + 40 * k)
        key_frame(f + 1)
    finish(act, 1, frames + 1, True)
    return act

def walk_body(ph):
    b = dict(BASE)
    w = 2 * math.pi * ph
    b["hips_dz"] += -0.012 * math.cos(2 * w)
    b["roll"] = 3 * math.sin(w)
    b["yaw"] = 5 * math.sin(w + 0.6)
    b["head_yaw"] = -4 * math.sin(w + 0.6)
    b["head"] += 2 * math.cos(2 * w)
    return b

def run_body(ph):
    b = dict(BASE)
    w = 2 * math.pi * ph
    flex = math.cos(w)                 # +1 gathered (hinds land), -1 extended
    b["hips_dz"] += 0.05 * max(0.0, math.cos(2 * (w - 2 * math.pi * 0.41))) - 0.02
    b["hips_pitch"] += 7 * flex
    b["spine"] += 6 * flex
    b["chest"] += 6 * flex
    b["neck"] -= 8 * flex
    b["head"] -= 8 * flex
    b["jaw"] = 10 + 6 * math.sin(w)
    return b

def idle_body(ph):
    b = dict(BASE)
    w = 2 * math.pi * ph
    b["hips_dz"] += 0.008 * math.sin(w)
    b["chest"] += 2.5 * math.sin(w)
    b["upper"] += 1.5 * math.sin(w)
    b["head_yaw"] = 14 * math.sin(w * 1) * math.sin(w * 0.5) ** 2
    b["jaw"] = 4 + 4 * max(0.0, math.sin(2 * w))
    return b

WALK = dict(frames=32, duty=0.68, stride=0.26, lift_f=0.07, lift_h=0.06,
            phases={"HL": 0.0, "FL": 0.75, "HR": 0.5, "FR": 0.25})
RUN = dict(frames=14, duty=0.32, stride=0.40, lift_f=0.14, lift_h=0.12,
           phases={"HL": 0.0, "HR": 0.94, "FL": 0.55, "FR": 0.49})

# ------------------------------------------------------------------ biped gaits
def make_biped(name, frames, duty, stride, lift, base, body_fn, arm_swing):
    """Two-legged cycle: left foot stance starts at phase 0, right at 0.5; arms counter-swing."""
    sh, hp = measure(base)
    homes = {s: Vector((hp[s].x + sign[s] * 0.05, hp[s].y + 0.02, ANKLE_Z[s])) for s in SIDES}
    rest_sh = {s: PB[f"UpperArm.{s}"].bone.head_local for s in SIDES}
    wrist = {s: PB[f"Hand.{s}"].bone.head_local - rest_sh[s] + sh[s] for s in SIDES}
    reach = max((homes[s] + Vector((0, d * stride / 2, 0)) - hp[s]).length / leg_len[s]
                for s in SIDES for d in (-1, 1))
    print(f"{name}: max leg reach fraction {reach:.2f}")
    act = new_action(name)
    for f in range(frames + 1):
        ph = f / frames
        reset()
        pose_body(**body_fn(ph, base))
        for s, p0 in (("L", 0.0), ("R", 0.5)):
            off, sw = step(ph + p0, duty, stride, lift)
            set_ik(f"IK_Foot.{s}", homes[s] + off, Rx(0 if sw is None else 30 * math.sin(math.pi * sw)))
            swing = -off.y * arm_swing
            set_ik(f"IK_Hand.{s}", wrist[s] + Vector((0, swing, abs(swing) * 0.4)), Rx(-swing * 120))
            fingers(s, 12)
        key_frame(f + 1)
    finish(act, 1, frames + 1, True)
    return act

def biped_body(ph, base, bob=0.015, sway=0.02, roll=4.0, yaw=6.0):
    b = dict(base)
    w = 2 * math.pi * ph
    side = math.cos(w - 2 * math.pi * 0.3)       # +1 while the left foot carries the weight
    b["hips_dz"] += bob * math.cos(2 * (w - 2 * math.pi * 0.3))
    b["hips_dx"] = sway * side
    b["roll"] = -roll * side
    b["yaw"] = yaw * math.sin(w)
    b["head_yaw"] = -yaw * 0.6 * math.sin(w)
    return b

BASE2 = dict(hips_dz=-0.05, hips_pitch=0, spine=0, chest=0, upper=0, neck=-4, head=-4)
BASE2_RUN = dict(hips_dz=-0.09, hips_pitch=14, spine=6, chest=4, upper=0, neck=-14, head=-12)

def make_idle():
    act = new_action("Quieto4")
    for f in range(49):
        reset(); pose_body(**idle_body(f / 48))
        for s in SIDES:
            place_foot(s); place_hand(s)
        key_frame(f + 1)
    finish(act, 1, 49, True)

def smooth(a, b, t):
    t = t * t * (3 - 2 * t)
    return {k: a.get(k, 0) + (b.get(k, 0) - a.get(k, 0)) * t for k in set(a) | set(b)}

JUMP_KEYS = [  # frame, body deltas, hand offset (dy,dz), foot offset (dy,dz), hand pitch delta, curl
    (1,  {}, (0, 0), (0, 0), 0, 8),
    (9,  {"hips_dz": -0.08, "hips_pitch": 6, "neck": -6, "head": -6}, (0, 0), (0, 0), 0, 8),
    (13, {"hips_dz": 0.10, "hips_pitch": -12, "chest": -6, "jaw": 25}, (-0.08, 0.16), (0.04, 0.0), 35, 30),
    (20, {"hips_dz": 0.30, "hips_pitch": -2, "chest": -4, "jaw": 30}, (-0.16, 0.34), (0.08, 0.22), 40, 40),
    (27, {"hips_dz": 0.08, "hips_pitch": 10, "chest": 6, "jaw": 12}, (-0.05, 0.02), (-0.04, 0.12), 5, 20),
    (31, {"hips_dz": -0.07, "hips_pitch": 7, "neck": -4, "head": -4}, (0, 0), (0, 0), 0, 8),
    (40, {}, (0, 0), (0, 0), 0, 8),
]

def make_jump():
    act = new_action("Salto")
    for f in range(1, 41):
        i = max(k for k in range(len(JUMP_KEYS)) if JUMP_KEYS[k][0] <= f)
        a = JUMP_KEYS[i]; b = JUMP_KEYS[min(i + 1, len(JUMP_KEYS) - 1)]
        t = 0.0 if b[0] == a[0] else (f - a[0]) / (b[0] - a[0])
        body = smooth(a[1], b[1], t)
        lerp = lambda x, y: x + (y - x) * (t * t * (3 - 2 * t))
        hdy, hdz = lerp(a[2][0], b[2][0]), lerp(a[2][1], b[2][1])
        fdy, fdz = lerp(a[3][0], b[3][0]), lerp(a[3][1], b[3][1])
        hp, curl = lerp(a[4], b[4]), lerp(a[5], b[5])
        full = dict(BASE)
        for k, v in body.items():
            full[k] = full.get(k, 0) + v
        reset(); pose_body(**full)
        for s in SIDES:
            place_hand(s, Vector((0, hdy, hdz)), pitch=HAND_PITCH + hp, curl=curl)
            place_foot(s, Vector((0, fdy, fdz)), pitch=fdz * 120)
        key_frame(f)
    finish(act, 1, 40, False)

# ------------------------------------------------------------------ preview renders
def setup_render():
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.show_xray = False
    scene.render.resolution_x = scene.render.resolution_y = TILE
    cd = bpy.data.cameras.new("PrevCam"); cd.type = 'ORTHO'; cd.ortho_scale = 1.45
    cam = bpy.data.objects.new("PrevCam", cd); scene.collection.objects.link(cam)
    return cam

def contact_sheet(act, frames, path, cam):
    rig.animation_data.action = act
    tiles = []
    for view in ("side", "front"):
        if view == "side":
            cam.location = (-5, -0.2, 0.45); cam.rotation_euler = (math.radians(90), 0, math.radians(-90))
        else:
            cam.location = (0, -5.2, 0.45); cam.rotation_euler = (math.radians(90), 0, 0)
        scene.camera = cam
        row = []
        for f in frames:
            scene.frame_set(f)
            p = os.path.join(RDIR, f"_tile.png")
            scene.render.filepath = p
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(p)
            a = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
            bpy.data.images.remove(img)
            row.append(a)
        tiles.append(np.concatenate(row, axis=1))
    sheet = np.concatenate(tiles[::-1], axis=0)  # pixel rows are bottom-up
    h, w = sheet.shape[:2]
    out = bpy.data.images.new("sheet", w, h)
    out.pixels = sheet.ravel()
    out.filepath_raw = path; out.file_format = 'PNG'; out.save()
    bpy.data.images.remove(out)

TILE = 380
if os.environ.get("BIG"):
    TILE = 700

make_idle()
walk = make_cycle("Caminar4", WALK["frames"], WALK["duty"], WALK["stride"], WALK["lift_f"], WALK["lift_h"], WALK["phases"], walk_body)
run = make_cycle("Correr4", RUN["frames"], RUN["duty"], RUN["stride"], RUN["lift_f"], RUN["lift_h"], RUN["phases"], run_body)
make_jump()
walk2 = make_biped("Caminar2", 32, 0.62, 0.30, 0.07, BASE2,
                   lambda ph, b: biped_body(ph, b), arm_swing=0.5)
run2 = make_biped("Correr2", 16, 0.38, 0.50, 0.15, BASE2_RUN,
                  lambda ph, b: biped_body(ph, b, bob=0.035, sway=0.015, roll=3, yaw=9), arm_swing=0.7)

cam = setup_render()
if os.environ.get("BIG"):
    contact_sheet(walk, [1, 17], os.path.join(RDIR, "big_walk.png"), cam)
    contact_sheet(walk2, [1, 9, 17], os.path.join(RDIR, "big_walk2.png"), cam)
    raise SystemExit
contact_sheet(walk2, [1, 5, 9, 13, 17, 21, 25, 29], os.path.join(RDIR, "sheet_walk2.png"), cam)
contact_sheet(run2, [1, 3, 5, 7, 9, 11, 13, 15], os.path.join(RDIR, "sheet_run2.png"), cam)
contact_sheet(walk, [1, 5, 9, 13, 17, 21, 25, 29], os.path.join(RDIR, "sheet_walk.png"), cam)
contact_sheet(run, [1, 3, 5, 7, 9, 11, 13], os.path.join(RDIR, "sheet_run.png"), cam)
contact_sheet(bpy.data.actions["Salto"], [1, 9, 13, 17, 20, 24, 27, 31, 40], os.path.join(RDIR, "sheet_jump.png"), cam)
contact_sheet(bpy.data.actions["Quieto4"], [1, 13, 25, 37], os.path.join(RDIR, "sheet_idle.png"), cam)

bpy.data.objects.remove(cam)
if not PREVIEW_ONLY:
    rig.animation_data.action = walk
    scene.frame_start, scene.frame_end = 1, WALK["frames"] + 1
    scene.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=OUT)
    print("SAVED", OUT)
print("ACTIONS", [(a.name, tuple(a.frame_range)) for a in bpy.data.actions])
