"""Inventory icons for the sanity resources, rendered from their real models in the mansion.

Usage: blender -b <mansion.blend> --python inventory_icons.py -- <unity_project>
Writes Assets/Resources/Iconos/{medicamento,foto,vela}.png (256 px, transparent background):
the first Recurso__Medicamento / Recurso__Fotografia / Recurso__Vela object, alone, under a warm light.
"""
import bpy, sys, os, math
from mathutils import Vector

PROJECT = sys.argv[sys.argv.index("--") + 1]
OUT = os.path.join(PROJECT, "Assets", "Resources", "Iconos")
os.makedirs(OUT, exist_ok=True)
ICONS = {"Medicamento": "medicamento", "Fotografia": "foto", "Vela": "vela"}

scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in
    bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
scene.render.resolution_x = scene.render.resolution_y = 256
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"
if scene.world is None:
    scene.world = bpy.data.worlds.new("w")
scene.world.use_nodes = True
bg = scene.world.node_tree.nodes.get("Background")
if bg:
    bg.inputs["Color"].default_value = (0.05, 0.05, 0.06, 1)
    bg.inputs["Strength"].default_value = 0.6

def tree(ob):
    yield ob
    for c in ob.children:
        yield from tree(c)

def world_bounds(obs):
    pts = [ob.matrix_world @ Vector(c) for ob in obs if ob.type == "MESH" for c in ob.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi

cam = bpy.data.objects.new("IconCam", bpy.data.cameras.new("IconCam"))
cam.data.type = "ORTHO"
scene.collection.objects.link(cam)
scene.camera = cam
key = bpy.data.objects.new("IconKey", bpy.data.lights.new("IconKey", "AREA"))
key.data.energy = 60
key.data.size = 1.5
key.data.color = (1.0, 0.88, 0.7)
scene.collection.objects.link(key)
fill = bpy.data.objects.new("IconFill", bpy.data.lights.new("IconFill", "AREA"))
fill.data.energy = 18
fill.data.size = 2
fill.data.color = (0.7, 0.8, 1.0)
scene.collection.objects.link(fill)
helpers = {cam, key, fill}

for kind, file in ICONS.items():
    root = next((o for o in bpy.data.objects if o.name.startswith(f"Recurso__{kind}")), None)
    if root is None:
        print("ICON missing", kind)
        continue
    keep = set(tree(root)) | helpers
    for ob in bpy.data.objects:
        ob.hide_render = ob not in keep
    lo, hi = world_bounds(keep - helpers)
    centre, size = (lo + hi) / 2, hi - lo
    span = max(size.x, size.y, size.z)
    # three-quarter view from above, like looking down at it in your hand
    direction = Vector((0.75, -1.0, 0.95)).normalized()
    cam.location = centre + direction * (span * 4 + 1)
    cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    cam.data.ortho_scale = span * 1.35
    cam.data.clip_end = span * 10 + 10
    key.location = centre + Vector((-1.0, -1.2, 1.6)) * (span + 0.5)
    key.rotation_euler = (centre - key.location).to_track_quat("-Z", "Y").to_euler()
    fill.location = centre + Vector((1.4, 0.6, 0.4)) * (span + 0.5)
    fill.rotation_euler = (centre - fill.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(OUT, file + ".png")
    bpy.ops.render.render(write_still=True)
    print("ICON", kind, root.name, "->", scene.render.filepath)
