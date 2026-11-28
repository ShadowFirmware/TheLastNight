"""Lettering for the store art (cover and banner): the title rendered with the game's real fonts, bevelled and
worn, on a transparent background, so Unity (CoverArt.Compose) can lay it over the picture with a glow.

blender -b --factory-startup --python cover_title.py -- <out.png> <width> <height> <lines.json>

lines.json: [{"text": "THE LAST NIGHT", "font": "Creepster-Regular", "width": 0.86, "y": 0.86,
              "color": [0.88, 0.84, 0.78], "spacing": 1.0}, ...]
  width: fraction of the image the line spans; y: its centre (0 bottom .. 1 top).
"""
import bpy, sys, os, json

args = sys.argv[sys.argv.index("--") + 1:]
OUT, W, H, LINES = args[0], int(args[1]), int(args[2]), json.load(open(args[3], encoding="utf8"))
FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Fuentes")

sc = bpy.context.scene
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in engines else 'BLENDER_EEVEE_NEXT'
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.film_transparent = True
sc.render.image_settings.color_mode = 'RGBA'
sc.view_settings.view_transform = 'Standard'
if sc.world is None:
    sc.world = bpy.data.worlds.new("w")
sc.world.color = (0.02, 0.02, 0.02)

U = 100.0   # pixels per Blender unit
cam_data = bpy.data.cameras.new("cam")
cam_data.type = 'ORTHO'
cam_data.ortho_scale = max(W, H) / U
cam = bpy.data.objects.new("cam", cam_data)
cam.location = (0, 0, 10)
sc.collection.objects.link(cam)
sc.camera = cam

key = bpy.data.lights.new("key", 'SUN'); key.energy = 3.2; key.angle = 0.3
ko = bpy.data.objects.new("key", key); ko.rotation_euler = (0.55, -0.45, 0.2); sc.collection.objects.link(ko)
fill = bpy.data.lights.new("fill", 'SUN'); fill.energy = 0.8
fo = bpy.data.objects.new("fill", fill); fo.rotation_euler = (-0.5, 0.4, 0); sc.collection.objects.link(fo)

def worn(color, name):
    """The letter's surface: its colour, mottled and scratched, a little self-lit so it reads at night."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    noise = nt.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 9.0; noise.inputs["Detail"].default_value = 12.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.35; ramp.color_ramp.elements[0].color = (*[c * 0.55 for c in color], 1)
    ramp.color_ramp.elements[1].position = 0.7; ramp.color_ramp.elements[1].color = (*color, 1)
    nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 0.35
    bsdf.inputs["Roughness"].default_value = 0.55
    return m

for i, line in enumerate(LINES):
    font = bpy.data.fonts.load(os.path.join(FONTS, line["font"] + ".ttf"))
    cu = bpy.data.curves.new(f"t{i}", 'FONT')
    cu.body = line["text"]
    cu.font = font
    cu.align_x = 'CENTER'
    cu.align_y = 'CENTER'
    cu.space_character = line.get("spacing", 1.0)
    cu.size = 1.0
    cu.extrude = 0.04
    cu.bevel_depth = line.get("bevel", 0.012)   # 0 for the typewriter font: its rough outline spikes when bevelled
    cu.bevel_resolution = 3
    ob = bpy.data.objects.new(f"t{i}", cu)
    sc.collection.objects.link(ob)
    ob.data.materials.append(worn(tuple(line["color"]), f"m{i}"))
    bpy.context.view_layer.update()
    target = line["width"] * W / U
    s = target / max(1e-6, ob.dimensions.x)
    ob.scale = (s, s, s)
    ob.location = (0, (line["y"] - 0.5) * H / U, 0)

sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("[Titulo] ->", OUT)
