"""Export Blender sources into the Unity project.

blender -b AnimacionMonstruo_anim.blend --python export_unity.py -- monster <unity_project>
blender -b casa_abandonada.blend       --python export_unity.py -- casa    <unity_project>
blender -b mansion.blend               --python export_unity.py -- mansion <unity_project>

Buildings: copies the image maps into Assets/Models/Casa/Texturas (shared), packs URP metallic/smoothness
maps, turns point lights into "LuzPos_*" empties and writes <name>_materiales.json for SceneBuilder.
"""
import bpy, sys, os, json, shutil
import numpy as np
from mathutils import Vector

MODE, PROJECT = sys.argv[sys.argv.index("--") + 1:][:2]
FBX_COMMON = dict(
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True,
    mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False,
)
SHARED_TEX = os.path.join(PROJECT, "Assets", "Models", "Casa", "Texturas")

def pixels(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = 'Non-Color'
    a = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
    size = tuple(img.size)
    bpy.data.images.remove(img)
    return a, size

def write_metallic_smoothness(metal_path, rough_path, out_path):
    """URP packing: R = metallic, A = smoothness (1 - roughness)."""
    rough, size = pixels(rough_path)
    out = np.zeros_like(rough)
    if metal_path:
        metal, msize = pixels(metal_path)
        if msize == size:
            out[..., 0] = metal[..., 0]
    out[..., 3] = 1.0 - rough[..., 0]
    img = bpy.data.images.new(os.path.basename(out_path), size[0], size[1], alpha=True)
    img.colorspace_settings.name = 'Non-Color'
    img.pixels = out.ravel()
    img.filepath_raw = out_path; img.file_format = 'PNG'; img.save()
    bpy.data.images.remove(img)

def select_only(objs):
    for o in bpy.data.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]

def material_info(m, tex_dest):
    bsdf = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    info = {"color": None, "normal": None, "ms": None, "baseColor": [1, 1, 1, 1], "smoothness": 0.5, "emission": None}
    if bsdf is None:   # procedural screen in the old house: dim emissive panel
        info.update(baseColor=[0.02, 0.05, 0.04, 1], emission=[0.1, 0.45, 0.3], smoothness=0.9)
        return info
    def linked_image(sock):
        if not sock.is_linked:
            return None
        n = sock.links[0].from_node
        if n.type == 'NORMAL_MAP':
            return linked_image(n.inputs["Color"])
        return bpy.path.abspath(n.image.filepath) if n.type == 'TEX_IMAGE' else None
    col = linked_image(bsdf.inputs["Base Color"])
    nrm = linked_image(bsdf.inputs["Normal"])
    rgh = linked_image(bsdf.inputs["Roughness"])
    met = linked_image(bsdf.inputs["Metallic"])
    if col:
        shutil.copy2(col, tex_dest); info["color"] = os.path.basename(col)
    else:
        c = bsdf.inputs["Base Color"].default_value
        info["baseColor"] = [c[0], c[1], c[2], bsdf.inputs["Alpha"].default_value]
        info["smoothness"] = 1.0 - bsdf.inputs["Roughness"].default_value
    if nrm:
        shutil.copy2(nrm, tex_dest); info["normal"] = os.path.basename(nrm)
    if rgh:
        ms_name = os.path.basename(rgh).replace("_Roughness.jpg", "_MS.png")
        ms_path = os.path.join(tex_dest, ms_name)
        if not os.path.exists(ms_path):
            write_metallic_smoothness(met, rgh, ms_path)
        info["ms"] = ms_name; info["smoothness"] = 1.0
    strength = bsdf.inputs["Emission Strength"].default_value
    if strength > 0:
        e = bsdf.inputs["Emission Color"].default_value
        info["emission"] = [e[0] * strength / 3, e[1] * strength / 3, e[2] * strength / 3]
    return info

def light_markers(scene):
    lights = []
    for o in [o for o in bpy.data.objects if o.type == 'LIGHT' and o.data.type == 'POINT']:
        name = "LuzPos_" + o.name.replace("Luz_", "")
        e = bpy.data.objects.new(name, None)
        e.location = o.location.copy()
        scene.collection.objects.link(e)
        lights.append({"name": name, "color": list(o.data.color), "energy": o.data.energy})
    return lights

def export_building(dest, fbx_name, json_name, extra_markers=None):
    os.makedirs(dest, exist_ok=True)
    os.makedirs(SHARED_TEX, exist_ok=True)
    scene = bpy.context.scene
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    mats = {m.name: material_info(m, SHARED_TEX)
            for m in {s.material for o in meshes for s in o.material_slots if s.material}}
    lights = light_markers(scene)
    if extra_markers:
        extra_markers(scene)
    with open(os.path.join(dest, json_name), "w", encoding="utf-8") as f:
        json.dump({"materials": [dict(name=k, **v) for k, v in sorted(mats.items())], "lights": lights}, f, indent=1)
    exp = [o for o in bpy.data.objects if o.type in ('MESH', 'EMPTY')]
    select_only(exp)
    bpy.ops.export_scene.fbx(filepath=os.path.join(dest, fbx_name), use_selection=True,
                             object_types={'MESH', 'EMPTY'}, bake_anim=False, **FBX_COMMON)
    print("EXPORTED", fbx_name, len(exp), "objects", len(mats), "materials", len(lights), "lights")

# ---------------------------------------------------------------- monster
if MODE == "monster":
    dest = os.path.join(PROJECT, "Assets", "Models", "Monster")
    rig = bpy.data.objects["Rig"]
    body = bpy.data.objects["Object_01.001"]
    base = bpy.data.actions.get("Base")
    if base:
        bpy.data.actions.remove(base)
    rig.animation_data.action = bpy.data.actions["Quieto4"]
    # Lighter mesh for the game; decimate before the armature modifier so weights are kept
    dec = body.modifiers.new("Decimate", 'DECIMATE')
    dec.ratio = 0.25
    with bpy.context.temp_override(object=body, active_object=body):
        bpy.ops.object.modifier_move_to_index(modifier="Decimate", index=0)
        bpy.ops.object.modifier_apply(modifier="Decimate")
    tex = {k: os.path.join(dest, f"horrific-creature-3d-model-rozvyvsrzsu_Material_01_{k}.png") for k in ("Metallic", "Roughness")}
    write_metallic_smoothness(tex["Metallic"], tex["Roughness"], os.path.join(dest, "Monstruo_MetallicSmoothness.png"))
    select_only([rig, body])
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(dest, "Monstruo.fbx"), use_selection=True,
        object_types={'ARMATURE', 'MESH'}, use_armature_deform_only=True, add_leaf_bones=False,
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, **FBX_COMMON)
    print("EXPORTED monster", [a.name for a in bpy.data.actions])

# ---------------------------------------------------------------- original house
if MODE == "casa":
    def casa_markers(scene):
        deps = bpy.context.evaluated_depsgraph_get()
        def marker(name, loc):
            e = bpy.data.objects.new(name, None); e.location = loc; scene.collection.objects.link(e)
        hall = bpy.data.objects["Luz_Pasillo_PB"].location
        hit, loc, *_ = scene.ray_cast(deps, Vector((hall.x, hall.y, hall.z - 0.3)), Vector((0, 0, -1)), distance=10)
        marker("Spawn_Monstruo", Vector((hall.x, hall.y, (loc.z if hit else hall.z - 2.7) + 0.02)))
        floor = bpy.data.objects["PB_Piso"]
        center = sum((floor.matrix_world @ Vector(c) for c in floor.bound_box), Vector()) / 8
        path = bpy.data.objects["Camino"]
        far = max((path.matrix_world @ v.co for v in path.data.vertices), key=lambda p: (p.xy - center.xy).length)
        marker("Spawn_Jugador", Vector((far.x, far.y, far.z + 0.05)))
        marker("Centro_Casa", center)
    export_building(os.path.join(PROJECT, "Assets", "Models", "Casa"), "Casa.fbx", "casa_materiales.json", casa_markers)

# ---------------------------------------------------------------- mansion (markers already in the file)
if MODE == "mansion":
    export_building(os.path.join(PROJECT, "Assets", "Models", "Mansion"), "Mansion.fbx", "mansion_materiales.json")
