"""The creature's kill: adds (or rebuilds) the action "Matar" on the monster rig and saves the .blend.

Usage: blender -b AnimacionMonstruo_anim.blend --python monster_kill_anim.py [-- --preview <dir>]
Model units (Unity scales the model by 2.5): the creature stands at the origin facing -Y; the player's eye is
at PLAYER_EYE (2 m in front, 1.6 m high) and rises with the claw that holds them. Timeline at 24 fps, used by
MonsterAI.Kill / KillCamera:
  1-12   rears up, right arm drawn back                       13  the hand goes through the player's chest
  14-24  lifts the player on its arm; the head comes round to look at them
  24-58  face to face: the head creeps closer, ALWAYS aimed at the player's eyes, the jaws opening wider and
         wider (teeth, throat), small tilts and a tremble
  58-66  it draws its head back to strike, jaws at their widest
  72     bite (the jaws close over the player's head)          73-106 tearing and chewing
From frame 24 on the head is placed with face(): the snout tip at a given distance from the eye and the head
bone aimed at it, so the face is seen from the front whatever the body is doing.
With --preview it also renders a few frames from the player's eye and from the side.
"""
import bpy, sys, math, os
from mathutils import Vector, Quaternion, Matrix

PLAYER_EYE = Vector((0.0, -0.8, 0.64))
FPS = 24
IMPALE_FRAME, BITE_FRAME, END_FRAME = 13, 72, 106
HAND_BASE = 0.47        # hand height when the camera starts riding on it (KillCamera.liftBase)

rig = bpy.data.objects["Rig"]
scene = bpy.context.scene
scene.render.fps = FPS
pbs = rig.pose.bones

# base: the upright stance from the two-legged walk (feet planted, frame 1)
rig.animation_data.action = bpy.data.actions["Caminar2"]
scene.frame_set(1)
BASE = {pb.name: (pb.location.copy(), pb.rotation_quaternion.copy(), pb.scale.copy()) for pb in pbs}
BASE_HAND = pbs["IK_Hand.R"].matrix.copy()
HEAD_LEN = rig.data.bones["Head"].length

old = bpy.data.actions.get("Matar")
if old:
    bpy.data.actions.remove(old)
act = bpy.data.actions.new("Matar")
act.use_fake_user = True
rig.animation_data.action = act


def bend(name, deg, axis=(1, 0, 0)):
    """Extra rotation in the bone's own space (+X bends the spine and neck forward, opens the jaw)."""
    pb = pbs[name]
    pb.rotation_quaternion = BASE[name][1] @ Quaternion(axis, math.radians(deg))


def hand_at(target, aim=(0, -1, -0.12)):
    """Right hand (IK target) at a point in armature space, fingers pointing along aim."""
    rot = Vector(aim).normalized().to_track_quat('Y', 'Z').to_matrix().to_4x4()
    pbs["IK_Hand.R"].matrix = Matrix.Translation(target) @ rot


def eye_for(hand_z):
    """Where the player's eye is: carried up by the claw once it is through the chest."""
    return PLAYER_EYE + Vector((0, 0, max(0.0, hand_z - HAND_BASE)))


# The face is on the underside of the skull: its "front" is the head bone's axis tilted towards the jaw by
# FACE_TILT degrees. FACE_CENTRE (between the snout and the chin) is what is held in front of the eye.
FACE_TILT = float(os.environ.get("FACE_TILT", "70"))
_rest = rig.data.bones["Head"].matrix_local.inverted()
_jaw_tip = _rest @ rig.data.bones["Jaw"].tail_local
_down = (_jaw_tip - Vector((0, _jaw_tip.y, 0))).normalized()          # perpendicular to the bone, towards the chin
FACE_LOCAL = (Vector((0, 1, 0)) * math.cos(math.radians(FACE_TILT)) + _down * math.sin(math.radians(FACE_TILT))).normalized()
FACE_CENTRE = (Vector((0, HEAD_LEN, 0)) + _jaw_tip) / 2


def face(eye, dist, up=0.0, side=0.0, aim_up=0.0, roll=0.0):
    """Hold the face in front of the eye: its centre <dist> away (along a direction from the eye towards the
    creature, tilted by up/side), the face (FACE_LOCAL) looking straight at the eye. The whole upper body moves
    (hips); the planted feet and the claw holding the player stay."""
    bpy.context.view_layer.update()
    target = eye + Vector((0, 0, aim_up))
    centre = eye + Vector((side, 1.0, up)).normalized() * dist
    m = pbs["Head"].matrix.copy()
    cur = (m.to_3x3() @ FACE_LOCAL).normalized()
    want = target - centre
    # at the bite the face is ON the eye: keep looking back along the way it came, never a null direction
    want = want.normalized() if want.length > 0.05 else -Vector((side, 1.0, up)).normalized()
    rot = cur.rotation_difference(want) @ m.to_quaternion()
    rot = Quaternion(want, math.radians(roll)) @ rot
    pivot = centre - rot.to_matrix() @ FACE_CENTRE
    pbs["Hips"].matrix = Matrix.Translation(pivot - m.to_translation()) @ pbs["Hips"].matrix
    bpy.context.view_layer.update()
    pbs["Head"].matrix = Matrix.Translation(pbs["Head"].matrix.to_translation()) @ rot.to_matrix().to_4x4()
    bpy.context.view_layer.update()


def key(frame, hand=None, aim=(0, -1, -0.12), spine=0, chest=0, upper=0, neck=0, head=0, roll=0, jaw=0, hips=0,
        lunge=0.0, rise=0.0, look=None):
    """lunge: the body thrown forward (towards the player, -Y) by moving the hips; the feet stay planted.
    look: (dist, up, side, roll) places the face in front of the player's eye with face()."""
    for pb in pbs:
        loc, rot, scl = BASE[pb.name]
        pb.location, pb.rotation_quaternion, pb.scale = loc.copy(), rot.copy(), scl.copy()
    bend("Hips", hips); bend("Spine", spine); bend("Chest", chest); bend("UpperChest", upper)
    bend("Neck", neck)
    pbs["Head"].rotation_quaternion = BASE["Head"][1] @ Quaternion((1, 0, 0), math.radians(head)) \
        @ Quaternion((0, 1, 0), math.radians(roll))
    bend("Jaw", jaw)
    bpy.context.view_layer.update()
    if lunge or rise:
        pbs["Hips"].matrix = Matrix.Translation((0, -lunge, rise)) @ pbs["Hips"].matrix
        bpy.context.view_layer.update()
    if hand is not None:
        hand_at(Vector(hand), aim)
    else:
        pbs["IK_Hand.R"].matrix = BASE_HAND
    if look is not None:
        dist, up, side, lroll = look
        face(eye_for(hand[2] if hand is not None else 0.0), dist, up, side, roll=lroll)
    for pb in pbs:
        pb.keyframe_insert("location", frame=frame)
        pb.keyframe_insert("rotation_quaternion", frame=frame)


# the hand goes in at the player's chest (0.17 below the eye) and comes out behind them
CHEST_Y = PLAYER_EYE.y
THROUGH = (-0.02, CHEST_Y - 0.16, 0.47)
HELD = lambda z: (-0.02, CHEST_Y - 0.14, z)
UP = (0, -1, 0.05)
B = dict(spine=3, chest=4, upper=5)
key(1)
key(7,  hand=(-0.26, -0.10, 0.80), aim=(0, -0.3, 1), upper=-12, neck=-14, head=-6, roll=-10, jaw=8, lunge=-0.04)   # rears, arm cocked
key(11, hand=(-0.25, -0.12, 0.82), aim=(0, -0.3, 1), upper=-15, neck=-16, head=-8, roll=-12, jaw=14, lunge=-0.06)
key(IMPALE_FRAME, hand=THROUGH, spine=4, chest=5, upper=6, jaw=22, lunge=0.22)                            # through the chest
key(16, hand=HELD(0.47), spine=3, chest=4, upper=5, jaw=18, lunge=0.17)
# face to face (dist, up, side, roll): it looks at what it caught, closer and closer, the jaws opening
key(24, hand=HELD(0.51), aim=UP, jaw=12, look=(0.38, 0.10, 0.04, 16), **B)    # head tilted, curious
key(32, hand=HELD(0.54), aim=UP, jaw=22, look=(0.31, 0.07, -0.02, -9), **B)
key(40, hand=HELD(0.56), aim=UP, jaw=30, look=(0.23, 0.05, 0.02, 6), **B)    # snarling
key(48, hand=HELD(0.57), aim=UP, jaw=40, look=(0.19, 0.04, -0.01, -4), **B)
key(54, hand=HELD(0.57), aim=UP, jaw=48, look=(0.165, 0.03, 0.01, 3), **B)
key(58, hand=HELD(0.57), aim=UP, jaw=54, look=(0.15, 0.03, 0.0, -2), **B)    # teeth, throat
key(66, hand=HELD(0.57), aim=UP, jaw=60, look=(0.29, 0.06, 0.0, 0), **B)      # draws back to strike
key(BITE_FRAME, hand=HELD(0.56), aim=UP, jaw=3, look=(0.0, 0.02, 0.0, 0), **B)   # bite
for i, f in enumerate(range(76, END_FRAME + 1, 5)):          # tearing: head shakes, jaw chews
    s = 1 if i % 2 == 0 else -1
    key(f, hand=HELD(0.55 - 0.004 * i), aim=UP, jaw=12 if i % 2 else 0, look=(0.0, 0.02, 0.02 * s, 14 * s), **B)

# small tremble while it stares (frames between the face keys): the head shivers on top of the keys
fcurves = act.layers[0].strips[0].channelbags[0].fcurves if hasattr(act, "layers") and act.layers else act.fcurves
for fc in fcurves:
    if fc.data_path == 'pose.bones["Head"].rotation_quaternion' and fc.array_index in (1, 3):
        mod = fc.modifiers.new('NOISE')
        mod.scale, mod.strength, mod.phase = 2.0, 0.035, 7 * fc.array_index
        mod.use_restricted_range, mod.frame_start, mod.frame_end = True, 24, 66
        mod.blend_in, mod.blend_out = 4, 4

# snappy strike and bite: the impale and bite keys arrive linearly
for fc in fcurves:
    for kp in fc.keyframe_points:
        if int(kp.co.x) in (IMPALE_FRAME, BITE_FRAME):
            kp.interpolation = 'LINEAR'
act.frame_range = (1, END_FRAME)


def report(frame):
    scene.frame_set(frame)
    hz = pbs["Hand.R"].head.z
    eye = eye_for(hz) if frame > IMPALE_FRAME else PLAYER_EYE
    w = lambda n, tail=False: rig.matrix_world @ (pbs[n].tail if tail else pbs[n].head)
    m = pbs["Head"].matrix
    snout = m @ FACE_CENTRE
    fwd = (m.to_3x3() @ FACE_LOCAL).normalized()
    print(f"KILL f{frame}: face->eye {(snout - eye).length:.3f}  facing {fwd.dot((eye - snout).normalized()):.2f}  "
          f"hand {tuple(round(v, 2) for v in w('Hand.R'))}  hips {tuple(round(v, 2) for v in w('Hips'))}")
for f in (1, 11, IMPALE_FRAME, 24, 40, 58, 66, BITE_FRAME, 90):
    report(f)

# "Cara": a bone at the centre of the face, pointing where the face looks, for the kill camera in Unity
# (MonsterAI.Face). Deform is on so the FBX keeps it, but no vertex group uses it.
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
eb = rig.data.edit_bones
cara = eb.get("Cara") or eb.new("Cara")
head_rest = rig.data.bones["Head"].matrix_local
cara.head = head_rest @ FACE_CENTRE
cara.tail = cara.head + (head_rest.to_3x3() @ FACE_LOCAL) * 0.05
cara.parent = eb["Head"]
cara.use_deform = True
bpy.ops.object.mode_set(mode='OBJECT')

rig.animation_data.action = bpy.data.actions["Quieto4"]
bpy.ops.wm.save_mainfile()
print("SAVED Matar", act.frame_range[:])

# ---------------------------------------------------------------- previews
if "--preview" in sys.argv:
    out = sys.argv[sys.argv.index("--preview") + 1]
    os.makedirs(out, exist_ok=True)
    rig.animation_data.action = act
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x, scene.render.resolution_y = 480, 270
    cam = bpy.data.objects.new("KillCam", bpy.data.cameras.new("KillCam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.clip_start = 0.02
    cam.data.sensor_fit = 'VERTICAL'
    cam.data.angle = math.radians(60)
    for f in (7, IMPALE_FRAME, 24, 40, 54, 58, 66, BITE_FRAME - 3):
        scene.frame_set(f)
        eye = eye_for(pbs["Hand.R"].head.z) if f > IMPALE_FRAME else PLAYER_EYE
        jaw = rig.matrix_world @ pbs["Jaw"].head
        mouth = jaw + (jaw - (rig.matrix_world @ pbs["Head"].head)) * 0.9    # MonsterAI.Mouth
        for name, loc, look in (("pov", eye, mouth), ("lado", Vector((1.2, -0.55, 0.7)), Vector((0, -0.55, 0.62)))):
            cam.location = loc
            cam.rotation_euler = (look - loc).to_track_quat('-Z', 'Y').to_euler()
            scene.render.filepath = os.path.join(out, f"kill_{name}_{f:02d}.png")
            bpy.ops.render.render(write_still=True)
