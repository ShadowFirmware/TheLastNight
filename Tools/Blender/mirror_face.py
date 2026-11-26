"""The face that appears in the mirrors: the creature's own head, jaw hanging open, lit from below.

Usage: blender -b AnimacionMonstruo_anim.blend --python mirror_face.py -- <unity_project>
Writes Assets/Resources/Imagenes/espejo_cara.png (512 px, transparent background).
"""
import bpy, sys, os, math
from mathutils import Vector, Quaternion

PROJECT = sys.argv[sys.argv.index("--") + 1]
out = os.path.join(PROJECT, "Assets", "Resources", "Imagenes", "espejo_cara.png")
scene = bpy.context.scene
rig = bpy.data.objects["Rig"]
rig.animation_data.action = bpy.data.actions["Caminar2"]   # upright
scene.frame_set(1)
pb = rig.pose.bones
pb["Jaw"].rotation_quaternion = pb["Jaw"].rotation_quaternion @ Quaternion((1, 0, 0), math.radians(38))
pb["Head"].rotation_quaternion = pb["Head"].rotation_quaternion @ Quaternion((1, 0, 0), math.radians(-25)) @ Quaternion((0, 1, 0), math.radians(12))
rig.animation_data.action = None
bpy.context.view_layer.update()

head = rig.matrix_world @ pb["Head"].head
face = rig.matrix_world @ ((pb["Head"].tail + pb["Jaw"].tail) / 2)
fwd = (face - head).normalized()
fwd.z = 0
fwd.normalize()

engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else "BLENDER_EEVEE_NEXT"
scene.render.resolution_x = scene.render.resolution_y = 512
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "AgX - High Contrast" if False else "None"
if scene.world is None:
    scene.world = bpy.data.worlds.new("w")
scene.world.use_nodes = True
bg = scene.world.node_tree.nodes.get("Background")
if bg:
    bg.inputs["Strength"].default_value = 0.0

cam = bpy.data.objects.new("Cara", bpy.data.cameras.new("Cara"))
scene.collection.objects.link(cam)
scene.camera = cam
target = face + Vector((0, 0, 0.02))
cam.location = target + fwd * 0.42 + Vector((0, 0, -0.03))
cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.data.lens = 55
cam.data.clip_start = 0.01

def light(name, loc, energy, color, size=0.2):
    l = bpy.data.objects.new(name, bpy.data.lights.new(name, "AREA"))
    l.data.energy = energy; l.data.color = color; l.data.size = size
    l.location = loc
    l.rotation_euler = (target - l.location).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(l)
light("Abajo", target + fwd * 0.35 + Vector((0, 0, -0.35)), 18, (1.0, 0.85, 0.7))     # from below: a torch held low
light("Borde", target - fwd * 0.3 + Vector((0.25, 0, 0.25)), 10, (0.5, 0.7, 1.0))     # cold rim from behind
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print("CARA", out)
