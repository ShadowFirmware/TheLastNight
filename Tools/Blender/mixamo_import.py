"""Prepares the Mixamo protagonist for Unity (the co-op mode's player body).

Mixamo downloads each animation with the whole character inside (about 54 MB each). This keeps the character
once (Protagonista.fbx) and turns every animation into a skeleton-only FBX (a few hundred KB), renamed:

    Ch31_nonPBR.fbx                      -> Protagonista.fbx      (the character, T-pose, textures embedded)
    Ch31_nonPBR@Idle.fbx                 -> Quieto.fbx
    Ch31_nonPBR@Walking.fbx              -> Caminar.fbx
    Ch31_nonPBR@Running.fbx              -> Correr.fbx
    Ch31_nonPBR@Male Crouch Pose.fbx     -> AgachadoQuieto.fbx
    Ch31_nonPBR@Crouched Walking.fbx     -> AgachadoCaminar.fbx
    Ch31_nonPBR@Jump.fbx                 -> Salto.fbx
    Ch31_nonPBR@BeingGrabbed.fbx         -> Atrapado.fbx

Usage:
  blender -b --factory-startup --python mixamo_import.py -- <folder with the Mixamo downloads> <Assets/Models/Protagonista>
Unity then imports them as Humanoid (Editor/ProtagonistImport) and Editor/MultiplayerBuilder puts the character on
the co-op avatar.
"""
import bpy, sys, os, shutil

SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(OUT, exist_ok=True)

NAMES = {
    "Idle": "Quieto",
    "Walking": "Caminar",
    "Running": "Correr",
    "Male Crouch Pose": "AgachadoQuieto",
    "Crouched Walking": "AgachadoCaminar",
    "Jump": "Salto",
    "BeingGrabbed": "Atrapado",
}

base = next((f for f in os.listdir(SRC) if f.lower().endswith(".fbx") and "@" not in f), None)
if base:
    shutil.copyfile(os.path.join(SRC, base), os.path.join(OUT, "Protagonista.fbx"))
    print(f"MIXAMO personaje {base} -> Protagonista.fbx")

for f in sorted(os.listdir(SRC)):
    if "@" not in f or not f.lower().endswith(".fbx"):
        continue
    key = f.split("@", 1)[1][:-4]
    name = NAMES.get(key)
    if name is None:
        print(f"MIXAMO ? {f}: animación sin nombre asignado, se omite")
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, f), automatic_bone_orientation=False)
    for o in list(bpy.data.objects):          # the skeleton only: no meshes, no textures
        if o.type != 'ARMATURE':
            bpy.data.objects.remove(o, do_unlink=True)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    arm.animation_data.action.name = name
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    out = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'},
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=False,
                             bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0,
                             bake_anim_force_startend_keying=True)
    print(f"MIXAMO {f} -> {name}.fbx ({os.path.getsize(out) // 1024} KB)")
