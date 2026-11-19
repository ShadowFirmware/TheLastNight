"""Preview images for the story items, rendered in Blender.

Usage: blender -b --factory-startup --python story_images.py -- <unity_project>
Writes Assets/Resources/Imagenes/<id>.png: the family photo, Lucía's drawing, the VHS tape, Elena's letter,
the locket, the diary, the seven documents and the carried photo of Lucía (foto_lucia).
Paper texts come from Assets/Resources/Historia.json so the images always match the story.
"""
import bpy, sys, os, json, math, random
import numpy as np
from mathutils import Vector, Euler
from bpy_extras.object_utils import world_to_camera_view

PROJECT = sys.argv[sys.argv.index("--") + 1]
OUT = os.path.join(PROJECT, "Assets", "Resources", "Imagenes")
os.makedirs(OUT, exist_ok=True)
with open(os.path.join(PROJECT, "Assets", "Resources", "Historia.json"), encoding="utf-8") as f:
    STORY = {e["id"]: e for e in json.load(f)["entradas"]}
FONTS = r"C:\Windows\Fonts"
random.seed(4)
scene = bpy.context.scene

# ---------------------------------------------------------------- scene helpers
def clear():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob)
    for coll in (bpy.data.meshes, bpy.data.curves, bpy.data.materials, bpy.data.cameras, bpy.data.lights):
        for item in list(coll):
            coll.remove(item)

_fonts = {}
def font(name):
    if name not in _fonts:
        _fonts[name] = bpy.data.fonts.load(os.path.join(FONTS, name))
    return _fonts[name]

def mat(color, metallic=0.0, rough=0.6, emission=None):
    m = bpy.data.materials.new("m")
    m.diffuse_color = (*color, 1)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emission:
        b.inputs["Emission Color"].default_value = (*emission, 1)
        b.inputs["Emission Strength"].default_value = 1.0
    return m

def link(ob, material=None):
    scene.collection.objects.link(ob)
    if material is not None and ob.data is not None:
        ob.data.materials.append(material)
    return ob

def rect(x0, y0, x1, y1, color, z=0.0, m=None):
    me = bpy.data.meshes.new("r")
    me.from_pydata([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], [], [(0, 1, 2, 3)])
    return link(bpy.data.objects.new("r", me), m or mat(color))

def text(body, x, y, size, fontname, color, width=None, align='LEFT', rot=0.0, z=0.002, extrude=0.0, m=None):
    cu = bpy.data.curves.new("t", 'FONT')
    cu.body = body
    cu.font = font(fontname)
    cu.size = size
    cu.align_x = align
    cu.extrude = extrude
    if width:
        cu.text_boxes[0].width = width
    ob = bpy.data.objects.new("t", cu)
    ob.location = (x, y, z)
    ob.rotation_euler.z = math.radians(rot)
    return link(ob, m or mat(color))

def stroke(points, color, width=0.008, z=0.003, jitter=0.0):
    cu = bpy.data.curves.new("s", 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = width
    cu.bevel_resolution = 1
    sp = cu.splines.new('POLY')
    sp.points.add(len(points) - 1)
    for i, (x, y) in enumerate(points):
        sp.points[i].co = (x + random.uniform(-jitter, jitter), y + random.uniform(-jitter, jitter), z, 1)
    return link(bpy.data.objects.new("s", cu), mat(color))

def circle_pts(cx, cy, r, n=24, rx=None):
    rx = rx or r
    return [(cx + rx * math.cos(2 * math.pi * k / n), cy + r * math.sin(2 * math.pi * k / n)) for k in range(n + 1)]

def ortho_camera(w, h):
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = max(w, h)
    cam.location = (w / 2, h / 2, 5)
    link(cam)
    scene.camera = cam
    scale = 1024 / max(w, h)
    scene.render.resolution_x, scene.render.resolution_y = int(w * scale), int(h * scale)
    return cam

def render_flat(path):
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'FLAT'
    scene.display.shading.color_type = 'MATERIAL'
    scene.display.shading.show_object_outline = False
    scene.display_settings.display_device = 'sRGB'
    scene.view_settings.view_transform = 'Standard'
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)

def render_eevee(path, res=(1024, 768), exposure=-1.6):
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.taa_render_samples = 48
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.view_settings.exposure = exposure
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)

def world(color, strength=1.0):
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    bg = nt.nodes.new("ShaderNodeBackground"); out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(bg.outputs[0], out.inputs[0])
    bg.inputs[0].default_value = (*color, 1); bg.inputs[1].default_value = strength
    scene.world = w

# ---------------------------------------------------------------- image post-processing
def load(path):
    img = bpy.data.images.load(path)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
    bpy.data.images.remove(img)
    return a

def save(a, path):
    h, w = a.shape[:2]
    img = bpy.data.images.new("o", w, h, alpha=True)
    img.pixels = np.clip(a, 0, 1).ravel()
    img.filepath_raw = path; img.file_format = 'PNG'; img.save()
    bpy.data.images.remove(img)

def age(a, amount=1.0, stains=2, folds=1):
    h, w = a.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    rng = np.random.default_rng(int(amount * 1000) + stains)
    a[..., :3] *= np.array([1.0, 0.97, 0.88]) ** amount
    edge = np.minimum.reduce([xx, yy, w - xx, h - yy]) / (0.08 * max(w, h))
    a[..., :3] *= (0.78 + 0.22 * np.clip(edge, 0, 1))[..., None] ** amount
    for _ in range(stains):
        cx, cy, r = rng.uniform(0.1, 0.9) * w, rng.uniform(0.1, 0.9) * h, rng.uniform(0.04, 0.12) * w
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
        ring = np.exp(-((d - r) / (0.08 * r)) ** 2) * 0.25 + (d < r) * 0.06
        a[..., :3] *= (1 - ring[..., None] * np.array([0.35, 0.55, 0.8]))
    for _ in range(folds):
        if rng.random() < 0.5:
            x = rng.uniform(0.35, 0.65) * w
            a[..., :3] *= (1 - 0.12 * np.exp(-((xx - x) / 2.5) ** 2))[..., None]
        else:
            y = rng.uniform(0.35, 0.65) * h
            a[..., :3] *= (1 - 0.12 * np.exp(-((yy - y) / 2.5) ** 2))[..., None]
    a[..., :3] += rng.normal(0, 0.025 * amount, a[..., :3].shape)
    return a

def sepia(a, strength=1.0):
    g = a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11
    s = np.stack([g * 1.07, g * 0.87, g * 0.66], -1)
    a[..., :3] = a[..., :3] * (1 - strength) + s * strength
    return a

def scratch_out(a, cx, cy, r, rng):
    """Frantic pen scratches over a face (cx, cy in pixels, origin bottom-left)."""
    h, w = a.shape[:2]
    for _ in range(70):
        x0, y0 = cx + rng.uniform(-r, r), cy + rng.uniform(-r, r)
        ang = rng.uniform(0, math.pi)
        for t in np.linspace(-r * 0.9, r * 0.9, int(r * 2)):
            x, y = int(x0 + math.cos(ang) * t), int(y0 + math.sin(ang) * t)
            if 1 <= x < w - 1 and 1 <= y < h - 1:
                a[y - 1:y + 2, x - 1:x + 2, :3] = (0.93, 0.9, 0.84)
    return a

def border(a, px, color=(0.93, 0.91, 0.85)):
    h, w = a.shape[:2]
    out = np.ones((h + 2 * px, w + 2 * px, 4), dtype=np.float32)
    out[..., :3] = color
    out[px:px + h, px:px + w] = a
    return out

# ---------------------------------------------------------------- papers
def paper(w, h, color=(0.95, 0.93, 0.86)):
    clear()
    ortho_camera(w, h)
    rect(0, 0, w, h, color, z=0)

def finish_paper(name, amount=1.0, stains=2, folds=1):
    path = os.path.join(OUT, name + ".png")
    render_flat(path)
    save(age(load(path), amount, stains, folds), path)
    print("IMAGE", name)

def body(entry_id):
    return STORY[entry_id]["texto"]

def make_drawing():
    w, h = 1.4, 1.0
    paper(w, h, (0.97, 0.96, 0.92))
    colors = [(0.85, 0.1, 0.1), (0.1, 0.35, 0.85), (0.1, 0.6, 0.15), (0.95, 0.6, 0.05), (0.6, 0.1, 0.6)]
    x = 0.36
    for k, ch in enumerate("MI FAMILIA"):
        if ch != " ":
            text(ch, x, 0.86, 0.085, "segoeprb.ttf", colors[k % len(colors)], rot=random.uniform(-8, 8))
        x += 0.07
    stroke(circle_pts(0.12, 0.86, 0.06), (0.98, 0.78, 0.05), 0.006, jitter=0.004)
    for k in range(10):
        a = 2 * math.pi * k / 10
        stroke([(0.12 + 0.08 * math.cos(a), 0.86 + 0.08 * math.sin(a)), (0.12 + 0.12 * math.cos(a), 0.86 + 0.12 * math.sin(a))], (0.98, 0.78, 0.05), 0.005)
    stroke([(0.02, 0.12), (1.38, 0.13)], (0.2, 0.6, 0.15), 0.01, jitter=0.01)

    def person(cx, height, color, label, skirt=False):
        top = 0.13 + height
        stroke(circle_pts(cx, top - 0.05, 0.05), color, 0.006, jitter=0.003)
        stroke([(cx, top - 0.1), (cx, 0.13 + height * 0.35)], color, 0.007, jitter=0.004)
        stroke([(cx - 0.06, 0.13), (cx, 0.13 + height * 0.35), (cx + 0.06, 0.13)], color, 0.007, jitter=0.004)
        if skirt:
            stroke([(cx - 0.05, 0.13 + height * 0.3), (cx, top - 0.12), (cx + 0.05, 0.13 + height * 0.3), (cx - 0.05, 0.13 + height * 0.3)], color, 0.006, jitter=0.003)
        stroke([(cx - 0.09, top - 0.22), (cx, top - 0.14), (cx + 0.09, top - 0.22)], color, 0.006, jitter=0.004)
        text(label, cx, 0.05, 0.045, "segoepr.ttf", color, align='CENTER')
    person(0.2, 0.55, (0.1, 0.35, 0.85), "papá")
    person(0.42, 0.48, (0.85, 0.1, 0.4), "mamá", skirt=True)
    person(0.62, 0.38, (0.1, 0.6, 0.15), "Tomi")
    person(0.8, 0.3, (0.95, 0.6, 0.05), "Lucía", skirt=True)
    for xa, xb, y in ((0.29, 0.33, 0.43), (0.51, 0.53, 0.35), (0.71, 0.71, 0.28)):
        stroke([(xa, y), (xb, y + 0.01)], (0.3, 0.3, 0.3), 0.004)
    # added later, in black, pressing hard: the fifth figure
    k = (0.02, 0.02, 0.02)
    cx = 1.17
    stroke(circle_pts(cx, 0.86, 0.04, rx=0.03), k, 0.008, jitter=0.004)
    stroke([(cx, 0.82), (cx + 0.01, 0.38)], k, 0.01, jitter=0.006)
    stroke([(cx - 0.06, 0.13), (cx + 0.01, 0.38), (cx + 0.07, 0.13)], k, 0.01, jitter=0.006)
    stroke([(cx - 0.02, 0.76), (cx - 0.12, 0.45), (cx - 0.15, 0.15), (cx - 0.19, 0.14), (cx - 0.15, 0.17), (cx - 0.13, 0.13)], k, 0.008, jitter=0.006)
    stroke([(cx + 0.02, 0.76), (cx + 0.13, 0.45), (cx + 0.16, 0.15), (cx + 0.2, 0.14), (cx + 0.16, 0.17), (cx + 0.14, 0.13)], k, 0.008, jitter=0.006)
    stroke(circle_pts(cx, 0.86, 0.025, n=12, rx=0.007), (0.7, 0.0, 0.0), 0.004)
    for _ in range(25):   # pressed-hard scribble on the body
        y = random.uniform(0.4, 0.8)
        stroke([(cx - 0.015, y), (cx + 0.015, y + random.uniform(-0.03, 0.03))], k, 0.004)
    text("yo ahora", cx - 0.17, 0.02, 0.05, "Inkfree.ttf", k, rot=-6)
    finish_paper("dibujo", amount=0.6, stains=1, folds=1)

def make_letter():
    paper(1.0, 1.35, (0.95, 0.92, 0.84))
    text(body("carta").split("\n\nEstaba")[0], 0.09, 1.25, 0.05, "segoesc.ttf", (0.08, 0.12, 0.35), width=0.84)
    finish_paper("carta", 1.0, 2, 2)

def make_newspaper():
    w, h = 1.25, 1.0
    paper(w, h, (0.88, 0.86, 0.8))
    ink = (0.1, 0.1, 0.1)
    text("EL HERALDO", w / 2, 0.93, 0.11, "timesbd.ttf", ink, align='CENTER')
    rect(0.05, 0.875, w - 0.05, 0.879, ink, z=0.001)
    text("Viernes 16 de agosto de 1996  ·  Edición regional  ·  $2.50", w / 2, 0.85, 0.022, "times.ttf", ink, align='CENTER')
    rect(0.05, 0.835, w - 0.05, 0.838, ink, z=0.001)
    text("TRAGEDIA EN LA MANSIÓN ALBARRÁN", w / 2, 0.80, 0.058, "georgiab.ttf", ink, align='CENTER')
    text("Muere ahogada la hija del célebre neurocientífico", w / 2, 0.73, 0.03, "georgia.ttf", ink, align='CENTER')
    rect(0.06, 0.32, 0.55, 0.69, (0.25, 0.25, 0.25), z=0.001)
    for (x0, y0, x1, y1) in ((0.12, 0.36, 0.49, 0.55), (0.2, 0.55, 0.41, 0.6)):
        rect(x0, y0, x1, y1, (0.12, 0.12, 0.12), z=0.002)
    for i in range(5):
        rect(0.14 + i * 0.07, 0.42, 0.17 + i * 0.07, 0.5, (0.55, 0.55, 0.5), z=0.003)
    text("La mansión Albarrán, ayer por la tarde.", 0.06, 0.30, 0.018, "times.ttf", ink)
    article = body("periodico").split("«", 1)[-1].rstrip("»")
    text(article, 0.6, 0.69, 0.024, "times.ttf", ink, width=0.6)
    text("Vecinos aseguran que el doctor no ha salido de la propiedad desde el sepelio. El cuerpo de la menor "
         "fue depositado en la cripta familiar.", 0.06, 0.25, 0.022, "times.ttf", ink, width=1.12)
    finish_paper("periodico", 1.3, 1, 1)

def make_prescription():
    paper(0.8, 1.0, (0.96, 0.96, 0.94))
    ink = (0.12, 0.12, 0.18)
    text("Dr. Ramón Medina Ugarte", 0.4, 0.93, 0.04, "georgiab.ttf", ink, align='CENTER')
    text("Psiquiatría  ·  Céd. Prof. 1182734", 0.4, 0.885, 0.022, "georgia.ttf", ink, align='CENTER')
    rect(0.05, 0.86, 0.75, 0.863, ink, z=0.001)
    text("Paciente: Elena Albarrán         Fecha: 02/10/96", 0.06, 0.83, 0.024, "cour.ttf", ink)
    text("Rx", 0.06, 0.76, 0.07, "timesbd.ttf", ink)
    text("Clonazepam 2 mg — 1 tab. c/12 h\nSertralina 100 mg — DOSIS DOBLE\n\nControl en 15 días.", 0.18, 0.74, 0.026, "cour.ttf", ink, width=0.55)
    stroke([(0.45, 0.52), (0.5, 0.56), (0.55, 0.5), (0.6, 0.57), (0.68, 0.52)], ink, 0.003, jitter=0.01)
    note = body("receta").split("\n\n")[-1]
    text(note, 0.06, 0.4, 0.04, "segoesc.ttf", (0.1, 0.15, 0.5), width=0.68, rot=-4)
    finish_paper("receta", 0.8, 1, 1)

def make_school_letter():
    paper(1.0, 1.3, (0.95, 0.94, 0.9))
    ink = (0.1, 0.1, 0.12)
    stroke(circle_pts(0.5, 1.2, 0.05), (0.15, 0.2, 0.45), 0.006)
    text("INTERNADO SAN GABRIEL", 0.5, 1.11, 0.045, "timesbd.ttf", (0.15, 0.2, 0.45), align='CENTER')
    text("Toluca, Edo. de México  ·  noviembre de 1996", 0.5, 1.07, 0.022, "times.ttf", ink, align='CENTER')
    text("Dr. Julián Albarrán:\n\nSu hijo Tomás pregunta todas las noches por su hermana y por qué no puede volver a casa. "
         "Le rogamos considere una visita o, al menos, una carta. El niño no duerme y ha dejado de comer.\n\n"
         "Atentamente,\nP. Andrés Ruiz, Director", 0.08, 0.98, 0.03, "cour.ttf", ink, width=0.84)
    text("Porque si vuelve, ella lo va a reconocer.", 0.1, 0.3, 0.045, "segoesc.ttf", (0.05, 0.05, 0.05), width=0.8, rot=3)
    finish_paper("internado", 1.0, 2, 1)

def make_lab_log():
    w, h = 1.0, 1.3
    paper(w, h, (0.96, 0.97, 0.95))
    for k in range(1, 26):
        rect(0, k * 0.05, w, k * 0.05 + 0.0015, (0.65, 0.78, 0.9), z=0.001)
    for k in range(1, 20):
        rect(k * 0.05, 0, k * 0.05 + 0.0015, h, (0.65, 0.78, 0.9), z=0.001)
    ink = (0.08, 0.08, 0.1)
    text("BITÁCORA — PROYECTO LÁZARO", 0.06, 1.23, 0.04, "courbd.ttf", ink)
    text("Día 12", 0.06, 1.17, 0.035, "courbd.ttf", (0.6, 0.05, 0.05))
    text(body("bitacora").strip("«»"), 0.06, 1.08, 0.04, "segoesc.ttf", ink, width=0.86)
    pts, x = [], 0.08
    while x < 0.92:
        pts.append((x, 0.25))
        if random.random() < 0.18:
            pts += [(x + 0.01, 0.4), (x + 0.02, 0.12), (x + 0.03, 0.25)]
            x += 0.03
        x += 0.03
    stroke(pts, (0.75, 0.05, 0.05), 0.003)
    finish_paper("bitacora", 0.9, 2, 1)

def make_exhumation():
    paper(1.0, 1.25, (0.93, 0.92, 0.86))
    ink = (0.1, 0.1, 0.1)
    text("PANTEÓN PARTICULAR ALBARRÁN", 0.5, 1.17, 0.032, "timesbd.ttf", ink, align='CENTER')
    text("ACTA DE EXHUMACIÓN", 0.5, 1.1, 0.055, "timesbd.ttf", ink, align='CENTER')
    fields = [("Nombre del finado:", "Lucía Albarrán Ortiz"), ("Edad:", "8 años"), ("Fecha de inhumación:", "17/08/1996"),
              ("Fecha de exhumación:", "03/09/1996"), ("Autoriza:", "Dr. Julián Albarrán (padre)"), ("Motivo:", "Traslado privado")]
    y = 0.98
    for label, value in fields:
        text(label, 0.08, y, 0.028, "times.ttf", ink)
        rect(0.42, y - 0.03, 0.92, y - 0.028, ink, z=0.001)
        text(value, 0.44, y - 0.02, 0.03, "cour.ttf", (0.1, 0.1, 0.3))
        y -= 0.08
    stroke(circle_pts(0.75, 0.42, 0.11), (0.7, 0.1, 0.1), 0.006)
    stroke(circle_pts(0.75, 0.42, 0.085), (0.7, 0.1, 0.1), 0.003)
    text("SELLADO", 0.75, 0.41, 0.03, "impact.ttf", (0.7, 0.1, 0.1), align='CENTER', rot=12)
    note = body("exhumacion").split("lápiz: ")[-1].strip("«»")
    text(note, 0.08, 0.28, 0.034, "segoepr.ttf", (0.42, 0.42, 0.42), width=0.84, rot=-2)
    finish_paper("exhumacion", 1.1, 2, 1)

def make_resignation():
    w, h = 1.0, 1.3
    paper(w, h, (0.97, 0.96, 0.92))
    for k in range(1, 25):
        rect(0, k * 0.05, w, k * 0.05 + 0.0015, (0.55, 0.7, 0.88), z=0.001)
    rect(0.12, 0, 0.123, h, (0.85, 0.3, 0.3), z=0.001)
    text(body("renuncia"), 0.15, 1.21, 0.036, "segoesc.ttf", (0.1, 0.1, 0.12), width=0.78)
    finish_paper("renuncia", 1.0, 2, 2)

def make_transcript():
    paper(1.0, 1.3, (0.94, 0.93, 0.88))
    ink = (0.1, 0.1, 0.1)
    text("TRANSCRIPCIÓN — CINTA 7 (última)", 0.06, 1.22, 0.032, "courbd.ttf", ink)
    text(body("grabacion").split("\n\n", 1)[-1].strip("«»"), 0.06, 1.14, 0.03, "cour.ttf", ink, width=0.88)
    for _ in range(4):
        y = random.uniform(0.15, 0.9)
        rect(random.uniform(0.06, 0.5), y, random.uniform(0.55, 0.94), y + 0.012, (0.05, 0.05, 0.05), z=0.003)
    finish_paper("grabacion", 1.2, 3, 1)

# ---------------------------------------------------------------- 3D renders
def area_light(loc, energy, size=1.0, color=(1, 0.95, 0.85)):
    l = bpy.data.lights.new("l", 'AREA'); l.energy = energy; l.size = size; l.color = color
    ob = bpy.data.objects.new("l", l); ob.location = loc
    ob.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return link(ob)

def persp_camera(loc, target, lens=50):
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    link(cam)
    scene.camera = cam
    return cam

def cube(loc, size, m, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    ob = bpy.context.object
    ob.scale = size
    ob.data.materials.append(m)
    return ob

def cyl(loc, r, depth, m, rot=(0, 0, 0), verts=32):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=depth, location=loc, rotation=rot, vertices=verts)
    ob = bpy.context.object
    ob.data.materials.append(m)
    return ob

def sphere(loc, r, m, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=loc, segments=24, ring_count=12)
    ob = bpy.context.object
    ob.scale = scale
    ob.data.materials.append(m)
    bpy.ops.object.shade_smooth()
    return ob

def make_vhs():
    clear()
    world((0.02, 0.02, 0.025), 1.0)
    cube((0, 0, -0.01), (1.2, 0.9, 0.02), mat((0.18, 0.1, 0.06), rough=0.5))
    body_m = mat((0.03, 0.03, 0.03), rough=0.35)
    cube((0, 0, 0.0125), (0.188, 0.104, 0.025), body_m, rot=(0, 0, math.radians(-12)))
    lab = cube((0.0, 0.0, 0.0255), (0.15, 0.06, 0.001), mat((0.92, 0.9, 0.82)), rot=(0, 0, math.radians(-12)))
    t = text("Lucía cumple 8", -0.06, 0.0, 0.016, "segoepr.ttf", (0.1, 0.1, 0.5), z=0.027)
    t.rotation_euler.z = math.radians(-12); t.location = (-0.062, 0.016, 0.027)
    t2 = text("14/08/96", -0.03, -0.012, 0.012, "segoepr.ttf", (0.6, 0.05, 0.05), z=0.027)
    t2.rotation_euler.z = math.radians(-12); t2.location = (-0.035, -0.008, 0.027)
    for dx in (-0.045, 0.045):
        p = Vector((dx, -0.035, 0.0256)); p.rotate(Euler((0, 0, math.radians(-12))))
        cyl((p.x, p.y, 0.0256), 0.018, 0.001, mat((0.1, 0.1, 0.1), rough=0.1))
    persp_camera((0.12, -0.24, 0.26), (0, 0, 0.01), 60)
    area_light((0.3, -0.2, 0.5), 30, 0.4)
    area_light((-0.4, 0.3, 0.3), 6, 0.6, (0.6, 0.7, 1.0))
    path = os.path.join(OUT, "vhs.png")
    render_eevee(path)
    save(age(load(path), 0.4, 0, 0), path)
    print("IMAGE vhs")

def make_locket():
    clear()
    world((0.01, 0.01, 0.012), 1.0)
    cube((0, 0, -0.01), (1, 0.8, 0.02), mat((0.25, 0.04, 0.05), rough=0.9))
    gold = mat((0.95, 0.75, 0.35), metallic=1.0, rough=0.25)
    cyl((-0.032, 0, 0.003), 0.03, 0.006, gold)
    cyl((0.032, 0, 0.003), 0.03, 0.006, gold)
    cyl((-0.032, 0, 0.0062), 0.024, 0.001, mat((0.6, 0.45, 0.4)))
    sphere((-0.032, 0.004, 0.0065), 0.008, mat((0.85, 0.75, 0.65)), (1, 1.2, 0.3))
    hair = mat((0.85, 0.7, 0.35), rough=0.5)
    for k in range(9):
        bpy.ops.curve.primitive_bezier_curve_add(location=(0.032, 0, 0.0065))
        c = bpy.context.object
        c.data.bevel_depth = 0.0007
        pts = c.data.splines[0].bezier_points
        pts[0].co = (-0.015, -0.01 + k * 0.0025, 0); pts[1].co = (0.015, 0.012 - k * 0.002, 0)
        for p in pts:
            p.handle_left_type = p.handle_right_type = 'AUTO'
        c.data.materials.append(hair)
    for k in range(14):
        a = k * 0.35
        bpy.ops.mesh.primitive_torus_add(location=(0.07 + k * 0.012, 0.03 + math.sin(a) * 0.02, 0.002),
                                         major_radius=0.004, minor_radius=0.0012, rotation=(math.radians(90 * (k % 2)), 0, a))
        bpy.context.object.data.materials.append(gold)
    persp_camera((0.02, -0.14, 0.17), (0.01, 0, 0), 55)
    area_light((0.15, -0.15, 0.3), 12, 0.3)
    area_light((-0.2, 0.1, 0.2), 4, 0.5, (0.7, 0.8, 1.0))
    path = os.path.join(OUT, "relicario.png")
    render_eevee(path)
    print("IMAGE relicario")

def make_diary():
    clear()
    world((0.02, 0.02, 0.02), 1.0)
    cube((0, 0, -0.01), (1.2, 0.9, 0.02), mat((0.15, 0.09, 0.05), rough=0.6))
    leather = mat((0.28, 0.05, 0.04), rough=0.55)
    cube((0, 0, 0.022), (0.17, 0.23, 0.044), leather, rot=(0, 0, math.radians(8)))
    cube((0.004, 0, 0.022), (0.16, 0.222, 0.036), mat((0.88, 0.84, 0.72)), rot=(0, 0, math.radians(8)))
    gold = mat((0.9, 0.7, 0.3), metallic=1, rough=0.3)
    t = text("PROYECTO\nLÁZARO", 0, 0.03, 0.022, "timesbd.ttf", (0.9, 0.7, 0.3), align='CENTER', z=0.0445, extrude=0.0006, m=gold)
    t.rotation_euler.z = math.radians(8)
    t2 = text("J. A.", 0.012, -0.07, 0.016, "times.ttf", (0.9, 0.7, 0.3), align='CENTER', z=0.0445, extrude=0.0005, m=gold)
    t2.rotation_euler.z = math.radians(8)
    cube((0.05, 0.0, 0.0445), (0.012, 0.25, 0.002), mat((0.12, 0.03, 0.02)), rot=(0, 0, math.radians(8)))
    persp_camera((0.1, -0.3, 0.32), (0, 0, 0.02), 55)
    area_light((0.25, -0.2, 0.45), 25, 0.4)
    area_light((-0.3, 0.3, 0.3), 5, 0.6, (0.6, 0.7, 1.0))
    path = os.path.join(OUT, "diario.png")
    render_eevee(path)
    print("IMAGE diario")

def silhouette(x, y, height, m, skirt=False, z0=0.0, arms=((-25, 0), (25, 0)), pigtails=False):
    """Person with legs, arms and head, made to read well against the light."""
    hip = z0 + height * 0.48
    for dx in (-0.06, 0.06):
        if not skirt:
            cyl((x + dx * height, y, z0 + height * 0.24), height * 0.045, height * 0.48, m, verts=12)
    if skirt:
        bpy.ops.mesh.primitive_cone_add(radius1=height * 0.17, radius2=height * 0.09, depth=height * 0.5, location=(x, y, z0 + height * 0.3), vertices=24)
        bpy.context.object.data.materials.append(m)
        for dx in (-0.05, 0.05):
            cyl((x + dx * height, y, z0 + height * 0.06), height * 0.03, height * 0.12, m, verts=10)
    sphere((x, y, hip + height * 0.18), height * 0.11, m, (1.1, 0.8, 1.9))   # torso
    sphere((x, y, z0 + height * 0.92), height * 0.075, m)                      # head
    if pigtails:
        for dx in (-1, 1):
            sphere((x + dx * height * 0.09, y, z0 + height * 0.9), height * 0.03, m, (0.8, 0.8, 1.6))
    for (ang, _), side in zip(arms, (-1, 1)):
        a = math.radians(ang)
        sx = x + side * height * 0.07
        top = z0 + height * 0.8
        end = (sx + math.sin(a) * height * 0.34 * side, y, top - math.cos(a) * height * 0.34)
        mid = ((sx + end[0]) / 2, y, (top + end[2]) / 2)
        length = math.dist((sx, y, top), end)
        cyl(mid, height * 0.03, length, m, rot=(0, -side * a, 0), verts=10)

def make_family_photo():
    """Backlit at sunset, as old photos often are: four silhouettes by the fountain."""
    clear()
    world((1.0, 0.82, 0.55), 2.2)
    dark = mat((0.02, 0.02, 0.02), rough=1)
    cube((0, 6, -0.05), (40, 30, 0.1), dark)
    cube((0, 14, 4), (22, 0.5, 8), mat((0.05, 0.05, 0.05)))   # the mansion far behind
    for xw in (-8, -5, 5, 8):
        cube((xw, 13.7, 4.5), (1.2, 0.1, 1.8), mat((0.6, 0.45, 0.25), emission=(1, 0.7, 0.35)))
    cyl((0, 4.5, 0.35), 2.2, 0.7, dark)
    cyl((0, 4.5, 1.0), 0.25, 1.4, dark)
    cyl((0, 4.5, 1.75), 0.9, 0.2, dark)
    heads = {}
    silhouette(-0.95, 1.2, 1.85, dark, arms=((15, 0), (-30, 0)))
    heads["papa"] = Vector((-0.95, 1.2, 1.85 * 0.92))
    silhouette(-0.3, 1.2, 1.65, dark, skirt=True, arms=((30, 0), (20, 0)))
    heads["mama"] = Vector((-0.3, 1.2, 1.65 * 0.92))
    silhouette(0.4, 1.25, 1.4, dark, arms=((150, 0), (150, 0)))          # Tomás holding Lucía's legs
    silhouette(0.4, 1.3, 0.95, dark, skirt=True, z0=1.18, arms=((120, 0), (60, 0)), pigtails=True)
    cam = persp_camera((0.0, -3.4, 1.2), (0.0, 1.2, 1.25), 42)
    path = os.path.join(OUT, "foto.png")
    render_eevee(path, (1024, 683), exposure=-0.6)
    a = sepia(load(path), 0.9)
    co = world_to_camera_view(scene, cam, heads["mama"])
    rng = np.random.default_rng(7)
    a = scratch_out(a, co.x * a.shape[1], co.y * a.shape[0], 38, rng)
    a = border(age(a, 1.2, 1, 1), 40)
    save(a, path)
    print("IMAGE foto")

def make_lucia_photo():
    """The last picture taken of her: Lucía balancing on the rim of the fountain, arms out, against the sunset."""
    clear()
    world((1.0, 0.78, 0.5), 2.4)
    dark = mat((0.02, 0.02, 0.02), rough=1)
    cube((0, 6, -0.05), (40, 30, 0.1), dark)
    cyl((0, 1.5, 0.35), 2.2, 0.7, dark, verts=48)
    cyl((0, 1.5, 0.75), 0.22, 1.0, dark)
    cyl((0, 1.5, 1.3), 0.8, 0.15, dark)
    for x in (-6, -4.5, 5, 6.5):   # trees far behind
        cyl((x, 12, 2), 0.15, 4, dark)
        sphere((x, 12, 4.2), 1.3, dark, (1, 1, 0.8))
    silhouette(-0.9, -0.55, 0.95, dark, skirt=True, z0=0.7, arms=((85, 0), (95, 0)), pigtails=True)
    cam = persp_camera((-0.6, -4.2, 1.0), (-0.5, 0.0, 1.1), 50)
    path = os.path.join(OUT, "foto_lucia.png")
    render_eevee(path, (640, 800), exposure=-0.4)
    save(border(age(sepia(load(path), 0.85), 1.0, 1, 0), 30), path)
    print("IMAGE foto_lucia")

make_drawing()
make_letter()
make_newspaper()
make_prescription()
make_school_letter()
make_lab_log()
make_exhumation()
make_resignation()
make_transcript()
make_vhs()
make_locket()
make_diary()
make_family_photo()
make_lucia_photo()
print("DONE", sorted(os.listdir(OUT)))
