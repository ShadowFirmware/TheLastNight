"""Procedural abandoned mansion for TheLastNight.

Usage: blender -b --factory-startup --python mansion_gen.py -- <out.blend>
Textures come from <out dir>/Texturas (ambientCG, CC0).

Coordinates: X east, Y north, Z up, metres. Footprint 40 x 26, front (south) at y = 0.
Levels: -1 Sotano, 0 Planta baja, 1 Primer piso, 2 Atico (under a mansard roof).
Naming contract with Unity (SceneBuilder.BuildMansion):
  Puerta__<id>[__LLAVE_<key>]   door leaf, origin at the hinge
  Reja__<n>__LLAVE_Reja         main gate leaves (escape)
  Llave__<key>                  key pickups
  Escondite__<id> / Salida__<id> hiding spot and where the player steps out
  Luz_<room>                    point lights (exported as markers)
  Spawn_Jugador, Spawn_Monstruo, Centro_Casa
"""
import bpy, bmesh, math, random, os, sys
import numpy as np
from mathutils import Vector, Matrix

OUT = sys.argv[sys.argv.index("--") + 1]
ROOT = os.path.dirname(os.path.abspath(OUT))
TEX = os.path.join(ROOT, "Texturas")
TINT_DIR = os.path.join(TEX, "Tintes")
os.makedirs(TINT_DIR, exist_ok=True)
random.seed(13)

H, SLAB, FIN = 3.9, 0.3, 0.15          # floor-to-floor, slab, floor finish
CEIL = H - SLAB                         # clear height 3.6
ATTIC_H = 3.0
EXT_T, INT_T = 0.35, 0.18
DOOR_H, DOUBLE_H = 2.6, 2.9           # roomy doorways: a 1.75 m player passes without brushing the frame
GRID = 0.1
W, D = 40.0, 26.0
FOOTPRINT = {-1: (0, 10, W, D), 0: (0, 0, W, D), 1: (0, 0, W, D), 2: (0, 0, W, D)}
LEVEL_NAME = {-1: "Sotano", 0: "PB", 1: "PP", 2: "Atico"}

def zl(L):
    return L * H

# ====================================================================== materials
SPECS = {
    "AB_MuroExterior":  ("PaintedPlaster012", 3.0, None),
    "AB_MuroInterior":  ("Wallpaper002C", 2.5, (0.85, 0.83, 0.78)),
    "AB_PapelVerde":    ("Wallpaper002C", 2.5, (0.6, 0.72, 0.58)),
    "AB_PapelRojo":     ("Wallpaper002C", 2.5, (0.78, 0.5, 0.46)),
    "AB_PapelViejo":    ("Wallpaper001C", 2.5, (0.78, 0.72, 0.62)),
    "AB_PanelMadera":   ("WoodSiding008", 2.0, (0.85, 0.7, 0.55)),
    "AB_MuroSotano":    ("Concrete032", 2.5, None),
    "AB_Cielo":         ("PaintedPlaster012", 3.0, (0.9, 0.9, 0.85)),
    "AB_PisoAzulejo":   ("Tiles133D", 2.0, (0.85, 0.83, 0.78)),
    "AB_Parquet":       ("WoodFloor043", 2.0, (0.8, 0.75, 0.7)),
    "AB_Marmol":        ("Marble012", 2.0, (0.85, 0.85, 0.82)),
    "AB_PisoMadera":    ("Wood080", 2.0, None),
    "AB_PisoConcreto":  ("Concrete044D", 2.0, None),
    "AB_PisoAtico":     ("Planks031B", 2.0, None),
    "AB_Techo":         ("RoofingTiles008", 2.0, (0.6, 0.58, 0.62)),
    "AB_MaderaPintada": ("PaintedWood009C", 1.0, None),
    "AB_Puerta":        ("PaintedWood005", 2.0, None),
    "AB_Escalera":      ("Concrete036", 1.5, None),
    "AB_MetalOxidado":  ("Metal021", 1.0, None),
    "AB_Acero":         ("Metal041B", 1.0, None),
    "AB_Blanco":        ("PaintedMetal012", 1.0, None),
    "AB_Negro":         ("Plastic018B", 1.0, (0.35, 0.35, 0.37)),
    "AB_Madera":        ("Wood080", 1.5, (0.85, 0.75, 0.65)),
    "AB_MaderaOscura":  ("WoodFloor043", 1.5, (0.55, 0.42, 0.35)),
    "AB_Carton":        ("Cardboard003", 1.0, None),
    "AB_Tela":          ("Fabric028", 1.0, (0.6, 0.65, 0.7)),
    "AB_Cortina":       ("Fabric028", 1.0, (0.95, 0.9, 0.8)),
    "AB_Alfombra":      ("Fabric028", 1.0, (0.8, 0.5, 0.4)),
    "AB_TelaAmarilla":  ("Fabric028", 1.0, (1.15, 0.95, 0.45)),
    "AB_TelaAzul":      ("Fabric028", 1.0, (0.55, 0.7, 1.05)),
    "AB_TelaRoja":      ("Fabric028", 1.0, (1.05, 0.45, 0.4)),
    "AB_TelaRosa":      ("Fabric028", 1.0, (1.1, 0.7, 0.8)),
    "AB_TelaVerde":     ("Fabric028", 1.0, (0.5, 0.75, 0.5)),
    "AB_Sabana":        ("Fabric028", 1.0, (1.05, 1.02, 0.95)),
    "AB_Piedra":        ("Concrete036", 1.0, (0.95, 0.95, 0.9)),
    "AB_Terreno":       ("Ground037", 4.0, None),
    "AB_Tierra":        ("Ground109", 2.0, None),
    "AB_Camino":        ("PavingStones149", 2.5, None),
    "AB_Banca":         ("WoodSiding008", 1.5, None),
    "AB_Tronco":        ("Bark015", 1.5, (0.75, 0.7, 0.65)),
    "AB_FollajeSeco":   ("ScatteredLeaves009", 2.0, (0.65, 0.55, 0.45)),
    # Victorian furniture palette (asset catalogue): dark carved wood, deep red velvet, worn leather
    "AB_MaderaTallada": ("WoodFloor043", 0.8, (0.42, 0.29, 0.22)),
    "AB_Terciopelo":    ("Fabric028", 0.6, (0.62, 0.11, 0.12)),
    "AB_TerciopeloOsc": ("Fabric028", 0.6, (0.36, 0.06, 0.07)),
    "AB_Cuero":         ("Fabric028", 0.8, (0.42, 0.22, 0.14)),
    "AB_PantallaLampara": ("Fabric028", 0.5, (1.1, 0.82, 0.52)),
}
FLAT = {  # name: (base color, roughness, alpha)
    "AB_Vidrio": ((0.30, 0.33, 0.28), 0.55, 0.45),
    "AB_Agua":   ((0.10, 0.11, 0.06), 0.08, 1.0),
    "AB_Llave":  ((0.85, 0.65, 0.25), 0.35, 1.0),
    "AB_Vela":   ((0.85, 0.80, 0.65), 0.6, 1.0),
    "AB_Carbon": ((0.04, 0.04, 0.04), 0.9, 1.0),
    "AB_Oro":    ((0.55, 0.40, 0.16), 0.45, 1.0),    # tarnished brass / gilding
    "AB_Espejo": ((0.30, 0.32, 0.32), 0.06, 1.0),
    "AB_VidrioVerde": ((0.03, 0.20, 0.07), 0.15, 1.0),
    "AB_Porcelana": ((0.80, 0.78, 0.72), 0.18, 1.0),   # toilets, basins, tubs
    "AB_Cromo":     ((0.60, 0.60, 0.58), 0.18, 1.0),   # taps, handles, trims
    "AB_Esmalte":   ((0.74, 0.70, 0.58), 0.35, 1.0),   # old enamelled appliances (cream)
    "AB_Hierro":    ((0.07, 0.07, 0.075), 0.6, 1.0),   # cast iron
    "AB_Rojo":      ((0.45, 0.04, 0.03), 0.45, 1.0),   # valve wheels, buttons
    "AB_Hueso":     ((0.62, 0.55, 0.42), 0.65, 1.0),    # bones
    "AB_Hueco":     ((0.012, 0.01, 0.008), 0.95, 1.0),  # eye sockets, nose: just darkness
    "AB_Sangre":    ((0.24, 0.025, 0.015), 0.3, 1.0),   # dried blood
}
IMAGES = {"AB_FotoFamilia": "FotoFamilia.png", "AB_FotoLucia": "FotoLucia.png"}   # Texturas/Fotos
EMISSIVE = {"AB_Pantalla": ((0.02, 0.05, 0.04), (0.1, 0.45, 0.3), 3.0),
            "AB_Led": ((0.2, 0.02, 0.01), (1.0, 0.12, 0.05), 2.5)}
TILE = {n: s for n, (_, s, _) in SPECS.items()}

def tex_path(asset, kind):
    d = os.path.join(TEX, asset)
    for f in os.listdir(d):
        if f.endswith(f"_{kind}.jpg"):
            return os.path.join(d, f)
    return None

def load(path, color):
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = 'sRGB' if color else 'Non-Color'
    return img

def tinted(asset, name, tint):
    out = os.path.join(TINT_DIR, f"{name}_Color.png")
    if not os.path.exists(out):
        src = bpy.data.images.load(tex_path(asset, "Color"))
        px = np.array(src.pixels[:], dtype=np.float32).reshape(-1, 4)
        px[:, :3] = np.clip(px[:, :3] * np.array(tint, dtype=np.float32), 0, 1)
        img = bpy.data.images.new(f"{name}_Color", src.size[0], src.size[1])
        img.pixels = px.ravel()
        img.filepath_raw = out; img.file_format = 'PNG'; img.save()
        bpy.data.images.remove(src); bpy.data.images.remove(img)
    return load(out, True)

def new_material(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial"); out.location = (400, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (100, 0)
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    return m, nt, bsdf

def textured_material(name, asset, tint):
    m, nt, bsdf = new_material(name)
    def img_node(img, y):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = img; n.location = (-500, y)
        return n
    col = img_node(tinted(asset, name, tint) if tint else load(tex_path(asset, "Color"), True), 300)
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    rough = img_node(load(tex_path(asset, "Roughness"), False), 0)
    nt.links.new(rough.outputs["Color"], bsdf.inputs["Roughness"])
    met_path = tex_path(asset, "Metalness")
    if met_path and asset.startswith(("Metal", "PaintedMetal")):
        met = img_node(load(met_path, False), 150)
        nt.links.new(met.outputs["Color"], bsdf.inputs["Metallic"])
    nrm = img_node(load(tex_path(asset, "NormalGL"), False), -300)
    nmap = nt.nodes.new("ShaderNodeNormalMap"); nmap.location = (-200, -300)
    nt.links.new(nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    m.diffuse_color = (*(tint or (0.6, 0.6, 0.6)), 1)
    return m

def image_material(name, file):
    m, nt, bsdf = new_material(name)
    n = nt.nodes.new("ShaderNodeTexImage"); n.image = load(os.path.join(TEX, "Fotos", file), True); n.location = (-500, 300)
    nt.links.new(n.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.75
    return m

def flat_material(name, color, rough, alpha):
    m, nt, bsdf = new_material(name)
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = rough
    if alpha < 1:
        bsdf.inputs["Alpha"].default_value = alpha
        m.surface_render_method = 'BLENDED'
    m.diffuse_color = (*color, alpha)
    return m

def emissive_material(name, color, emission, strength):
    m, nt, bsdf = new_material(name)
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Emission Color"].default_value = (*emission, 1)
    bsdf.inputs["Emission Strength"].default_value = strength
    return m

# ====================================================================== geometry builder
FACES = [('-z', (0, 3, 2, 1)), ('+z', (4, 5, 6, 7)), ('-y', (0, 1, 5, 4)),
         ('+y', (2, 3, 7, 6)), ('-x', (3, 0, 4, 7)), ('+x', (1, 2, 6, 5))]
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

def Rz(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'Z')

def T(x, y, z):
    return Matrix.Translation((x, y, z))

def Rx(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'X')

def Ry(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'Y')

FURNITURE_BOXES = []   # (label, min, max) of every furniture part, for the clearance check
class MB:
    """Accumulates world-space polygons with per-face material names."""
    def __init__(self, record=None):
        self.v, self.f, self.m = [], [], []
        self.uv = {}            # face index -> explicit UVs (photos)
        self.record = record    # label: log the parts' bounds in FURNITURE_BOXES

    def _rec(self, start):
        if self.record is not None and len(self.v) > start:
            pts = self.v[start:]
            FURNITURE_BOXES.append((self.record, Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))),
                                    Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))))

    def box(self, mn, mx, mat, M=None, side=None):
        x0, y0, z0 = mn; x1, y1, z1 = mx
        if x1 - x0 < 1e-4 or y1 - y0 < 1e-4 or z1 - z0 < 1e-4:
            return
        c = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
             (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        b = len(self.v)
        self.v += [(M @ Vector(p)) if M else Vector(p) for p in c]
        for key, idx in FACES:
            self.f.append([b + i for i in idx])
            self.m.append((side or {}).get(key, mat))
        self._rec(b)

    def photo(self, corners, mat, M=None):
        """Quad showing a whole image: corners bottom-left, bottom-right, top-right, top-left (as seen)."""
        b = len(self.v)
        self.v += [(M @ Vector(p)) if M else Vector(p) for p in corners]
        self.f.append([b, b + 1, b + 2, b + 3]); self.m.append(mat)
        self.uv[len(self.f) - 1] = [(0, 0), (1, 0), (1, 1), (0, 1)]

    def beam(self, p0, p1, w, h, mat):
        """Box of section w x h running from p0 to p1."""
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        if d.length < 1e-4:
            return
        up = Z if abs(d.normalized().dot(Z)) < 0.95 else X
        rot = d.to_track_quat('Y', 'Z' if up is Z else 'X').to_matrix().to_4x4()
        self.box((-w / 2, 0, -h / 2), (w / 2, d.length, h / 2), mat, Matrix.Translation(p0) @ rot)

    def cyl(self, c, r, h, mat, n=12, M=None, rz=None):
        """Vertical cylinder from c (base centre) up h; rz = top radius (cone/taper)."""
        rz = r if rz is None else rz
        b = len(self.v)
        pts = []
        for k in range(n):
            a = 2 * math.pi * k / n
            pts.append(Vector((c[0] + r * math.cos(a), c[1] + r * math.sin(a), c[2])))
        for k in range(n):
            a = 2 * math.pi * k / n
            pts.append(Vector((c[0] + rz * math.cos(a), c[1] + rz * math.sin(a), c[2] + h)))
        self.v += [(M @ p) if M else p for p in pts]
        for k in range(n):
            k2 = (k + 1) % n
            self.f.append([b + k, b + k2, b + n + k2, b + n + k]); self.m.append(mat)
        self.f.append([b + k for k in reversed(range(n))]); self.m.append(mat)
        self.f.append([b + n + k for k in range(n)]); self.m.append(mat)
        self._rec(b)

    def ico(self, c, r, mat, sx=1.0, sy=1.0, sz=1.0):
        b = len(self.v)
        for p in ICO_V:
            self.v.append(Vector((c[0] + p.x * r * sx, c[1] + p.y * r * sy, c[2] + p.z * r * sz)))
        for f in ICO_F:
            self.f.append([b + i for i in f]); self.m.append(mat)
        self._rec(b)

    def poly(self, pts, mat, back=None):
        b = len(self.v)
        self.v += [Vector(p) for p in pts]
        self.f.append(list(range(b, b + len(pts)))); self.m.append(mat)
        if back:
            b2 = len(self.v)
            self.v += [Vector(p) for p in pts]
            self.f.append(list(reversed(range(b2, b2 + len(pts))))); self.m.append(back)

_bm = bmesh.new()
bmesh.ops.create_icosphere(_bm, subdivisions=1, radius=1.0)
ICO_V = [v.co.copy() for v in _bm.verts]
ICO_F = [[v.index for v in f.verts] for f in _bm.faces]
_bm.free()

COLLS = {}
def coll(name):
    if name not in COLLS:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
        COLLS[name] = c
    return COLLS[name]

def fix_coplanar(mb, push=0.0015):
    """Two faces of different materials lying in the same plane, facing the same way and overlapping (where two
    boxes meet: a tiled wall and the plaster next to it, a carved panel on a wardrobe) flicker in the game: the
    GPU can't tell which one is in front. Nudge the smaller one (the detail) 1.5 mm outwards so it always wins.
    Same-material overlaps look identical (world-projected UVs) and are left alone."""
    buckets = {}
    for fi, (face, mat) in enumerate(zip(mb.f, mb.m)):
        if len(face) < 3:
            continue
        p0, p1, p2 = (Vector(mb.v[face[0]]), Vector(mb.v[face[1]]), Vector(mb.v[face[2]]))
        n = (p1 - p0).cross(p2 - p0)
        if n.length < 1e-8:
            continue
        n.normalize()
        pts = [Vector(mb.v[i]) for i in face]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        ext = sorted(hi - lo)
        area = ext[1] * ext[2]
        if area < 1e-4:
            continue
        key = (round(n.x, 2), round(n.y, 2), round(n.z, 2), round(n.dot(p0), 3))
        buckets.setdefault(key, []).append((lo.x, fi, lo, hi, area, n, mat))
    moved = set()
    for key, faces in buckets.items():
        if len(faces) < 2:
            continue
        faces.sort(key=lambda e: e[0])
        for i in range(len(faces)):
            _, fa, alo, ahi, aarea, n, amat = faces[i]
            for j in range(i + 1, len(faces)):
                _, fb, blo, bhi, barea, _, bmat = faces[j]
                if blo.x - ahi.x > 0.02:
                    break   # sorted by x: nothing further overlaps
                if amat == bmat:
                    continue
                ov = sorted(min(ahi[k], bhi[k]) - max(alo[k], blo[k]) for k in range(3))
                if not (ov[0] > -0.001 and ov[1] > 0.02 and ov[2] > 0.02):
                    continue
                small = fa if aarea < barea else fb
                if small in moved:
                    continue
                moved.add(small)
                for vi in set(mb.f[small]):
                    mb.v[vi] = Vector(mb.v[vi]) + n * push
    return len(moved)

COPLANAR_FIXED = [0]

def build(name, mb, collection, origin=None):
    if not mb.f:
        return None
    for _ in range(4):   # a nudged detail may land on another one: until nothing is left
        n = fix_coplanar(mb)
        COPLANAR_FIXED[0] += n
        if n == 0:
            break
    o = Vector(origin) if origin is not None else Vector()
    me = bpy.data.meshes.new(name)
    me.from_pydata([v - o for v in mb.v], [], mb.f)
    names = sorted(set(mb.m))
    for n in names:
        me.materials.append(MATS[n])
    idx = {n: i for i, n in enumerate(names)}
    for poly, n in zip(me.polygons, mb.m):
        poly.material_index = idx[n]
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        if poly.index in mb.uv:
            for k, li in enumerate(poly.loop_indices):
                uv.data[li].uv = mb.uv[poly.index][k]
            continue
        n = poly.normal
        t = TILE.get(names[poly.material_index], 1.0)
        if abs(n.z) > 0.95:
            u, v = X, Y
        else:
            u = Z.cross(n).normalized(); v = n.cross(u)
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co + o
            uv.data[li].uv = (p.dot(u) / t, p.dot(v) / t)
    me.validate()
    me.update()
    obj = bpy.data.objects.new(name, me)
    obj.location = o
    coll(collection).objects.link(obj)
    return obj

def empty(name, loc, collection="Marcadores"):
    e = bpy.data.objects.new(name, None)
    e.location = loc
    e.empty_display_size = 0.3
    coll(collection).objects.link(e)
    return e

# ====================================================================== layout
ROOMS = {}       # name -> dict(L, kind, rects)   (names are unique per level: suffix added)
def room(L, name, kind, *rects):
    ROOMS[(L, name)] = dict(L=L, name=name, kind=kind, rects=[tuple(map(float, r)) for r in rects])

# --- Sotano (back half only)
room(-1, "PasilloSotano", "pasillo_sot", (0, 10, 40, 13))
room(-1, "Bodega", "bodega", (0, 13, 12, 26))
room(-1, "Calderas", "calderas", (12, 13, 21, 20))
room(-1, "Taller", "taller", (12, 20, 21, 26))
room(-1, "EscaleraServicio", "escalera", (21, 13, 25, 21))
room(-1, "Almacen", "almacen", (21, 21, 25, 26))
room(-1, "Monitoreo", "monitoreo", (25, 13, 32, 26))
room(-1, "CuartoNino", "nino", (32, 13, 40, 20))
room(-1, "Cripta", "cripta", (32, 20, 40, 26))
# --- Planta baja
room(0, "Sala", "sala", (0, 0, 15, 10))
room(0, "Vestibulo", "vestibulo", (17, 0, 25, 10), (15, 0, 17, 7))
room(0, "Guardarropa", "guardarropa", (15, 7, 17, 10))
room(0, "Biblioteca", "biblioteca", (25, 0, 40, 10))
room(0, "Pasillo", "pasillo", (0, 10, 40, 13))
room(0, "Comedor", "comedor", (0, 13, 12, 26))
room(0, "Cocina", "cocina", (12, 13, 21, 26))
room(0, "EscaleraServicio", "escalera", (21, 13, 25, 21))
room(0, "Despensa", "despensa", (21, 21, 25, 23.5))
room(0, "Lavanderia", "lavanderia", (21, 23.5, 25, 26))
room(0, "SalonMusica", "musica", (25, 13, 33, 26))
room(0, "BanoVisitas", "bano", (33, 13, 36, 18))
room(0, "CuartoServicio", "servicio", (36, 13, 40, 18))
room(0, "Despacho", "despacho", (33, 18, 40, 26))
# --- Primer piso
room(1, "RecamaraPrincipal", "recamara_principal", (0, 0, 11, 10))
room(1, "Vestidor", "vestidor", (11, 0, 15, 5))
room(1, "BanoPrincipal", "bano", (11, 5, 15, 10))
room(1, "Galeria", "galeria", (15, 0, 25, 10))
room(1, "RecamaraHuespedes1", "recamara", (25, 0, 33, 10))
room(1, "RecamaraHuespedes2", "recamara", (33, 0, 40, 10))
room(1, "PasilloPP", "pasillo", (0, 10, 40, 13))
room(1, "CuartoNinos", "ninos", (0, 13, 8, 26))
room(1, "SalaJuegos", "juegos", (8, 13, 15, 26))
room(1, "BanoPP", "bano", (15, 13, 21, 20))
room(1, "SalaCostura", "costura", (15, 20, 21, 26))
room(1, "EscaleraServicio", "escalera", (21, 13, 25, 21))
room(1, "Roperia", "roperia", (21, 21, 25, 26))
room(1, "RecamaraServicio", "rec_servicio", (25, 13, 31, 26))
room(1, "Estudio", "estudio", (31, 13, 36, 26))
room(1, "RecamaraHuespedes3", "recamara", (36, 13, 40, 26))
# --- Atico (inset from the mansard slopes)
room(2, "AticoOeste", "atico", (1.2, 1.2, 21, 24.8), (21, 1.2, 25, 13), (21, 21, 25, 24.8))
room(2, "EscaleraServicio", "escalera", (21, 13, 25, 21))
room(2, "AticoEste", "atico", (25, 9, 38.8, 24.8), (25, 1.2, 32, 9))
room(2, "CuartoOculto", "oculto", (32, 1.2, 38.8, 9))

KIND = {  # kind: (wall material, floor material)
    "sala": ("AB_PapelVerde", "AB_Parquet"), "vestibulo": ("AB_PapelViejo", "AB_Marmol"),
    "guardarropa": ("AB_PapelViejo", "AB_Parquet"), "biblioteca": ("AB_PanelMadera", "AB_Parquet"),
    "pasillo": ("AB_MuroInterior", "AB_PisoMadera"), "comedor": ("AB_PapelRojo", "AB_Parquet"),
    "cocina": ("AB_PisoAzulejo", "AB_PisoAzulejo"), "escalera": ("AB_MuroInterior", "AB_PisoMadera"),
    "despensa": ("AB_MuroInterior", "AB_PisoAzulejo"), "lavanderia": ("AB_PisoAzulejo", "AB_PisoAzulejo"),
    "musica": ("AB_PapelRojo", "AB_Parquet"), "bano": ("AB_PisoAzulejo", "AB_Marmol"),
    "servicio": ("AB_MuroInterior", "AB_PisoConcreto"), "despacho": ("AB_PanelMadera", "AB_Parquet"),
    "recamara": ("AB_MuroInterior", "AB_PisoMadera"), "recamara_principal": ("AB_PapelRojo", "AB_Parquet"),
    "vestidor": ("AB_PapelViejo", "AB_PisoMadera"), "galeria": ("AB_PapelViejo", "AB_Marmol"),
    "ninos": ("AB_PapelVerde", "AB_PisoMadera"), "juegos": ("AB_PapelViejo", "AB_PisoMadera"),
    "costura": ("AB_PapelViejo", "AB_PisoMadera"), "roperia": ("AB_MuroInterior", "AB_PisoMadera"),
    "rec_servicio": ("AB_MuroInterior", "AB_PisoMadera"), "estudio": ("AB_PanelMadera", "AB_Parquet"),
    "pasillo_sot": ("AB_MuroSotano", "AB_PisoConcreto"), "bodega": ("AB_MuroSotano", "AB_PisoConcreto"),
    "calderas": ("AB_MuroSotano", "AB_PisoConcreto"), "taller": ("AB_MuroSotano", "AB_PisoConcreto"),
    "almacen": ("AB_MuroSotano", "AB_PisoConcreto"), "monitoreo": ("AB_MuroSotano", "AB_PisoConcreto"),
    "nino": ("AB_PapelVerde", "AB_PisoMadera"), "cripta": ("AB_Escalera", "AB_Escalera"),
    "atico": ("AB_PisoMadera", "AB_PisoAtico"), "oculto": ("AB_PapelViejo", "AB_PisoAtico"),
}

# Doors: (level, roomA, roomB or "EXT", width, lock key or None, centre point or None, leaf)
DOORS = [
    (-1, "EscaleraServicio", "PasilloSotano", 1.2, None, (23.95, 13), True),
    (-1, "Bodega", "PasilloSotano", 1.2, None, None, True),
    (-1, "Calderas", "PasilloSotano", 1.2, None, None, True),
    (-1, "Taller", "Calderas", 1.2, None, None, True),
    (-1, "Almacen", "EscaleraServicio", 1.0, None, (23.95, 21), True),
    (-1, "Monitoreo", "PasilloSotano", 1.2, "Sotano", None, True),
    (-1, "CuartoNino", "PasilloSotano", 1.0, "Nino", None, True),
    (-1, "Cripta", "Monitoreo", 1.0, None, (32, 23), True),
    (0, "Vestibulo", "EXT", 2.0, None, (20, 0), True),
    (0, "Vestibulo", "Sala", 2.0, None, (15, 4), True),
    (0, "Vestibulo", "Biblioteca", 2.0, None, (25, 5), True),
    (0, "Vestibulo", "Pasillo", 2.0, None, (23.5, 10), True),
    (0, "Vestibulo", "Guardarropa", 1.0, None, (16, 7), True),
    (0, "Sala", "Pasillo", 1.2, None, None, True),
    (0, "Biblioteca", "Pasillo", 1.2, None, None, True),
    (0, "Biblioteca", "EXT", 1.2, None, (40, 5), True),
    (0, "Pasillo", "Comedor", 2.0, None, None, True),
    (0, "Pasillo", "Cocina", 1.2, None, None, True),
    (0, "Comedor", "Cocina", 1.2, None, None, True),
    (0, "Pasillo", "EscaleraServicio", 1.2, None, (23.95, 13), True),
    (0, "Cocina", "Despensa", 1.0, None, None, True),
    (0, "Cocina", "Lavanderia", 1.0, None, None, True),
    (0, "Lavanderia", "EXT", 1.0, None, (22.5, 26), True),
    (0, "Pasillo", "SalonMusica", 2.0, None, None, True),
    (0, "Pasillo", "BanoVisitas", 1.0, None, None, True),
    (0, "Pasillo", "CuartoServicio", 1.0, None, None, True),
    (0, "SalonMusica", "Despacho", 1.2, "Despacho", None, True),
    (1, "Galeria", "PasilloPP", 3.0, None, (20, 10), False),
    (1, "RecamaraPrincipal", "PasilloPP", 1.2, None, None, True),
    (1, "RecamaraPrincipal", "Vestidor", 1.0, None, (11, 2.5), True),
    (1, "RecamaraPrincipal", "BanoPrincipal", 1.0, None, (11, 7.5), True),
    (1, "RecamaraHuespedes1", "PasilloPP", 1.2, None, None, True),
    (1, "RecamaraHuespedes2", "PasilloPP", 1.2, None, None, True),
    (1, "Galeria", "RecamaraHuespedes1", 1.2, None, (25, 5), True),
    (1, "CuartoNinos", "PasilloPP", 1.2, None, None, True),
    (1, "CuartoNinos", "SalaJuegos", 1.0, None, None, True),
    (1, "SalaJuegos", "PasilloPP", 1.2, None, None, True),
    (1, "SalaJuegos", "SalaCostura", 1.0, None, None, True),
    (1, "BanoPP", "PasilloPP", 1.0, None, None, True),
    (1, "EscaleraServicio", "PasilloPP", 1.2, None, (23.95, 13), True),
    (1, "Roperia", "EscaleraServicio", 1.0, None, (23.95, 21), True),
    (1, "RecamaraServicio", "PasilloPP", 1.2, None, None, True),
    (1, "Estudio", "PasilloPP", 1.2, None, None, True),
    (1, "Estudio", "RecamaraServicio", 1.0, None, None, True),
    (1, "RecamaraHuespedes3", "PasilloPP", 1.0, None, None, True),
    (2, "EscaleraServicio", "AticoOeste", 1.2, None, (23.95, 13), False),
    (2, "EscaleraServicio", "AticoEste", 1.2, None, (25, 14.6), False),
    (2, "CuartoOculto", "AticoEste", 1.0, "Atico", (34.5, 9), True),
]
KEYS = {"Biblioteca": "Despacho", "Despacho": "Sotano", "Monitoreo": "Nino",
        "CuartoNino": "Atico", "CuartoOculto": "Reja"}
# Story (texts live in Unity: Assets/Resources/Historia.json). Six memory objects drive the threat;
# the deeper ones sit behind the key chain so the creature grows as the house opens up.
STORY_OBJECTS = {"foto": "Sala", "dibujo": "CuartoNinos", "vhs": "SalaJuegos",
                 "carta": "Despacho", "relicario": "Cripta", "diario": "CuartoNino"}
STORY_DOCUMENTS = {"periodico": "Biblioteca", "receta": "BanoPrincipal", "internado": "Estudio",
                   "bitacora": "Monitoreo", "exhumacion": "Bodega", "renuncia": "RecamaraServicio",
                   "grabacion": "CuartoOculto"}
RESOURCES = {
    "Medicamento": ["BanoVisitas", "BanoPrincipal", "BanoPP", "Cocina", "RecamaraHuespedes2", "Almacen", "Taller"],
    "Fotografia": ["Galeria", "Comedor", "RecamaraHuespedes1", "Estudio", "AticoOeste", "Sala"],
    "Vela": ["Vestibulo", "Pasillo", "PasilloSotano", "Bodega", "Calderas", "AticoEste", "Cripta", "PasilloPP"],
}
MUSIC_BOXES = ["CuartoNinos", "SalonMusica"]
LIT = {  # rooms with a (failing) light: colour, energy
    "Vestibulo": ((1.0, 0.65, 0.35), 80), "Pasillo": ((0.75, 0.88, 1.0), 40), "Cocina": ((0.75, 1.0, 0.7), 45),
    "Biblioteca": ((1.0, 0.6, 0.3), 55), "Comedor": ((1.0, 0.55, 0.28), 50), "Galeria": ((0.7, 0.8, 1.0), 45),
    "PasilloPP": ((1.0, 0.7, 0.45), 35), "CuartoNinos": ((0.9, 0.65, 0.85), 35), "SalaCostura": ((1.0, 0.8, 0.5), 30),
    "Monitoreo": ((0.4, 1.0, 0.65), 50), "Calderas": ((1.0, 0.35, 0.2), 60), "Cripta": ((1.0, 0.55, 0.25), 40),
    "PasilloSotano": ((0.7, 0.8, 1.0), 30), "CuartoOculto": ((1.0, 0.4, 0.3), 35), "AticoEste": ((0.9, 0.8, 0.6), 30),
}
# Stairs rising +Y: (level, x0, x1, y0, y1, grand)
# grand stair: 1.6 m from the west wall, 2.6 m from the east one and a 1.4 m landing before the north wall.
# service flights run y 14.6 → 19.3 in a 4 x 8 m well: 1.6 m between the south door and the foot (room to
# come in and turn onto them) and 1.7 m at the top; the attic doors open away from the stair hole.
STAIRS = [(0, 18.6, 22.4, 2.4, 8.6, True)] + [(L, 21.0, 22.9, 14.6, 19.3, False) for L in (-1, 0, 1)]
HOLES = {L: [] for L in (-1, 0, 1, 2)}
for (L, x0, x1, y0, y1, _) in STAIRS:
    # the opening in the floor above starts where the flight is only 0.7 m up. Walking DOWN, a 1.75 m
    # CharacterController meets the slab edge head-first before the slope lowers it; at 1.2 m it got stuck.
    HOLES[L + 1].append((x0, y0 + (y1 - y0) * 0.7 / H, x1, y1))

# ====================================================================== raster & walls
NX, NY = int(round(W / GRID)), int(round(D / GRID))
def gi(v):
    return int(round(v / GRID))

LEVEL_ROOMS = {L: [k for k in ROOMS if k[0] == L] for L in FOOTPRINT}
ID = {}          # (L, name) -> id >= 1
for L, keys in LEVEL_ROOMS.items():
    for i, k in enumerate(keys):
        ID[k] = i + 1

def raster(L):
    ids = np.zeros((NX, NY), dtype=np.int32)
    fx0, fy0, fx1, fy1 = FOOTPRINT[L]
    ids[gi(fx0):gi(fx1), gi(fy0):gi(fy1)] = -1
    for k in LEVEL_ROOMS[L]:
        for (x0, y0, x1, y1) in ROOMS[k]["rects"]:
            ids[gi(x0):gi(x1), gi(y0):gi(y1)] = ID[k]
    return ids

def segments(ids):
    """Wall runs between cells of different rooms: (axis, c, s0, s1, a, b); a on the - side."""
    P = np.pad(ids, 1)
    out = []
    # 'x': lines x = i*GRID between columns i-1 and i; 'y': lines y = j*GRID (arrays transposed)
    for axis, A, B in (('x', P[:-1, 1:-1], P[1:, 1:-1]), ('y', P[1:-1, :-1].T, P[1:-1, 1:].T)):
        diff = (A != B) & ~((A <= 0) & (B <= 0))
        runs = {}
        for i, j in zip(*np.nonzero(diff)):
            runs.setdefault((i, int(A[i, j]), int(B[i, j])), []).append(j)
        for (i, a, b), js in runs.items():
            js.sort()
            start = prev = js[0]
            for j in js[1:] + [None]:
                if j is not None and j == prev + 1:
                    prev = j
                    continue
                out.append((axis, i * GRID, start * GRID, (prev + 1) * GRID, a, b))
                if j is not None:
                    start = prev = j
    return out

SEGS = {L: segments(raster(L)) for L in FOOTPRINT}
NAME_OF = {(k[0], ID[k]): k for k in ID}

def wall_mat(L, rid):
    if rid > 0:
        return KIND[ROOMS[NAME_OF[(L, rid)]]["kind"]][0]
    return "AB_PisoMadera" if L == 2 else "AB_MuroExterior"

# Openings registry: (L, axis, c) -> list of dict(s0, s1, z0, z1, kind)
OPEN = {}
DOOR_DEFS = []
def add_open(L, axis, c, s0, s1, z0, z1, kind):
    OPEN.setdefault((L, axis, round(c, 2)), []).append(dict(s0=s0, s1=s1, z0=z0, z1=z1, kind=kind))

WIDEN = {1.0: 1.4, 1.2: 1.5, 2.0: 2.4}   # every doorway is wider than first designed: room to move and turn
for n, (L, a, b, w, lock, at, leaf) in enumerate(DOORS):
    w = WIDEN.get(w, w)
    ida = ID[(L, a)]
    idb = 0 if b == "EXT" else ID[(L, b)]
    cands = [s for s in SEGS[L] if {s[4], s[5]} == {ida, idb} or (b == "EXT" and s[4] in (ida,) and s[5] <= 0)
             or (b == "EXT" and s[5] == ida and s[4] <= 0)]
    seg = None
    if at is not None:
        for s in cands:
            axis, c, s0, s1 = s[:4]
            p, q = (at[0], at[1]) if axis == 'x' else (at[1], at[0])
            if abs(c - p) < 0.06 and s0 <= q <= s1:
                seg, centre = s, q
                break
    else:
        seg = max(cands, key=lambda s: s[3] - s[2])
        centre = (seg[2] + seg[3]) / 2
    assert seg is not None, f"door not placed: {DOORS[n]}"
    axis, c = seg[0], seg[1]
    dh = DOUBLE_H if w >= 1.6 else DOOR_H
    add_open(L, axis, c, centre - w / 2, centre + w / 2, zl(L), zl(L) + dh, "door")
    DOOR_DEFS.append(dict(n=n, L=L, axis=axis, c=c, centre=centre, w=w, h=dh, lock=lock, leaf=leaf,
                          ext=(b == "EXT"), rooms=(a, b)))

# Windows on exterior walls of the two main floors
for L in (0, 1):
    for (axis, c, s0, s1, a, b) in SEGS[L]:
        if not ((a > 0) ^ (b > 0)) or min(a, b) != 0:
            continue
        length = s1 - s0
        n = int((length - 1.6) // 3.2)
        if n < 1:
            continue
        start = s0 + (length - (n - 1) * 3.2) / 2
        for k in range(n):
            cx = start + k * 3.2
            doors = [o for o in OPEN.get((L, axis, round(c, 2)), []) if o["kind"] == "door"]
            if any(o["s0"] - 1.0 < cx < o["s1"] + 1.0 for o in doors):
                continue
            add_open(L, axis, c, cx - 0.7, cx + 0.7, zl(L) + 0.9, zl(L) + 3.1, "window")

# Walkways that furniture must leave free: 1.3 m on both sides of every doorway, the foot of every flight
# and its arrival landing. Room.wall() and random_floor_point() avoid them; check_clearance() reports leftovers.
def clear_zones(L):
    zs = []
    for d in DOOR_DEFS:
        if d["L"] != L:
            continue
        a, b, c = d["centre"] - d["w"] / 2 - 0.15, d["centre"] + d["w"] / 2 + 0.15, d["c"]
        zs.append(((c - 1.3, a, c + 1.3, b) if d["axis"] == 'x' else (a, c - 1.3, b, c + 1.3), f"puerta {d['rooms']}"))
    for (SL, x0, x1, y0, y1, grand) in STAIRS:
        if SL == L:
            zs.append(((x0, y0 - 1.3, x1 + 0.2, y0 + 0.05), "pie de escalera"))
            if grand:   # walk past it on either side, nothing against its flanks
                zs.append(((x0 - 1.0, y0, x0, y1), "costado de escalera"))
                zs.append(((x1, y0, x1 + 1.0, y1), "costado de escalera"))
        if SL + 1 == L:
            zs.append(((x0, y1 - 0.05, x1 + 0.2, y1 + 1.2), "llegada de escalera"))
    return zs
ZONES = {L: clear_zones(L) for L in FOOTPRINT}

def blocks_path(L, x0, y0, x1, y1, pad=0.0):
    return next((why for (zx0, zy0, zx1, zy1), why in ZONES.get(L, [])
                 if x0 - pad < zx1 and x1 + pad > zx0 and y0 - pad < zy1 and y1 + pad > zy0), None)

def check_clearance():
    """Reports every furniture part standing in a walkway at body height."""
    bad = {}
    for label, mn, mx in FURNITURE_BOXES:
        L = math.floor((mn.z + 0.2) / H)
        if mx.z < zl(L) + 0.2 or mn.z > zl(L) + 1.2:
            continue   # rugs, papers, low debris, wall decoration
        why = blocks_path(L, mn.x, mn.y, mx.x, mx.y)
        if why:
            bad.setdefault((label, why), []).append((round(mn.x, 1), round(mn.y, 1)))
    for (label, why), where in bad.items():
        print(f"CLEARANCE {label} invade {why}: {len(where)} piezas, p. ej. {where[0]}")
    print(f"COPLANAR fixed {COPLANAR_FIXED[0]}")
    print(f"CLEARANCE total {len(bad)}")

def wall_z(L, ext):
    zb = zl(L) - (SLAB if ext else 0) - (0.6 if (L == 0 and ext) else 0)
    if L == 2:
        return zl(L), zl(L) + ATTIC_H
    zt = zl(L) + CEIL + (SLAB if (ext and L == 1) else 0)
    return zb, zt

def build_walls(L):
    mb = MB()
    for (axis, c, s0, s1, a, b) in SEGS[L]:
        ext = (a <= 0 or b <= 0) and L != 2
        t = EXT_T if ext else INT_T
        zb, zt = wall_z(L, ext)
        ma, mbm = wall_mat(L, a), wall_mat(L, b)
        side = {'-x': ma, '+x': mbm} if axis == 'x' else {'-y': ma, '+y': mbm}
        rest = "AB_MuroExterior" if ext else (ma if a > 0 else mbm)   # end faces show at outside corners
        ops = sorted([o for o in OPEN.get((L, axis, round(c, 2)), []) if o["s1"] > s0 and o["s0"] < s1],
                     key=lambda o: o["s0"])
        def piece(p0, p1, z0, z1):
            if axis == 'x':
                mb.box((c - t / 2, p0, z0), (c + t / 2, p1, z1), rest, side=side)
            else:
                mb.box((p0, c - t / 2, z0), (p1, c + t / 2, z1), rest, side=side)
        cur = s0 - t / 2
        for o in ops:
            piece(cur, o["s0"], zb, zt)
            if o["z0"] > zb:
                piece(o["s0"], o["s1"], zb, o["z0"])
            if o["z1"] < zt:
                piece(o["s0"], o["s1"], o["z1"], zt)
            cur = o["s1"]
        piece(cur, s1 + t / 2, zb, zt)
    return mb

# ====================================================================== floors, ceilings
def rect_minus(r, h):
    x0, y0, x1, y1 = r; hx0, hy0, hx1, hy1 = h
    if hx1 <= x0 or hx0 >= x1 or hy1 <= y0 or hy0 >= y1:
        return [r]
    out = []
    if hy0 > y0: out.append((x0, y0, x1, hy0))
    if hy1 < y1: out.append((x0, hy1, x1, y1))
    yy0, yy1 = max(y0, hy0), min(y1, hy1)
    if hx0 > x0: out.append((x0, yy0, hx0, yy1))
    if hx1 < x1: out.append((hx1, yy0, x1, yy1))
    return out

def rects_minus(rects, holes):
    for h in holes:
        rects = [p for r in rects for p in rect_minus(r, h)]
    return rects

def build_floors(L):
    mb = MB()
    for k in LEVEL_ROOMS[L]:
        r = ROOMS[k]
        fmat = KIND[r["kind"]][1]
        for (x0, y0, x1, y1) in rects_minus(r["rects"], HOLES[L]):
            mb.box((x0, y0, zl(L) - FIN), (x1, y1, zl(L)), fmat)
        if L < 2:
            for (x0, y0, x1, y1) in rects_minus(r["rects"], HOLES[L + 1]):
                mb.box((x0, y0, zl(L) + CEIL), (x1, y1, zl(L) + H - FIN), "AB_Cielo")
    if L == 0:  # plinth under the front half (no basement there) so no gap shows above the ground
        mb.box((0, 0, -0.9), (W, 10, -0.3), "AB_MuroExterior")
    return mb

def build_ramps():
    """Invisible slopes over every flight: a CharacterController climbs a smooth ramp far more reliably
    than individual steps. Unity keeps their colliders and hides the mesh (object name "Rampas")."""
    mb = MB()
    for (L, x0, x1, y0, y1, grand) in STAIRS:
        xc = (x0 + x1) / 2
        run = (y1 - y0) / int(round(H / 0.18))
        # top surface on the line through the step noses (the beam is 0.1 thick, centred on it): from the
        # floor one tread before the first riser up to the start of the last tread, already at landing level
        start = Vector((xc, y0 - run, zl(L) - 0.05))
        end = Vector((xc, y1 - run, zl(L) + H - 0.05))
        mb.beam(start, end, (x1 - x0) - 0.16, 0.1, "AB_MaderaOscura" if grand else "AB_Escalera")   # footsteps: wood or stone
    for (start, end, width) in EXTRA_RAMPS:   # the mausoleum stairs
        mb.beam(start, end, width, 0.1, "AB_Escalera")
    return mb

def build_stairs():
    mb = MB()
    for (L, x0, x1, y0, y1, grand) in STAIRS:
        n = int(round(H / 0.18)); rise = H / n; run = (y1 - y0) / n
        mat = "AB_MaderaOscura" if grand else "AB_Escalera"
        for i in range(n):
            top = zl(L) + (i + 1) * rise
            mb.box((x0, y0 + i * run, top - 0.25), (x1, y0 + (i + 1) * run + 0.02, top), mat)
        slope = Vector((0, y1 - y0, H))
        for x in (x0, x1):
            mb.beam((x, y0, zl(L) - 0.1), (x, y1, zl(L) + H - 0.1), 0.08, 0.35, mat)
        if grand:
            for x in (x0 + 0.05, x1 - 0.05):
                for i in range(0, n, 3):
                    yb = y0 + (i + 0.5) * run; zb = zl(L) + (i + 1) * rise
                    mb.box((x - 0.03, yb - 0.03, zb), (x + 0.03, yb + 0.03, zb + 0.9), "AB_MaderaOscura")
                mb.beam((x, y0, zl(L) + rise + 0.9), (x, y1, zl(L) + H + 0.9), 0.08, 0.08, "AB_MaderaOscura")
            mb.cyl((x0 - 0.1, y0 - 0.1, zl(L)), 0.15, 1.2, "AB_MaderaOscura", 8)
            mb.cyl((x1 + 0.1, y0 - 0.1, zl(L)), 0.15, 1.2, "AB_MaderaOscura", 8)
    # balustrades around the holes, except where the flight arrives
    for L, holes in HOLES.items():
        for (x0, y0, x1, y1) in holes:
            z = zl(L)
            edges = [((x1, y0), (x1, y1))]
            if x1 - x0 > 2:                           # grand stair: both sides and the far end
                edges += [((x0, y0), (x0, y1)), ((x0, y0), (x1, y0))]
            elif L == 2:
                edges += [((x0, y0), (x1, y0))]
            for (p, q) in edges:
                p, q = Vector((*p, z)), Vector((*q, z))
                length = (q - p).length
                for k in range(int(length / 0.5) + 1):
                    pt = p.lerp(q, k * 0.5 / length) if length else p
                    mb.box((pt.x - 0.03, pt.y - 0.03, z), (pt.x + 0.03, pt.y + 0.03, z + 1.0), "AB_MetalOxidado")
                mb.beam(p + Vector((0, 0, 1.0)), q + Vector((0, 0, 1.0)), 0.07, 0.07, "AB_MaderaOscura")
    return mb

# ====================================================================== openings: frames, glass, door leaves
def build_frames_and_glass():
    frames, glass = MB(), MB()
    for (L, axis, c), ops in OPEN.items():
        for o in ops:
            s0, s1, z0, z1 = o["s0"], o["s1"], o["z0"], o["z1"]
            def bx(p0, p1, q0, q1, za, zb, mat, mb):
                if axis == 'x':
                    mb.box((c + q0, p0, za), (c + q1, p1, zb), mat)
                else:
                    mb.box((p0, c + q0, za), (p1, c + q1, zb), mat)
            if o["kind"] == "door":
                for sgn in (-1, 1):   # casings on both faces
                    q0, q1 = (0.08, 0.12) if sgn > 0 else (-0.12, -0.08)
                    bx(s0 - 0.12, s0, q0, q1, z0, z1 + 0.12, "AB_MaderaPintada", frames)
                    bx(s1, s1 + 0.12, q0, q1, z0, z1 + 0.12, "AB_MaderaPintada", frames)
                    bx(s0 - 0.12, s1 + 0.12, q0, q1, z1, z1 + 0.12, "AB_MaderaPintada", frames)
            else:
                bx(s0, s1, -0.08, 0.08, z0, z0 + 0.08, "AB_MaderaPintada", frames)
                bx(s0, s1, -0.08, 0.08, z1 - 0.08, z1, "AB_MaderaPintada", frames)
                bx(s0, s0 + 0.08, -0.08, 0.08, z0, z1, "AB_MaderaPintada", frames)
                bx(s1 - 0.08, s1, -0.08, 0.08, z0, z1, "AB_MaderaPintada", frames)
                mid = (s0 + s1) / 2
                bx(mid - 0.03, mid + 0.03, -0.05, 0.05, z0, z1, "AB_MaderaPintada", frames)
                bx(s0, s1, -0.05, 0.05, z0 + 1.45, z0 + 1.5, "AB_MaderaPintada", frames)
                bx(s0 - 0.1, s1 + 0.1, -0.25, 0.25, z0 - 0.05, z0, "AB_Piedra", frames)  # sill
                bx(s0 + 0.08, s1 - 0.08, -0.01, 0.01, z0 + 0.08, z1 - 0.08, "AB_Vidrio", glass)
                if random.random() < 0.4:  # boarded up on the outside face
                    out_sign = 1 if (axis == 'x' and c > 1) or (axis == 'y' and c > 1) else -1
                    for k in range(3):
                        zc = z0 + 0.4 + k * 0.6 + random.uniform(-0.1, 0.1)
                        tilt = random.uniform(-12, 12)
                        a = Vector((s0 - 0.15, 0, zc)); b = Vector((s1 + 0.15, 0, zc + math.tan(math.radians(tilt)) * (s1 - s0)))
                        off = out_sign * (EXT_T / 2 + 0.03)
                        if axis == 'x':
                            frames.beam((c + off, a.x, a.z), (c + off, b.x, b.z), 0.03, 0.18, "AB_Banca")
                        else:
                            frames.beam((a.x, c + off, a.z), (b.x, c + off, b.z), 0.03, 0.18, "AB_Banca")
    return frames, glass

def door_leaf(length, height, flip):
    """Leaf mesh in hinge-local space: runs along +X (or -X when flip), thickness on Y, up Z."""
    mb = MB()
    sx = -1 if flip else 1
    def bx(a, b, y0, y1, z0, z1, mat):
        lo, hi = sorted((sx * a, sx * b))
        mb.box((lo, y0, z0), (hi, y1, z1), mat)
    # dark carved wood, raised panels (two columns on wide leaves), brass escutcheon and knob
    bx(0.02, length - 0.01, -0.025, 0.025, 0.01, height - 0.02, "AB_MaderaTallada")
    cols = [(0.13, length - 0.13)] if length < 0.8 else [(0.13, length / 2 - 0.05), (length / 2 + 0.05, length - 0.13)]
    for a, b in cols:
        for z0, z1 in ((0.22, 1.0), (1.2, height - 0.22)):
            for s in (-1, 1):
                y0, y1 = sorted((s * 0.025, s * 0.037))
                bx(a, b, y0, y1, z0, z1, "AB_MaderaOscura")
                y0, y1 = sorted((s * 0.037, s * 0.045))
                bx(a + 0.06, b - 0.06, y0, y1, z0 + 0.06, z1 - 0.06, "AB_MaderaTallada")
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.025, s * 0.032))
        bx(length - 0.125, length - 0.075, y0, y1, 0.82, 1.12, "AB_Oro")
        y0, y1 = sorted((s * 0.032, s * 0.075))
        bx(length - 0.115, length - 0.085, y0, y1, 0.95, 0.99, "AB_Oro")
        y0, y1 = sorted((s * 0.06, s * 0.08))
        bx(length - 0.125, length - 0.075, y0, y1, 0.945, 0.995, "AB_Oro")
    return mb

def place_doors():
    for d in DOOR_DEFS:
        if not d["leaf"]:
            continue
        L, axis, c, s, w, h = d["L"], d["axis"], d["c"], d["centre"], d["w"], d["h"]
        leaves = [(s - w / 2, False, w)] if w < 1.6 else [(s - w / 2, False, w / 2), (s + w / 2, True, w / 2)]
        for k, (hinge_s, flip, lw) in enumerate(leaves):
            mb = door_leaf(lw, h, flip)
            name = f"Puerta__{LEVEL_NAME[L]}_{d['n']:02d}_{k}" + (f"__LLAVE_{d['lock']}" if d["lock"] else "")
            if axis == 'x':   # wall along Y: rotate leaf so +X runs along +Y
                M = T(c, hinge_s, zl(L)) @ Rz(90)
                origin = (c, hinge_s, zl(L))
            else:
                M = T(hinge_s, c, zl(L))
                origin = (hinge_s, c, zl(L))
            world = MB()
            world.v = [M @ v for v in mb.v]; world.f = mb.f; world.m = mb.m
            build(name, world, "Interactivos", origin)

# ====================================================================== furniture
class Room:
    def __init__(self, key):
        r = ROOMS[key]
        self.key, self.L, self.kind = key, r["L"], r["kind"]
        self.rect = max(r["rects"], key=lambda q: (q[2] - q[0]) * (q[3] - q[1]))
        self.z = zl(self.L)
        self.used = {s: [] for s in "SNWE"}
        self.mb = MB(record=f"{LEVEL_NAME[self.L]}/{key[1]}")
        self.key_spot = None

    def side_line(self, side):
        x0, y0, x1, y1 = self.rect
        return {'S': ('y', y0, x0, x1), 'N': ('y', y1, x0, x1), 'W': ('x', x0, y0, y1), 'E': ('x', x1, y0, y1)}[side]

    def free(self, side, tall):
        axis, c, a, b = self.side_line(side)
        blocked = [(o["s0"] - 1.0, o["s1"] + 1.0) for o in OPEN.get((self.L, axis, round(c, 2)), []) if o["kind"] == "door"]
        if tall:
            blocked += [(o["s0"] - 0.1, o["s1"] + 0.1) for o in OPEN.get((self.L, axis, round(c, 2)), []) if o["kind"] == "window"]
        blocked += self.used[side]
        spans = [(a + 0.7, b - 0.7)]
        for (p, q) in blocked:
            spans = [r for (s0, s1) in spans for r in ((s0, min(s1, p)), (max(s0, q), s1)) if r[1] - r[0] > 1e-3]
        return spans

    def frame(self, side, centre):
        x0, y0, x1, y1 = self.rect
        g = 0.2
        return {'S': T(centre, y0 + g, self.z), 'N': T(centre, y1 - g, self.z) @ Rz(180),
                'W': T(x0 + g, centre, self.z) @ Rz(-90), 'E': T(x1 - g, centre, self.z) @ Rz(90)}[side]

    def wall(self, width, sides="SNWE", tall=False, depth=0.9):
        """Reserve a stretch of wall; returns the item's local frame (x across, +y into the room) or None.
        Skips spots whose footprint (width x depth) would stand in a doorway or stair walkway."""
        for side in sides:
            spans = [s for s in self.free(side, tall) if s[1] - s[0] >= width]
            random.shuffle(spans)
            for s0, s1 in spans:
                for _ in range(10):
                    pos = random.uniform(s0, s1 - width)
                    M = self.frame(side, pos + width / 2)
                    pts = [M @ Vector((x, y, 0)) for x in (-width / 2, width / 2) for y in (0.0, depth)]
                    if blocks_path(self.L, min(p.x for p in pts), min(p.y for p in pts),
                                   max(p.x for p in pts), max(p.y for p in pts)):
                        continue
                    self.used[side].append((pos - 0.1, pos + width + 0.1))
                    return M
        return None

    def at(self, fx, fy, rot=0.0):
        """Frame at a fraction of the room rectangle (inset from the walls)."""
        x0, y0, x1, y1 = self.rect
        return T(x0 + 1.3 + (x1 - x0 - 2.6) * fx, y0 + 1.3 + (y1 - y0 - 2.6) * fy, self.z) @ Rz(rot)

    def centre(self):
        x0, y0, x1, y1 = self.rect
        return Vector(((x0 + x1) / 2, (y0 + y1) / 2, self.z))

def B(mb, M, x0, y0, z0, x1, y1, z1, mat):
    mb.box((x0, y0, z0), (x1, y1, z1), mat, M)

WOODS = ("AB_Madera", "AB_MaderaOscura", "AB_MaderaTallada")

def cab_leg(mb, M, x, y, h, mat, ox, oy, s=1.0):
    """Cabriole leg in frame M: the knee bulges outwards (ox, oy = ±1), slim ankle, pad foot."""
    P = lambda a, b, c: M @ Vector((a, b, c))
    top, knee = P(x, y, h), P(x + ox * 0.03 * s, y + oy * 0.03 * s, h * 0.7)
    ankle, foot = P(x - ox * 0.012 * s, y - oy * 0.012 * s, h * 0.13), P(x + ox * 0.02 * s, y + oy * 0.02 * s, 0.0)
    mb.beam(top, knee, 0.075 * s, 0.075 * s, mat)
    mb.beam(knee, ankle, 0.05 * s, 0.05 * s, mat)
    mb.beam(ankle, foot + Vector((0, 0, 0.02 * s)), 0.038 * s, 0.038 * s, mat)
    mb.ico(foot + Vector((0, 0, 0.02 * s)), 0.032 * s, mat, 1, 1, 0.6)

def table(mb, M, w, d, h=0.76, mat="AB_Madera", y=0.0):
    """Table top with a moulded edge and an apron; turned legs in wood, square ones in metal."""
    wood = mat in WOODS
    B(mb, M, -w / 2, y, h - 0.045, w / 2, y + d, h, mat)
    if wood:
        B(mb, M, -w / 2 - 0.02, y - 0.02, h - 0.065, w / 2 + 0.02, y + d + 0.02, h - 0.04, mat)
    if w > 0.45 and d > 0.35:
        B(mb, M, -w / 2 + 0.05, y + 0.05, h - 0.15, w / 2 - 0.05, y + d - 0.05, h - 0.06, mat)
    for sx in (-1, 1):
        for yy in (y + 0.08, y + d - 0.08):
            x = sx * (w / 2 - 0.08)
            if wood:
                mb.cyl((x, yy, 0), 0.026, h - 0.06, mat, 8, M=M, rz=0.04)
                mb.ico(M @ Vector((x, yy, h * 0.3)), 0.045, mat, 1, 1, 1.4)
            else:
                B(mb, M, x - 0.03, yy - 0.03, 0, x + 0.03, yy + 0.03, h - 0.05, mat)
    return M @ Vector((0, y + d / 2, h))

def chair(mb, M, mat="AB_MaderaTallada", seat="AB_Terciopelo"):
    """Victorian side chair: padded seat, cabriole front legs, upholstered back with a carved crest."""
    if mat == "AB_MaderaOscura": mat = "AB_MaderaTallada"
    if seat == "AB_TelaRoja": seat = "AB_Terciopelo"
    B(mb, M, -0.22, 0.0, 0.42, 0.22, 0.44, 0.5, seat)
    B(mb, M, -0.21, 0.01, 0.35, 0.21, 0.43, 0.43, mat)
    for sx in (-1, 1):
        cab_leg(mb, M, sx * 0.18, 0.39, 0.36, mat, sx, 1, 0.6)
        B(mb, M, sx * 0.185 - 0.022, 0.0, 0, sx * 0.185 + 0.022, 0.045, 1.02, mat)   # back posts
    B(mb, M, -0.14, 0.006, 0.56, 0.14, 0.036, 0.94, seat)
    B(mb, M, -0.21, 0.0, 0.96, 0.21, 0.05, 1.04, mat)
    mb.ico(M @ Vector((0, 0.025, 1.06)), 0.045, mat, 1.5, 0.5, 0.8)

def sofa(mb, M, w, mat="AB_Terciopelo", wood="AB_MaderaTallada"):
    """Camel-back tufted sofa (catalogue 01): back against y = 0, seat towards +y."""
    if mat in ("AB_Tela", "AB_TelaRoja"): mat = "AB_Terciopelo"
    if wood == "AB_MaderaOscura": wood = "AB_MaderaTallada"
    d = 0.92
    B(mb, M, -w / 2 + 0.04, 0.05, 0.2, w / 2 - 0.04, d - 0.02, 0.34, wood)          # carved apron
    B(mb, M, -w / 2 + 0.02, 0.03, 0.31, w / 2 - 0.02, d, 0.36, wood)
    B(mb, M, -w / 2 + 0.15, 0.22, 0.36, w / 2 - 0.15, d - 0.02, 0.5, mat)           # cushion
    n = max(5, int(w / 0.3))
    for i in range(n):
        xa = -w / 2 + 0.1 + i * (w - 0.2) / n; xb = xa + (w - 0.2) / n
        t = ((xa + xb) / 2) / (w / 2)
        top = 0.9 + 0.22 * math.cos(t * math.pi / 2) ** 2
        B(mb, M, xa, 0.06, 0.36, xb, 0.24, top, mat)
        B(mb, M, xa - 0.004, 0.03, top - 0.02, xb + 0.004, 0.25, top + 0.05, wood)  # crest rail
    for i in range(1, n):
        x = -w / 2 + 0.1 + i * (w - 0.2) / n
        for zz in (0.58, 0.76):
            mb.ico(M @ Vector((x, 0.245, zz)), 0.017, "AB_TerciopeloOsc")
    mb.ico(M @ Vector((0, 0.13, 1.16)), 0.07, wood, 1.7, 0.45, 0.9)                 # crest carving
    for sx in (-1, 1):
        xo, xi = sx * w / 2, sx * (w / 2 - 0.16)
        B(mb, M, min(xo, xi), 0.06, 0.34, max(xo, xi), d - 0.05, 0.62, mat)
        mb.cyl((0, 0, 0), 0.09, d - 0.08, mat, 10, M=M @ T(sx * (w / 2 - 0.08), 0.05, 0.63) @ Rx(-90))   # rolled arm
        mb.ico(M @ Vector((sx * (w / 2 - 0.08), d - 0.03, 0.63)), 0.075, wood, 0.9, 0.45, 0.9)       # scroll
        for yy, oy in ((0.1, -1), (d - 0.1, 1)):
            cab_leg(mb, M, sx * (w / 2 - 0.1), yy, 0.22, wood, sx, oy, 0.9)

def armchair(mb, M, mat="AB_Terciopelo", wood="AB_MaderaTallada"):
    """Wingback armchair (catalogue 02)."""
    w, d = 0.86, 0.86
    B(mb, M, -w / 2 + 0.03, 0.05, 0.22, w / 2 - 0.03, d - 0.02, 0.36, wood)
    B(mb, M, -w / 2 + 0.13, 0.2, 0.36, w / 2 - 0.13, d - 0.03, 0.52, mat)
    B(mb, M, -w / 2 + 0.06, 0.05, 0.36, w / 2 - 0.06, 0.22, 1.14, mat)
    B(mb, M, -w / 2 + 0.04, 0.03, 1.12, w / 2 - 0.04, 0.23, 1.18, wood)
    mb.ico(M @ Vector((0, 0.13, 1.21)), 0.06, wood, 1.5, 0.45, 0.9)
    for x in (-0.18, 0.0, 0.18):
        for zz in (0.62, 0.86):
            mb.ico(M @ Vector((x, 0.225, zz)), 0.016, "AB_TerciopeloOsc")
    for sx in (-1, 1):
        xo, xi = sx * w / 2, sx * (w / 2 - 0.13)
        B(mb, M, min(xo, xi), 0.06, 0.36, max(xo, xi), d - 0.05, 0.6, mat)
        mb.cyl((0, 0, 0), 0.075, d - 0.1, mat, 10, M=M @ T(sx * (w / 2 - 0.065), 0.06, 0.62) @ Rx(-90))
        B(mb, M, min(xo, xi), 0.05, 0.62, max(xo, xi), 0.42, 1.08, mat)             # wing
        for yy, oy in ((0.1, -1), (d - 0.1, 1)):
            cab_leg(mb, M, sx * (w / 2 - 0.09), yy, 0.22, wood, sx, oy, 0.85)

def coffee_table(mb, M, w=1.3, d=0.7, h=0.48, wood="AB_MaderaTallada"):
    """Carved centre table (catalogue 03), centred on M; returns its top centre."""
    B(mb, M, -w / 2, -d / 2, h - 0.04, w / 2, d / 2, h, wood)
    B(mb, M, -w / 2 - 0.03, -d / 2 - 0.03, h - 0.07, w / 2 + 0.03, d / 2 + 0.03, h - 0.035, wood)
    B(mb, M, -w / 2 + 0.06, -d / 2 + 0.06, h - 0.16, w / 2 - 0.06, d / 2 - 0.06, h - 0.07, wood)
    for sy in (-1, 1):
        mb.ico(M @ Vector((0, sy * (d / 2 - 0.05), h - 0.14)), 0.05, wood, 1.6, 0.4, 0.8)
    for sx in (-1, 1):
        for sy in (-1, 1):
            cab_leg(mb, M, sx * (w / 2 - 0.09), sy * (d / 2 - 0.09), h - 0.07, wood, sx, sy, 0.8)
    return M @ Vector((0, 0, h))

def table_lamp(mb, M, s=1.0):
    """Brass table lamp with a fringed shade (catalogue 09); M sits on the surface."""
    mb.cyl((0, 0, 0), 0.08 * s, 0.03 * s, "AB_Oro", 12, M=M)
    mb.cyl((0, 0, 0.03 * s), 0.05 * s, 0.12 * s, "AB_Oro", 10, M=M, rz=0.022 * s)
    mb.ico(M @ Vector((0, 0, 0.21 * s)), 0.07 * s, "AB_Oro", 1, 1, 1.15)
    mb.cyl((0, 0, 0.27 * s), 0.016 * s, 0.14 * s, "AB_Oro", 8, M=M)
    mb.cyl((0, 0, 0.36 * s), 0.21 * s, 0.24 * s, "AB_PantallaLampara", 12, M=M, rz=0.11 * s)
    mb.cyl((0, 0, 0.33 * s), 0.215 * s, 0.035 * s, "AB_Oro", 12, M=M)          # fringe band
    mb.ico(M @ Vector((0, 0, 0.62 * s)), 0.025 * s, "AB_Oro")

def bankers_lamp(mb, M):
    mb.cyl((0, 0, 0), 0.08, 0.025, "AB_Oro", 12, M=M)
    mb.cyl((0, 0, 0.025), 0.012, 0.28, "AB_Oro", 8, M=M)
    mb.cyl((0, 0, 0), 0.065, 0.32, "AB_VidrioVerde", 10, M=M @ T(-0.16, 0.02, 0.33) @ Ry(90), rz=0.05)

MIRRORS = [0]
def mirror_marker(M, w, h, centre, out=0.4):
    """Where a mirror glass is (Espejo__NN__WxH, its centre) and which way it faces (EspejoN__NN, in front of
    it): Unity puts the mirror jumpscare there."""
    MIRRORS[0] += 1
    n = MIRRORS[0]
    c = M @ Vector(centre)
    empty(f"Espejo__{n:02d}__{int(w * 100)}x{int(h * 100)}", c, "Interactivos")
    empty(f"EspejoN__{n:02d}", M @ (Vector(centre) + Vector((0, out, 0))), "Interactivos")

def mirror(mb, M, w=0.7, h=1.0, z=1.0, y=0.0):
    """Gilded, cracked wall mirror (catalogue 10). Back against y, facing +y."""
    g, f = "AB_Oro", 0.08
    B(mb, M, -w / 2, y, z, w / 2, y + 0.05, z + f, g)
    B(mb, M, -w / 2, y, z + h - f, w / 2, y + 0.05, z + h, g)
    B(mb, M, -w / 2, y, z, -w / 2 + f, y + 0.05, z + h, g)
    B(mb, M, w / 2 - f, y, z, w / 2, y + 0.05, z + h, g)
    mb.ico(M @ Vector((0, y + 0.03, z + h + 0.06)), 0.11, g, 1.6, 0.35, 0.9)
    mb.ico(M @ Vector((0, y + 0.03, z - 0.03)), 0.07, g, 1.5, 0.35, 0.7)
    for sx in (-1, 1):
        for zz in (z, z + h):
            mb.ico(M @ Vector((sx * w / 2, y + 0.03, zz)), 0.05, g, 1, 0.5, 1)
    B(mb, M, -w / 2 + f, y + 0.015, z + f, w / 2 - f, y + 0.03, z + h - f, "AB_Espejo")
    mirror_marker(M, w - 2 * f, h - 2 * f, (0, y + 0.032, z + h / 2))
    c = Vector((random.uniform(-w / 5, w / 5), y + 0.031, z + h * random.uniform(0.35, 0.65)))
    for _ in range(6):   # cracks from an impact point
        a = random.uniform(0, 2 * math.pi)
        e = c + Vector((math.cos(a) * (w / 2 - f), 0, math.sin(a) * (h / 2 - f)))
        e.x = max(-w / 2 + f, min(w / 2 - f, e.x)); e.z = max(z + f, min(z + h - f, e.z))
        mb.beam(M @ c, M @ e, 0.006, 0.003, "AB_Negro")

def photo_frame(mb, M, img, w, h, z, y=0.0):
    """Framed photograph hanging on a wall (back at y, facing +y), the real image inside a gilded frame."""
    f = 0.06
    for (a, b, c, d) in ((-w / 2 - f, w / 2 + f, z - f, z), (-w / 2 - f, w / 2 + f, z + h, z + h + f),
                         (-w / 2 - f, -w / 2, z, z + h), (w / 2, w / 2 + f, z, z + h)):
        B(mb, M, a, y, c, b, y + 0.05, d, "AB_Oro")
    B(mb, M, -w / 2, y, z, w / 2, y + 0.02, z + h, "AB_MaderaOscura")
    q = y + 0.021
    # seen from +y the viewer's left is +x: bottom-left, bottom-right, top-right, top-left
    mb.photo([(w / 2, q, z), (-w / 2, q, z), (-w / 2, q, z + h), (w / 2, q, z + h)], img, M)

def bench(mb, M, w):
    B(mb, M, -w / 2, -0.2, 0.36, w / 2, 0.2, 0.47, "AB_Terciopelo")
    B(mb, M, -w / 2 + 0.03, -0.18, 0.3, w / 2 - 0.03, 0.18, 0.37, "AB_MaderaTallada")
    for sx in (-1, 1):
        for sy in (-1, 1):
            cab_leg(mb, M, sx * (w / 2 - 0.08), sy * 0.12, 0.31, "AB_MaderaTallada", sx, sy, 0.7)

def desk(mb, M, w=1.7, d=0.85, h=0.78, wood="AB_MaderaTallada"):
    """Pedestal writing desk with drawers and a banker's lamp (catalogue 05). The writer sits on +y.
    Returns a free spot on the top."""
    B(mb, M, -w / 2, 0, h - 0.045, w / 2, d, h, wood)
    B(mb, M, -w / 2 - 0.025, -0.025, h - 0.07, w / 2 + 0.025, d + 0.025, h - 0.04, wood)
    for sx in (-1, 1):
        xa, xb = sorted((sx * (w / 2 - 0.46), sx * (w / 2 - 0.03)))
        B(mb, M, xa - 0.02, 0.02, 0, xb + 0.02, d - 0.02, 0.07, wood)                 # plinth
        B(mb, M, xa, 0.05, 0.07, xb, d - 0.05, h - 0.07, wood)
        for k in range(3):
            z0 = 0.1 + k * (h - 0.2) / 3
            B(mb, M, xa + 0.03, d - 0.05, z0 + 0.02, xb - 0.03, d - 0.03, z0 + (h - 0.2) / 3 - 0.02, "AB_MaderaOscura")
            mb.ico(M @ Vector(((xa + xb) / 2, d - 0.02, z0 + (h - 0.2) / 6)), 0.018, "AB_Oro")
    B(mb, M, -w / 2 + 0.46, 0.04, 0.3, w / 2 - 0.46, 0.08, h - 0.07, wood)           # modesty panel
    B(mb, M, -w / 2 + 0.48, d - 0.06, h - 0.17, w / 2 - 0.48, d - 0.03, h - 0.08, "AB_MaderaOscura")
    bankers_lamp(mb, M @ T(w / 2 - 0.3, 0.22, h))
    B(mb, M, -0.3, 0.3, h, 0.1, 0.62, h + 0.004, "AB_Sabana")                       # papers
    return M @ Vector((-w / 2 + 0.35, d / 2 + 0.05, h))

BOOKS = ["AB_TelaRoja", "AB_TelaAzul", "AB_TelaVerde", "AB_TelaAmarilla", "AB_Negro", "AB_Carton"]
def bookshelf(mb, M, w, h=2.4, d=0.38, full=0.8):
    mat = "AB_MaderaOscura"
    B(mb, M, -w / 2, 0, 0, -w / 2 + 0.04, d, h, mat)
    B(mb, M, w / 2 - 0.04, 0, 0, w / 2, d, h, mat)
    B(mb, M, -w / 2, 0, 0, w / 2, 0.02, h, mat)
    z = 0.05
    while z < h - 0.1:
        B(mb, M, -w / 2, 0, z, w / 2, d, z + 0.03, mat)
        x = -w / 2 + 0.06
        while x < w / 2 - 0.1:
            run = random.uniform(0.12, 0.45)
            if random.random() < full:
                hh = random.uniform(0.2, 0.3)
                B(mb, M, x, 0.04, z + 0.03, min(x + run, w / 2 - 0.06), d - 0.05, z + 0.03 + hh, random.choice(BOOKS))
            x += run + random.uniform(0.0, 0.08)
        z += 0.4
    B(mb, M, -w / 2, 0, h - 0.03, w / 2, d, h, mat)
    # catalogue 04: plinth, fluted side pilasters and a stepped crown in carved wood
    t = "AB_MaderaTallada"
    B(mb, M, -w / 2 - 0.02, 0, 0, w / 2 + 0.02, d + 0.03, 0.05, t)
    for sx in (-1, 1):
        B(mb, M, sx * w / 2 - 0.05, d - 0.01, 0.05, sx * w / 2 + 0.05, d + 0.025, h, t)
        mb.ico(M @ Vector((sx * w / 2, d + 0.02, h - 0.12)), 0.04, t, 1, 0.5, 1.2)
    B(mb, M, -w / 2 - 0.04, -0.01, h, w / 2 + 0.04, d + 0.04, h + 0.06, t)
    B(mb, M, -w / 2 - 0.07, -0.01, h + 0.06, w / 2 + 0.07, d + 0.07, h + 0.12, t)
    if w > 1.3 and h > 2.0:
        mb.ico(M @ Vector((0, d + 0.04, h + 0.17)), 0.1, t, 2.0, 0.3, 0.8)

def fireplace(mb, M):
    B(mb, M, -1.0, 0, 0, 1.0, 0.55, 1.25, "AB_Piedra")
    B(mb, M, -0.55, 0.25, 0.05, 0.55, 0.56, 0.85, "AB_Carbon")
    B(mb, M, -1.15, 0, 1.25, 1.15, 0.65, 1.33, "AB_MaderaOscura")
    B(mb, M, -0.7, 0, 1.33, 0.7, 0.4, CEIL, "AB_Piedra")
    for k in range(4):
        B(mb, M, -0.4 + k * 0.2, 0.3, 0.05, -0.3 + k * 0.2, 0.5, 0.15, "AB_Tronco")

def bed_obj(room, M, w, l, tag):
    """Bed with clearance underneath: a hiding spot."""
    """Carved bed (catalogue 06): tall arched headboard, turned posts, red throw. Clear underneath: a hiding spot."""
    mb = MB(record=f"{LEVEL_NAME[room.L]}/{room.key[1]}")
    wd, dk = "AB_MaderaTallada", "AB_MaderaOscura"
    hb = 1.6 if w > 1.2 else 1.3
    n = 6
    for i in range(n):   # arched headboard
        xa = -w / 2 + 0.06 + i * (w - 0.12) / n; xb = xa + (w - 0.12) / n
        t = ((xa + xb) / 2) / (w / 2)
        top = hb - 0.2 + 0.22 * math.cos(t * math.pi / 2) ** 2
        B(mb, M, xa, 0.0, 0.3, xb, 0.07, top, wd)
        B(mb, M, xa - 0.003, -0.01, top - 0.02, xb + 0.003, 0.08, top + 0.04, dk)
    B(mb, M, -w / 2 + 0.2, 0.07, 0.75, w / 2 - 0.2, 0.09, hb - 0.4, dk)
    mb.ico(M @ Vector((0, 0.05, hb + 0.08)), 0.09, wd, 1.8, 0.4, 0.9)
    for (y, ph) in ((0.035, hb), (l - 0.035, 1.0)):
        for x in (-w / 2 + 0.035, w / 2 - 0.035):
            mb.cyl((x, y, 0), 0.04, ph, wd, 8, M=M)
            for zz in (0.25, ph * 0.6):
                mb.ico(M @ Vector((x, y, zz)), 0.055, wd, 1, 1, 0.7)
            mb.ico(M @ Vector((x, y, ph + 0.05)), 0.06, wd, 1, 1, 1.3)
    B(mb, M, -w / 2 + 0.06, l - 0.07, 0.3, w / 2 - 0.06, l, 0.85, wd)               # footboard
    B(mb, M, -w / 2 + 0.15, l - 0.085, 0.4, w / 2 - 0.15, l - 0.07, 0.75, dk)
    for x in (-w / 2, w / 2 - 0.07):
        B(mb, M, x, 0.07, 0.3, x + 0.07, l - 0.07, 0.45, wd)                            # side rails
    B(mb, M, -w / 2 + 0.06, 0.08, 0.45, w / 2 - 0.06, l - 0.08, 0.66, "AB_Sabana")
    for px in ([0.0] if w < 1.2 else [-w / 4, w / 4]):
        mb.ico(M @ Vector((px, 0.32, 0.72)), 0.22, "AB_Sabana", min(1.0, w / 2 / 0.22 * 0.8), 0.6, 0.35)
    throw = random.choice(["AB_Terciopelo", "AB_Terciopelo", "AB_TerciopeloOsc", "AB_TelaAzul"])
    B(mb, M, -w / 2 + 0.04, l * 0.45, 0.66, w / 2 - 0.04, l - 0.09, 0.71, throw)
    for sx in (-1, 1):
        B(mb, M, sx * (w / 2 - 0.02) - 0.02, l * 0.45, 0.38, sx * (w / 2 - 0.02) + 0.02, l - 0.09, 0.71, throw)
    hide(room, mb, M, tag, exit_y=None, side_exit=w / 2 + 0.6, length=l)

def wardrobe_obj(room, M, w, tag):
    """Armoire (catalogue 07): plinth, two panelled doors (one ajar), brass pulls, carved crown."""
    mb = MB(record=f"{LEVEL_NAME[room.L]}/{room.key[1]}")
    d, h = 0.65, 2.2
    wd, dk = "AB_MaderaTallada", "AB_MaderaOscura"
    B(mb, M, -w / 2, 0, 0, w / 2, 0.03, h, dk)
    B(mb, M, -w / 2, 0, 0, -w / 2 + 0.04, d, h, wd)
    B(mb, M, w / 2 - 0.04, 0, 0, w / 2, d, h, wd)
    B(mb, M, -w / 2, 0, h - 0.04, w / 2, d, h, wd)
    B(mb, M, -w / 2 - 0.03, 0, 0, w / 2 + 0.03, d + 0.03, 0.12, wd)                   # plinth
    for xa, xb in ((-w / 2 + 0.04, -0.01), (0.03, w / 2 - 0.04)):                      # doors (one ajar gap)
        B(mb, M, xa, d - 0.03, 0.12, xb, d, h - 0.04, wd)
        for z0, z1 in ((0.25, 1.0), (1.15, h - 0.2)):
            B(mb, M, xa + 0.07, d, z0, xb - 0.07, d + 0.012, z1, dk)
            B(mb, M, xa + 0.12, d + 0.012, z0 + 0.05, xb - 0.12, d + 0.02, z1 - 0.05, wd)
    for x in (-0.06, 0.08):
        B(mb, M, x - 0.012, d, 1.0, x + 0.012, d + 0.04, 1.2, "AB_Oro")
    B(mb, M, -w / 2 - 0.05, -0.02, h, w / 2 + 0.05, d + 0.05, h + 0.07, wd)            # stepped crown
    B(mb, M, -w / 2 - 0.08, -0.03, h + 0.07, w / 2 + 0.08, d + 0.08, h + 0.14, wd)
    mb.ico(M @ Vector((0, d + 0.03, h + 0.24)), 0.13, wd, 1.8, 0.3, 0.8)
    hide(room, mb, M, tag, exit_y=d + 0.7)

HIDE_N = [0]
def hide(room, mb, M, tag, exit_y=None, side_exit=None, length=None):
    HIDE_N[0] += 1
    hid = f"{tag}{HIDE_N[0]:02d}"
    pivot = M @ Vector((0, 0, 0))
    build(f"Escondite__{hid}", mb, "Interactivos", pivot)
    if exit_y is not None:
        exit_p = M @ Vector((0, exit_y, 0))
    else:
        exit_p = M @ Vector((side_exit, length * 0.5, 0))
    empty(f"Salida__{hid}", exit_p, "Interactivos")

# ---------------------------------------------------------------- recognisable fixtures (kitchen, bath, laundry...)
def knob(mb, M, x, y, z, mat="AB_Oro", r=0.018):
    mb.ico(M @ Vector((x, y, z)), r, mat)

def out_cyl(mb, M, x, y, z, r, h, mat, n=12):
    """Cylinder pointing out of the wall (+y): dials, gauges, washer doors, clock faces."""
    mb.cyl((0, 0, 0), r, h, mat, n, M=M @ T(x, y, z) @ Rx(-90))

def side_cyl(mb, M, x, y, z, r, l, mat, n=10):
    """Cylinder lying along +x: rounded tops, rails, rollers."""
    mb.cyl((0, 0, 0), r, l, mat, n, M=M @ T(x, y, z) @ Ry(90))

def faucet(mb, M, x, y, z, reach=0.18, taps=True):
    """Chrome gooseneck tap rising at (x, y, z) and curving out over +y, with two cross handles."""
    mb.cyl((x, y, z), 0.018, 0.3, "AB_Cromo", 8, M=M)
    mb.beam(M @ Vector((x, y, z + 0.3)), M @ Vector((x, y + reach, z + 0.3)), 0.028, 0.028, "AB_Cromo")
    mb.beam(M @ Vector((x, y + reach, z + 0.31)), M @ Vector((x, y + reach + 0.02, z + 0.2)), 0.024, 0.024, "AB_Cromo")
    if taps:
        for dx in (-0.11, 0.11):
            mb.cyl((x + dx, y, z), 0.014, 0.07, "AB_Cromo", 6, M=M)
            B(mb, M, x + dx - 0.035, y - 0.008, z + 0.07, x + dx + 0.035, y + 0.008, z + 0.085, "AB_Cromo")
            B(mb, M, x + dx - 0.008, y - 0.035, z + 0.07, x + dx + 0.008, y + 0.035, z + 0.085, "AB_Cromo")

def basin(mb, M, x0, y0, x1, y1, ztop, depth, mat="AB_Porcelana", wall=0.025):
    """An open box (sink, washtub): bottom, four walls and murky water near the bottom."""
    B(mb, M, x0, y0, ztop - depth, x1, y1, ztop - depth + 0.02, mat)
    B(mb, M, x0, y0, ztop - depth, x0 + wall, y1, ztop, mat)
    B(mb, M, x1 - wall, y0, ztop - depth, x1, y1, ztop, mat)
    B(mb, M, x0, y0, ztop - depth, x1, y0 + wall, ztop, mat)
    B(mb, M, x0, y1 - wall, ztop - depth, x1, y1, ztop, mat)
    B(mb, M, x0 + wall, y0 + wall, ztop - depth + 0.02, x1 - wall, y1 - wall, ztop - depth + 0.05, "AB_Agua")

def kitchen_base(mb, M, w, sink=False, splash=True):
    """Base cabinets: toe kick, a drawer and a panelled door per 50 cm with brass knobs, marble top
    (with a porcelain sink and gooseneck tap if asked) and a tiled backsplash."""
    d, h = 0.6, 0.9
    B(mb, M, -w / 2, 0.0, 0, w / 2, d - 0.07, 0.1, "AB_Negro")
    B(mb, M, -w / 2, 0.0, 0.1, w / 2, d - 0.02, h - 0.04, "AB_MaderaPintada")
    n = max(1, round(w / 0.5)); cw = w / n
    for i in range(n):
        xa = -w / 2 + i * cw + 0.012; xb = xa + cw - 0.024
        B(mb, M, xa, d - 0.02, h - 0.22, xb, d, h - 0.06, "AB_MaderaPintada")          # drawer
        B(mb, M, (xa + xb) / 2 - 0.06, d, h - 0.15, (xa + xb) / 2 + 0.06, d + 0.02, h - 0.13, "AB_Oro")
        B(mb, M, xa, d - 0.02, 0.13, xb, d, h - 0.25, "AB_MaderaPintada")              # door
        B(mb, M, xa + 0.05, d, 0.18, xb - 0.05, d + 0.012, h - 0.3, "AB_Madera")       # raised panel
        knob(mb, M, xb - 0.06 if i % 2 == 0 else xa + 0.06, d + 0.015, h - 0.32)
    if sink:
        sx0, sx1, sy0, sy1 = -0.34, 0.34, 0.1, 0.52
        top = "AB_Marmol"
        B(mb, M, -w / 2 - 0.02, 0, h - 0.04, sx0, d + 0.03, h, top)
        B(mb, M, sx1, 0, h - 0.04, w / 2 + 0.02, d + 0.03, h, top)
        B(mb, M, sx0, 0, h - 0.04, sx1, sy0, h, top)
        B(mb, M, sx0, sy1, h - 0.04, sx1, d + 0.03, h, top)
        basin(mb, M, sx0, sy0, sx1, sy1, h, 0.22)
        faucet(mb, M, 0, 0.05, h)
        B(mb, M, sx0 + 0.05, sy0 + 0.08, h - 0.17, sx0 + 0.3, sy0 + 0.33, h - 0.15, "AB_Blanco")   # a dirty plate
    else:
        B(mb, M, -w / 2 - 0.02, 0, h - 0.04, w / 2 + 0.02, d + 0.03, h, "AB_Marmol")
    if splash:
        B(mb, M, -w / 2, 0, h, w / 2, 0.015, h + 0.5, "AB_PisoAzulejo")
    return M @ Vector((0, 0.3, h))

def kitchen_upper(mb, M, w):
    """Wall cupboards with glazed doors, knobs and a cornice."""
    z0, z1, d = 1.45, 2.2, 0.34
    B(mb, M, -w / 2, 0, z0, w / 2, d - 0.02, z1, "AB_MaderaPintada")
    n = max(1, round(w / 0.5)); cw = w / n
    for i in range(n):
        xa = -w / 2 + i * cw + 0.012; xb = xa + cw - 0.024
        B(mb, M, xa, d - 0.02, z0 + 0.02, xb, d, z1 - 0.02, "AB_MaderaPintada")
        B(mb, M, xa + 0.05, d, z0 + 0.08, xb - 0.05, d + 0.006, z1 - 0.08, "AB_Vidrio")
        B(mb, M, (xa + xb) / 2 - 0.004, d, z0 + 0.08, (xa + xb) / 2 + 0.004, d + 0.008, z1 - 0.08, "AB_MaderaPintada")
        knob(mb, M, xb - 0.05 if i % 2 == 0 else xa + 0.05, d + 0.015, z0 + 0.1)
        for k in range(3):   # jars behind the glass
            mb.cyl((xa + 0.09 + k * (cw - 0.18) / 2, d - 0.15, z0 + 0.03), 0.045, 0.16, random.choice(["AB_Vidrio", "AB_VidrioVerde", "AB_Blanco"]), 8, M=M)
    B(mb, M, -w / 2 - 0.02, 0, z1, w / 2 + 0.02, d + 0.04, z1 + 0.06, "AB_MaderaPintada")

def counter(mb, M, w, sink=False):
    top = kitchen_base(mb, M, w, sink)
    kitchen_upper(mb, M, w)
    return top

def stove(mb, M, w=0.95):
    """Old cast-iron range: enamelled body on legs, oven door with window and bar handle, warming cupboard,
    knobs, four burners with grates, a pot, a high back with a shelf and clock, and the flue to the ceiling."""
    d, h = 0.65, 0.9
    for x in (-w / 2 + 0.06, w / 2 - 0.06):
        for y in (0.08, d - 0.06):
            mb.cyl((x, y, 0), 0.035, 0.14, "AB_Hierro", 6, M=M, rz=0.025)
    B(mb, M, -w / 2, 0, 0.14, w / 2, d, h, "AB_Esmalte")
    B(mb, M, -w / 2 - 0.01, 0, 0.14, w / 2 + 0.01, d + 0.01, 0.2, "AB_Hierro")             # base band
    B(mb, M, -w / 2 + 0.05, d, 0.24, 0.06, d + 0.03, 0.74, "AB_Esmalte")                    # oven door
    B(mb, M, -w / 2 + 0.12, d + 0.03, 0.42, -0.01, d + 0.035, 0.64, "AB_Negro")            # window
    mb.beam(M @ Vector((-w / 2 + 0.09, d + 0.07, 0.7)), M @ Vector((0.02, d + 0.07, 0.7)), 0.022, 0.022, "AB_Cromo")
    for x in (-w / 2 + 0.1, 0.01):
        B(mb, M, x - 0.01, d + 0.03, 0.69, x + 0.01, d + 0.07, 0.71, "AB_Cromo")
    for z0, z1 in ((0.24, 0.47), (0.51, 0.74)):                                             # warming cupboards
        B(mb, M, 0.1, d, z0, w / 2 - 0.05, d + 0.025, z1, "AB_Esmalte")
        B(mb, M, w / 2 - 0.12, d + 0.025, (z0 + z1) / 2 - 0.05, w / 2 - 0.1, d + 0.05, (z0 + z1) / 2 + 0.05, "AB_Cromo")
    for k in range(5):                                                                       # knobs
        out_cyl(mb, M, -w / 2 + 0.12 + k * (w - 0.24) / 4, d, 0.82, 0.025, 0.035, "AB_Negro", 8)
    B(mb, M, -w / 2 - 0.01, 0, h, w / 2 + 0.01, d + 0.01, h + 0.03, "AB_Hierro")             # cooktop
    for bx in (-0.22, 0.22):
        for by in (0.2, 0.47):
            mb.cyl((bx, by, h + 0.03), 0.1, 0.015, "AB_Negro", 12, M=M)
            mb.beam(M @ Vector((bx - 0.11, by, h + 0.05)), M @ Vector((bx + 0.11, by, h + 0.05)), 0.015, 0.015, "AB_Hierro")
            mb.beam(M @ Vector((bx, by - 0.11, h + 0.05)), M @ Vector((bx, by + 0.11, h + 0.05)), 0.015, 0.015, "AB_Hierro")
    mb.cyl((-0.22, 0.47, h + 0.06), 0.12, 0.15, "AB_Acero", 12, M=M)                         # a pot with its lid
    mb.cyl((-0.22, 0.47, h + 0.21), 0.125, 0.015, "AB_Acero", 12, M=M, rz=0.04)
    B(mb, M, -w / 2, 0, h + 0.03, w / 2, 0.06, h + 0.6, "AB_Esmalte")                         # high back
    B(mb, M, -w / 2 - 0.02, 0, h + 0.6, w / 2 + 0.02, 0.22, h + 0.63, "AB_Esmalte")          # shelf
    out_cyl(mb, M, 0, 0.06, h + 0.36, 0.09, 0.02, "AB_Cromo", 16)                             # clock
    out_cyl(mb, M, 0, 0.065, h + 0.36, 0.08, 0.02, "AB_Blanco", 16)
    mb.beam(M @ Vector((0, 0.09, h + 0.36)), M @ Vector((0.05, 0.09, h + 0.39)), 0.008, 0.004, "AB_Negro")
    mb.beam(M @ Vector((0, 0.09, h + 0.36)), M @ Vector((-0.02, 0.09, h + 0.42)), 0.008, 0.004, "AB_Negro")
    mb.cyl((0.25, 0.12, h + 0.63), 0.08, CEIL - h - 0.68, "AB_Hierro", 10, M=M)               # flue
    for b in (0.06, 0.12):
        mb.cyl((-0.2 + b, 0.1, h + 0.63), 0.03, 0.12, random.choice(["AB_Vidrio", "AB_Blanco"]), 8, M=M)

def fridge(mb, M, w=0.76):
    """A 1950s refrigerator: rounded enamel body, chrome lever handles, freezer line, badge and kick plate."""
    d, h = 0.7, 1.72
    B(mb, M, -w / 2 + 0.04, 0.04, 0, w / 2 - 0.04, d - 0.06, 0.08, "AB_Negro")
    B(mb, M, -w / 2, 0, 0.08, w / 2, d, h - 0.09, "AB_Esmalte")
    B(mb, M, -w / 2, 0.09, h - 0.09, w / 2, d - 0.09, h, "AB_Esmalte")
    for y in (0.09, d - 0.09):
        side_cyl(mb, M, -w / 2, y, h - 0.09, 0.09, w, "AB_Esmalte", 12)
    for x in (-w / 2 + 0.02, w / 2 - 0.02):                                                 # door edges
        B(mb, M, x - 0.006, d, 0.1, x + 0.006, d + 0.006, h - 0.1, "AB_Cromo")
    B(mb, M, -w / 2 + 0.02, d, 1.2, w / 2 - 0.02, d + 0.006, 1.215, "AB_Negro")             # freezer door line
    for z0, z1 in ((0.85, 1.12), (1.3, 1.5)):                                               # lever handles
        B(mb, M, w / 2 - 0.13, d, z0, w / 2 - 0.09, d + 0.05, z1, "AB_Cromo")
        B(mb, M, w / 2 - 0.13, d + 0.05, z0, w / 2 - 0.09, d + 0.07, z0 + 0.05, "AB_Cromo")
    B(mb, M, -0.1, d, 1.42, 0.08, d + 0.008, 1.46, "AB_Cromo")                              # badge
    B(mb, M, -w / 2 + 0.05, d, 0.1, w / 2 - 0.05, d + 0.008, 0.16, "AB_Cromo")              # kick plate grille

def stool(mb, p):
    mb.cyl(p, 0.17, 0.05, "AB_Cuero", 12, rz=0.16)
    for a in range(4):
        ang = a * math.pi / 2 + 0.4
        q = Vector((p[0] + 0.2 * math.cos(ang), p[1] + 0.2 * math.sin(ang), p[2] - 0.68))
        mb.beam(q, Vector((p[0] + 0.1 * math.cos(ang), p[1] + 0.1 * math.sin(ang), p[2])), 0.025, 0.025, "AB_Cromo")
    mb.cyl((p[0], p[1], p[2] - 0.4), 0.17, 0.02, "AB_Cromo", 10)

def shelf_metal(mb, M, w, h=2.0, boxes=True):
    for x in (-w / 2, w / 2 - 0.04):
        for y in (0, 0.46):
            B(mb, M, x, y, 0, x + 0.04, y + 0.04, h, "AB_Acero")
    for z in (0.1, 0.6, 1.1, 1.6, h - 0.03):
        B(mb, M, -w / 2, 0, z, w / 2, 0.5, z + 0.03, "AB_Acero")
        if boxes and z < h - 0.1:
            x = -w / 2 + 0.05
            while x < w / 2 - 0.3:
                bw = random.uniform(0.25, 0.45)
                if random.random() < 0.7:
                    B(mb, M, x, 0.03, z + 0.03, x + bw, 0.47, z + 0.03 + random.uniform(0.2, 0.4), "AB_Carton")
                x += bw + 0.05

def toppled_chair(mb, p, rot):
    M = T(*p) @ Rz(rot) @ Matrix.Rotation(math.radians(90), 4, 'X') @ T(0, -0.5, 0)
    chair(mb, M)

def over_hole(L, x, y, margin=0.8):
    """True if (x, y) is on or next to a stair opening of level L (nothing may float over the void)."""
    return any(hx0 - margin < x < hx1 + margin and hy0 - margin < y < hy1 + margin for (hx0, hy0, hx1, hy1) in HOLES[L])

def random_floor_point(room, inset):
    x0, y0, x1, y1 = room.rect
    for _ in range(30):
        x, y = random.uniform(x0 + inset, x1 - inset), random.uniform(y0 + inset, y1 - inset)
        if not over_hole(room.L, x, y) and not blocks_path(room.L, x - 0.6, y - 0.6, x + 0.6, y + 0.6):
            return (x, y, room.z)
    return None

def debris(mb, room, n):
    for _ in range(max(2, int(n * 0.55))):   # thinned out: the floor stays readable and walkable
        p = random_floor_point(room, 0.6)
        if p is None:
            continue
        kind = random.random()
        M = T(*p) @ Rz(random.uniform(0, 360))
        if kind < 0.45:   # plank
            B(mb, M, -random.uniform(0.4, 1.2), -0.06, 0, random.uniform(0.2, 0.8), 0.06, 0.03, random.choice(["AB_PisoMadera", "AB_Banca"]))
        elif kind < 0.75:  # plaster chunks
            for _ in range(3):
                s = random.uniform(0.05, 0.2)
                q = Vector((random.uniform(-0.3, 0.3), random.uniform(-0.3, 0.3), 0))
                B(mb, M @ T(*q) @ Rz(random.uniform(0, 90)), -s, -s, 0, s, s, s * 0.6, "AB_Piedra")
        else:              # paper / cloth scraps
            B(mb, M, -0.2, -0.15, 0, 0.2, 0.15, 0.005, random.choice(["AB_Sabana", "AB_Carton", "AB_Cortina"]))

def painting(room, side=None):
    for s in (side or random.sample("SNWE", 4)):
        spans = [p for p in room.free(s, True) if p[1] - p[0] > 1.2]
        if spans:
            s0, s1 = random.choice(spans)
            c = random.uniform(s0 + 0.5, s1 - 0.5)
            M = room.frame(s, c) @ T(0, -0.07, 0) @ Matrix.Rotation(math.radians(random.uniform(-6, 6)), 4, 'Y')
            w, h = random.uniform(0.7, 1.1), random.uniform(0.6, 1.2)
            B(room.mb, M, -w / 2, 0.05, 1.5, w / 2, 0.09, 1.5 + h, random.choice(["AB_Oro", "AB_MaderaTallada"]))
            B(room.mb, M, -w / 2 + 0.06, 0.09, 1.56, w / 2 - 0.06, 0.1, 1.5 + h - 0.06, random.choice(["AB_TelaRoja", "AB_Tela", "AB_Negro", "AB_TelaVerde"]))
            return

def rug(room, w, l, M=None, mat="AB_Alfombra"):
    M = M or T(*room.centre())
    B(room.mb, M, -w / 2, -l / 2, 0, w / 2, l / 2, 0.012, mat)

def sheet_covered(mb, p, size, rot=0):
    M = T(*p) @ Rz(rot)
    sx, sy, sz = size
    B(mb, M, -sx / 2, -sy / 2, 0, sx / 2, sy / 2, sz, "AB_Sabana")
    B(mb, M, -sx / 2 - 0.05, -sy / 2 - 0.05, 0, sx / 2 + 0.05, sy / 2 + 0.05, sz * 0.4, "AB_Sabana")

def candles(mb, p, n=5):
    for _ in range(n):
        q = (p[0] + random.uniform(-0.25, 0.25), p[1] + random.uniform(-0.25, 0.25), p[2])
        mb.cyl(q, 0.03, random.uniform(0.08, 0.25), "AB_Vela", 6)

def mannequin(mb, p):
    mb.cyl(p, 0.18, 0.05, "AB_MaderaOscura", 8)
    mb.cyl((p[0], p[1], p[2] + 0.05), 0.02, 0.9, "AB_MaderaOscura", 6)
    mb.cyl((p[0], p[1], p[2] + 0.95), 0.16, 0.6, "AB_Sabana", 10, rz=0.2)
    mb.ico((p[0], p[1], p[2] + 1.65), 0.11, "AB_Sabana")

def toys(mb, room, n):
    for _ in range(int(n * 0.6)):
        p = random_floor_point(room, 0.8)
        if p is None:
            continue
        s = random.uniform(0.06, 0.15)
        M = T(*p) @ Rz(random.uniform(0, 90))
        if random.random() < 0.5:
            B(mb, M, -s, -s, 0, s, s, 2 * s, random.choice(["AB_TelaRoja", "AB_TelaAzul", "AB_TelaAmarilla", "AB_TelaVerde"]))
        else:
            mb.ico((p[0], p[1], p[2] + s), s, random.choice(["AB_TelaRoja", "AB_TelaAzul", "AB_TelaAmarilla"]))

def rocking_horse(mb, M):
    B(mb, M, -0.1, 0.2, 0.35, 0.1, 0.9, 0.6, "AB_Madera")
    B(mb, M, -0.08, 0.75, 0.55, 0.08, 1.0, 0.95, "AB_Madera")
    for x in (-0.2, 0.17):
        mb.beam(M @ Vector((x, 0.0, 0.05)), M @ Vector((x, 1.1, 0.05)), 0.04, 0.08, "AB_MaderaOscura")
        for y in (0.25, 0.85):
            mb.beam(M @ Vector((x, y, 0.05)), M @ Vector((0, y, 0.4)), 0.04, 0.04, "AB_Madera")

# ---------------------------------------------------------------- curved shapes (instruments, attic pieces)
# Everything below draws with its own random.Random (never the global one), so adding or changing a piece does
# not reshuffle the rest of the house.

def catmull(pts, n=6, closed=False):
    """Smooth curve through pts (2D or 3D): n samples per segment (Catmull-Rom)."""
    P = [Vector(p) for p in pts]
    m = len(P)
    out = []
    segs = m if closed else m - 1
    for i in range(segs):
        p0 = P[(i - 1) % m] if (closed or i > 0) else P[0]
        p1, p2 = P[i], P[(i + 1) % m]
        p3 = P[(i + 2) % m] if (closed or i + 2 < m) else P[-1]
        for k in range(n):
            t = k / n
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((p1 * 2) + (p2 - p0) * t + (p0 * 2 - p1 * 5 + p2 * 4 - p3) * t2 + (p1 * 3 - p0 - p2 * 3 + p3) * t3))
    if not closed:
        out.append(P[-1])
    return [tuple(v) for v in out]

def clean(outline):
    """Drop repeated points; counter-clockwise seen from +z."""
    pts = []
    for p in outline:
        if not pts or (Vector(p) - Vector(pts[-1])).length > 1e-4:
            pts.append((p[0], p[1]))
    if len(pts) > 2 and (Vector(pts[0]) - Vector(pts[-1])).length < 1e-4:
        pts.pop()
    area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    return pts if area > 0 else list(reversed(pts))

def inset(outline, d):
    """The outline moved inwards by d (counter-clockwise outline)."""
    n = len(outline)
    out = []
    for i in range(n):
        a, b, c = Vector(outline[i - 1]), Vector(outline[i]), Vector(outline[(i + 1) % n])
        e1, e2 = (b - a).normalized(), (c - b).normalized()
        n1, n2 = Vector((-e1.y, e1.x)), Vector((-e2.y, e2.x))
        mid = n1 + n2
        if mid.length < 1e-6:
            mid = n1
        mid.normalize()
        out.append(tuple(b + mid * (d / max(0.35, mid.dot(n1)))))
    return out

def prism(mb, M, outline, z0, z1, mat, top=None, bottom=None):
    """A flat shape (counter-clockwise outline in x, y) extruded from z0 to z1 in frame M."""
    lo = [M @ Vector((x, y, z0)) for x, y in outline]
    hi = [M @ Vector((x, y, z1)) for x, y in outline]
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        mb.poly([lo[i], lo[j], hi[j], hi[i]], mat)
    mb.poly(list(reversed(lo)), bottom or mat)
    mb.poly(hi, top or mat)

def ring(mb, M, outer, inner, z0, z1, mat):
    """A wall following an outline (outer and inner faces and the top edge): a case's rim."""
    n = len(outer)
    oL = [M @ Vector((x, y, z0)) for x, y in outer]; oH = [M @ Vector((x, y, z1)) for x, y in outer]
    iL = [M @ Vector((x, y, z0)) for x, y in inner]; iH = [M @ Vector((x, y, z1)) for x, y in inner]
    for i in range(n):
        j = (i + 1) % n
        mb.poly([oL[i], oL[j], oH[j], oH[i]], mat)
        mb.poly([iH[i], iH[j], iL[j], iL[i]], mat)
        mb.poly([oH[i], oH[j], iH[j], iH[i]], mat)

def ell(mb, M, c, r, sx=1.0, sy=1.0, sz=1.0, mat="AB_Madera"):
    """Ellipsoid in frame M."""
    b = len(mb.v)
    for p in ICO_V:
        mb.v.append(M @ Vector((c[0] + p.x * r * sx, c[1] + p.y * r * sy, c[2] + p.z * r * sz)))
    for f in ICO_F:
        mb.f.append([b + i for i in f]); mb.m.append(mat)

def tube(mb, p0, p1, r0, r1, mat, n=10):
    """Round tube (or cone) from p0 to p1, any direction."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-5:
        return
    dn = d.normalized()
    q = dn.to_track_quat('Z', 'X' if abs(dn.y) > 0.9 else 'Y').to_matrix().to_4x4()
    mb.cyl((0, 0, 0), r0, d.length, mat, n, M=Matrix.Translation(p0) @ q, rz=r1)

def polyline(mb, pts, w, h, mat):
    for a, b in zip(pts, pts[1:]):
        mb.beam(a, b, w, h, mat)

# ---------------------------------------------------------------- the music room
PIANO_SIDE = [(0.74, 0.35), (0.71, 0.62), (0.52, 0.95), (0.27, 1.24), (0.16, 1.5), (0.06, 1.74),
              (-0.18, 1.92), (-0.48, 1.97), (-0.68, 1.9), (-0.74, 1.76)]

def grand_piano(mb, M, rng):
    """Concert grand, keyboard along x at the front (y < 0), the case reaching back to +y: the bentside curve
    and rounded tail, black lacquer rim around a spruce soundboard, the gilded iron plate with its holes, 44
    strings (copper-wound basses crossing over), tuning pins and dampers; the lid raised on its prop stick, the
    music desk with yellowed sheets, 52 ivory and 36 ebony keys (a few sunk, one missing), three turned legs on
    brass casters, the pedal lyre, and its bench."""
    curve = catmull(PIANO_SIDE, 5)
    out = clean([(-0.74, 0.0), (0.74, 0.0)] + curve)
    inner = inset(out, 0.045)
    prism(mb, M, out, 0.64, 0.86, "AB_Negro", top="AB_Madera")          # body up to the soundboard
    ring(mb, M, out, inner, 0.86, 0.99, "AB_Negro")                      # the rim
    plate = [(x, max(y, 0.2)) for x, y in inset(out, 0.11)]
    prism(mb, M, clean(plate), 0.86, 0.884, "AB_Oro")
    for x, y in ((-0.38, 0.8), (-0.05, 0.62), (0.28, 0.72), (-0.42, 1.3), (-0.12, 1.12)):
        mb.cyl((x, y, 0.884), 0.07, 0.003, "AB_Negro", 14, M=M)
    B(mb, M, -0.68, 0.06, 0.86, 0.68, 0.2, 0.89, "AB_MaderaOscura")       # pin block
    back = sorted(curve)
    def far(x):
        for (xa, ya), (xb, yb) in zip(back, back[1:]):
            if xa <= x <= xb:
                return ya + (yb - ya) * (x - xa) / max(1e-6, xb - xa)
        return back[0][1] if x < back[0][0] else back[-1][1]
    for i in range(44):
        x = -0.64 + i * 1.28 / 43
        bass = i < 16
        z = 0.908 if bass else 0.9
        xe = x + (0.14 * (1 - i / 16) if bass else 0.0)
        mb.beam(M @ Vector((x, 0.16, z)), M @ Vector((xe, far(xe) - 0.14, z)), 0.004, 0.004, "AB_Oro" if bass else "AB_Cromo")
        B(mb, M, x - 0.005, 0.13, 0.89, x + 0.005, 0.14, 0.915, "AB_Cromo")
    B(mb, M, -0.66, 0.24, 0.905, 0.66, 0.31, 0.95, "AB_Negro")           # dampers
    # lid: front flap shut, the main lid hinged along the straight side and raised on its stick
    prism(mb, M, [(-0.74, 0.04), (0.74, 0.04), (0.74, 0.32), (-0.74, 0.32)], 0.99, 1.012, "AB_Negro")
    hinge = M @ T(-0.74, 0, 0.99) @ Ry(-38) @ T(0.74, 0, -0.99)
    lid = clean([(-0.74, 0.32), (0.74, 0.32)] + curve)
    prism(mb, hinge, lid, 0.99, 1.012, "AB_Negro")
    mb.beam(M @ Vector((0.35, 1.05, 0.99)), hinge @ Vector((0.35, 1.05, 0.99)), 0.018, 0.018, "AB_Negro")
    # music desk with its sheets
    D = M @ T(0, 0.1, 1.012) @ Rx(-14)
    B(mb, D, -0.42, 0, 0, 0.42, 0.02, 0.3, "AB_Negro")
    B(mb, D, -0.44, -0.05, 0, 0.44, 0.02, 0.035, "AB_Negro")
    B(mb, D, -0.31, -0.006, 0.035, -0.01, 0.0, 0.29, "AB_PapelViejo")
    B(mb, D, 0.0, -0.006, 0.035, 0.29, 0.0, 0.27, "AB_PapelViejo")
    # keyboard
    B(mb, M, -0.74, -0.34, 0.62, 0.74, 0.0, 0.7, "AB_Negro")
    B(mb, M, -0.74, -0.34, 0.7, -0.675, 0.0, 0.8, "AB_Negro")
    B(mb, M, 0.675, -0.34, 0.7, 0.74, 0.0, 0.8, "AB_Negro")
    B(mb, M, -0.675, -0.015, 0.7, 0.675, 0.04, 0.8, "AB_Negro")
    B(mb, M, -0.12, -0.02, 0.755, 0.12, -0.015, 0.77, "AB_Oro")
    empty("Piano__0", tuple(M @ Vector((0, -0.16, 0.76))))   # Unity: the keys can be played (Piano.cs)
    w = 1.35 / 52
    sunk = set(rng.sample(range(52), 3))
    missing = rng.randrange(4, 48)
    for i in range(52):
        xa = -0.675 + i * w
        if i != missing:
            B(mb, M, xa + 0.0012, -0.31, 0.7, xa + w - 0.0012, -0.015, 0.718 if i in sunk else 0.73, "AB_Porcelana")
        if i < 51 and "ABCDEFG"[i % 7] in "ACDFG":
            xb = xa + w
            B(mb, M, xb - 0.0068, -0.2, 0.73, xb + 0.0068, -0.015, 0.748, "AB_Negro")
    # legs, lyre, bench
    for x, y in ((-0.62, 0.1), (0.62, 0.1), (-0.5, 1.62)):
        mb.cyl((x, y, 0.07), 0.045, 0.45, "AB_Negro", 12, M=M, rz=0.065)
        mb.cyl((x, y, 0.5), 0.075, 0.05, "AB_Oro", 12, M=M)
        mb.cyl((x, y, 0.55), 0.07, 0.09, "AB_Negro", 12, M=M, rz=0.09)
        mb.cyl((x, y, 0.0), 0.04, 0.07, "AB_Oro", 10, M=M)
    for sx in (-1, 1):
        mb.beam(M @ Vector((sx * 0.07, 0.32, 0.64)), M @ Vector((sx * 0.11, 0.32, 0.36)), 0.03, 0.03, "AB_Negro")
        mb.beam(M @ Vector((sx * 0.11, 0.32, 0.36)), M @ Vector((sx * 0.06, 0.32, 0.08)), 0.03, 0.03, "AB_Negro")
    B(mb, M, -0.16, 0.24, 0.0, 0.16, 0.4, 0.09, "AB_Negro")
    for px in (-0.07, 0.0, 0.07):
        mb.beam(M @ Vector((px, 0.25, 0.055)), M @ Vector((px, 0.08, 0.045)), 0.03, 0.012, "AB_Oro")
    mb.beam(M @ Vector((0, 0.4, 0.06)), M @ Vector((0, 1.0, 0.64)), 0.025, 0.025, "AB_Negro")
    Bm = M @ T(0, -0.62, 0) @ Rz(rng.uniform(-6, 6))
    B(mb, Bm, -0.42, -0.17, 0.44, 0.42, 0.17, 0.49, "AB_Negro")
    B(mb, Bm, -0.4, -0.15, 0.49, 0.4, 0.15, 0.55, "AB_Terciopelo")
    for sx in (-1, 1):
        for sy in (-1, 1):
            cab_leg(mb, Bm, sx * 0.36, sy * 0.12, 0.44, "AB_Negro", sx, sy, 0.8)
    for k in range(3):   # pages that slid to the floor
        P = M @ T(rng.uniform(-0.6, 0.6), rng.uniform(-1.3, -0.9), 0.003) @ Rz(rng.uniform(0, 360))
        B(mb, P, -0.11, -0.15, 0, 0.11, 0.15, 0.003, "AB_PapelViejo")

FIDDLE = [(0.0, 0.0), (0.04, 0.12), (0.12, 0.2), (0.27, 0.22), (0.41, 0.18), (0.5, 0.135), (0.58, 0.15),
          (0.7, 0.185), (0.82, 0.17), (0.93, 0.11), (1.0, 0.0)]

def fiddle_outline(length, scale):
    """Violin-family body: lower bout, C-bout waist, upper bout (length along +y, centred on x = 0)."""
    prof = catmull(FIDDLE, 4)
    right = [(w * scale, t * length) for t, w in prof]
    left = [(-x, y) for x, y in reversed(right)]
    return clean(right + left[1:-1])

def cello(mb, M, rng):
    """Cello on its endpin, leaning back against the wall (M: wall frame, +y into the room): carved body,
    f-holes, neck, ebony fingerboard, pegbox and scroll, bridge, tailpiece and four strings; its bow on the floor."""
    C = M @ T(0, 0.42, 0) @ Rx(16)
    body = C @ T(0, 0, 0.1) @ Rx(90)
    prism(mb, body, fiddle_outline(0.76, 1.0), -0.06, 0.06, "AB_MaderaOscura")
    for sx in (-1, 1):
        B(mb, body, sx * 0.075 - 0.006, 0.3, -0.064, sx * 0.075 + 0.006, 0.46, -0.059, "AB_Negro")
    tube(mb, C @ Vector((0, 0.0, 0.84)), C @ Vector((0, 0.0, 1.12)), 0.022, 0.02, "AB_MaderaTallada")
    mb.beam(C @ Vector((0, 0.072, 0.55)), C @ Vector((0, 0.035, 1.12)), 0.055, 0.012, "AB_Negro")
    mb.beam(C @ Vector((0, 0.0, 1.12)), C @ Vector((0, -0.01, 1.24)), 0.045, 0.05, "AB_MaderaTallada")
    ell(mb, C, (0, -0.012, 1.27), 0.036, 0.8, 1.0, 1.0, "AB_MaderaTallada")
    for k in range(4):
        side = -1 if k % 2 == 0 else 1
        mb.beam(C @ Vector((0, -0.01, 1.15 + k * 0.025)), C @ Vector((side * 0.07, -0.01, 1.15 + k * 0.025)), 0.012, 0.012, "AB_Negro")
    B(mb, C, -0.05, 0.06, 0.435, 0.05, 0.1, 0.45, "AB_Madera")
    mb.beam(C @ Vector((0, 0.07, 0.14)), C @ Vector((0, 0.08, 0.33)), 0.05, 0.01, "AB_Negro")
    for k in range(4):
        x = -0.018 + k * 0.012
        mb.beam(C @ Vector((x, 0.085, 0.3)), C @ Vector((x, 0.1, 0.45)), 0.002, 0.002, "AB_Cromo")
        mb.beam(C @ Vector((x, 0.1, 0.45)), C @ Vector((x * 0.7, 0.045, 1.12)), 0.002, 0.002, "AB_Cromo")
    mb.beam(C @ Vector((0, 0, 0.1)), C @ Vector((0, 0, 0.0)), 0.012, 0.012, "AB_Acero")
    Bw = M @ T(0.45, 0.75, 0.0) @ Rz(rng.uniform(-30, 30))
    mb.beam(Bw @ Vector((-0.36, 0, 0.012)), Bw @ Vector((0.36, 0, 0.012)), 0.01, 0.01, "AB_MaderaOscura")
    mb.beam(Bw @ Vector((-0.3, 0.025, 0.008)), Bw @ Vector((0.36, 0.012, 0.008)), 0.012, 0.003, "AB_Blanco")
    B(mb, Bw, -0.36, 0, 0, -0.3, 0.035, 0.03, "AB_Negro")

def violin_case(mb, M, rng):
    """Leather violin case open on the floor: red velvet, the lid standing up, the violin lying in it."""
    B(mb, M, -0.4, -0.13, 0, 0.4, 0.13, 0.07, "AB_Cuero")
    B(mb, M, -0.38, -0.11, 0.07, 0.38, 0.11, 0.074, "AB_Terciopelo")
    L = M @ T(0, 0.13, 0.07) @ Rx(-100)
    B(mb, L, -0.4, -0.26, 0, 0.4, 0, 0.03, "AB_Cuero")
    B(mb, L, -0.38, -0.24, 0.03, 0.38, -0.02, 0.034, "AB_Terciopelo")
    V = M @ T(-0.3, 0, 0.074) @ Rz(-90)
    prism(mb, V, fiddle_outline(0.36, 0.47), 0, 0.04, "AB_MaderaOscura")
    mb.beam(V @ Vector((0, 0.36, 0.025)), V @ Vector((0, 0.6, 0.025)), 0.024, 0.02, "AB_MaderaTallada")
    mb.beam(V @ Vector((0, 0.22, 0.046)), V @ Vector((0, 0.58, 0.046)), 0.028, 0.005, "AB_Negro")
    ell(mb, V, (0, 0.625, 0.025), 0.018, 0.8, 1.0, 1.0, "AB_MaderaTallada")
    B(mb, V, -0.025, 0.12, 0.04, 0.025, 0.128, 0.065, "AB_Madera")

def music_stand(mb, M, rng):
    """Iron music stand: tripod feet, column, tilted slatted desk with a ledge; a page on most of them."""
    for k in range(3):
        a = math.radians(k * 120 + 30)
        mb.beam(M @ Vector((0.28 * math.cos(a), 0.28 * math.sin(a), 0.0)), M @ Vector((0, 0, 0.32)), 0.018, 0.018, "AB_MetalOxidado")
    mb.cyl((0, 0, 0.3), 0.014, 0.85, "AB_MetalOxidado", 8, M=M)
    D = M @ T(0, 0, 1.15) @ Rx(-20)
    for k in range(5):
        B(mb, D, -0.26, -0.01, 0.02 + k * 0.075, 0.26, 0.0, 0.05 + k * 0.075, "AB_MetalOxidado")
    for x in (-0.26, 0.0, 0.25):
        B(mb, D, x, -0.012, 0.0, x + 0.012, 0.0, 0.36, "AB_MetalOxidado")
    B(mb, D, -0.28, -0.06, 0, 0.28, 0.0, 0.025, "AB_MetalOxidado")
    if rng.random() < 0.7:
        B(mb, D @ Ry(rng.uniform(-8, 8)), -0.2, -0.018, 0.025, 0.2, -0.013, 0.3, "AB_PapelViejo")

def harp(mb, M, rng):
    """Concert harp: gilded column, the soundbox rising back from the base, the curved neck, strings (the
    red C strings among them; some snapped)."""
    B(mb, M, -0.2, -0.12, 0, 0.2, 0.35, 0.12, "AB_MaderaTallada")
    for x, y in ((-0.17, -0.09), (0.17, -0.09), (-0.17, 0.32), (0.17, 0.32)):
        ell(mb, M, (x, y, 0.02), 0.03, 1, 1, 0.7, "AB_Oro")
    mb.cyl((0, 0, 0.12), 0.045, 1.6, "AB_Oro", 12, M=M, rz=0.035)
    ell(mb, M, (0, 0, 1.76), 0.07, 1, 1, 1.2, "AB_Oro")
    sb0, sb1 = Vector((0, 0.12, 0.14)), Vector((0, 0.78, 1.5))
    tube(mb, M @ sb0, M @ sb1, 0.11, 0.04, "AB_MaderaTallada", 12)
    neck = catmull([(0, 0.0, 1.74), (0, 0.22, 1.6), (0, 0.45, 1.7), (0, 0.66, 1.62), (0, 0.8, 1.52)], 4)
    pts = [M @ Vector(p) for p in neck]
    polyline(mb, pts, 0.05, 0.07, "AB_MaderaTallada")
    snapped = set(rng.sample(range(26), 3))
    for k in range(26):
        s = 0.06 + k * 0.88 / 25
        p = sb0.lerp(sb1, s)
        top = None
        for a, b in zip(neck, neck[1:]):
            if a[1] <= p.y <= b[1]:
                top = a[2] + (b[2] - a[2]) * (p.y - a[1]) / max(1e-6, b[1] - a[1])
        if top is None or top - p.z < 0.1:
            continue
        mat = "AB_Rojo" if k % 7 == 0 else "AB_Cromo"
        if k in snapped:   # a broken string curling down from the neck
            mb.beam(M @ Vector((0, p.y, top - 0.03)), M @ Vector((0.03, p.y + 0.02, top - 0.35)), 0.003, 0.003, mat)
        else:
            mb.beam(M @ Vector((0, p.y, p.z + 0.06)), M @ Vector((0, p.y, top - 0.03)), 0.003, 0.003, mat)

def gramophone(mb, M, rng):
    """Gramophone on a side table against the wall: wooden case, crank, a record on the green felt, tone arm,
    and the big brass horn flaring out into the room."""
    table(mb, M, 0.55, 0.45, 0.72, "AB_MaderaTallada")
    G = M @ T(0, 0.225, 0.72) @ Rz(rng.uniform(-15, 15))
    B(mb, G, -0.17, -0.17, 0, 0.17, 0.17, 0.14, "AB_MaderaTallada")
    B(mb, G, -0.18, -0.18, 0.13, 0.18, 0.18, 0.15, "AB_MaderaOscura")
    mb.cyl((0, 0, 0.15), 0.13, 0.012, "AB_TelaVerde", 20, M=G)
    mb.cyl((0, 0, 0.162), 0.12, 0.004, "AB_Negro", 20, M=G)
    mb.cyl((0, 0, 0.166), 0.035, 0.002, "AB_TelaRoja", 12, M=G)
    mb.beam(G @ Vector((0.17, 0, 0.07)), G @ Vector((0.25, 0, 0.07)), 0.012, 0.012, "AB_Oro")
    mb.beam(G @ Vector((0.25, 0, 0.07)), G @ Vector((0.25, 0.0, 0.15)), 0.012, 0.012, "AB_Oro")
    path = [G @ Vector(p) for p in ((0.12, -0.12, 0.15), (0.12, -0.12, 0.3), (0.09, -0.07, 0.42), (0.04, 0.03, 0.5), (0.01, 0.16, 0.56), (0.0, 0.3, 0.6))]
    radii = [0.014, 0.016, 0.026, 0.05, 0.11, 0.25]
    for i in range(len(path) - 1):
        tube(mb, path[i], path[i + 1], radii[i], radii[i + 1], "AB_Oro", 18)
    d = (path[-1] - path[-2]).normalized()
    tube(mb, path[-1] + d * 0.001, path[-1] + d * 0.004, 0.235, 0.235, "AB_Negro", 18)
    mb.beam(G @ Vector((0.12, -0.12, 0.17)), G @ Vector((0.02, 0.05, 0.175)), 0.012, 0.012, "AB_Oro")

def music_extras(room):
    """After the room is furnished: harp, gramophone, the violin case (own random, free floor and wall only)."""
    rng = random.Random(4100)
    mb, z = room.mb, room.z
    x0, y0, x1, y1 = room.rect
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    def free(px, py, r):
        return not blocks_path(room.L, px - r, py - r, px + r, py + r) and not over_hole(room.L, px, py)
    for hx, hy in ((cx + 2.7, cy + 1.2), (cx + 2.6, cy - 0.6), (cx + 2.5, cy + 2.6), (cx - 2.6, cy - 3.0), (cx + 2.6, cy - 4.5)):
        if free(hx, hy, 0.6):
            harp(mb, T(hx, hy, z) @ Rz(-120), rng)
            print(f"[Musica] arpa en ({hx:.1f}, {hy:.1f})")
            break
    if free(cx - 0.4, cy + 3.7, 0.45):
        violin_case(mb, T(cx - 0.4, cy + 3.7, z) @ Rz(rng.uniform(-25, 25)), rng)
    M = own_wall(room, 0.7, rng, "WSE", 0.6)
    if M is not None:
        gramophone(mb, M, rng)

def own_wall(room, width, rng, sides="SNWE", depth=0.9, tall=False):
    """Room.wall with its own random: a free stretch of wall (marked used), its frame (+y into the room)."""
    sides = list(sides)
    rng.shuffle(sides)
    for side in sides:
        spans = [s for s in room.free(side, tall) if s[1] - s[0] >= width]
        rng.shuffle(spans)
        for s0, s1 in spans:
            for _ in range(10):
                pos = rng.uniform(s0, s1 - width)
                M = room.frame(side, pos + width / 2)
                pts = [M @ Vector((x, y, 0)) for x in (-width / 2, width / 2) for y in (0.0, depth)]
                if blocks_path(room.L, min(p.x for p in pts), min(p.y for p in pts), max(p.x for p in pts), max(p.y for p in pts)):
                    continue
                room.used[side].append((pos - 0.1, pos + width + 0.1))
                return M
    return None

# ---------------------------------------------------------------- the attic: a century of things put away
def trunk(mb, M, rng):
    """Steamer trunk: banded body, brass corners and lock, side handles; some lie open, clothes spilling."""
    w, d, h = rng.uniform(0.8, 1.0), rng.uniform(0.45, 0.55), rng.uniform(0.42, 0.52)
    body = rng.choice(["AB_Cuero", "AB_MaderaOscura", "AB_TelaVerde", "AB_Cuero"])
    opened = rng.random() < 0.3
    top = h * 0.74 if opened else h
    B(mb, M, -w / 2, -d / 2, 0, w / 2, d / 2, top, body)
    for x in (-w / 2 + 0.14, w / 2 - 0.14):
        B(mb, M, x - 0.025, -d / 2 - 0.006, 0, x + 0.025, d / 2 + 0.006, top + 0.004, "AB_MaderaTallada")
    B(mb, M, -w / 2 - 0.006, -d / 2 - 0.006, h * 0.7, w / 2 + 0.006, d / 2 + 0.006, h * 0.74, "AB_Hierro")
    for sx in (-1, 1):
        for sy in (-1, 1):
            for zz in (0.0, top - 0.06):
                B(mb, M, sx * w / 2 - (0.06 if sx > 0 else -0.0) - (0 if sx > 0 else 0.008), sy * d / 2 - (0.06 if sy > 0 else 0) - (0 if sy > 0 else 0.008),
                  zz, sx * w / 2 + (0.008 if sx > 0 else 0.06), sy * d / 2 + (0.008 if sy > 0 else 0.06), zz + 0.06, "AB_Oro")
        mb.beam(M @ Vector((sx * (w / 2 + 0.02), -0.1, h * 0.55)), M @ Vector((sx * (w / 2 + 0.02), 0.1, h * 0.55)), 0.02, 0.02, "AB_Cuero")
    B(mb, M, -0.04, -d / 2 - 0.012, h * 0.6, 0.04, -d / 2, h * 0.76, "AB_Oro")
    if opened:
        L = M @ T(0, d / 2, top) @ Rx(-105)
        B(mb, L, -w / 2, -d, 0, w / 2, 0, h - top + 0.02, body)
        for _ in range(rng.randint(2, 4)):
            ell(mb, M, (rng.uniform(-w / 3, w / 3), rng.uniform(-d / 5, d / 5), top - 0.02), rng.uniform(0.1, 0.16), 1.6, 1.0, 0.45,
                rng.choice(["AB_Tela", "AB_TelaRosa", "AB_Sabana", "AB_Cortina"]))
        if rng.random() < 0.4:   # a doll's porcelain face among the clothes
            ell(mb, M, (rng.uniform(-0.15, 0.15), 0.0, top + 0.03), 0.055, 1, 1, 1.1, "AB_Porcelana")
    else:
        B(mb, M, -w / 2 + 0.01, -d / 2 + 0.01, h, w / 2 - 0.01, d / 2 - 0.01, h + 0.05, body)

def suitcases(mb, M, rng):
    z = 0.0
    for k in range(rng.randint(2, 4)):
        w, d, h = 0.75 - k * 0.08 + rng.uniform(-0.05, 0.05), 0.45 - k * 0.04, rng.uniform(0.16, 0.24)
        S = M @ T(rng.uniform(-0.04, 0.04), rng.uniform(-0.04, 0.04), z) @ Rz(rng.uniform(-12, 12))
        mat = rng.choice(["AB_Cuero", "AB_TelaRoja", "AB_Cuero", "AB_TelaAzul", "AB_Carton"])
        B(mb, S, -w / 2, -d / 2, 0, w / 2, d / 2, h, mat)
        for x in (-w / 4, w / 4):
            B(mb, S, x - 0.02, -d / 2 - 0.004, -0.0, x + 0.02, d / 2 + 0.004, h + 0.004, "AB_Negro")
        mb.beam(S @ Vector((-0.08, -d / 2 - 0.02, h * 0.6)), S @ Vector((0.08, -d / 2 - 0.02, h * 0.6)), 0.02, 0.02, "AB_Cuero")
        z += h

def chair_stack(mb, M, rng):
    chair(mb, M, "AB_MaderaTallada", rng.choice(["AB_Terciopelo", "AB_TelaRoja", "AB_Tela"]))
    chair(mb, M @ T(0, 0.44, 1.0) @ Ry(180) @ Rz(rng.uniform(-8, 8)), "AB_MaderaTallada", "AB_Terciopelo")
    if rng.random() < 0.5:
        chair(mb, M @ T(0.6, 0.1, 0) @ Rz(rng.uniform(150, 210)), "AB_MaderaTallada", "AB_Tela")

def rocker_curve(y0, y1, z0, lift, n=8):
    return [(y0 + (y1 - y0) * k / (n - 1), z0 + lift * (2 * k / (n - 1) - 1) ** 2) for k in range(n)]

def rocking_chair(mb, M, rng):
    """Bentwood rocking chair with a shawl left over its back."""
    wood = "AB_MaderaOscura"
    for sx in (-1, 1):
        pts = [M @ Vector((sx * 0.24, y, z)) for y, z in rocker_curve(-0.42, 0.48, 0.02, 0.09)]
        polyline(mb, pts, 0.035, 0.03, wood)
        for y in (-0.2, 0.25):
            mb.beam(M @ Vector((sx * 0.24, y, 0.03)), M @ Vector((sx * 0.22, y, 0.44)), 0.035, 0.035, wood)
    B(mb, M, -0.25, -0.24, 0.42, 0.25, 0.27, 0.47, wood)
    Bk = M @ T(0, 0.26, 0.46) @ Rx(-14)
    for sx in (-1, 1):
        mb.beam(Bk @ Vector((sx * 0.22, 0, 0)), Bk @ Vector((sx * 0.21, 0, 0.75)), 0.035, 0.035, wood)
        mb.beam(Bk @ Vector((sx * 0.22, 0, 0.22)), M @ Vector((sx * 0.25, -0.2, 0.68)), 0.03, 0.035, wood)
        mb.beam(M @ Vector((sx * 0.25, -0.2, 0.47)), M @ Vector((sx * 0.25, -0.2, 0.68)), 0.025, 0.025, wood)
    B(mb, Bk, -0.23, -0.02, 0.7, 0.23, 0.02, 0.8, wood)
    for k in range(7):
        x = -0.15 + k * 0.05
        mb.beam(Bk @ Vector((x, 0, 0.05)), Bk @ Vector((x, 0, 0.7)), 0.014, 0.014, wood)
    if rng.random() < 0.7:
        B(mb, Bk, -0.26, -0.04, 0.42, 0.26, 0.03, 0.82, rng.choice(["AB_TelaRosa", "AB_Cortina", "AB_Tela"]))

def iron_bed(mb, M, rng):
    """Iron bedstead: barred head and foot, a bare stained mattress."""
    for y, h in ((0.0, 1.15), (1.95, 0.85)):
        for sx in (-1, 1):
            mb.cyl((sx * 0.5, y, 0), 0.022, h, "AB_Hierro", 8, M=M)
            ell(mb, M, (sx * 0.5, y, h + 0.02), 0.035, mat="AB_Oro")
        for z in (0.3, h - 0.05):
            mb.beam(M @ Vector((-0.5, y, z)), M @ Vector((0.5, y, z)), 0.025, 0.025, "AB_Hierro")
        for k in range(9):
            x = -0.4 + k * 0.1
            mb.beam(M @ Vector((x, y, 0.3)), M @ Vector((x, y, h - 0.05)), 0.012, 0.012, "AB_Hierro")
    for sx in (-1, 1):
        mb.beam(M @ Vector((sx * 0.5, 0, 0.32)), M @ Vector((sx * 0.5, 1.95, 0.32)), 0.03, 0.05, "AB_Hierro")
    B(mb, M, -0.47, 0.04, 0.34, 0.47, 1.91, 0.5, "AB_Sabana")
    for _ in range(rng.randint(1, 2)):
        x, y, s = rng.uniform(-0.25, 0.25), rng.uniform(0.4, 1.5), rng.uniform(0.12, 0.25)
        B(mb, M @ T(x, y, 0.5) @ Rz(rng.uniform(0, 90)), -s, -s * 0.7, 0, s, s * 0.7, 0.003, "AB_Sangre")

def attic_rocking_horse(mb, M, rng):
    """A child's dappled rocking horse, paint flaking."""
    paint = "AB_MaderaPintada"
    for sx in (-1, 1):
        pts = [M @ Vector((sx * 0.2, y, z)) for y, z in rocker_curve(-0.6, 0.6, 0.02, 0.1)]
        polyline(mb, pts, 0.04, 0.03, "AB_MaderaOscura")
    mb.beam(M @ Vector((-0.2, -0.35, 0.06)), M @ Vector((0.2, -0.35, 0.06)), 0.03, 0.03, "AB_MaderaOscura")
    mb.beam(M @ Vector((-0.2, 0.35, 0.06)), M @ Vector((0.2, 0.35, 0.06)), 0.03, 0.03, "AB_MaderaOscura")
    ell(mb, M, (0, 0, 0.58), 0.13, 0.9, 2.5, 1.0, paint)
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.beam(M @ Vector((sx * 0.08, sy * 0.22, 0.52)), M @ Vector((sx * 0.17, sy * 0.33, 0.07)), 0.045, 0.045, paint)
    mb.beam(M @ Vector((0, -0.26, 0.62)), M @ Vector((0, -0.38, 0.9)), 0.09, 0.08, paint)
    ell(mb, M, (0, -0.45, 0.92), 0.08, 0.8, 1.6, 0.9, paint)
    ell(mb, M, (0, -0.56, 0.88), 0.05, 0.9, 1.0, 0.8, "AB_Negro")
    for k in range(6):
        mb.beam(M @ Vector((0, -0.24 - k * 0.03, 0.68 + k * 0.045)), M @ Vector((0.0, -0.18 - k * 0.03, 0.66 + k * 0.045)), 0.05, 0.02, "AB_Tela")
    B(mb, M, -0.12, -0.08, 0.66, 0.12, 0.14, 0.72, "AB_TelaRoja")
    mb.beam(M @ Vector((0, 0.3, 0.62)), M @ Vector((0, 0.45, 0.35)), 0.03, 0.03, "AB_Tela")

def cradle(mb, M, rng):
    """Wooden cradle on rockers, spindled sides, a blanket and a small porcelain doll in it."""
    wood = "AB_MaderaTallada"
    for sx in (-1, 1):
        pts = [M @ Vector((sx * 0.3, y, z)) for y, z in rocker_curve(-0.5, 0.5, 0.02, 0.06)]
        polyline(mb, pts, 0.03, 0.03, wood)
        mb.beam(M @ Vector((sx * 0.3, -0.3, 0.05)), M @ Vector((sx * 0.25, -0.3, 0.3)), 0.03, 0.03, wood)
        mb.beam(M @ Vector((sx * 0.3, 0.3, 0.05)), M @ Vector((sx * 0.25, 0.3, 0.3)), 0.03, 0.03, wood)
    B(mb, M, -0.26, -0.42, 0.3, 0.26, 0.42, 0.34, wood)
    for sx in (-1, 1):
        mb.beam(M @ Vector((sx * 0.26, -0.42, 0.62)), M @ Vector((sx * 0.26, 0.42, 0.62)), 0.03, 0.03, wood)
        for k in range(9):
            y = -0.38 + k * 0.095
            mb.beam(M @ Vector((sx * 0.26, y, 0.34)), M @ Vector((sx * 0.26, y, 0.62)), 0.015, 0.015, wood)
    B(mb, M, -0.27, -0.44, 0.3, 0.27, -0.42, 0.85, wood)
    B(mb, M, -0.27, 0.42, 0.3, 0.27, 0.44, 0.68, wood)
    B(mb, M, -0.24, -0.4, 0.34, 0.24, 0.4, 0.42, rng.choice(["AB_TelaRosa", "AB_TelaAzul", "AB_Sabana"]))
    if rng.random() < 0.7:
        ell(mb, M, (0.0, -0.2, 0.47), 0.05, 1, 1, 1.1, "AB_Porcelana")
        ell(mb, M, (0.0, -0.05, 0.45), 0.07, 1, 1.6, 0.6, "AB_TelaRosa")

def dollhouse(mb, M, rng):
    """A dollhouse on a low table: two floors of windows, a pitched roof, its front door ajar."""
    table(mb, M, 0.9, 0.55, 0.62, "AB_MaderaOscura")
    H = M @ T(0, 0.27, 0.62)
    w, d, h = 0.6, 0.36, 0.42
    B(mb, H, -w / 2, -d / 2, 0, w / 2, d / 2, h, "AB_MaderaPintada")
    for zz in (0.07, 0.25):
        for x in (-0.2, 0.0, 0.2):
            if zz < 0.1 and x == 0.0:
                B(mb, H, -0.045, -d / 2 - 0.004, 0.0, 0.045, -d / 2, 0.14, "AB_Negro")   # the door
                continue
            B(mb, H, x - 0.04, -d / 2 - 0.004, zz, x + 0.04, -d / 2, zz + 0.1, rng.choice(["AB_Negro", "AB_Negro", "AB_Led"]))
    R = H @ T(0, 0, h) @ Rx(90)
    prism(mb, R, clean([(-w / 2 - 0.04, 0.0), (w / 2 + 0.04, 0.0), (0.0, 0.22)]), -d / 2 - 0.03, d / 2 + 0.03, "AB_Rojo")
    B(mb, H, 0.14, -0.05, h + 0.06, 0.2, 0.02, h + 0.24, "AB_Piedra")

def sewing_machine(mb, M, rng):
    """Treadle sewing machine: cast-iron sides, the flywheel, a wooden top and the black machine head."""
    for sx in (-1, 1):
        x = sx * 0.36
        mb.beam(M @ Vector((x, -0.2, 0.0)), M @ Vector((x, 0.18, 0.72)), 0.025, 0.02, "AB_Hierro")
        mb.beam(M @ Vector((x, 0.2, 0.0)), M @ Vector((x, -0.18, 0.72)), 0.025, 0.02, "AB_Hierro")
        B(mb, M, x - 0.015, -0.22, 0, x + 0.015, 0.22, 0.04, "AB_Hierro")
    B(mb, M, -0.3, -0.12, 0.08, 0.3, 0.16, 0.1, "AB_Hierro")
    side_cyl(mb, M, 0.3, 0.0, 0.42, 0.2, 0.025, "AB_Hierro", 18)
    B(mb, M, -0.45, -0.24, 0.72, 0.45, 0.24, 0.76, "AB_MaderaTallada")
    B(mb, M, -0.25, -0.06, 0.76, 0.25, 0.08, 0.8, "AB_Negro")
    B(mb, M, 0.12, -0.05, 0.8, 0.22, 0.07, 1.04, "AB_Negro")
    B(mb, M, -0.22, -0.04, 0.96, 0.22, 0.06, 1.05, "AB_Negro")
    B(mb, M, -0.24, -0.03, 0.84, -0.17, 0.05, 1.05, "AB_Negro")
    side_cyl(mb, M, 0.22, 0.01, 0.97, 0.06, 0.025, "AB_Cromo", 14)
    B(mb, M, -0.1, -0.042, 0.98, 0.1, -0.04, 1.02, "AB_Oro")
    mb.cyl((-0.06, 0.12, 0.76), 0.02, 0.05, "AB_Madera", 8, M=M)
    mb.cyl((-0.06, 0.12, 0.81), 0.03, 0.01, "AB_TelaRoja", 8, M=M)

def birdcage(mb, M, rng):
    """Brass birdcage on its stand; something small and dead on its floor."""
    for k in range(3):
        a = math.radians(k * 120)
        mb.beam(M @ Vector((0.25 * math.cos(a), 0.25 * math.sin(a), 0)), M @ Vector((0, 0, 0.3)), 0.02, 0.02, "AB_Hierro")
    mb.cyl((0, 0, 0.28), 0.015, 1.0, "AB_Hierro", 8, M=M)
    C = M @ T(0, 0, 1.28)
    mb.cyl((0, 0, 0), 0.2, 0.03, "AB_Oro", 16, M=C)
    mb.cyl((0, 0, 0.35), 0.2, 0.01, "AB_Oro", 16, M=C)
    for k in range(16):
        a = 2 * math.pi * k / 16
        c, s = math.cos(a), math.sin(a)
        pts = [C @ Vector((0.2 * c, 0.2 * s, 0.03)), C @ Vector((0.2 * c, 0.2 * s, 0.35)),
               C @ Vector((0.15 * c, 0.15 * s, 0.46)), C @ Vector((0.06 * c, 0.06 * s, 0.52)), C @ Vector((0, 0, 0.53))]
        polyline(mb, pts, 0.006, 0.006, "AB_Oro")
    ell(mb, C, (0, 0, 0.56), 0.025, mat="AB_Oro")
    if rng.random() < 0.7:
        ell(mb, C, (0.04, 0.02, 0.05), 0.03, 1.6, 0.9, 0.7, "AB_Hueso")

def rolled_rugs(mb, M, rng):
    for k in range(rng.randint(2, 3)):
        L = rng.uniform(1.4, 2.1)
        r = rng.uniform(0.09, 0.13)
        y = -0.15 + k * 0.24 if k < 2 else 0.0
        z = r if k < 2 else 0.22 + r
        S = M @ T(0, y, 0) @ Rz(rng.uniform(-5, 5))
        side_cyl(mb, S, -L / 2, 0, z, r, L, rng.choice(["AB_Alfombra", "AB_Tela", "AB_Alfombra"]), 12)
        for x in (-L / 3, L / 3):
            side_cyl(mb, S, x, 0, z, r + 0.006, 0.02, "AB_Carton", 12)

def book_piles(mb, M, rng):
    for _ in range(rng.randint(2, 4)):
        px, py = rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3)
        z = 0.0
        for k in range(rng.randint(4, 11)):
            w, d, h = rng.uniform(0.15, 0.26), rng.uniform(0.11, 0.18), rng.uniform(0.025, 0.06)
            S = M @ T(px, py, z) @ Rz(rng.uniform(-25, 25))
            B(mb, S, -w / 2, -d / 2, 0, w / 2, d / 2, h, rng.choice(["AB_Cuero", "AB_TelaRoja", "AB_TelaVerde", "AB_TelaAzul", "AB_PapelViejo"]))
            z += h

def wheelchair(mb, M, rng):
    """An old cane wheelchair: big spoked wheels, small front casters, a cane seat and back."""
    for sx in (-1, 1):
        x = sx * 0.3
        rim = [M @ Vector((x, 0.1 + 0.3 * math.cos(2 * math.pi * k / 20), 0.3 + 0.3 * math.sin(2 * math.pi * k / 20))) for k in range(21)]
        polyline(mb, rim, 0.025, 0.03, "AB_Negro")
        for k in range(8):
            a = 2 * math.pi * k / 8
            mb.beam(M @ Vector((x, 0.1, 0.3)), M @ Vector((x, 0.1 + 0.28 * math.cos(a), 0.3 + 0.28 * math.sin(a))), 0.006, 0.006, "AB_Cromo")
        side_cyl(mb, M, x - 0.03, 0.1, 0.3, 0.035, 0.06, "AB_Hierro", 10)
        side_cyl(mb, M, x * 0.8 - 0.01, -0.35, 0.07, 0.07, 0.02, "AB_Negro", 12)
        mb.beam(M @ Vector((x * 0.8, -0.35, 0.07)), M @ Vector((x * 0.85, -0.3, 0.48)), 0.02, 0.02, "AB_Hierro")
        mb.beam(M @ Vector((x * 0.85, -0.38, 0.48)), M @ Vector((x * 0.85, 0.18, 0.48)), 0.025, 0.025, "AB_Hierro")
        mb.beam(M @ Vector((x * 0.85, 0.18, 0.48)), M @ Vector((x * 0.85, 0.26, 1.0)), 0.025, 0.025, "AB_Hierro")
        mb.beam(M @ Vector((x * 0.85, 0.26, 1.0)), M @ Vector((x * 0.85, 0.4, 1.02)), 0.025, 0.025, "AB_Cuero")
        mb.beam(M @ Vector((x * 0.85, -0.25, 0.68)), M @ Vector((x * 0.85, 0.2, 0.68)), 0.04, 0.03, "AB_MaderaOscura")
    B(mb, M, -0.24, -0.35, 0.46, 0.24, 0.18, 0.5, "AB_Banca")
    Bk = M @ T(0, 0.19, 0.5) @ Rx(-12)
    B(mb, Bk, -0.24, -0.01, 0.0, 0.24, 0.01, 0.48, "AB_Banca")
    B(mb, M, -0.2, -0.55, 0.12, 0.2, -0.4, 0.14, "AB_Hierro")
    mb.beam(M @ Vector((0, -0.38, 0.46)), M @ Vector((0, -0.48, 0.14)), 0.02, 0.02, "AB_Hierro")
    if rng.random() < 0.5:
        B(mb, M, -0.22, -0.33, 0.5, 0.22, 0.16, 0.56, rng.choice(["AB_Sabana", "AB_TelaRosa"]))

def clothes_rack(mb, M, rng):
    """A wardrobe rail of old coats and dresses on wire hangers."""
    for sx in (-1, 1):
        x = sx * 0.7
        mb.beam(M @ Vector((x, -0.25, 0.02)), M @ Vector((x, 0.25, 0.02)), 0.04, 0.04, "AB_Hierro")
        mb.cyl((x, 0, 0.02), 0.018, 1.62, "AB_Hierro", 8, M=M)
    mb.beam(M @ Vector((-0.7, 0, 1.62)), M @ Vector((0.7, 0, 1.62)), 0.025, 0.025, "AB_Hierro")
    n = rng.randint(4, 7)
    for k in range(n):
        x = -0.6 + 1.2 * (k + 0.5) / n + rng.uniform(-0.04, 0.04)
        H = M @ T(x, 0, 1.6) @ Rz(rng.uniform(-12, 12)) @ Rx(90)
        mb.beam(M @ Vector((x, 0, 1.64)), M @ Vector((x, 0, 1.56)), 0.006, 0.006, "AB_Acero")
        long_ = rng.uniform(0.75, 1.15)
        cloth = rng.choice(["AB_TerciopeloOsc", "AB_Tela", "AB_TelaRosa", "AB_TelaVerde", "AB_Cortina", "AB_TelaAzul"])
        prism(mb, H, clean([(-0.2, -0.02), (0.2, -0.02), (0.25, -long_), (-0.25, -long_)]), -0.06, 0.06, cloth)

def attic_floor_lamp(mb, M, rng):
    mb.cyl((0, 0, 0), 0.16, 0.04, "AB_Oro", 14, M=M, rz=0.12)
    mb.cyl((0, 0, 0.04), 0.015, 1.45, "AB_Oro", 8, M=M)
    tilt = M @ T(0, 0, 1.4) @ Rx(rng.uniform(-18, 18))
    mb.cyl((0, 0, 0.0), 0.24, 0.3, "AB_PantallaLampara", 14, M=tilt, rz=0.13)
    for k in range(14):
        a = 2 * math.pi * k / 14
        mb.beam(tilt @ Vector((0.24 * math.cos(a), 0.24 * math.sin(a), 0.0)), tilt @ Vector((0.245 * math.cos(a), 0.245 * math.sin(a), -0.06)), 0.01, 0.004, "AB_TelaRoja")

def globe(mb, M, rng):
    for k in range(3):
        a = math.radians(k * 120)
        mb.beam(M @ Vector((0.22 * math.cos(a), 0.22 * math.sin(a), 0)), M @ Vector((0, 0, 0.55)), 0.03, 0.03, "AB_MaderaTallada")
    G = M @ T(0, 0, 0.82) @ Rx(23)
    ell(mb, G, (0, 0, 0), 0.22, mat="AB_PapelViejo")
    ring_pts = [G @ Vector((0.24 * math.sin(2 * math.pi * k / 24), 0, 0.24 * math.cos(2 * math.pi * k / 24))) for k in range(25)]
    polyline(mb, ring_pts, 0.015, 0.01, "AB_Oro")
    mb.beam(M @ Vector((0, 0, 0.55)), G @ Vector((0, 0, -0.24)), 0.02, 0.02, "AB_Oro")

def big_sheet(mb, M, rng):
    """Furniture under a dust sheet: a wide lump with the cloth pooled around its feet."""
    w, d, h = rng.uniform(1.2, 2.0), rng.uniform(0.6, 0.9), rng.uniform(0.7, 1.1)
    B(mb, M, -w / 2, -d / 2, 0, w / 2, d / 2, h * 0.55, "AB_Sabana")                         # a sofa or a chest under it:
    B(mb, M @ Rz(rng.uniform(-4, 4)), -w / 2 + 0.05, 0.0, h * 0.55, w / 2 - 0.05, d / 2, h, "AB_Sabana")   # its back
    for sx in (-1, 1):
        B(mb, M, sx * w / 2 - 0.12, -d / 2, h * 0.55, sx * w / 2 + 0.02 * sx, d / 2, h * 0.72, "AB_Sabana")  # the arms
    B(mb, M, -w / 2 - 0.08, -d / 2 - 0.1, 0, w / 2 + 0.08, d / 2 + 0.06, 0.04, "AB_Sabana")        # pooled on the floor

def leaning_frames(mb, M, rng):
    """Paintings stacked face-out against the wall; one canvas slashed."""
    n = rng.randint(2, 4)
    for k in range(n):
        w, h = rng.uniform(0.6, 1.1), rng.uniform(0.6, 1.2)
        P = M @ T(rng.uniform(-0.15, 0.15), 0.12 + k * 0.06, 0) @ Rx(10)
        B(mb, P, -w / 2, 0, 0, w / 2, 0.04, h, rng.choice(["AB_Oro", "AB_MaderaTallada", "AB_Oro"]))
        canvas = rng.choice(["AB_TelaRoja", "AB_TelaVerde", "AB_Negro", "AB_PapelViejo", "AB_TelaAzul"])
        B(mb, P, -w / 2 + 0.07, 0.04, 0.07, w / 2 - 0.07, 0.044, h - 0.07, canvas)
        if k == n - 1 and rng.random() < 0.6:
            for s in range(3):
                x = rng.uniform(-w / 4, w / 4)
                B(mb, P @ T(x, 0.045, h / 2) @ Ry(rng.uniform(-30, 30)), -0.01, 0, -h / 3, 0.01, 0.002, h / 3, "AB_Negro")

def covered_mirror(mb, M, rng):
    """A tall mirror leaning on the wall, a sheet thrown over it, one corner of glass showing."""
    P = M @ T(0, 0.18, 0) @ Rx(9)
    B(mb, P, -0.35, 0, 0, 0.35, 0.05, 1.7, "AB_Oro")
    B(mb, P, -0.29, 0.05, 0.06, 0.29, 0.052, 1.64, "AB_Espejo")
    B(mb, P, -0.38, 0.055, 0.45, 0.38, 0.09, 1.76, "AB_Sabana")
    B(mb, P, -0.38, 0.09, 0.2, 0.2, 0.12, 0.9, "AB_Sabana")

def bulbs(mb, room, rng, n, ceiling):
    x0, y0, x1, y1 = room.rect
    for _ in range(n):
        x, y = rng.uniform(x0 + 2.5, x1 - 2.5), rng.uniform(y0 + 2.5, y1 - 2.5)
        drop = rng.uniform(0.6, 1.0)
        mb.beam((x, y, ceiling), (x, y, ceiling - drop), 0.008, 0.008, "AB_Negro")
        mb.cyl((x, y, ceiling - drop - 0.04), 0.012, 0.04, "AB_Hierro", 8)
        ell(mb, Matrix.Identity(4), (x, y, ceiling - drop - 0.09), 0.035, 1, 1, 1.3, "AB_Vidrio")

ATTIC_FLOOR = [  # piece, radius of its footprint, weight
    (trunk, 0.6, 5), (suitcases, 0.5, 3), (chair_stack, 0.6, 2), (rocking_chair, 0.55, 2), (iron_bed, 1.1, 1),
    (attic_rocking_horse, 0.65, 1), (cradle, 0.6, 1), (dollhouse, 0.6, 1), (sewing_machine, 0.55, 1), (birdcage, 0.35, 1),
    (rolled_rugs, 1.1, 2), (book_piles, 0.45, 3), (wheelchair, 0.6, 1), (clothes_rack, 0.8, 2), (attic_floor_lamp, 0.3, 2),
    (globe, 0.3, 1), (big_sheet, 1.0, 3)]
ATTIC_WALL = [(leaning_frames, 1.1, 3), (covered_mirror, 0.8, 1)]
ATTIC_TAKEN = {}    # (room key) -> [(x, y, r)] what the attic already holds
PICKUP_SPOTS = []   # where the story things and pickups were put

def attic_extras(room):
    """After the attic is furnished: fill its floor with what a family puts away over a century, keeping the
    walkways, doorways, stairs, pickups, the creature's appearance points and the existing pieces clear."""
    rng = random.Random(9000 + sum(ord(c) for c in room.key[1]))
    mb, z, L = room.mb, room.z, room.L
    x0, y0, x1, y1 = room.rect
    taken = list(ATTIC_TAKEN.get(room.key, []))
    taken += [(p.x, p.y, 0.9) for p in PICKUP_SPOTS if abs(p.z - z) < 2.5 and x0 - 1 < p.x < x1 + 1 and y0 - 1 < p.y < y1 + 1]
    c = room.centre()
    taken += [(c.x, c.y, 1.1), (c.x + 0.5, c.y + 0.5, 0.9)]
    if x1 - x0 > 12:
        taken += [(x, c.y, 1.0) for x in np.arange(x0 + 3, x1 - 2, 6.0)]
    if y1 - y0 > 12:
        taken += [(c.x, y, 1.0) for y in np.arange(y0 + 3, y1 - 2, 6.0)]
    pieces = [p for p in ATTIC_FLOOR for _ in range(p[2])]
    want = int((x1 - x0) * (y1 - y0) / 11)
    placed = 0
    for _ in range(want * 12):
        if placed >= want:
            break
        fn, r, _w = rng.choice(pieces)
        x, y = rng.uniform(x0 + r + 0.5, x1 - r - 0.5), rng.uniform(y0 + r + 0.5, y1 - r - 0.5)
        if over_hole(L, x, y) or blocks_path(L, x - r - 0.3, y - r - 0.3, x + r + 0.3, y + r + 0.3):
            continue
        if any((x - tx) ** 2 + (y - ty) ** 2 < (r + tr + 0.55) ** 2 for tx, ty, tr in taken):
            continue
        fn(mb, T(x, y, z) @ Rz(rng.uniform(0, 360)), rng)
        taken.append((x, y, r))
        placed += 1
    walls = [p for p in ATTIC_WALL for _ in range(p[2])]
    for _ in range(int((x1 - x0 + y1 - y0) / 6)):
        fn, wdt, _w = rng.choice(walls)
        M = own_wall(room, wdt, rng, "SNWE", 0.5, tall=True)
        if M is None:
            continue
        p = M @ Vector((0, 0.3, 0))
        if any((p.x - tx) ** 2 + (p.y - ty) ** 2 < (wdt / 2 + tr + 0.3) ** 2 for tx, ty, tr in taken):
            continue
        fn(mb, M, rng)
        taken.append((p.x, p.y, wdt / 2))
    bulbs(mb, room, rng, max(3, int((x1 - x0) * (y1 - y0) / 60)), z + ATTIC_H - 0.05)
    print(f"[Atico] {room.key[1]}: {placed} piezas más en el piso")

def boiler(mb, p, face=0.0):
    """Riveted coal boiler: banded drum, a firebox door with its handle, a pressure gauge, a red valve wheel,
    a water-level glass and pipes running to the ceiling. Its front faces +y rotated by `face` degrees."""
    M = T(*p) @ Rz(face)
    mb.cyl((0, 0, 0), 0.85, 0.12, "AB_Hierro", 16, M=M)                                     # plinth
    mb.cyl((0, 0, 0.12), 0.8, 2.2, "AB_MetalOxidado", 16, M=M)
    for z in (0.35, 1.0, 1.65, 2.25):                                                      # riveted bands
        mb.cyl((0, 0, z), 0.82, 0.07, "AB_Hierro", 16, M=M)
        for a in range(16):
            ang = a * math.pi / 8
            mb.ico(M @ Vector((0.83 * math.cos(ang), 0.83 * math.sin(ang), z + 0.035)), 0.018, "AB_Hierro")
    mb.cyl((0, 0, 2.32), 0.8, 0.28, "AB_MetalOxidado", 16, M=M, rz=0.35)                   # domed top
    B(mb, M, -0.3, 0.55, 0.2, 0.3, 0.86, 0.72, "AB_Hierro")                                 # firebox door
    B(mb, M, -0.24, 0.86, 0.26, 0.24, 0.88, 0.66, "AB_MetalOxidado")
    B(mb, M, 0.12, 0.88, 0.44, 0.22, 0.93, 0.48, "AB_Cromo")
    for k in range(5):
        B(mb, M, -0.2 + k * 0.08, 0.88, 0.62, -0.17 + k * 0.08, 0.885, 0.64, "AB_Carbon")
    out_cyl(mb, M, -0.35, 0.74, 1.55, 0.13, 0.06, "AB_Cromo", 16)                           # pressure gauge
    out_cyl(mb, M, -0.35, 0.8, 1.55, 0.11, 0.01, "AB_Blanco", 16)
    mb.beam(M @ Vector((-0.35, 0.815, 1.55)), M @ Vector((-0.29, 0.815, 1.6)), 0.01, 0.005, "AB_Rojo")
    out_cyl(mb, M, 0.35, 0.74, 1.35, 0.03, 0.18, "AB_Acero", 8)                             # valve wheel on its stem
    out_cyl(mb, M, 0.35, 0.92, 1.35, 0.17, 0.025, "AB_Rojo", 16)
    out_cyl(mb, M, 0.35, 0.93, 1.35, 0.13, 0.03, "AB_Hierro", 16)
    out_cyl(mb, M, 0.35, 0.94, 1.35, 0.04, 0.03, "AB_Rojo", 8)
    B(mb, M, 0.55, 0.6, 0.9, 0.6, 0.72, 1.4, "AB_Cromo")                                    # water-level glass
    B(mb, M, 0.56, 0.72, 0.95, 0.59, 0.73, 1.35, "AB_VidrioVerde")
    for k in range(3):                                                                       # pipes to the ceiling
        ang = k * 2.1 + 0.6
        a = M @ Vector((0.45 * math.cos(ang), 0.45 * math.sin(ang), 2.45))
        mb.cyl((a.x, a.y, a.z), 0.07, CEIL - 2.45 - 0.25, "AB_Acero", 10)
        mb.cyl((a.x, a.y, a.z + 0.5), 0.09, 0.06, "AB_Hierro", 10)
        bend = Vector((a.x, a.y, p[2] + CEIL - 0.25))
        mb.beam(bend, bend + Vector((random.uniform(-3, 3), random.uniform(-2, 2), 0)), 0.14, 0.14, "AB_Acero")

def workbench(mb, M, w=2.2):
    """Carpenter's bench: plank top, braced legs, a shelf of tins, drawers, an iron vice and a pegboard of
    tools on the wall behind it (hammer, saw, wrenches, screwdrivers)."""
    d, h = 0.75, 0.9
    for k in range(5):
        B(mb, M, -w / 2 + k * w / 5 + 0.003, 0, h - 0.06, -w / 2 + (k + 1) * w / 5 - 0.003, d, h, "AB_Madera")
    for x in (-w / 2 + 0.05, w / 2 - 0.12):
        for y in (0.05, d - 0.12):
            B(mb, M, x, y, 0, x + 0.07, y + 0.07, h - 0.06, "AB_MaderaOscura")
    B(mb, M, -w / 2 + 0.05, 0.05, 0.15, w / 2 - 0.05, d - 0.05, 0.18, "AB_Madera")          # low shelf
    for k in range(int(w / 0.3)):
        if random.random() < 0.7:
            mb.cyl((-w / 2 + 0.2 + k * 0.3, random.uniform(0.2, 0.5), 0.18), 0.08, 0.16, random.choice(["AB_MetalOxidado", "AB_Acero"]), 10, M=M)
    for k in range(2):                                                                       # drawers
        xa = -0.5 + k * 0.5
        B(mb, M, xa, d, h - 0.22, xa + 0.46, d + 0.02, h - 0.08, "AB_Madera")
        B(mb, M, xa + 0.18, d + 0.02, h - 0.16, xa + 0.28, d + 0.04, h - 0.14, "AB_Acero")
    vx = w / 2 - 0.3                                                                         # vice
    B(mb, M, vx - 0.12, d - 0.2, h, vx + 0.12, d - 0.05, h + 0.14, "AB_Hierro")
    B(mb, M, vx - 0.12, d + 0.01, h - 0.03, vx + 0.12, d + 0.08, h + 0.14, "AB_Hierro")
    mb.beam(M @ Vector((vx, d + 0.08, h + 0.05)), M @ Vector((vx, d + 0.22, h + 0.05)), 0.03, 0.03, "AB_Acero")
    mb.beam(M @ Vector((vx - 0.13, d + 0.22, h + 0.05)), M @ Vector((vx + 0.13, d + 0.22, h + 0.05)), 0.02, 0.02, "AB_Acero")
    B(mb, M, -w / 2, 0, 1.05, w / 2, 0.02, 1.85, "AB_Carton")                               # pegboard
    for k in range(12):
        for j in range(5):
            B(mb, M, -w / 2 + 0.1 + k * (w - 0.2) / 11, 0.02, 1.12 + j * 0.16, -w / 2 + 0.11 + k * (w - 0.2) / 11, 0.021, 1.13 + j * 0.16, "AB_Negro")
    x = -w / 2 + 0.25                                                                        # hammer
    B(mb, M, x - 0.015, 0.02, 1.25, x + 0.015, 0.05, 1.6, "AB_Madera")
    B(mb, M, x - 0.07, 0.02, 1.6, x + 0.07, 0.06, 1.65, "AB_Hierro")
    x += 0.35                                                                                # saw
    mb.poly([M @ Vector((x - 0.05, 0.03, 1.2)), M @ Vector((x + 0.05, 0.03, 1.2)), M @ Vector((x + 0.1, 0.03, 1.72)), M @ Vector((x - 0.05, 0.03, 1.72))], "AB_Acero", "AB_Acero")
    B(mb, M, x - 0.07, 0.02, 1.72, x + 0.12, 0.05, 1.82, "AB_Madera")
    for k in range(4):                                                                       # wrenches
        xx = x + 0.3 + k * 0.1
        B(mb, M, xx - 0.012, 0.02, 1.3, xx + 0.012, 0.035, 1.55 + k * 0.03, "AB_Acero")
        B(mb, M, xx - 0.03, 0.02, 1.55 + k * 0.03, xx + 0.03, 0.035, 1.6 + k * 0.03, "AB_Acero")
    for k in range(5):                                                                       # screwdrivers
        xx = x + 0.8 + k * 0.08
        B(mb, M, xx - 0.004, 0.02, 1.3, xx + 0.004, 0.03, 1.45, "AB_Acero")
        B(mb, M, xx - 0.015, 0.02, 1.45, xx + 0.015, 0.05, 1.56, random.choice(["AB_Rojo", "AB_Madera", "AB_TelaAmarilla"]))
    out_cyl(mb, M, w / 2 - 0.35, 0.02, 1.45, 0.14, 0.04, "AB_Hierro", 12)                   # coil of wire
    for b in range(3):
        mb.cyl((-0.2 + b * 0.25, random.uniform(0.15, 0.5), h), random.uniform(0.04, 0.07), random.uniform(0.06, 0.14), random.choice(["AB_MetalOxidado", "AB_Madera", "AB_Acero"]), 8, M=M)

# ---------------------------------------------------------------- bathroom
def toilet(mb, M):
    """Porcelain toilet: pedestal, oval bowl, wooden seat with the dark water showing, lid up, tank and lever."""
    mb.cyl((0, 0.42, 0), 0.13, 0.26, "AB_Porcelana", 12, M=M, rz=0.15)
    S = M @ T(0, 0.43, 0.26) @ Matrix.Diagonal((1.0, 1.3, 1.0, 1.0))
    mb.cyl((0, 0, 0), 0.15, 0.14, "AB_Porcelana", 16, M=S, rz=0.19)
    mb.cyl((0, 0, 0.14), 0.2, 0.03, "AB_MaderaOscura", 16, M=S)                              # seat
    mb.cyl((0, 0, 0.171), 0.13, 0.002, "AB_Agua", 16, M=S)                                  # the hole and water
    B(mb, M, -0.19, 0.2, 0.43, 0.19, 0.23, 0.86, "AB_MaderaOscura")                          # lid, up
    B(mb, M, -0.22, 0.02, 0.44, 0.22, 0.21, 0.84, "AB_Porcelana")                            # tank
    B(mb, M, -0.24, 0.0, 0.84, 0.24, 0.23, 0.87, "AB_Porcelana")
    mb.beam(M @ Vector((-0.17, 0.215, 0.78)), M @ Vector((-0.07, 0.25, 0.78)), 0.02, 0.012, "AB_Cromo")
    mb.cyl((0.16, 0.05, 0.0), 0.015, 0.45, "AB_Cromo", 6, M=M)                               # supply pipe
    B(mb, M, -0.004, 0.0, 0.86, 0.004, 0.004, 0.87, "AB_Agua")

def pedestal_sink(mb, M):
    """Pedestal basin with a splashback, chrome taps, and a mirrored medicine cabinet with a cracked door."""
    mb.cyl((0, 0.26, 0), 0.12, 0.06, "AB_Porcelana", 12, M=M)
    mb.cyl((0, 0.26, 0.06), 0.085, 0.62, "AB_Porcelana", 12, M=M, rz=0.11)
    S = M @ T(0, 0.27, 0.68) @ Matrix.Diagonal((1.3, 1.0, 1.0, 1.0))
    mb.cyl((0, 0, 0), 0.14, 0.15, "AB_Porcelana", 16, M=S, rz=0.24)
    mb.cyl((0, 0, 0.15), 0.19, 0.002, "AB_Agua", 16, M=S)
    B(mb, M, -0.32, 0, 0.8, 0.32, 0.05, 1.0, "AB_Porcelana")                                 # splashback
    faucet(mb, M, 0, 0.07, 0.83, reach=0.14)
    B(mb, M, -0.28, 0, 1.2, 0.28, 0.14, 1.9, "AB_MaderaPintada")                              # medicine cabinet
    B(mb, M, -0.25, 0.14, 1.23, 0.25, 0.15, 1.87, "AB_Espejo")
    mirror_marker(M, 0.5, 0.64, (0, 0.152, 1.55))
    mb.beam(M @ Vector((-0.2, 0.152, 1.75)), M @ Vector((0.12, 0.152, 1.35)), 0.004, 0.002, "AB_Blanco")
    mb.beam(M @ Vector((0.0, 0.152, 1.55)), M @ Vector((0.2, 0.152, 1.7)), 0.004, 0.002, "AB_Blanco")
    B(mb, M, 0.2, 0.15, 1.5, 0.23, 0.17, 1.58, "AB_Cromo")
    out_cyl(mb, M, 0, 0.02, 2.0, 0.07, 0.12, "AB_Cromo", 10)                                 # sconce
    mb.ico(M @ Vector((0, 0.17, 2.0)), 0.06, "AB_Vidrio")

def clawfoot_tub(mb, M, l=1.7):
    """Roll-top bath on four brass claw feet, filled with dark water, tap and a shower riser with a torn curtain."""
    w, zb, ht = 0.78, 0.18, 0.62
    r = w / 2; yc = 0.08 + r
    B(mb, M, -l / 2 + r, 0.08, zb, l / 2 - r, 0.08 + w, ht, "AB_Porcelana")
    for sx in (-1, 1):
        mb.cyl((sx * (l / 2 - r), yc, zb), r * 0.9, ht - zb, "AB_Porcelana", 16, M=M, rz=r)
        mb.cyl((sx * (l / 2 - r), yc, ht), r + 0.03, 0.045, "AB_Porcelana", 16, M=M)       # rolled rim
        mb.cyl((sx * (l / 2 - r), yc, ht + 0.046), r - 0.06, 0.002, "AB_Agua", 16, M=M)
    B(mb, M, -l / 2 + r, 0.05, ht, l / 2 - r, 0.11 + w, ht + 0.045, "AB_Porcelana")
    B(mb, M, -l / 2 + r, 0.08 + 0.06, ht + 0.046, l / 2 - r, 0.08 + w - 0.06, ht + 0.048, "AB_Agua")
    for sx in (-1, 1):                                                                       # claw feet
        for y in (0.08 + 0.15, 0.08 + w - 0.15):
            x = sx * (l / 2 - 0.25)
            mb.beam(M @ Vector((x, y, zb + 0.02)), M @ Vector((x + sx * 0.04, y, 0.05)), 0.06, 0.06, "AB_Oro")
            mb.ico(M @ Vector((x + sx * 0.05, y, 0.04)), 0.06, "AB_Oro", 1.3, 1.0, 0.7)
    tx = -l / 2 + 0.12
    mb.cyl((tx, 0.04, 0), 0.02, 1.95, "AB_Cromo", 8, M=M)                                   # riser + shower rose
    mb.beam(M @ Vector((tx, 0.04, 1.95)), M @ Vector((tx, yc, 1.95)), 0.02, 0.02, "AB_Cromo")
    mb.cyl((tx, yc, 1.88), 0.1, 0.07, "AB_Cromo", 12, M=M, rz=0.03)
    faucet(mb, M, tx + 0.15, 0.04, ht + 0.05, reach=0.2)
    mb.beam(M @ Vector((-l / 2, yc - r - 0.05, 1.95)), M @ Vector((l / 2, yc - r - 0.05, 1.95)), 0.015, 0.015, "AB_Cromo")
    for k in range(4):                                                                       # what is left of the curtain
        xa = -l / 2 + 0.05 + k * 0.14
        B(mb, M, xa, yc + r + 0.02, 1.95 - random.uniform(0.9, 1.5), xa + 0.13, yc + r + 0.03, 1.94, "AB_Cortina")
    mb.beam(M @ Vector((-l / 2, yc + r + 0.025, 1.96)), M @ Vector((l / 2, yc + r + 0.025, 1.96)), 0.015, 0.015, "AB_Cromo")

def towel_rail(mb, M):
    for x in (-0.3, 0.3):
        out_cyl(mb, M, x, 0, 1.3, 0.015, 0.09, "AB_Cromo", 6)
    side_cyl(mb, M, -0.32, 0.09, 1.3, 0.015, 0.64, "AB_Cromo", 6)
    B(mb, M, -0.22, 0.075, 0.85, 0.18, 0.105, 1.32, random.choice(["AB_Sabana", "AB_TelaAzul", "AB_TelaRosa"]))

# ---------------------------------------------------------------- laundry
def washer(mb, M):
    """Front-loading washing machine: round chrome-ringed glass door, control panel with a dial and lights."""
    w, d, h = 0.62, 0.62, 0.86
    for x in (-w / 2 + 0.05, w / 2 - 0.05):
        for y in (0.06, d - 0.06):
            mb.cyl((x, y, 0), 0.025, 0.03, "AB_Negro", 6, M=M)
    B(mb, M, -w / 2, 0, 0.03, w / 2, d, h, "AB_Blanco")
    B(mb, M, -w / 2, 0, h, w / 2, 0.18, h + 0.14, "AB_Blanco")                              # control panel
    out_cyl(mb, M, 0.17, 0.18, h + 0.07, 0.045, 0.03, "AB_Cromo", 12)                        # dial
    B(mb, M, 0.165, 0.21, h + 0.05, 0.175, 0.215, h + 0.1, "AB_Negro")
    for k in range(3):
        out_cyl(mb, M, -0.2 + k * 0.06, 0.18, h + 0.07, 0.012, 0.01, "AB_Led" if k == 0 else "AB_Negro", 6)
    B(mb, M, -0.27, d, h - 0.12, -0.05, d + 0.012, h - 0.04, "AB_Acero")                     # soap drawer
    out_cyl(mb, M, 0, d, 0.42, 0.21, 0.035, "AB_Cromo", 20)                                  # door ring, glass
    out_cyl(mb, M, 0, d + 0.035, 0.42, 0.17, 0.01, "AB_Vidrio", 20)
    out_cyl(mb, M, 0, d - 0.01, 0.42, 0.18, 0.02, "AB_Negro", 20)
    B(mb, M, 0.18, d + 0.03, 0.38, 0.23, d + 0.06, 0.46, "AB_Cromo")                        # door handle

def wash_sink(mb, M, w=1.2):
    """Concrete laundry tub on legs with a tap, a washboard inside and a bar of soap."""
    h = 0.9
    for x in (-w / 2 + 0.05, w / 2 - 0.05):
        for y in (0.05, 0.55):
            mb.cyl((x, y, 0), 0.03, h - 0.4, "AB_Acero", 6, M=M)
    B(mb, M, -w / 2, 0, h - 0.42, w / 2, 0.6, h - 0.38, "AB_Piedra")
    basin(mb, M, -w / 2, 0, w / 2, 0.6, h, 0.4, "AB_Piedra", 0.05)
    faucet(mb, M, -w / 4, 0.0, h + 0.05, reach=0.2)
    B(mb, M, w / 4 - 0.18, 0.3, h - 0.35, w / 4 + 0.18, 0.33, h + 0.25, "AB_Madera")         # washboard
    for k in range(8):
        B(mb, M, w / 4 - 0.15, 0.33, h - 0.28 + k * 0.05, w / 4 + 0.15, 0.345, h - 0.26 + k * 0.05, "AB_Acero")
    B(mb, M, -0.05, 0.08, h, 0.05, 0.13, h + 0.03, "AB_Vela")                                # soap

# ---------------------------------------------------------------- monitoring room
SCREENS = [0]
def crt(mb, M, x, z, size=1.0):
    """A CRT monitor sitting at (x, z) facing +y; its screen is a separate object Pantalla__N (Unity plays
    the camera feeds on it)."""
    w, hh = 0.5 * size, 0.42 * size
    B(mb, M, x - w / 2, 0.14, z, x + w / 2, 0.45, z + hh, "AB_Negro")                        # case
    B(mb, M, x - w / 2 + 0.08, 0.0, z + 0.05, x + w / 2 - 0.08, 0.14, z + hh - 0.07, "AB_Negro")   # tube
    B(mb, M, x - w / 2 + 0.02, 0.45, z + 0.02, x - w / 2 + 0.035, 0.46, z + hh - 0.02, "AB_Acero")
    B(mb, M, x + w / 2 - 0.035, 0.45, z + 0.02, x + w / 2 - 0.02, 0.46, z + hh - 0.02, "AB_Acero")
    for k in range(2):
        out_cyl(mb, M, x + w / 2 - 0.06 - k * 0.05, 0.45, z + 0.035, 0.012, 0.015, "AB_Acero", 6)
    out_cyl(mb, M, x - w / 2 + 0.06, 0.45, z + 0.035, 0.008, 0.01, "AB_Led", 6)
    SCREENS[0] += 1
    s = MB()
    sx, sz0, sz1 = w / 2 - 0.05, z + 0.05, z + hh - 0.07
    s.photo([(x + sx, 0.455, sz0), (x - sx, 0.455, sz0), (x - sx, 0.455, sz1), (x + sx, 0.455, sz1)], "AB_Pantalla", M)
    build(f"Pantalla__{SCREENS[0]:02d}", s, "Muebles")

def monitors(mb, M, w):
    """Surveillance desk: steel desk, two rows of CRTs on a rack, a sloped console of buttons and lights,
    VCR decks, a keyboard, tapes and a reel recorder."""
    table(mb, M, w, 0.8, 0.78, "AB_Acero")
    n = int(w / 0.6)
    for k in range(n):
        x = -w / 2 + 0.3 + k * 0.6
        crt(mb, M, x, 0.82)
        crt(mb, M, x, 1.32)
    B(mb, M, -w / 2, 0.0, 1.27, w / 2, 0.5, 1.3, "AB_Acero")                                 # rack shelf
    B(mb, M, -w / 2, 0.0, 1.78, w / 2, 0.5, 1.82, "AB_Acero")
    for x in (-w / 2, w / 2 - 0.03):
        B(mb, M, x, 0.0, 0.78, x + 0.03, 0.5, 1.82, "AB_Acero")
    P = M @ T(0, 0.55, 0.78) @ Rx(-12)                                                       # sloped console
    B(mb, P, -w / 2 + 0.4, 0, 0, w / 2 - 0.4, 0.22, 0.06, "AB_Hierro")
    for i in range(int((w - 1.0) / 0.06)):
        for j in range(3):
            mat = random.choice(["AB_Negro", "AB_Negro", "AB_Rojo", "AB_Led", "AB_Oro", "AB_Blanco"])
            bx = -w / 2 + 0.48 + i * 0.06
            B(mb, P, bx, 0.03 + j * 0.06, 0.06, bx + 0.03, 0.06 + j * 0.06, 0.075, mat)
    B(mb, M, -0.25, 0.62, 0.78, 0.25, 0.78, 0.8, "AB_Negro")                                 # keyboard
    for i in range(12):
        for j in range(3):
            B(mb, M, -0.23 + i * 0.038, 0.635 + j * 0.045, 0.8, -0.2 + i * 0.038, 0.665 + j * 0.045, 0.812, "AB_Blanco")
    for k in range(3):                                                                       # VCR decks under the desk top
        B(mb, M, -w / 2 + 0.2, 0.15, 0.1 + k * 0.13, -w / 2 + 0.65, 0.6, 0.2 + k * 0.13, "AB_Negro")
        B(mb, M, -w / 2 + 0.25, 0.6, 0.14 + k * 0.13, -w / 2 + 0.45, 0.605, 0.16 + k * 0.13, "AB_Hierro")
        out_cyl(mb, M, -w / 2 + 0.58, 0.6, 0.15 + k * 0.13, 0.008, 0.006, "AB_Led", 6)
    for k in range(6):                                                                       # tapes
        B(mb, M @ T(w / 2 - 0.6 + k * 0.05, 0.6, 0.78) @ Rz(random.uniform(-10, 10)), -0.02, -0.1, 0, 0.02, 0.1, 0.12, "AB_Negro")
    rx = w / 2 - 0.25                                                                        # reel recorder
    B(mb, M, rx - 0.18, 0.55, 0.78, rx + 0.18, 0.8, 0.9, "AB_Acero")
    for dx in (-0.09, 0.09):
        mb.cyl((rx + dx, 0.66, 0.9), 0.08, 0.015, "AB_Negro", 16, M=M)

def office_chair(mb, M):
    for a in range(5):
        ang = a * 2 * math.pi / 5
        q = M @ Vector((0.3 * math.cos(ang), 0.3 * math.sin(ang), 0.05))
        mb.beam(M @ Vector((0, 0, 0.08)), q, 0.04, 0.03, "AB_Negro")
        mb.ico(q - Vector((0, 0, 0.02)), 0.03, "AB_Negro")
    mb.cyl((0, 0, 0.08), 0.03, 0.35, "AB_Cromo", 8, M=M)
    mb.cyl((0, 0, 0.43), 0.24, 0.07, "AB_Cuero", 12, M=M)
    B(mb, M, -0.2, -0.27, 0.55, 0.2, -0.2, 1.05, "AB_Cuero")
    B(mb, M, -0.04, -0.24, 0.45, 0.04, -0.2, 0.6, "AB_Cromo")

def filing_cabinet(mb, M):
    """Four-drawer steel filing cabinet: handles, label holders, one drawer pulled out with folders."""
    w, d, h = 0.48, 0.62, 1.35
    B(mb, M, -w / 2, 0, 0, w / 2, d, h, "AB_Acero")
    open_k = random.randrange(4)
    for k in range(4):
        z0 = 0.05 + k * (h - 0.06) / 4; z1 = z0 + (h - 0.06) / 4 - 0.02
        dy = 0.3 if k == open_k else 0.0
        B(mb, M, -w / 2 + 0.02, d - 0.01 + dy - (0.3 if dy else 0), z0, w / 2 - 0.02, d + 0.01 + dy, z1, "AB_Acero")
        B(mb, M, -0.09, d + 0.01 + dy, (z0 + z1) / 2 - 0.015, 0.09, d + 0.04 + dy, (z0 + z1) / 2 + 0.015, "AB_Cromo")
        B(mb, M, -0.05, d + 0.01 + dy, z1 - 0.07, 0.05, d + 0.015 + dy, z1 - 0.035, "AB_Sabana")
        if dy:
            for f in range(5):
                B(mb, M, -w / 2 + 0.05, d - 0.25 + f * 0.05, z1 - 0.02, w / 2 - 0.05, d - 0.235 + f * 0.05, z1 + 0.05, "AB_Carton")

def barrel(mb, p):
    mb.cyl(p, 0.33, 0.95, "AB_Madera", 12, rz=0.3)
    for z in (0.15, 0.8):
        mb.cyl((p[0], p[1], p[2] + z), 0.345, 0.05, "AB_MetalOxidado", 12)

def wine_rack(mb, M, w, h=2.2):
    for x in [-w / 2 + k * w / 5 for k in range(6)]:
        B(mb, M, x, 0, 0, x + 0.04, 0.4, h, "AB_MaderaOscura")
    for z in [k * 0.3 for k in range(8)]:
        B(mb, M, -w / 2, 0, z, w / 2, 0.4, z + 0.03, "AB_MaderaOscura")
        for k in range(int(w / 0.12)):
            if random.random() < 0.6:   # bottles
                B(mb, M, -w / 2 + 0.05 + k * 0.12, 0.05, z + 0.04, -w / 2 + 0.12 + k * 0.12, 0.38, z + 0.11, "AB_Negro")

def sarcophagus(mb, M):
    B(mb, M, -0.5, -1.1, 0, 0.5, 1.1, 0.75, "AB_Escalera")
    lid = M @ T(0.15, 0, 0.75) @ Rz(random.uniform(-10, 10))
    B(mb, lid, -0.55, -1.15, 0, 0.55, 1.15, 0.12, "AB_Piedra")

def floor_lamp(mb, M):
    P = M @ T(0, 0.25, 0)
    mb.cyl((0, 0, 0), 0.2, 0.04, "AB_Oro", 12, M=P)
    for a in range(3):   # tripod feet
        ang = a * 2.094
        mb.beam(P @ Vector((0, 0, 0.3)), P @ Vector((math.cos(ang) * 0.2, math.sin(ang) * 0.2, 0.02)), 0.025, 0.025, "AB_Oro")
    mb.cyl((0, 0, 0.04), 0.018, 1.42, "AB_Oro", 8, M=P)
    for zz in (0.5, 1.0):
        mb.ico(P @ Vector((0, 0, zz)), 0.04, "AB_Oro", 1, 1, 1.3)
    mb.cyl((0, 0, 1.38), 0.3, 0.3, "AB_PantallaLampara", 12, M=P, rz=0.16)
    mb.cyl((0, 0, 1.34), 0.305, 0.045, "AB_Oro", 12, M=P)

def dead_plant(mb, M):
    base = M @ Vector((0, 0.3, 0))
    mb.cyl(base, 0.18, 0.45, "AB_Escalera", 10, rz=0.24)
    for _ in range(5):
        top = base + Vector((random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0.7, 1.3)))
        mb.beam(base + Vector((0, 0, 0.4)), top, 0.02, 0.02, "AB_Tronco")

def chest(mb, M):
    B(mb, M, -0.45, 0, 0, 0.45, 0.5, 0.48, "AB_Madera")
    B(mb, M, -0.47, -0.02, 0.48, 0.47, 0.52, 0.55, "AB_MaderaOscura")
    B(mb, M, -0.05, 0.5, 0.3, 0.05, 0.53, 0.42, "AB_MetalOxidado")

def pickup_mesh(kind):
    """Small pickup geometry in local space (on a surface at z = 0, facing +Y)."""
    mb = MB()
    if kind == "foto":   # catalogue 12: the real family photo in a gilded frame, lying face up
        a, b = 0.12, 0.12                         # image aspect 1254 x 1254 (square)
        mb.box((-a - 0.035, -b - 0.035, 0), (a + 0.035, b + 0.035, 0.02), "AB_Oro")
        mb.box((-a - 0.012, -b - 0.012, 0.02), (a + 0.012, b + 0.012, 0.024), "AB_MaderaOscura")
        for sx in (-1, 1):
            for sy in (-1, 1):
                mb.ico((sx * (a + 0.03), sy * (b + 0.03), 0.022), 0.022, "AB_Oro", 1, 1, 0.5)
        mb.photo([(-a, -b, 0.0255), (a, -b, 0.0255), (a, b, 0.0255), (-a, b, 0.0255)], "AB_FotoFamilia")
    elif kind == "dibujo":
        mb.box((-0.15, -0.105, 0), (0.15, 0.105, 0.004), "AB_Sabana")
        for k, mat in enumerate(["AB_TelaRoja", "AB_TelaAzul", "AB_TelaAmarilla", "AB_Negro"]):
            mb.box((-0.11 + k * 0.06, -0.06, 0.004), (-0.09 + k * 0.06, 0.07 - k * 0.01, 0.006), mat)
    elif kind == "vhs":
        mb.box((-0.095, -0.05, 0), (0.095, 0.05, 0.026), "AB_Negro")
        mb.box((-0.07, -0.03, 0.026), (0.07, 0.03, 0.028), "AB_Sabana")
    elif kind == "carta":
        mb.box((-0.12, -0.07, 0), (0.12, 0.07, 0.006), "AB_Cortina")
        mb.cyl((0, 0, 0.006), 0.02, 0.006, "AB_TelaRoja", 10)
    elif kind == "relicario":
        mb.cyl((0, 0, 0), 0.03, 0.012, "AB_Llave", 12)
        mb.beam((0, 0.03, 0.005), (0.08, 0.12, 0.005), 0.006, 0.006, "AB_Llave")
        mb.beam((0.08, 0.12, 0.005), (-0.05, 0.14, 0.005), 0.006, 0.006, "AB_Llave")
    elif kind == "diario":   # catalogue 11: leather-bound book with brass corners and a centre boss
        mb.box((-0.12, -0.085, 0), (0.12, 0.085, 0.008), "AB_Cuero")
        mb.box((-0.12, -0.085, 0.042), (0.12, 0.085, 0.05), "AB_Cuero")
        mb.box((-0.128, -0.085, 0), (-0.11, 0.085, 0.05), "AB_Cuero")
        mb.box((-0.11, -0.08, 0.008), (0.115, 0.08, 0.042), "AB_Sabana")
        for sx in (-1, 1):
            for sy in (-1, 1):
                xa, xb = sorted((sx * 0.123, sx * 0.1)); ya, yb = sorted((sy * 0.088, sy * 0.065))
                mb.box((xa, ya, 0.046), (xb, yb, 0.053), "AB_Oro")
        mb.ico((0, 0, 0.05), 0.03, "AB_Oro", 1, 1, 0.25)
        for x in (-0.123, -0.115):
            mb.box((x, -0.085, 0.01), (x + 0.004, 0.085, 0.04), "AB_Oro")
    elif kind == "papel":
        mb.box((-0.105, -0.148, 0), (0.105, 0.148, 0.003), "AB_Sabana")
        mb.box((-0.08, -0.13, 0.003), (0.13, 0.16, 0.005), "AB_Sabana", Rz(12))
    elif kind == "Medicamento":
        mb.cyl((0, 0, 0), 0.035, 0.1, "AB_Blanco", 10)
        mb.cyl((0, 0, 0.1), 0.037, 0.02, "AB_TelaRoja", 10)
    elif kind == "Fotografia":   # a worn print of Lucía in the tree
        a, b = 0.07, 0.075
        mb.box((-a - 0.008, -b - 0.008, 0), (a + 0.008, b + 0.008, 0.003), "AB_Sabana")
        mb.photo([(-a, -b, 0.0035), (a, -b, 0.0035), (a, b, 0.0035), (-a, b, 0.0035)], "AB_FotoLucia")
    elif kind == "Vela":   # catalogue 14: brass chamberstick, dripping candle
        mb.cyl((0, 0, 0), 0.075, 0.012, "AB_Oro", 14)
        mb.cyl((0, 0, 0.012), 0.08, 0.012, "AB_Oro", 14, rz=0.06)
        mb.beam((0.075, 0, 0.02), (0.11, 0, 0.02), 0.012, 0.008, "AB_Oro")
        mb.cyl((0.12, 0, 0.012), 0.018, 0.012, "AB_Oro", 8)
        mb.cyl((0, 0, 0.012), 0.03, 0.03, "AB_Oro", 10)
        mb.cyl((0, 0, 0.04), 0.026, 0.16, "AB_Vela", 10, rz=0.024)
        for k in range(4):
            ang = k * 1.7 + 0.4
            mb.ico((math.cos(ang) * 0.025, math.sin(ang) * 0.025, 0.09 + 0.03 * math.sin(k * 2.3)), 0.012, "AB_Vela", 1, 1, 2.5)
        mb.cyl((0, 0, 0.026), 0.04, 0.008, "AB_Vela", 10)
        mb.box((-0.002, -0.002, 0.2), (0.002, 0.002, 0.215), "AB_Negro")
    elif kind == "caja":   # catalogue 15: carved box on bun feet, velvet lining, ballerina on her spindle
        mb.box((-0.13, -0.09, 0.015), (0.13, 0.09, 0.115), "AB_MaderaTallada")
        for z0 in (0.015, 0.1):
            mb.box((-0.133, -0.093, z0), (0.133, 0.093, z0 + 0.012), "AB_Oro")
        for sx in (-1, 1):
            for sy in (-1, 1):
                mb.ico((sx * 0.115, sy * 0.075, 0.012), 0.016, "AB_Oro")
            mb.ico((sx * 0.133, 0, 0.065), 0.02, "AB_Oro", 0.4, 1.2, 1)
        mb.box((-0.12, -0.08, 0.112), (0.12, 0.08, 0.116), "AB_Terciopelo")
        lid = T(0, 0.09, 0.115) @ Matrix.Rotation(math.radians(-75), 4, 'X')   # open lid
        mb.box((-0.13, 0, 0), (0.13, 0.18, 0.025), "AB_MaderaTallada", lid)
        mb.box((-0.12, 0.01, -0.002), (0.12, 0.17, 0.0), "AB_Terciopelo", lid)
        mb.box((-0.04, 0.03, -0.004), (0.04, 0.09, -0.002), "AB_Espejo", lid)
        mb.cyl((0, 0, 0.116), 0.025, 0.02, "AB_Oro", 10)
        mb.beam((0, 0, 0.136), (0, 0, 0.17), 0.006, 0.006, "AB_Oro")
        mb.cyl((0, 0, 0.165), 0.035, 0.018, "AB_TelaRosa", 10, rz=0.012)       # tutu
        mb.cyl((0, 0, 0.183), 0.01, 0.03, "AB_TelaRosa", 8, rz=0.008)           # bodice
        mb.ico((0, 0, 0.222), 0.01, "AB_Vela")                                 # head
        mb.beam((-0.03, 0, 0.215), (0.03, 0, 0.215), 0.004, 0.004, "AB_Vela")   # arms
        mb.beam((0, 0, 0.215), (0.01, 0, 0.245), 0.004, 0.004, "AB_Vela")
    return mb

def stand(room):
    """Side table against a free wall to show a pickup on; falls back to the floor."""
    M = room.wall(0.7, random.sample("SNWE", 4))
    if M is not None:
        table(room.mb, M, 0.55, 0.45, 0.75, "AB_MaderaOscura")
        return M @ Vector((0, 0.22, 0.75)), M
    p = random_floor_point(room, 1.3) or room.centre()
    frame = T(*p) @ Rz(random.uniform(0, 360))
    return Vector(p), frame

def place_pickup(name, kind, room):
    top, frame = stand(room)
    PICKUP_SPOTS.append(Vector(top))
    world_frame = T(*top) @ frame.to_3x3().to_4x4() @ Rz(random.uniform(-25, 25))
    local = pickup_mesh(kind)
    mb = MB()
    mb.v = [world_frame @ v for v in local.v]; mb.f = local.f; mb.m = local.m; mb.uv = local.uv
    build(name, mb, "Interactivos", top)

RES_N = [0]
def place_story_and_resources(room):
    name = room.key[1]
    for oid, where in STORY_OBJECTS.items():
        if where == name:
            place_pickup(f"Objeto__{oid}", oid, room)
    for did, where in STORY_DOCUMENTS.items():
        if where == name:
            place_pickup(f"Documento__{did}", "papel", room)
    for kind, where in RESOURCES.items():
        for _ in range(where.count(name)):
            RES_N[0] += 1
            place_pickup(f"Recurso__{kind}__{RES_N[0]:02d}", kind, room)
    if name in MUSIC_BOXES:
        place_pickup(f"CajaMusical__{MUSIC_BOXES.index(name)}", "caja", room)

def spawn_points(room):
    """Where the creature may appear: room centre, plus every ~6 m along long rooms."""
    x0, y0, x1, y1 = room.rect
    z = room.z + 0.05
    pts = [((x0 + x1) / 2, (y0 + y1) / 2)]
    if x1 - x0 > 12:
        pts += [(x, (y0 + y1) / 2) for x in np.arange(x0 + 3, x1 - 2, 6.0)]
    if y1 - y0 > 12:
        pts += [((x0 + x1) / 2, y) for y in np.arange(y0 + 3, y1 - 2, 6.0)]
    for k, (x, y) in enumerate(pts):
        empty(f"Aparicion__{LEVEL_NAME[room.L]}_{room.key[1]}_{k}", (x, y, z))

FILL = {"sala": 5, "comedor": 4, "musica": 4, "galeria": 4, "recamara": 3, "recamara_principal": 4,
        "estudio": 3, "despacho": 3, "biblioteca": 2, "pasillo": 6, "costura": 3, "juegos": 3, "rec_servicio": 2}

def fill(room):
    """Small wall-side clutter so big rooms don't look empty."""
    for _ in range(FILL.get(room.kind, 0)):
        M = room.wall(0.7, random.sample("SNWE", 4))
        if M is None:
            return
        random.choice([floor_lamp, dead_plant, chest, armchair,
                       lambda mb, M: table_lamp(mb, T(*table(mb, M, 0.55, 0.5, 0.65, "AB_MaderaTallada")) @ M.to_3x3().to_4x4(), 0.8),
                       lambda mb, M: table(mb, M, 0.55, 0.5, 0.65, "AB_MaderaOscura")])(room.mb, M)

# ---------------------------------------------------------------- per room kind
def furnish(room):
    k, mb, wall = room.kind, room.mb, room.wall
    x0, y0, x1, y1 = room.rect
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    z = room.z
    if k == "sala":
        M = wall(2.2, "NE", tall=True)
        if M:
            fireplace(mb, M)
            photo_frame(mb, M, "AB_FotoFamilia", 0.74, 0.74, 1.7, y=0.41)   # the family above the hearth
            for dx in (-0.85, 0.85):
                mb.cyl((0, 0, 0), 0.04, 0.012, "AB_Oro", 10, M=M @ T(dx, 0.5, 1.33))
                mb.cyl((0, 0, 1.345), 0.018, 0.2, "AB_Vela", 8, M=M @ T(dx, 0.5, 0))
        rug(room, 4.5, 3.5)
        sofa(mb, T(cx, cy - 1.6, z), 2.4)
        for dx in (-2.3, 2.3):
            armchair(mb, T(cx + dx, cy, z) @ Rz(90 if dx > 0 else -90))
        top = coffee_table(mb, T(cx, cy + 0.15, z))
        for i in range(3):
            B(mb, T(top.x - 0.35, top.y, top.z + i * 0.045) @ Rz(random.uniform(-12, 12)), -0.13, -0.09, 0, 0.13, 0.09, 0.045, random.choice(BOOKS))
        candles(mb, (top.x + 0.3, top.y, top.z), 2)
        for _ in range(2):
            M = wall(1.6, "SW", tall=True)
            if M: bookshelf(mb, M, 1.6, 2.0, full=0.5)
        sheet_covered(mb, (x0 + 2.0, y1 - 1.6, z), (2.0, 0.9, 0.9), 5)
        toppled_chair(mb, (cx + 3.5, cy + 2.2, z), 30)
        for _ in range(3): painting(room)
        debris(mb, room, 10)
    elif k == "vestibulo":
        B(mb, T(20.5, 1.1, z), -1.2, -1.0, 0, 1.2, 1.0, 0.012, "AB_Alfombra")
        # fallen chandelier, in the west alcove out of every walkway
        c = Vector((16.0, 1.15, z))
        mb.cyl(c, 0.7, 0.12, "AB_Oro", 16)
        for a in range(8):
            ang = a * math.pi / 4
            p = c + Vector((math.cos(ang) * 0.7, math.sin(ang) * 0.7, 0.06))
            mb.beam(c + Vector((0, 0, 0.3)), p, 0.04, 0.04, "AB_Oro")
            mb.cyl((p.x, p.y, z + 0.06), 0.02, 0.08, "AB_Vela", 6)
            B(mb, T(p.x + random.uniform(-0.3, 0.3), p.y + random.uniform(-0.3, 0.3), z) @ Rz(random.uniform(0, 90)),
              -0.04, -0.04, 0, 0.04, 0.04, 0.03, "AB_Vidrio")
        M = wall(0.5, "E", tall=True, depth=0.5)
        if M:   # grandfather clock
            B(mb, M, -0.24, 0, 0, 0.24, 0.4, 0.3, "AB_MaderaTallada")
            B(mb, M, -0.2, 0, 0.3, 0.2, 0.32, 1.5, "AB_MaderaTallada")
            B(mb, M, -0.24, 0, 1.5, 0.24, 0.4, 2.05, "AB_MaderaTallada")
            mb.ico(M @ Vector((0, 0.3, 2.12)), 0.12, "AB_MaderaTallada", 2.0, 0.6, 0.8)
            mb.cyl((0, 0, 0), 0.17, 0.02, "AB_Blanco", 16, M=M @ T(0, 0.4, 1.77) @ Rx(-90))
            mb.beam(M @ Vector((0, 0.33, 1.3)), M @ Vector((0.06, 0.33, 0.6)), 0.015, 0.01, "AB_Oro")
        M = wall(1.4, "E", depth=0.5)
        if M:   # console with a lamp and a cracked mirror over it
            top = table(mb, M, 1.3, 0.42, 0.8, "AB_MaderaTallada")
            table_lamp(mb, T(*top) @ M.to_3x3().to_4x4() @ T(0.4, 0, 0), 0.8)
            candles(mb, (top.x, top.y, top.z), 3)
            mirror(mb, M, 0.75, 1.0, 1.25, y=-0.02)
        debris(mb, room, 8)
        painting(room, "E")
    elif k == "guardarropa":
        M = room.frame("W", 9.0)
        wardrobe_obj(room, M, 1.2, "R")
        for y in (9.75,):
            mb.beam((16.9, y, z), (16.9, y, z + 1.8), 0.05, 0.05, "AB_MaderaOscura")
    elif k == "biblioteca":
        for side in "NSWE":
            for width in (2.0, 2.0, 2.0, 1.4, 1.4, 1.4, 1.4):   # narrower cases fit between windows
                M = wall(width, side, tall=True)
                if M: bookshelf(mb, M, width, 3.0)
        for (xs, ys) in ((29.75, 2.2), (35.25, 2.2), (29.75, 7.8), (35.25, 7.8)):   # back-to-back stacks
            bookshelf(mb, T(xs, ys, z), 2.5, 2.2)
            bookshelf(mb, T(xs, ys, z) @ Rz(180), 2.5, 2.2)
        room.key_spot = table(mb, T(cx, cy, z) @ Rz(90), 2.2, 1.1, 0.78, "AB_MaderaTallada", y=-0.55)
        table_lamp(mb, T(cx + 0.2, cy + 0.7, z + 0.78), 0.9)
        chair(mb, T(cx - 1.0, cy, z) @ Rz(-90), "AB_MaderaOscura", "AB_TelaRoja")
        for dx in (-3.5, 3.5):
            armchair(mb, T(cx + dx, cy + 1.5, z) @ Rz(180), "AB_Cuero")
        rug(room, 6, 4)
        mb.ico((cx + 4, cy - 2, z + 1.0), 0.35, "AB_Carton")
        mb.cyl((cx + 4, cy - 2, z), 0.08, 0.65, "AB_MaderaOscura", 8)
        for _ in range(6):   # fallen books
            p = (random.uniform(x0 + 1, x1 - 1), random.uniform(y0 + 1, y1 - 1), z)
            B(mb, T(*p) @ Rz(random.uniform(0, 180)), -0.12, -0.08, 0, 0.12, 0.08, 0.04, random.choice(BOOKS))
        mb.beam((x0 + 3, y1 - 0.5, z), (x0 + 3, y1 - 1.6, z + 2.8), 0.4, 0.05, "AB_Madera")
        debris(mb, room, 6)
    elif k == "pasillo":
        for _ in range(5):
            M = wall(1.0, "NS")
            if M:
                r = random.random()
                if r < 0.4: table(mb, M, 0.9, 0.4, 0.8, "AB_MaderaOscura")
                elif r < 0.7: chair(mb, M)
                else: B(mb, M, -0.2, 0, 0, 0.2, 0.4, 1.0, "AB_Piedra"); mb.ico(M @ Vector((0, 0.2, 1.25)), 0.22, "AB_Piedra")
        B(mb, T(*room.centre()), -(x1 - x0) / 2 + 1.5, -0.6, 0, (x1 - x0) / 2 - 1.5, 0.6, 0.01, "AB_Alfombra")
        for _ in range(5): painting(room, random.choice(["N", "S"]))
        debris(mb, room, 14)
        toppled_chair(mb, (random.uniform(x0 + 3, x1 - 3), cy, z), random.uniform(0, 180))
    elif k == "comedor":
        rug(room, 4.0, 9.0)
        table(mb, T(cx, cy, z) @ Rz(90), 7.0, 1.4, 0.78, "AB_MaderaOscura", y=-0.7)
        for k2 in range(6):
            yy = cy - 3.0 + k2 * 1.2
            for sx in (-1, 1):
                p = (cx + sx * 1.15, yy, z)
                if random.random() < 0.25:
                    toppled_chair(mb, (p[0] + sx * 0.6, p[1], z), random.uniform(0, 180))
                else:
                    chair(mb, T(*p) @ Rz(-90 if sx < 0 else 90), "AB_MaderaOscura", "AB_TelaRoja")
        for sy in (-1, 1):
            chair(mb, T(cx, cy + sy * 4.0, z) @ Rz(0 if sy < 0 else 180), "AB_MaderaOscura", "AB_TelaRoja")
        for yy in (cy - 2, cy, cy + 2):
            candles(mb, (cx, yy, z + 0.78), 3)
        for _ in range(2):
            M = wall(2.4, "WE")
            if M:
                B(mb, M, -1.2, 0, 0, 1.2, 0.5, 0.95, "AB_MaderaOscura")
                B(mb, M, -1.0, 0, 0.95, 1.0, 0.3, 2.2, "AB_MaderaOscura")
        for _ in range(4): painting(room)
        debris(mb, room, 8)
    elif k == "cocina":
        M = wall(1.0, "NWE", tall=True)                 # the range and its flue first: it needs a clear wall
        if M: stove(mb, M)
        M = wall(0.8, "NWE", tall=True)
        if M: fridge(mb, M)
        sink = True
        for side in "NWE":
            for _ in range(4):
                M = wall(2.0, side)
                if M:
                    counter(mb, M, 2.0, sink=sink)
                    sink = False
        I = T(cx, cy, z)                                 # island: cabinets back to back under one top, stools
        kitchen_base(mb, I @ T(0, -0.6, 0), 2.6, splash=False)
        kitchen_base(mb, I @ T(0, 0.6, 0) @ Rz(180), 2.6, splash=False)
        for k in range(3):
            if random.random() < 0.8:
                stool(mb, (cx - 0.9 + k * 0.9, cy - 0.95, z + 0.7))
        for _ in range(10):
            p = (cx + random.uniform(-3, 3), cy + random.uniform(-3, 3), z)
            B(mb, T(*p) @ Rz(random.uniform(0, 180)), -0.08, -0.08, 0, 0.08, 0.08, 0.015, "AB_Blanco")
        debris(mb, room, 6)
    elif k == "despensa":
        for side in "NEW":
            M = wall(1.8, side, tall=True)
            if M: shelf_metal(mb, M, 1.8)
        for _ in range(3): barrel(mb, (cx + random.uniform(0.2, 0.7), cy + random.uniform(-0.6, 0.6), z))   # clear of the kitchen door
    elif k == "lavanderia":
        for _ in range(2):
            M = wall(0.7, "NWE")
            if M: washer(mb, M)
        M = wall(1.3, "NWE")
        if M: wash_sink(mb, M)
        mb.beam((x0 + 0.3, cy, z + 2.0), (x1 - 0.3, cy, z + 2.0), 0.01, 0.01, "AB_Acero")
        for k2 in range(3):
            B(mb, T(x0 + 0.8 + k2 * 0.7, cy, z), -0.25, -0.01, 1.2, 0.25, 0.01, 2.0, random.choice(["AB_Sabana", "AB_Tela"]))
    elif k == "musica":
        grand_piano(mb, T(cx - 1.5, cy + 0.5, z) @ Rz(20), random.Random(4000))
        rug(room, 5, 6)
        for r_ in range(2):
            for c_ in range(4):
                p = (cx + 1.0 + c_ * 0.8, cy - 2.5 - r_ * 1.0, z)
                if random.random() < 0.3:
                    toppled_chair(mb, p, random.uniform(0, 360))
                else:
                    chair(mb, T(*p) @ Rz(180), "AB_MaderaOscura", "AB_TelaRoja")
        stand_rng = random.Random(4200)
        for p in ((cx + 1.5, cy + 3.5), (cx + 0.5, cy + 4.2)):
            music_stand(mb, T(p[0], p[1], z) @ Rz(stand_rng.uniform(-20, 20)), stand_rng)
        M = wall(0.8, "NE", tall=True)
        if M:   # cello case leaning
            cello(mb, M, random.Random(4300))
        for _ in range(4): painting(room)
        debris(mb, room, 8)
    elif k == "bano":
        big = (x1 - x0) * (y1 - y0) > 25
        M = wall(0.6, "NSWE", depth=0.75)
        if M: toilet(mb, M)
        M = wall(0.7, "NSWE", tall=True, depth=0.55)
        if M: pedestal_sink(mb, M)
        if big or random.random() < 0.7:
            M = wall(1.8, "NSWE", tall=True)
            if M: clawfoot_tub(mb, M, 1.7)
        M = wall(0.7, "NSWE", tall=True, depth=0.2)
        if M: towel_rail(mb, M)
        debris(mb, room, 4)
    elif k == "servicio":
        M = wall(1.6, "NWE", tall=True)
        if M: shelf_metal(mb, M, 1.6)
        M = wall(1.1, "NWE", tall=True)
        if M: wardrobe_obj(room, M, 1.1, "R")
        for _ in range(3):
            mb.cyl((cx + random.uniform(-1, 1), cy + random.uniform(-1, 1), z), 0.16, 0.3, "AB_MetalOxidado", 10, rz=0.19)
    elif k == "despacho":
        room.key_spot = desk(mb, T(cx, cy - 0.5, z))
        armchair(mb, T(cx, cy + 1.3, z) @ Rz(180), "AB_Cuero")
        for side in "NE":
            for _ in range(3):
                M = wall(1.8, side, tall=True)
                if M: bookshelf(mb, M, 1.8, 2.6)
        M = wall(0.8, "WS")
        if M:   # safe, door hanging open
            B(mb, M, -0.4, 0, 0, 0.4, 0.7, 1.0, "AB_Acero")
            B(mb, M @ T(0.4, 0.7, 0) @ Rz(-110), 0, 0, 0.05, 0.75, 0.04, 0.95, "AB_Acero")
        sofa(mb, T(cx - 2, cy - 2.5, z), 1.5)
        mirror(mb, room.frame('W', cy + 2.0), 0.6, 0.9, 1.3, y=-0.02) if not blocks_path(room.L, x0, cy + 1.6, x0 + 0.3, cy + 2.4) else None
        rug(room, 4, 3)
        for _ in range(2): painting(room)
        debris(mb, room, 6)
    elif k in ("recamara", "recamara_principal", "rec_servicio"):
        main = k == "recamara_principal"
        beds = 2 if k == "rec_servicio" else 1
        for _ in range(beds):
            M = wall(2.0 if main else 1.5, "NSWE", depth=2.3)   # the whole bed, not just its head
            if M: bed_obj(room, M, 1.9 if main else (1.0 if k == "rec_servicio" else 1.4), 2.15, "C")
        for _ in range(2 if main else 1):
            M = wall(1.3, "NSWE", tall=True)
            if M: wardrobe_obj(room, M, 1.3, "R")
        for _ in range(2):   # nightstands with a lamp
            M = wall(0.5, "NSWE", depth=0.5)
            if M:
                B(mb, M, -0.25, 0, 0.08, 0.25, 0.4, 0.6, "AB_MaderaTallada")
                B(mb, M, -0.21, 0.4, 0.38, 0.21, 0.415, 0.55, "AB_MaderaOscura")
                for sx in (-1, 1):
                    for yy in (0.04, 0.36):
                        mb.ico(M @ Vector((sx * 0.21, yy, 0.05)), 0.04, "AB_MaderaTallada", 1, 1, 1.2)
                table_lamp(mb, M @ T(0, 0.2, 0.6), 0.75)
        M = wall(1.4, "NSWE", tall=True, depth=0.6)
        if M:   # dresser and its mirror
            B(mb, M, -0.7, 0, 0.08, 0.7, 0.5, 0.85, "AB_MaderaTallada")
            B(mb, M, -0.72, -0.01, 0.85, 0.72, 0.52, 0.88, "AB_MaderaTallada")
            for zz in (0.18, 0.42, 0.64):
                B(mb, M, -0.64, 0.5, zz, 0.64, 0.515, zz + 0.18, "AB_MaderaOscura")
                for sx in (-1, 1):
                    mb.ico(M @ Vector((sx * 0.35, 0.52, zz + 0.09)), 0.016, "AB_Oro")
            mirror(mb, M, 0.8, 1.0, 0.95, y=-0.02)
        if main:
            M = wall(2.2, "NSWE", tall=True)
            if M: fireplace(mb, M)
            sofa(mb, room.at(0.5, 0.2), 1.5)
        rug(room, 3.0, 2.2, room.at(0.5, 0.5))
        if random.random() < 0.6: toppled_chair(mb, room.at(random.random(), random.random()).to_translation(), random.uniform(0, 360))
        for _ in range(2): painting(room)
        debris(mb, room, 6)
    elif k == "vestidor":
        for side in "SWE":
            M = wall(1.2, side, tall=True)
            if M: wardrobe_obj(room, M, 1.2, "R")
        mannequin(mb, room.centre())
    elif k == "galeria":
        for _ in range(3):
            M = wall(0.6, "SWE")
            if M:
                B(mb, M, -0.3, 0, 0, 0.3, 0.6, 1.0, "AB_Piedra")
                mb.ico(M @ Vector((0, 0.3, 1.35)), 0.28, "AB_Piedra", 0.8, 0.8, 1.2)
        for _ in range(4): painting(room)
        for p in ((16.5, 1.5), (23.5, 1.5)):
            bench(mb, T(p[0], p[1], z), 1.2)
        debris(mb, room, 6)
    elif k == "ninos":
        for _ in range(2):
            M = wall(1.1, "SWE")
            if M: bed_obj(room, M, 0.9, 1.7, "C")
        M = wall(1.1, "SWE", tall=True)
        if M: wardrobe_obj(room, M, 1.1, "R")
        M = wall(1.0, "NSWE")
        if M: B(mb, M, -0.5, 0, 0, 0.5, 0.5, 0.5, "AB_TelaAzul")
        rocking_horse(mb, room.at(0.3, 0.6, 30))
        table(mb, room.at(0.6, 0.4), 0.9, 0.6, 0.5, "AB_Madera")
        for s in random.sample("SWE", 3):   # Lucía in her tree, framed over her things
            spans = [p for p in room.free(s, True) if p[1] - p[0] > 1.0]
            if spans:
                s0, s1 = random.choice(spans)
                photo_frame(mb, room.frame(s, (s0 + s1) / 2), "AB_FotoLucia", 0.5, 0.53, 1.45, y=-0.02)
                break
        toys(mb, room, 18)
        room.key_spot = None
        debris(mb, room, 4)
    elif k == "juegos":
        B(mb, room.at(0.5, 0.5), -1.3, -0.75, 0.65, 1.3, 0.75, 0.82, "AB_TelaVerde")
        B(mb, room.at(0.5, 0.5), -1.4, -0.85, 0, 1.4, 0.85, 0.65, "AB_MaderaOscura")
        M = wall(1.5, "NSWE", tall=True)
        if M:   # dollhouse
            B(mb, M, -0.6, 0, 0.6, 0.6, 0.5, 1.4, "AB_TelaRosa")
            B(mb, M, -0.65, 0, 1.4, 0.65, 0.55, 1.5, "AB_TelaRoja")
            table(mb, M, 1.4, 0.55, 0.6, "AB_Madera")
        for _ in range(2):
            M = wall(1.5, "NSWE", tall=True)
            if M: bookshelf(mb, M, 1.5, 1.6, full=0.5)
        toys(mb, room, 20)
        rocking_horse(mb, room.at(0.2, 0.8, 120))
    elif k == "costura":
        table(mb, room.at(0.5, 0.4), 1.6, 0.8, 0.76, "AB_Madera")
        B(mb, room.at(0.5, 0.4), -0.25, 0.25, 0.76, 0.25, 0.5, 1.05, "AB_Negro")
        for f in (0.2, 0.5, 0.8):
            mannequin(mb, room.at(f, 0.85).to_translation())
        M = wall(1.2, "NSWE", tall=True)
        if M: wardrobe_obj(room, M, 1.2, "R")
        for _ in range(6):
            p = room.at(random.random(), random.random()).to_translation()
            mb.cyl(p, 0.08, 1.0, random.choice(["AB_TelaRoja", "AB_TelaAzul", "AB_Cortina"]), 8)
    elif k == "roperia":
        for side in "NWE":
            M = wall(1.4, side, tall=True)
            if M:
                shelf_metal(mb, M, 1.4, 2.0, boxes=False)
                for zz in (0.13, 0.63, 1.13):
                    B(mb, M, -0.6, 0.05, zz, 0.6, 0.45, zz + 0.25, "AB_Sabana")
        M = wall(1.0, "NSWE", tall=True)
        if M: wardrobe_obj(room, M, 1.0, "R")
    elif k == "estudio":
        room.key_spot = table(mb, room.at(0.5, 0.3), 1.6, 0.8, 0.78, "AB_MaderaOscura")
        B(mb, room.at(0.5, 0.3), -0.2, 0.2, 0.78, 0.2, 0.5, 0.95, "AB_Negro")
        chair(mb, room.at(0.5, 0.15), "AB_MaderaOscura", "AB_TelaRoja")
        for _ in range(4):
            M = wall(1.6, "NSWE", tall=True)
            if M: bookshelf(mb, M, 1.6, 2.4)
        debris(mb, room, 6)
    elif k == "pasillo_sot":
        for _ in range(6):
            M = wall(1.2, "NS")
            if M:
                if random.random() < 0.5: shelf_metal(mb, M, 1.2, 1.6)
                else: barrel(mb, M.to_translation() + (M.to_3x3() @ Vector((0, 0.4, 0))))
        for xx in range(4):
            mb.beam((x0 + 1, y0 + 0.4 + xx * 0.12, z + CEIL - 0.3), (x1 - 1, y0 + 0.4 + xx * 0.12, z + CEIL - 0.3), 0.08, 0.08, "AB_MetalOxidado")
        debris(mb, room, 10)
    elif k == "bodega":
        for side in "NSW":
            for _ in range(4):
                M = wall(2.0, side, tall=True)
                if M: wine_rack(mb, M, 2.0)
        for i in range(3):
            for j in range(3):
                barrel(mb, (x0 + 4 + i * 1.6, y0 + 4 + j * 1.8, z))
        table(mb, room.at(0.8, 0.8), 1.2, 0.8, 0.8)
    elif k == "calderas":
        boiler(mb, (cx - 2.0, cy, z), 180)
        boiler(mb, (cx + 1.5, cy + 1.0, z), 200)
        for k in range(2):   # a coal shovel and a poker leaning on the pile
            mb.beam((x0 + 2.6 + k * 0.2, y1 - 2.4, z + 0.05), (x0 + 2.4 + k * 0.2, y1 - 2.9, z + 1.2), 0.03, 0.03, "AB_Madera")
        B(mb, T(x0 + 2.6, y1 - 2.4, z), -0.12, -0.15, 0, 0.12, 0.15, 0.03, "AB_Hierro")
        mb.ico((x0 + 1.5, y1 - 1.5, z), 1.2, "AB_Carbon", 1, 1, 0.5)
        M = wall(2.0, "NSE")
        if M: table(mb, M, 2.0, 0.8, 0.9, "AB_Madera")
    elif k == "taller":
        for _ in range(2):
            M = wall(2.2, "NSWE", tall=True)
            if M: workbench(mb, M, 2.2)
        M = wall(1.6, "NSWE", tall=True)
        if M: shelf_metal(mb, M, 1.6)
        for k2 in range(6):
            mb.beam((x0 + 1 + k2 * 0.2, y1 - 0.4, z), (x0 + 1.2 + k2 * 0.2, y1 - 0.4, z + 2.6), 0.15, 0.04, "AB_PisoMadera")
    elif k == "almacen":
        for side in "NE":
            M = wall(1.6, side, tall=True)
            if M: shelf_metal(mb, M, 1.6)
        sheet_covered(mb, (cx, cy, z), (1.4, 1.0, 1.1), 10)
    elif k == "monitoreo":
        M = wall(4.2, "EN", tall=False)
        if M:
            monitors(mb, M, 4.2)
            room.key_spot = M @ Vector((-1.6, 0.6, 0.78))
            office_chair(mb, M @ T(0.4, 1.25, 0) @ Rz(200))
        for _ in range(3):
            M = wall(0.6, "SW", tall=True)
            if M: filing_cabinet(mb, M)
        for _ in range(12):
            p = (random.uniform(x0 + 1, x1 - 1), random.uniform(y0 + 1, y1 - 1), z)
            B(mb, T(*p) @ Rz(random.uniform(0, 180)), -0.11, -0.15, 0, 0.11, 0.15, 0.003, "AB_Sabana")
    elif k == "nino":
        M = wall(1.0, "NWE")
        if M: bed_obj(room, M, 0.9, 1.7, "C")
        chair(mb, T(x0 + 0.9, y1 - 0.9, z) @ Rz(135))   # facing the corner
        toys(mb, room, 10)
        for k2 in range(8):   # drawings on the walls
            side = random.choice("WE")
            xw = x0 + 0.1 if side == "W" else x1 - 0.1
            yw = random.uniform(y0 + 0.8, y1 - 0.8)
            B(mb, T(xw, yw, z) @ Rz(random.uniform(-15, 15)), -0.005, -0.15, 1.0 + random.uniform(0, 0.8), 0.005, 0.15, 1.4 + random.uniform(0, 0.8), "AB_Sabana")
        for k2 in range(3):
            mb.beam((x1 - 0.3, cy - 1 + k2, z + 1.5), (x1 - 1.2 - k2 * 0.3, cy - 1 + k2, z), 0.04, 0.04, "AB_MetalOxidado")
    elif k == "cripta":
        for i in range(3):
            if i == 1:   # Lucía's coffin is its own object (third ending)
                tomb = MB()
                sarcophagus(tomb, T(x0 + 2.0 + i * 1.9, cy, z))
                build("Tumba_Lucia", tomb, "Interactivos", (x0 + 2.0 + i * 1.9, cy, z))
            else:
                sarcophagus(mb, T(x0 + 2.0 + i * 1.9, cy, z))
        M = wall(2.0, "E", tall=True)
        if M:
            B(mb, M, -1.0, 0, 0, 1.0, 0.8, 1.0, "AB_Piedra")
            candles(mb, M @ Vector((0, 0.4, 1.0)), 9)
            B(mb, M, -0.05, 0.1, 1.0, 0.05, 0.2, 2.2, "AB_MetalOxidado")
            B(mb, M, -0.4, 0.1, 1.8, 0.4, 0.2, 1.9, "AB_MetalOxidado")
        for _ in range(4): candles(mb, (random.uniform(x0 + 1, x1 - 1), random.uniform(y0 + 1, y1 - 1), z), 4)
    elif k == "atico":
        x0b, y0b, x1b, y1b = room.rect
        for _ in range(22):
            p = random_floor_point(room, 1.2)
            if p is None:
                continue
            if blocks_path(room.L, p[0] - 1.15, p[1] - 1.15, p[0] + 1.15, p[1] + 1.15):
                continue   # big sheeted shapes: keep their whole footprint out of the walkways
            ATTIC_TAKEN.setdefault(room.key, []).append((p[0], p[1], 1.15))
            r = random.random()
            if r < 0.4:
                sheet_covered(mb, p, (random.uniform(0.8, 2.0), random.uniform(0.6, 1.0), random.uniform(0.6, 1.4)), random.uniform(0, 360))
            elif r < 0.7:
                for s in range(random.randint(1, 3)):
                    B(mb, T(p[0], p[1], z + s * 0.45) @ Rz(random.uniform(-10, 10)), -0.35, -0.3, 0, 0.35, 0.3, 0.45, "AB_Carton")
            elif r < 0.85:
                B(mb, T(*p) @ Rz(random.uniform(0, 360)), -0.5, -0.3, 0, 0.5, 0.3, 0.5, "AB_MaderaOscura")
            else:
                mannequin(mb, p)
        M = wall(1.2, "NSWE", tall=True)
        if M: wardrobe_obj(room, M, 1.2, "R")
        debris(mb, room, 10)
    elif k == "oculto":
        table(mb, room.at(0.5, 0.5), 1.4, 0.8, 0.9, "AB_MaderaOscura")
        room.key_spot = room.at(0.5, 0.5) @ Vector((0, 0.4, 0.9))
        candles(mb, room.at(0.5, 0.5) @ Vector((0, 0.4, 0.9)), 8)
        M = wall(1.0, "NSW")
        if M: bed_obj(room, M, 0.9, 1.7, "C")
        for k2 in range(14):
            side = random.choice("NW")
            M = room.frame(side, (random.uniform(3.6, 6.5) + room.rect[0]) if side == "N" else (random.uniform(2, 6) + room.rect[1]))
            B(mb, M @ Rz(random.uniform(-20, 20)), -0.15, -0.15, 0.8 + random.uniform(0, 1.6), 0.15, -0.14, 1.1 + random.uniform(0, 1.6), "AB_Sabana")
        toys(mb, room, 6)
    elif k == "escalera":
        pass

# ====================================================================== roof & exterior
def build_roof():
    mb = MB()
    zb = zl(2) - 0.1
    ins, rise = 1.3, 3.5
    ztop, zr = zb + rise, zb + rise + 1.4
    o = 0.35
    base = [(-o, -o), (W + o, -o), (W + o, D + o), (-o, D + o)]
    top = [(ins, ins), (W - ins, ins), (W - ins, D - ins), (ins, D - ins)]
    for i in range(4):
        a, b = base[i], base[(i + 1) % 4]
        c, d = top[(i + 1) % 4], top[i]
        mb.poly([(a[0], a[1], zb), (b[0], b[1], zb), (c[0], c[1], ztop), (d[0], d[1], ztop)], "AB_Techo", back="AB_PisoAtico")
    r0, r1 = (ins + (D - 2 * ins) / 2, D / 2), (W - ins - (D - 2 * ins) / 2, D / 2)
    tx0, ty0, tx1, ty1 = ins, ins, W - ins, D - ins
    rz = (r0[0], r0[1], zr); rz1 = (r1[0], r1[1], zr)
    mb.poly([(tx0, ty0, ztop), (tx1, ty0, ztop), rz1, rz], "AB_Techo", back="AB_PisoAtico")
    mb.poly([(tx1, ty1, ztop), (tx0, ty1, ztop), rz, rz1], "AB_Techo", back="AB_PisoAtico")
    mb.poly([(tx0, ty1, ztop), (tx0, ty0, ztop), rz], "AB_Techo", back="AB_PisoAtico")
    mb.poly([(tx1, ty0, ztop), (tx1, ty1, ztop), rz1], "AB_Techo", back="AB_PisoAtico")
    # cornice ring (a ring, not a slab: a solid slab would plug the attic stair hole) and chimneys
    for (x0, y0, x1, y1) in ((-0.3, -0.3, W + 0.3, 0.3), (-0.3, D - 0.3, W + 0.3, D + 0.3),
                             (-0.3, 0.3, 0.3, D - 0.3), (W - 0.3, 0.3, W + 0.3, D - 0.3)):
        mb.box((x0, y0, zb - 0.35), (x1, y1, zb + 0.05), "AB_Piedra")
    for (x, y) in ((6, 13), (34, 13)):
        mb.box((x - 0.7, y - 0.5, zb), (x + 0.7, y + 0.5, zr + 1.6), "AB_Escalera")
        mb.box((x - 0.8, y - 0.6, zr + 1.6), (x + 0.8, y + 0.6, zr + 1.8), "AB_Piedra")
    return mb

def build_exterior():
    terr, path, fence, deco = MB(), MB(), MB(), MB()
    zg = -0.6
    X0, Y0, X1, Y1 = -35, -40, 75, 55
    hx0, hy0, hx1, hy1 = MAUS   # the mausoleum stands in a hole in the ground: its stairs go down from it
    for (a, b, c, d) in ((X0, Y0, X1, 0), (X0, D, X1, Y1), (X0, 0, 0, D), (W, 0, X1, D)):
        for (p, q, r, s) in ((a, b, c, min(d, hy0)), (a, max(b, hy1), c, d), (a, max(b, hy0), min(c, hx0), min(d, hy1)), (max(a, hx1), max(b, hy0), c, min(d, hy1))):
            if r - p > 1e-3 and s - q > 1e-3:
                terr.box((p, q, zg - 0.5), (r, s, zg), "AB_Terreno")
    # porch, steps, portico
    deco.box((16, -3.2, zg), (24, 0, 0), "AB_Escalera")
    for k in range(4):
        deco.box((17, -3.2 - 0.3 * (k + 1), zg), (23, -3.2 - 0.3 * k, zg + 0.15 * (3 - k) + 0.15), "AB_Escalera")
    for x in (16.5, 18.2, 21.8, 23.5):
        deco.cyl((x, -2.8, 0), 0.22, 3.6, "AB_Piedra", 12)
    deco.box((15.8, -3.5, 3.6), (24.2, 0, 3.9), "AB_Piedra")
    for (x0, y0, x1, y1) in ((21.5, 26, 23.5, 27.2), (40, 4, 41.2, 6)):
        deco.box((x0, y0, zg), (x1, y1, -0.3), "AB_Escalera")
    # path with a ring around the fountain
    fx, fy = 20.0, -16.0
    path.box((18.8, -36, zg), (21.2, fy - 4.2, zg + 0.04), "AB_Camino")
    path.box((18.8, fy + 4.2, zg), (21.2, -4.4, zg + 0.04), "AB_Camino")
    for k in range(20):
        a0, a1 = 2 * math.pi * k / 20, 2 * math.pi * (k + 1) / 20
        p0 = Vector((fx + 3.6 * math.cos(a0), fy + 3.6 * math.sin(a0), zg + 0.02))
        p1 = Vector((fx + 3.6 * math.cos(a1), fy + 3.6 * math.sin(a1), zg + 0.02))
        path.beam(p0, p1, 1.2, 0.04, "AB_Camino")
    deco.cyl((fx, fy, zg), 2.6, 0.6, "AB_Escalera", 24)
    deco.cyl((fx, fy, zg + 0.35), 2.35, 0.05, "AB_Agua", 24)
    deco.cyl((fx, fy, zg), 0.3, 1.6, "AB_Escalera", 12)
    deco.cyl((fx, fy, zg + 1.6), 1.0, 0.25, "AB_Escalera", 16, rz=1.2)
    deco.ico((fx, fy, zg + 2.3), 0.35, "AB_Piedra", 1, 1, 1.4)
    # iron fence with stone posts and a gate gap at x 18.5..21.5 on the south side
    fx0, fy0, fx1, fy1 = -25, -36, 65, 48
    def fence_run(p, q):
        p, q = Vector((*p, zg)), Vector((*q, zg))
        L = (q - p).length
        d = (q - p) / L
        n = int(L / 0.3)
        for k in range(n + 1):
            c = p + d * k * 0.3
            fence.box((c.x - 0.02, c.y - 0.02, zg), (c.x + 0.02, c.y + 0.02, zg + 2.0), "AB_MetalOxidado")
            fence.cyl((c.x, c.y, zg + 2.0), 0.035, 0.15, "AB_MetalOxidado", 4, rz=0.0)
        for zz in (0.25, 1.8):
            fence.beam(p + Vector((0, 0, zz)), q + Vector((0, 0, zz)), 0.04, 0.05, "AB_MetalOxidado")
        for k in range(int(L / 6) + 1):
            c = p + d * min(k * 6, L)
            fence.box((c.x - 0.25, c.y - 0.25, zg), (c.x + 0.25, c.y + 0.25, zg + 2.3), "AB_Piedra")
    fence_run((fx0, fy0), (18.5, fy0)); fence_run((21.5, fy0), (fx1, fy0))
    fence_run((fx1, fy0), (fx1, fy1)); fence_run((fx1, fy1), (fx0, fy1)); fence_run((fx0, fy1), (fx0, fy0))
    for k, (hx, sgn) in enumerate(((18.5, 1), (21.5, -1))):
        g = MB()
        for j in range(6):
            x = hx + sgn * (0.1 + j * 0.25)
            g.box((x - 0.02, fy0 - 0.02, zg + 0.05), (x + 0.02, fy0 + 0.02, zg + 2.2), "AB_MetalOxidado")
        for zz in (0.3, 1.2, 2.1):
            g.beam((hx, fy0, zg + zz), (hx + sgn * 1.48, fy0, zg + zz), 0.05, 0.05, "AB_MetalOxidado")
        build(f"Reja__{k}__LLAVE_Reja", g, "Interactivos", (hx, fy0, zg))
    # graveyard east of the house
    gx0, gy0, gx1, gy1 = 46, 8, 60, 30
    for (p, q) in (((gx0, gy0), (gx1, gy0)), ((gx1, gy0), (gx1, gy1)), ((gx1, gy1), (gx0, gy1)), ((gx0, gy1), (gx0, 20)), ((gx0, 17), (gx0, gy0))):
        p3, q3 = Vector((*p, zg)), Vector((*q, zg))
        L = (q3 - p3).length
        for k in range(int(L / 0.4) + 1):
            c = p3.lerp(q3, k * 0.4 / L)
            deco.box((c.x - 0.015, c.y - 0.015, zg), (c.x + 0.015, c.y + 0.015, zg + 1.1), "AB_MetalOxidado")
        deco.beam(p3 + Vector((0, 0, 1.0)), q3 + Vector((0, 0, 1.0)), 0.03, 0.03, "AB_MetalOxidado")
    for i in range(4):
        for j in range(4):
            if random.random() < 0.15:
                continue
            x, y = gx0 + 2.0 + i * 3.2, gy0 + 3 + j * 5.0
            if MAUS[0] - 2 < x < MAUS[2] + 1.5 and MAUS[1] - 4 < y < MAUS[3] + 1.5:
                continue   # the mausoleum and the ground in front of its door
            M = T(x, y, zg) @ Rz(random.uniform(-8, 8)) @ Matrix.Rotation(math.radians(random.uniform(-12, 12)), 4, 'X')
            if random.random() < 0.3:
                deco.box((-0.06, -0.06, 0), (0.06, 0.06, 1.3), "AB_Escalera", M)
                deco.box((-0.35, -0.06, 0.85), (0.35, 0.06, 0.97), "AB_Escalera", M)
            else:
                deco.box((-0.35, -0.1, 0), (0.35, 0.1, 0.8), "AB_Escalera", M)
                deco.cyl((0, 0, 0), 0.35, 0.2, "AB_Escalera", 12, M=M @ T(0, 0, 0.8) @ Matrix.Rotation(math.radians(90), 4, 'X') @ T(0, 0, -0.1))
            deco.box((x - 0.4, y + 0.3, zg), (x + 0.4, y + 2.0, zg + 0.08), "AB_Tierra")
    # the mausoleum itself is build_mausoleum()
    # dead trees and dry bushes
    trees = MB()
    placed = 0
    while placed < 28:
        x, y = random.uniform(fx0 + 2, fx1 - 2), random.uniform(fy0 + 2, fy1 - 2)
        if -4 < x < W + 4 and -6 < y < D + 4: continue
        if abs(x - 20) < 4 and y < 0: continue
        if gx0 - 1 < x < gx1 + 1 and gy0 - 1 < y < gy1 + 1 and random.random() < 0.7: continue
        if MAUS[0] - 4 < x < MAUS[2] + 4 and MAUS[1] - 4 < y < MAUS[3] + 4: continue
        h = random.uniform(5, 9)
        base = Vector((x, y, zg))
        top = base + Vector((random.uniform(-0.6, 0.6), random.uniform(-0.6, 0.6), h))
        trees.cyl(base, random.uniform(0.25, 0.4), h, "AB_Tronco", 8, rz=0.08)
        for _ in range(random.randint(4, 7)):
            t = random.uniform(0.4, 0.9)
            p = base.lerp(top, t)
            ang = random.uniform(0, 2 * math.pi)
            q = p + Vector((math.cos(ang) * random.uniform(1.5, 3.5), math.sin(ang) * random.uniform(1.5, 3.5), random.uniform(0.5, 2.5)))
            trees.beam(p, q, 0.12, 0.12, "AB_Tronco")
            for _ in range(2):
                r = q + Vector((random.uniform(-1.2, 1.2), random.uniform(-1.2, 1.2), random.uniform(0.2, 1.2)))
                trees.beam(q, r, 0.05, 0.05, "AB_Tronco")
        placed += 1
    for _ in range(20):
        x, y = random.uniform(fx0 + 2, fx1 - 2), random.uniform(fy0 + 2, fy1 - 2)
        if -2 < x < W + 2 and -4 < y < D + 2: continue
        if abs(x - 20) < 3 and y < 0: continue
        trees.ico((x, y, zg + 0.3), random.uniform(0.5, 1.0), "AB_FollajeSeco", 1.3, 1.0, 0.7)
    build("Exterior_Terreno", terr, "Exterior")
    build("Exterior_Camino", path, "Exterior")
    build("Exterior_Reja", fence, "Exterior")
    build("Exterior_Decoracion", deco, "Exterior")
    build("Exterior_Arboles", trees, "Exterior")

def key_mesh(p):
    """Ornate skeleton key (catalogue 13): trefoil bow, collared shaft, toothed bit."""
    mb = MB()
    x, y, z = p[0], p[1], p[2]
    c = Vector((x - 0.085, y, z + 0.007))
    for k in range(10):   # bow ring
        a0, a1 = k * 2 * math.pi / 10, (k + 1) * 2 * math.pi / 10
        mb.beam(c + Vector((math.cos(a0) * 0.032, math.sin(a0) * 0.032, 0)),
                c + Vector((math.cos(a1) * 0.032, math.sin(a1) * 0.032, 0)), 0.009, 0.009, "AB_Llave")
    for a in (math.pi / 2, math.pi, 3 * math.pi / 2):   # trefoil lobes
        mb.ico(c + Vector((math.cos(a) * 0.04, math.sin(a) * 0.04, 0)), 0.013, "AB_Llave", 1, 1, 0.6)
    mb.ico(c, 0.01, "AB_Llave", 1, 1, 0.6)
    mb.box((x - 0.055, y - 0.006, z + 0.001), (x + 0.1, y + 0.006, z + 0.013), "AB_Llave")
    for xx in (-0.05, -0.035, 0.0):
        mb.box((x + xx, y - 0.01, z), (x + xx + 0.007, y + 0.01, z + 0.014), "AB_Llave")
    mb.box((x + 0.065, y - 0.034, z + 0.001), (x + 0.1, y, z + 0.013), "AB_Llave")
    for xx in (0.07, 0.085):   # notches
        mb.box((x + xx, y - 0.042, z + 0.001), (x + xx + 0.006, y - 0.034, z + 0.013), "AB_Llave")
    return mb

# ====================================================================== main
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
MATS = {n: textured_material(n, a, t) for n, (a, _, t) in SPECS.items()}
MATS.update({n: flat_material(n, *v) for n, v in FLAT.items()})
MATS.update({n: emissive_material(n, *v) for n, v in EMISSIVE.items()})
MATS.update({n: image_material(n, f) for n, f in IMAGES.items()})

for L in FOOTPRINT:
    build(f"Muros_{LEVEL_NAME[L]}", build_walls(L), "Estructura")
    build(f"Pisos_{LEVEL_NAME[L]}", build_floors(L), "Estructura")
# ====================================================================== CCTV sets (seen only on the basement monitors)
CCTV_O = Vector((160.0, 0.0, -40.0))   # far away and underground: never reachable, never in view

def cctv_room(mb, x0, y0, x1, y1, h, wall, floor):
    """A closed room made of thick slabs, so its inner faces look into it."""
    o = CCTV_O
    mb.box(o + Vector((x0 - 0.3, y0 - 0.3, -0.3)), o + Vector((x1 + 0.3, y1 + 0.3, 0)), floor)
    mb.box(o + Vector((x0 - 0.3, y0 - 0.3, h)), o + Vector((x1 + 0.3, y1 + 0.3, h + 0.3)), "AB_MuroSotano")
    mb.box(o + Vector((x0 - 0.3, y0 - 0.3, 0)), o + Vector((x0, y1 + 0.3, h)), wall)
    mb.box(o + Vector((x1, y0 - 0.3, 0)), o + Vector((x1 + 0.3, y1 + 0.3, h)), wall)
    mb.box(o + Vector((x0, y0 - 0.3, 0)), o + Vector((x1, y0, h)), wall)
    mb.box(o + Vector((x0, y1, 0)), o + Vector((x1, y1 + 0.3, h)), wall)

def build_cctv_sets():
    """Lucía's experiment room (Proyecto Lázaro) and the creature's cell, filmed by the cameras CamCCTV__*
    (each looks at Mira__*). The lamp and the sheet are separate objects so Unity can move them."""
    o = CCTV_O
    lab = MB()
    cctv_room(lab, 0, 0, 6, 5, 3.0, "AB_PisoAzulejo", "AB_PisoAzulejo")
    L = T(*o)
    # gurney with straps; a small body under a sheet is its own object (it breathes)
    G = L @ T(3.0, 2.5, 0)
    for x in (-0.95, 0.95):
        for y in (-0.35, 0.35):
            lab.cyl((x, y, 0), 0.025, 0.85, "AB_Acero", 6, M=G)
            lab.cyl((x, y, 0), 0.05, 0.05, "AB_Negro", 8, M=G)
    B(lab, G, -1.0, -0.4, 0.78, 1.0, 0.4, 0.85, "AB_Acero")
    B(lab, G, -0.98, -0.37, 0.85, 0.98, 0.37, 0.93, "AB_Sabana")
    for x in (-0.6, 0.0, 0.6):
        B(lab, G, x - 0.05, -0.42, 0.88, x + 0.05, 0.42, 1.08, "AB_Cuero")
        B(lab, G, x - 0.03, 0.42, 0.95, x + 0.03, 0.44, 1.0, "AB_Cromo")
    body = MB()
    body.ico(G @ Vector((-0.65, 0, 1.02)), 0.12, "AB_Sabana", 1.2, 1.1, 0.8)      # head
    body.ico(G @ Vector((0.05, 0, 0.98)), 0.25, "AB_Sabana", 2.6, 0.9, 0.45)      # small body
    B(body, G, -0.9, -0.3, 0.93, 0.9, 0.3, 0.96, "AB_Sabana")
    build("CCTV_Sabana", body, "CCTV", G @ Vector((0, 0, 0.88)))   # pivot on the gurney: it breathes from there
    # IV stand, instrument tray, restraint chair, cabinet with jars, blood
    I = L @ T(1.7, 3.2, 0)
    for a in range(4):
        ang = a * math.pi / 2
        lab.beam(I @ Vector((0, 0, 0.1)), I @ Vector((0.25 * math.cos(ang), 0.25 * math.sin(ang), 0.02)), 0.02, 0.02, "AB_Cromo")
    lab.cyl((0, 0, 0.1), 0.012, 1.8, "AB_Cromo", 6, M=I)
    B(lab, I, 0.0, -0.06, 1.55, 0.14, 0.06, 1.85, "AB_Vidrio")
    lab.beam(I @ Vector((0.07, 0, 1.55)), G @ Vector((-0.3, -0.2, 1.0)), 0.008, 0.008, "AB_Vidrio")
    Y = L @ T(4.6, 1.2, 0)
    table(lab, Y, 0.8, 0.5, 0.9, "AB_Acero")
    for k in range(6):
        B(lab, Y @ T(-0.3 + k * 0.11, random.uniform(-0.1, 0.1), 0.9) @ Rz(random.uniform(-20, 20)), -0.01, -0.12, 0, 0.01, 0.12, 0.01, "AB_Cromo")
    B(lab, Y, 0.1, 0.05, 0.9, 0.3, 0.2, 0.95, "AB_Porcelana")
    C = L @ T(5.0, 4.0, 0) @ Rz(210)
    chair(lab, C, "AB_Acero", "AB_Cuero")
    for z in (0.5, 0.7):
        B(lab, C, -0.25, -0.05, z, 0.25, 0.05, z + 0.05, "AB_Cuero")
    K = L @ T(0.0, 1.0, 0) @ Rz(-90)
    shelf_metal(lab, K, 1.6, 2.0, boxes=False)
    for z in (0.63, 1.13, 1.63):
        for k in range(5):
            lab.cyl((-0.6 + k * 0.3, 0.25, z), 0.07, 0.25, random.choice(["AB_VidrioVerde", "AB_Vidrio"]), 8, M=K)
    for k in range(5):
        blood_splat(lab, o + Vector((random.uniform(1.5, 4.5), random.uniform(1.2, 3.8), 0)), random.uniform(0.12, 0.3))
    B(lab, L, 2.0, 4.99, 0.6, 3.6, 5.0, 1.6, "AB_Rojo")   # something written in blood on the back wall
    B(lab, L, 2.05, 4.985, 0.65, 3.55, 4.99, 1.55, "AB_Sabana")
    for k in range(7):
        x = 2.15 + k * 0.2
        B(lab, L, x, 4.98, 0.75 + (k % 2) * 0.1, x + 0.05, 4.985, 1.45, "AB_Rojo")
    build("CCTV_Laboratorio", lab, "CCTV")
    lamp = MB()                                         # hanging lamp, pivot at the ceiling
    lp = o + Vector((3.0, 2.5, 3.0))
    lamp.beam(lp, lp - Vector((0, 0, 1.0)), 0.01, 0.01, "AB_Negro")
    lamp.cyl((lp.x, lp.y, lp.z - 1.3), 0.3, 0.3, "AB_Acero", 14, rz=0.05)
    lamp.ico(lp - Vector((0, 0, 1.25)), 0.06, "AB_Vela")
    build("CCTV_Lampara", lamp, "CCTV", lp)
    # the cell: concrete, bars, chains and claw marks
    cell = MB()
    cctv_room(cell, 10, 0, 14, 4, 3.0, "AB_MuroSotano", "AB_PisoConcreto")
    for k in range(13):
        x = 10.1 + k * 0.3
        cell.cyl((o.x + x, o.y + 3.0, o.z), 0.025, 3.0, "AB_MetalOxidado", 6)
    cell.box(o + Vector((10, 2.95, 1.0)), o + Vector((14, 3.05, 1.06)), "AB_MetalOxidado")
    for k in range(4):
        chain(cell, o + Vector((10.0, 0.8 + k * 0.7, 1.8)), 11)
        shackle(cell, o + Vector((10.25, 0.8 + k * 0.7 + 0.1, 0.0)), random.uniform(0, 360))
    for k in range(14):
        x = 11 + random.uniform(0, 2.5); z = random.uniform(0.5, 2.3)
        cell.beam(o + Vector((x, 0.005, z)), o + Vector((x + random.uniform(-0.2, 0.2), 0.005, z - random.uniform(0.3, 0.7))), 0.02, 0.005, "AB_Negro")
    for k in range(10):
        cell.ico(o + Vector((random.uniform(10.5, 13.5), random.uniform(0.3, 2.6), 0)), random.uniform(0.05, 0.15), random.choice(["AB_Blanco", "AB_Carbon", "AB_Tela"]), 1, 1, 0.4)
    build("CCTV_Celda", cell, "CCTV")
    for name, pos, look in (("lab_a", (5.7, 0.3, 2.7), (2.8, 2.6, 0.8)), ("lab_b", (0.3, 4.7, 2.7), (3.2, 2.4, 0.9)),
                            ("celda", (13.4, 3.8, 2.6), (11.8, 1.4, 0.7))):
        empty(f"CamCCTV__{name}", o + Vector(pos), "CCTV")
        empty(f"Mira__{name}", o + Vector(look), "CCTV")
    empty("Monstruo_Celda", o + Vector((12.0, 1.5, 0.0)), "CCTV")

# ====================================================================== the mausoleum and what is under it
MAUS = (54.5, 24.5, 59.5, 29.5)        # footprint in the graveyard (x0, y0, x1, y1)
ZG = -0.6                              # ground level
ZU = ZG - 3.8                          # floor of the rooms underneath (ceiling 3 m above, the earth above that)
EXTRA_RAMPS = []

def blood_splat(mb, p, size):
    """A pool of dried blood: overlapping flat discs of different sizes and a few drops around it."""
    for k in range(random.randint(3, 6)):
        r = size * random.uniform(0.3, 0.7)
        c = (p[0] + random.uniform(-size, size) * 0.6, p[1] + random.uniform(-size, size) * 0.6, p[2] + 0.002 + k * 0.0004)
        mb.cyl(c, r, 0.002, "AB_Sangre", 10)
    for k in range(random.randint(4, 9)):
        a = random.uniform(0, 2 * math.pi); d = size * random.uniform(1.0, 1.8)
        mb.cyl((p[0] + math.cos(a) * d, p[1] + math.sin(a) * d, p[2] + 0.003), size * random.uniform(0.04, 0.1), 0.002, "AB_Sangre", 6)

def sphere(mb, c, r, mat, sx=1.0, sy=1.0, sz=1.0, seg=12, rings=8, M=None):
    """Smooth UV sphere (the icosphere is too coarse up close): skulls, joints, knuckles."""
    b = len(mb.v)
    for i in range(rings + 1):
        th = math.pi * i / rings
        for j in range(seg):
            ph = 2 * math.pi * j / seg
            p = Vector((c[0] + r * sx * math.sin(th) * math.cos(ph), c[1] + r * sy * math.sin(th) * math.sin(ph), c[2] + r * sz * math.cos(th)))
            mb.v.append(M @ p if M else p)
    for i in range(rings):
        for j in range(seg):
            a = b + i * seg + j; a2 = b + i * seg + (j + 1) % seg
            d = b + (i + 1) * seg + j; d2 = b + (i + 1) * seg + (j + 1) % seg
            mb.f.append([a, d, d2, a2]); mb.m.append(mat)
    mb._rec(b)

def long_bone(mb, a, b, r, mat="AB_Hueso", heads=True):
    """A long bone from a to b: a shaft that narrows in the middle and knobbly ends."""
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    if L < 1e-4:
        return
    M = Matrix.Translation(a) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    mb.cyl((0, 0, 0), r * 1.3, L * 0.5, mat, 10, M=M, rz=r * 0.75)
    mb.cyl((0, 0, L * 0.5), r * 0.75, L * 0.5, mat, 10, M=M, rz=r * 1.3)
    if heads:
        sphere(mb, (0, 0, 0), r * 1.55, mat, 1.25, 1.0, 1.0, 10, 6, M=M)
        sphere(mb, (0, 0, L), r * 1.55, mat, 1.0, 1.25, 1.0, 10, 6, M=M)

def curve(mb, pts, w, h, mat):
    for p, q in zip(pts, pts[1:]):
        mb.beam(p, q, w, h, mat)

def hand(mb, M, wrist, ax, up, curl=0.6, mat="AB_Hueso"):
    """Carpals and five fingers of three phalanges, spreading along ax and curling towards -up
    (also used for the feet)."""
    wrist, ax, up = Vector(wrist), Vector(ax).normalized(), Vector(up).normalized()
    side = ax.cross(up).normalized()
    sphere(mb, M @ (wrist + ax * 0.02), 0.02, mat, 1.3, 1.0, 0.6, 8, 5)
    for f in range(5):
        spread = (f - 2) * 0.018
        base = wrist + ax * 0.035 + side * spread
        knuckle = base + ax * (0.05 if f else 0.035) + side * spread * 0.4
        long_bone(mb, M @ base, M @ knuckle, 0.0045, mat)
        prev, dirv = knuckle, ax
        for length in ((0.03, 0.02, 0.015) if f else (0.025, 0.02)):
            dirv = (dirv - up * curl * 0.5).normalized()
            nxt = prev + dirv * length
            long_bone(mb, M @ prev, M @ nxt, 0.0035, mat, heads=False)
            prev = nxt

def skeleton(mb, M):
    """Julián, sitting against the wall where he died: slumped skull, spine, ribs closing on the sternum,
    one arm on his lap (the note is in that hand), the other on the floor, one knee up, the lab coat in rags
    and his glasses beside him. M: pelvis on the floor, back to the wall at y=0, facing +y."""
    bone, dark = "AB_Hueso", "AB_Hueco"
    P = lambda x, y, z: M @ Vector((x, y, z))
    # pelvis: sacrum, iliac wings, pubic arch
    sphere(mb, P(0, 0.09, 0.12), 0.045, bone, 0.75, 0.4, 0.9, 10, 6)                          # sacrum
    for s in (-1, 1):                                                                           # iliac wings, flared outwards
        sphere(mb, (0, 0, 0), 0.085, bone, 1.0, 0.22, 0.55, 14, 8, M=M @ T(s * 0.1, 0.14, 0.14) @ Rz(s * 30) @ Ry(-s * 25))
        sphere(mb, P(s * 0.1, 0.23, 0.1), 0.03, bone)
        curve(mb, [P(s * 0.1, 0.23, 0.09), P(s * 0.07, 0.29, 0.06), P(0, 0.31, 0.06)], 0.018, 0.014, bone)
    # spine against the wall
    spine = [Vector((0, 0.1 - 0.05 * t + 0.035 * math.sin(math.pi * t), 0.2 + 0.52 * t)) for t in [k / 16 for k in range(17)]]
    for k, p in enumerate(spine):
        mb.cyl((0, 0, -0.011), 0.021, 0.022, bone, 10, M=M @ Matrix.Translation(p))
        mb.beam(P(p.x, p.y, p.z), P(p.x, p.y - 0.04, p.z - 0.01), 0.012, 0.01, bone)
    # ribs: from the spine round to the sternum
    front = []
    for i in range(9):
        t = 0.44 + i * 0.055
        p = spine[min(16, int(t * 16))]
        rx = 0.1 + 0.05 * math.sin(math.pi * (i + 1) / 10)
        ry = 0.17 + 0.03 * math.sin(math.pi * (i + 1) / 10)
        for s in (-1, 1):
            pts = [P(s * rx * math.sin(a), p.y + ry * (1 - math.cos(a)) * 0.5, p.z - 0.06 * math.sin(a / 2))
                   for a in [math.pi * j / 8 for j in range(9)]]
            curve(mb, pts[:7] if i > 6 else pts, 0.016, 0.009, bone)
        front.append(P(0, p.y + ry, p.z - 0.06))
    curve(mb, front[1:8], 0.03, 0.012, bone)                                                   # sternum
    for s in (-1, 1):                                                                           # clavicles, shoulder blades
        long_bone(mb, P(s * 0.02, 0.16, 0.71), P(s * 0.17, 0.1, 0.72), 0.009)
        sphere(mb, P(s * 0.11, 0.03, 0.6), 0.075, bone, 0.65, 0.12, 0.95, 10, 6)
    # the skull, fallen forward and to one side
    S = M @ T(0.03, 0.17, 0.79) @ Rx(40) @ Ry(-18)                                             # slumped onto his chest
    neck_top, neck_base = M @ Vector((0, spine[-1].y, spine[-1].z + 0.01)), S @ Vector((0, -0.035, -0.06))
    for k in range(1, 4):                                                                      # neck vertebrae
        sphere(mb, neck_top.lerp(neck_base, k / 4), 0.019, bone, 1.0, 1.0, 0.8, 8, 5)
    sphere(mb, (0, -0.015, 0.03), 0.1, bone, 0.8, 1.0, 0.9, 16, 12, M=S)                     # cranium
    sphere(mb, (0, 0.05, -0.045), 0.055, bone, 0.85, 0.7, 0.85, 12, 8, M=S)                   # face
    for s in (-1, 1):
        sphere(mb, (s * 0.052, 0.055, -0.03), 0.024, bone, 1.0, 1.0, 0.8, 8, 6, M=S)          # cheekbones
        sphere(mb, (s * 0.031, 0.072, -0.005), 0.027, dark, 1.0, 0.45, 0.9, 10, 6, M=S)        # eye sockets, sunk in
    mb.beam(S @ Vector((-0.06, 0.084, 0.03)), S @ Vector((0.06, 0.084, 0.03)), 0.012, 0.014, bone)   # brow
    sphere(mb, (0, 0.085, -0.045), 0.012, dark, 0.8, 0.45, 1.5, 8, 6, M=S)                     # nose
    for k in range(8):                                                                          # teeth
        a = math.pi * (0.2 + 0.6 * k / 7)
        x, y = -0.045 * math.cos(a), 0.045 + 0.045 * math.sin(a)
        B(mb, S, x - 0.006, y - 0.005, -0.085, x + 0.006, y + 0.005, -0.065, "AB_Blanco")
    J = M @ T(-0.02, 0.36, 0.11) @ Rz(25) @ Rx(-10)                                            # the jaw, on his lap
    curve(mb, [J @ Vector((0.045 * math.cos(a), 0.05 * math.sin(a), 0)) for a in [math.pi * k / 8 for k in range(9)]], 0.014, 0.022, bone)
    for s in (-1, 1):
        mb.beam(J @ Vector((s * 0.045, 0, 0)), J @ Vector((s * 0.045, -0.02, 0.05)), 0.012, 0.018, bone)
    # arms: the right one on his lap holding the note, the left fallen to the floor
    for s, elbow, wrist, ax, curl in ((1, (0.25, 0.25, 0.42), (0.12, 0.43, 0.2), (-0.6, 0.5, -0.2), 0.9),
                                      (-1, (-0.27, 0.2, 0.4), (-0.33, 0.42, 0.04), (-0.1, 1.0, -0.05), 0.2)):
        sh = Vector((s * 0.17, 0.09, 0.69))
        sphere(mb, M @ sh, 0.028, bone)
        long_bone(mb, M @ sh, P(*elbow), 0.014)
        e, w = Vector(elbow), Vector(wrist)
        off = (w - e).cross(Vector((0, 0, 1))).normalized() * 0.012
        long_bone(mb, M @ (e + off), M @ (w + off), 0.008)                                      # radius
        long_bone(mb, M @ (e - off), M @ (w - off), 0.007)                                      # ulna
        hand(mb, M, w, ax, (0, 0, 1), curl)
    # legs: the left knee up, the right one stretched out
    for hip, knee, ankle, foot, up in (((-0.1, 0.24, 0.1), (-0.16, 0.58, 0.4), (-0.13, 0.86, 0.05), (0.0, 1.0, -0.1), (0, 0, 1)),
                                       ((0.1, 0.24, 0.1), (0.12, 0.62, 0.08), (0.14, 1.0, 0.05), (0.1, 0.2, 1.0), (0, -1, 0))):
        long_bone(mb, P(*hip), P(*knee), 0.018)
        sphere(mb, P(knee[0], knee[1] + 0.03, knee[2] + 0.01), 0.022, bone, 1.0, 0.6, 1.0, 8, 6)   # kneecap
        k_, a_ = Vector(knee), Vector(ankle)
        long_bone(mb, M @ k_, M @ a_, 0.014)                                                    # tibia
        long_bone(mb, M @ (k_ + Vector((0.025, 0, 0))), M @ (a_ + Vector((0.02, 0, 0))), 0.006)   # fibula
        hand(mb, M, a_, foot, up, 0.15)                                                         # foot bones
    # the lab coat, in rags: a torn back behind the spine, sleeves around the upper arms, scraps on the floor
    x = -0.26                                                                                   # torn back panel of the coat
    while x < 0.24:
        wdt = random.uniform(0.03, 0.08)
        if random.random() < 0.8:
            mb.box((x, 0.004, random.uniform(0.08, 0.4)), (x + wdt, 0.012, 0.72 - abs(x) * 0.25 - random.uniform(0, 0.06)), "AB_Sabana",
                   M @ T(x, 0, 0.7) @ Ry(random.uniform(-9, 9)) @ T(-x, 0, -0.7))
        x += wdt + random.uniform(0.0, 0.02)
    for k in range(3):                                                                          # the rest of it, crumpled by his hip
        sphere(mb, P(-0.32 + k * 0.07, 0.12 + k * 0.05, 0.03), 0.09 - k * 0.015, "AB_Sabana", 1.3, 0.9, 0.35, 10, 6)
    for k in range(4):
        p = P(random.uniform(-0.45, 0.45), random.uniform(0.3, 0.9), 0.004)
        mb.box((p.x - 0.08, p.y - 0.05, p.z), (p.x + 0.08, p.y + 0.05, p.z + 0.006), "AB_Sabana")
    G = M @ T(-0.42, 0.62, 0.005) @ Rz(25)                                                      # glasses
    for gx in (-0.035, 0.035):
        mb.cyl((gx, 0, 0), 0.025, 0.004, "AB_Oro", 10, M=G)
        mb.cyl((gx, 0, 0.004), 0.021, 0.002, "AB_Vidrio", 10, M=G)
    B(mb, G, -0.012, -0.003, 0, 0.012, 0.003, 0.004, "AB_Oro")

def chain(mb, top, links, mat="AB_Acero", out=(1, 0, 0)):
    """A hanging iron chain: an anchor plate on the wall and interlocking oval links in alternating planes."""
    top, out = Vector(top), Vector(out).normalized()
    side = out.cross(Vector((0, 0, 1))).normalized()
    lo, hi = top - side * 0.05 - Vector((0, 0, 0.05)), top + side * 0.05 + Vector((0, 0, 0.05)) + out * 0.015
    mb.box((min(lo.x, hi.x), min(lo.y, hi.y), lo.z), (max(lo.x, hi.x), max(lo.y, hi.y), hi.z), "AB_Hierro")
    for k in range(links):
        c = top + out * 0.04 - Vector((0, 0, 0.02 + k * 0.07))
        u = side if k % 2 == 0 else out
        pts = [c + u * 0.022 * math.sin(2 * math.pi * j / 10) + Vector((0, 0, 0.042 * math.cos(2 * math.pi * j / 10))) for j in range(11)]
        curve(mb, pts, 0.011, 0.011, mat)

def shackle(mb, p, ang, mat="AB_Acero"):
    """An open iron cuff lying on the floor with its hinge knuckle."""
    R = T(*p) @ Rz(ang)
    pts = [R @ Vector((0.055 * math.cos(a), 0.055 * math.sin(a), 0.012)) for a in [math.pi * (0.15 + 1.4 * j / 10) for j in range(11)]]
    curve(mb, pts, 0.03, 0.018, mat)
    sphere(mb, R @ Vector((0.055, 0, 0.012)), 0.014, mat)

def iron_gate_leaf(length, height):
    """Mausoleum door: wrought-iron bars with scrolls, hinge-local like door_leaf (runs along +X)."""
    mb = MB()
    for zz in (0.1, 1.0, height - 0.08):
        mb.box((0.02, -0.025, zz), (length - 0.01, 0.025, zz + 0.05), "AB_Hierro")
    for x in (0.02, length - 0.06):
        mb.box((x, -0.03, 0.02), (x + 0.05, 0.03, height - 0.02), "AB_Hierro")
    n = int(length / 0.12)
    for k in range(1, n):
        x = k * length / n
        mb.box((x - 0.012, -0.012, 0.1), (x + 0.012, 0.012, height - 0.05), "AB_Hierro")
        mb.cyl((x, 0, height - 0.05), 0.025, 0.12, "AB_Hierro", 4, rz=0.0)
    for k in range(3):   # scroll work between the rails
        c = Vector((length * (k + 1) / 4, 0, 1.45))
        for a in range(8):
            a0, a1 = a * math.pi / 4, (a + 1) * math.pi / 4
            mb.beam(c + Vector((0.12 * math.cos(a0), 0, 0.12 * math.sin(a0))), c + Vector((0.12 * math.cos(a1), 0, 0.12 * math.sin(a1))), 0.015, 0.015, "AB_Hierro")
    mb.box((length - 0.16, -0.06, 0.95), (length - 0.1, 0.06, 1.05), "AB_MetalOxidado")   # latch
    return mb

def flight(mb, x0, x1, y_top, y_bottom, z_top, z_bottom, mat="AB_Escalera"):
    """A solid flight between two levels in either direction along Y; its invisible ramp goes to EXTRA_RAMPS."""
    n = int(round((z_top - z_bottom) / 0.19)); rise = (z_top - z_bottom) / n
    sgn = 1 if y_bottom > y_top else -1
    run = abs(y_bottom - y_top) / n
    for i in range(n):
        top = z_top - (i + 1) * rise
        ya, yb = sorted((y_top + sgn * i * run, y_top + sgn * (i + 1) * run))
        mb.box((x0, ya, ZU), (x1, yb, top), mat)
    xc = (x0 + x1) / 2
    EXTRA_RAMPS.append((Vector((xc, y_bottom + sgn * run, z_bottom - 0.05)), Vector((xc, y_top + sgn * run, z_top - 0.05)), (x1 - x0) - 0.16))

def wall_box(mb, x0, y0, x1, y1, z0, z1, mat):
    mb.box((x0, y0, z0), (x1, y1, z1), mat)

CELLS_X = (42.3, 44.15, 46.0, 47.85, 49.7)   # the four cells side by side, west of the underground hall

def build_cells(u, conc, zc):
    """Co-op: a corridor off the underground hall (west of it) with four barred cells. Whoever the creature
    catches is locked in cell N (their player number) until the others find its key: Llave__CeldaN waits out
    of reach (under the world) until then, and the game hides it somewhere in the house. Celda__N marks where
    the prisoner stands. The cells use their own dice so the rest of the house comes out exactly the same."""
    rng = random.Random(77)
    y_front, y_back = 18.7, 15.3
    for (a, b, c, d) in ((42.0, 19.0, 49.7, 22.3), (42.0, 15.0, 49.7, 19.0)):   # floors and ceilings
        u.box((a, b, ZU - 0.3), (c, d, ZU), "AB_PisoConcreto")
        u.box((a, b, zc), (c, d, zc + 0.3), conc)
    for (a, b, c, d) in ((42.0, 22.0, 49.7, 22.3),                               # corridor, north wall
                         (42.0, 15.0, 42.3, 22.3),                               # the far end
                         (42.0, 15.0, 49.7, 15.3)):                              # the back of the cells
        u.box((a, b, ZU), (c, d, zc), conc)
    for x in CELLS_X[1:-1]:                                                      # between the cells
        u.box((x - 0.1, y_back, ZU), (x + 0.1, y_front - 0.05, zc), conc)
    for k in range(5):                                                           # pipes along the corridor
        u.beam((42.3, 21.8 - k * 0.08, zc - 0.15 - k * 0.04), (49.7, 21.8 - k * 0.08, zc - 0.15 - k * 0.04), 0.05, 0.05, "AB_MetalOxidado" if k % 2 else "AB_Negro")
    for n in range(4):
        a, b = CELLS_X[n], CELLS_X[n + 1]
        cx = (a + b) / 2
        d0, d1 = cx - 0.45, cx + 0.45                                            # the door
        x = a + 0.12
        while x < b - 0.08:                                                      # bars on both sides of the door
            if not (d0 - 0.06 < x < d1 + 0.06):
                u.cyl((x, y_front, ZU), 0.022, zc - ZU, "AB_MetalOxidado", 6)
            x += 0.14
        u.box((a, y_front - 0.04, ZU + 2.3), (b, y_front + 0.04, ZU + 2.38), "AB_MetalOxidado")   # rails
        u.box((a, y_front - 0.04, ZU + 1.0), (d0 - 0.04, y_front + 0.04, ZU + 1.06), "AB_MetalOxidado")
        u.box((d1 + 0.04, y_front - 0.04, ZU + 1.0), (b, y_front + 0.04, ZU + 1.06), "AB_MetalOxidado")
        x = d0
        while x <= d1 + 0.01:                                                    # bars above the door
            u.cyl((x, y_front, ZU + 2.38), 0.022, zc - ZU - 2.38, "AB_MetalOxidado", 6)
            x += 0.15
        # inside: a plank bed on chains, a bucket, a shackle on the floor, scratches on the back wall
        B(u, T(a + 0.12, y_back + 0.15, ZU), 0, 0, 0.42, 0.62, 1.85, 0.48, "AB_MaderaOscura")
        for yy in (0.2, 1.75):
            chain(u, (a + 0.14, y_back + 0.15 + yy, ZU + 1.25), 9, out=(1, 0, 0))
        u.cyl((b - 0.35, y_back + 0.4, ZU), 0.15, 0.32, "AB_MetalOxidado", 10, rz=0.13)
        shackle(u, (b - 0.5, y_back + 1.4, ZU), rng.uniform(0, 360))
        for k in range(12):
            xx = rng.uniform(a + 0.3, b - 0.3); zz = rng.uniform(0.6, 1.9)
            u.beam((xx, y_back + 0.005, ZU + zz), (xx + rng.uniform(-0.15, 0.15), y_back + 0.005, ZU + zz - rng.uniform(0.2, 0.6)), 0.02, 0.005, "AB_Negro")
        for k in range(3):                                                       # dried blood
            c = (rng.uniform(a + 0.3, b - 0.3), rng.uniform(y_back + 0.4, y_front - 0.5), ZU + 0.002 + k * 0.0004)
            u.cyl(c, rng.uniform(0.05, 0.18), 0.002, "AB_Sangre", 10)
        gate = iron_gate_leaf(d1 - d0, 2.28)
        w = MB(); w.v = [T(d0, y_front, ZU) @ v for v in gate.v]; w.f = gate.f; w.m = gate.m
        build(f"Puerta__Celda{n + 1}_00_0__LLAVE_Celda{n + 1}", w, "Interactivos", (d0, y_front, ZU))
        empty(f"Celda__{n + 1}", (cx, 16.9, ZU + 0.05), "Interactivos")
        kp = Vector((44.0 + n * 0.5, 17.0, -60.0))                               # its key, out of reach for now
        build(f"Llave__Celda{n + 1}", key_mesh(kp + Vector((0, 0, 0.005))), "Interactivos", kp)

def lab_stain(u, p, size, rng):
    """A dark blood stain on the floor (own random: blood_splat draws from the global one)."""
    for _ in range(4):
        s = size * rng.uniform(0.4, 1.0)
        q = Vector(p) + Vector((rng.uniform(-size, size) * 0.6, rng.uniform(-size, size) * 0.6, 0.004))
        B(u, T(*q) @ Rz(rng.uniform(0, 180)), -s, -s * 0.6, 0, s, s * 0.6, 0.002, "AB_Sangre")

def experiment_lab(u, L_, rng):
    """Proyecto Lázaro's operating room, as it was left the night it went wrong (local frame L_: x 0..6 east,
    y -0.5..5.7 north, the doorway at x 2.5..4.0 on the north wall):
      the surgical lamp over the table and the electrode crown at its head, cables sagging from the ceiling to
      the generator — a tall cabinet of dials, a knife switch thrown, vacuum tubes and copper coils; the monitor
      cart with its green trace; specimen tanks (one burst); a bench of glassware and a microscope; the tray of
      instruments; oxygen bottles; and the board of notes with Lucía's photograph pinned in the middle."""
    P = lambda x, y, z: L_ @ Vector((x, y, z))
    G = L_ @ T(3.0, 2.5, 0) @ Rz(8)   # the operating table (built above)

    # --- the surgical lamp, ceiling-mounted on an arm, tilted over the table
    top = P(3.0, 2.5, 3.0)
    u.cyl((top.x, top.y, top.z - 0.06), 0.14, 0.06, "AB_Acero", 14)
    elbow = top - Vector((0, 0, 0.75))
    u.beam(top, elbow, 0.06, 0.06, "AB_Acero")
    ell(u, Matrix.Identity(4), tuple(elbow), 0.06, mat="AB_Acero")
    head = G @ Vector((-0.2, 0.0, 1.95))
    u.beam(elbow, head + Vector((0, 0, 0.12)), 0.05, 0.05, "AB_Acero")
    H = T(*head) @ Ry(-14) @ Rx(6)
    u.cyl((0, 0, -0.12), 0.45, 0.14, "AB_Acero", 22, M=H, rz=0.2)
    for k in range(6):
        a = k * math.pi / 3
        u.cyl((0.26 * math.cos(a), 0.26 * math.sin(a), -0.13), 0.085, 0.02, "AB_Vidrio", 12, M=H)
    u.cyl((0, 0, -0.13), 0.1, 0.02, "AB_Vidrio", 12, M=H)
    u.beam(H @ Vector((0.45, 0, -0.05)), H @ Vector((0.62, 0, -0.2)), 0.03, 0.03, "AB_Acero")   # its handle

    # --- the table: headrest, open leather cuffs, a drain, the electrode crown over the head end
    B(u, G, -1.25, -0.22, 0.86, -0.98, 0.22, 0.98, "AB_Acero")
    B(u, G, -1.22, -0.18, 0.98, -1.0, 0.18, 1.02, "AB_Cuero")
    for x, y in ((-0.55, 0.38), (-0.55, -0.38), (0.75, 0.2), (0.75, -0.2)):
        u.cyl((0, 0, 0), 0.055, 0.06, "AB_Cuero", 10, M=G @ T(x, y + (0.08 if y > 0 else -0.08), 0.88) @ Rz(rng.uniform(-30, 30)))
        B(u, G, x - 0.03, y - 0.02, 0.86, x + 0.03, y + 0.02, 0.9, "AB_Hierro")
    u.cyl((0, 0, 0), 0.06, 0.02, "AB_Negro", 10, M=G @ T(0.85, 0, 0.84))
    crown = G @ T(-1.12, 0, 1.28)
    pts = [crown @ Vector((0.16 * math.cos(2 * math.pi * k / 16), 0.16 * math.sin(2 * math.pi * k / 16), 0)) for k in range(17)]
    polyline(u, pts, 0.025, 0.025, "AB_Cromo")
    for k in range(6):
        a = 2 * math.pi * k / 6
        p = crown @ Vector((0.16 * math.cos(a), 0.16 * math.sin(a), 0))
        u.beam(p, p + Vector((0, 0, -0.12)), 0.012, 0.012, "AB_Cromo")
        ell(u, Matrix.Identity(4), tuple(p + Vector((0, 0, -0.13))), 0.02, mat="AB_Oro")
    for sx in (-1, 1):   # its stand at the head of the table
        u.beam(G @ Vector((-1.25, sx * 0.3, 0)), G @ Vector((-1.25, sx * 0.3, 1.5)), 0.035, 0.035, "AB_Acero")
    u.beam(G @ Vector((-1.25, -0.3, 1.5)), G @ Vector((-1.25, 0.3, 1.5)), 0.035, 0.035, "AB_Acero")
    u.beam(G @ Vector((-1.25, 0.0, 1.5)), crown @ Vector((0, 0, 0.02)), 0.025, 0.025, "AB_Acero")

    # --- the generator: a tall cabinet against the south wall, east corner
    C = L_ @ T(4.75, -0.45, 0)
    B(u, C, -0.7, 0, 0, 0.7, 0.75, 2.3, "AB_MetalOxidado")
    B(u, C, -0.66, 0.75, 0.08, 0.66, 0.77, 2.22, "AB_Hierro")
    for k in range(7):   # hazard stripes along the base
        B(u, C @ T(-0.6 + k * 0.2, 0.77, 0.1) @ Ry(35), -0.04, 0, -0.08, 0.04, 0.006, 0.12, "AB_TelaAmarilla")
    for i, x in enumerate((-0.5, -0.15, 0.2, 0.55)):   # gauges
        out_cyl(u, C, x, 0.77, 1.75, 0.13, 0.03, "AB_Cromo", 16)
        out_cyl(u, C, x, 0.8, 1.75, 0.11, 0.004, "AB_Blanco", 16)
        a = math.radians(rng.uniform(-70, 70))
        u.beam(C @ Vector((x, 0.806, 1.75)), C @ Vector((x + 0.09 * math.sin(a), 0.806, 1.75 + 0.09 * math.cos(a))), 0.008, 0.004, "AB_Negro")
    for r in range(3):   # rows of knobs and red lamps
        for k in range(6):
            x = -0.5 + k * 0.2
            if (r + k) % 3 == 0:
                out_cyl(u, C, x, 0.77, 1.2 - r * 0.22, 0.03, 0.03, "AB_Led", 10)
            else:
                out_cyl(u, C, x, 0.77, 1.2 - r * 0.22, 0.035, 0.05, "AB_Negro", 10)
    K = C @ T(0.0, 0.77, 0.45)   # the knife switch, thrown
    B(u, K, -0.3, 0, -0.2, 0.3, 0.04, 0.2, "AB_Negro")
    for x in (-0.15, 0.0, 0.15):
        B(u, K, x - 0.015, 0.04, 0.05, x + 0.015, 0.09, 0.12, "AB_Oro")
        u.beam(K @ Vector((x, 0.07, -0.1)), K @ Vector((x, 0.32, 0.12)), 0.02, 0.012, "AB_Oro")
    u.beam(K @ Vector((-0.17, 0.32, 0.12)), K @ Vector((0.17, 0.32, 0.12)), 0.03, 0.03, "AB_Negro")
    for k in range(5):   # vacuum tubes on top, some still glowing
        x = -0.52 + k * 0.26
        u.cyl((x, 0.37, 2.3), 0.06, 0.04, "AB_Negro", 10, M=C)
        u.cyl((x, 0.37, 2.34), 0.045, 0.22, "AB_Vidrio", 10, M=C)
        ell(u, C, (x, 0.37, 2.56), 0.045, mat="AB_Vidrio")
        if k % 2 == 0:
            u.cyl((x, 0.37, 2.36), 0.015, 0.12, "AB_Led", 6, M=C)
    for sx in (-1, 1):   # copper coils at the sides
        Q = C @ T(sx * 0.95, 0.4, 0)
        u.cyl((0, 0, 0), 0.22, 0.12, "AB_Hierro", 14, M=Q)
        u.cyl((0, 0, 0.12), 0.12, 1.2, "AB_Negro", 12, M=Q)
        for k in range(22):
            u.cyl((0, 0, 0.18 + k * 0.05), 0.15, 0.03, "AB_Oro", 14, M=Q)
        ell(u, Q, (0, 0, 1.45), 0.13, 1, 1, 0.7, "AB_Cromo")

    # --- cables: from the generator up to the ceiling, along it, and down to the crown
    for k in range(4):
        a = C @ Vector((-0.5 + k * 0.33, 0.3, 2.3))
        b = Vector((a.x, a.y, ZU + 2.92))
        mid = (b + crown @ Vector((0, 0, 0.3))) / 2
        c = Vector((mid.x + rng.uniform(-0.3, 0.3), mid.y + rng.uniform(-0.3, 0.3), ZU + 2.9 - rng.uniform(0.3, 0.7)))
        d = crown @ Vector((0.16 * math.cos(k * 1.6), 0.16 * math.sin(k * 1.6), 0.05))
        polyline(u, [Vector(p) for p in catmull([tuple(a), tuple(b), tuple(c), tuple(d)], 6)], 0.03, 0.03, "AB_Negro")
    for k in range(3):   # and thick ones snaking over the floor to the table
        a = C @ Vector((-0.7 + k * 0.1, 0.8, 0.05))
        e = G @ Vector((-0.8 + k * 0.3, -0.4, 0.02))
        e.z = ZU + 0.03
        m1 = Vector(((a.x + e.x) / 2 + rng.uniform(-0.6, 0.6), (a.y + e.y) / 2 + rng.uniform(-0.4, 0.4), ZU + 0.03))
        polyline(u, [Vector(p) for p in catmull([tuple(a), tuple(m1), tuple(e)], 8)], 0.05, 0.045, "AB_Negro")

    # --- the monitor cart beside the head of the table: a CRT with its green trace, a box of dials
    Mc = L_ @ T(1.55, 3.25, 0) @ Rz(160)   # its screen towards whoever comes in
    table(u, Mc, 0.6, 0.45, 0.8, "AB_Acero")
    B(u, Mc, -0.25, 0.05, 0.8, 0.25, 0.42, 1.2, "AB_Hierro")
    B(u, Mc, -0.2, 0.0, 0.86, 0.2, 0.05, 1.14, "AB_Negro")
    B(u, Mc, -0.17, -0.004, 0.89, 0.17, 0.0, 1.11, "AB_Pantalla")
    pts = [Mc @ Vector((-0.15 + i * 0.01, -0.006, 1.0 + (0.08 if i % 10 == 5 else -0.03 if i % 10 == 6 else 0.0))) for i in range(31)]
    polyline(u, pts, 0.004, 0.003, "AB_Led")
    for k in range(4):
        out_cyl(u, Mc @ Rz(180), -0.15 + k * 0.1, 0.0, 0.84, 0.018, 0.02, "AB_Negro", 8)
    u.beam(Mc @ Vector((0.2, 0.3, 0.9)), G @ Vector((-0.9, 0.1, 0.95)), 0.012, 0.012, "AB_Negro")
    u.beam(Mc @ Vector((0.1, 0.3, 0.9)), G @ Vector((-0.6, -0.1, 0.95)), 0.012, 0.012, "AB_Rojo")

    # --- specimen tanks along the east wall: green fluid, something curled up inside; one burst
    for i, y in enumerate((1.9, 2.75, 3.6)):
        S_ = L_ @ T(5.55, y, 0)
        u.cyl((0, 0, 0), 0.34, 0.25, "AB_Hierro", 16, M=S_)
        for k in range(4):
            a = k * math.pi / 2 + 0.4
            u.beam(S_ @ Vector((0.32 * math.cos(a), 0.32 * math.sin(a), 0.25)), S_ @ Vector((0.32 * math.cos(a), 0.32 * math.sin(a), 1.85)), 0.025, 0.025, "AB_Hierro")
        if i == 1:   # burst: jagged glass on its base, the fluid on the floor
            for k in range(9):
                a = 2 * math.pi * k / 9
                h = rng.uniform(0.1, 0.6)
                B(u, S_ @ Rz(math.degrees(a)) @ T(0.29, 0, 0.25), -0.005, -0.1, 0, 0.005, 0.1, h, "AB_Vidrio")
            B(u, S_ @ Rz(20), -0.9, -0.5, 0.003, 0.4, 0.5, 0.006, "AB_VidrioVerde")
            for k in range(14):
                q = S_ @ Vector((rng.uniform(-1.3, 0.2), rng.uniform(-0.8, 0.8), 0.006))
                B(u, T(*q) @ Rz(rng.uniform(0, 180)), -0.05, -0.03, 0, 0.05, 0.03, 0.006, "AB_Vidrio")
            u.cyl((0, 0, 1.85), 0.34, 0.2, "AB_Hierro", 16, M=S_)
            continue
        u.cyl((0, 0, 0.25), 0.3, 1.6, "AB_VidrioVerde", 18, M=S_)
        u.cyl((0, 0, 1.85), 0.34, 0.2, "AB_Hierro", 16, M=S_)
        for k in range(3):
            a = S_ @ Vector((0.1 * k - 0.1, 0, 2.05))
            u.beam(a, Vector((a.x, a.y, ZU + 2.95)), 0.02, 0.02, "AB_Negro")
        # the thing inside, curled
        ell(u, S_, (0, 0, 0.95), 0.16, 0.9, 0.8, 1.3, "AB_Hueso")
        ell(u, S_, (0.03, -0.04, 1.25), 0.09, 1, 1, 1.1, "AB_Hueso")
        for k in range(4):
            a = rng.uniform(0, 2 * math.pi)
            u.beam(S_ @ Vector((0, 0, 0.95)), S_ @ Vector((0.22 * math.cos(a), 0.22 * math.sin(a), 0.8 + rng.uniform(-0.3, 0.3))), 0.03, 0.03, "AB_Hueso")
        B(u, S_, -0.12, -0.31, 1.3, 0.12, -0.305, 1.45, "AB_PapelViejo")   # its label

    # --- the bench along the north wall, west of the door: glassware and a microscope
    Bn = L_ @ T(1.2, 5.7, 0) @ Rz(180)
    table(u, Bn, 2.0, 0.65, 0.9, "AB_Acero")
    B(u, Bn, -1.0, 0.0, 0.9, 1.0, 0.03, 1.5, "AB_Esmalte")   # splash board
    m = Bn @ T(-0.6, 0.3, 0.9)   # microscope
    B(u, m, -0.09, -0.12, 0, 0.09, 0.12, 0.03, "AB_Negro")
    u.beam(m @ Vector((0, 0.08, 0.03)), m @ Vector((0, 0.06, 0.3)), 0.04, 0.05, "AB_Negro")
    u.beam(m @ Vector((0, 0.06, 0.3)), m @ Vector((0, -0.06, 0.38)), 0.035, 0.035, "AB_Negro")
    u.cyl((0, 0, 0.1), 0.02, 0.16, "AB_Cromo", 8, M=m @ T(0, -0.04, 0) @ Rx(-20))
    B(u, m, -0.06, -0.08, 0.12, 0.06, 0.02, 0.13, "AB_Cromo")
    for k in range(rng.randint(7, 10)):   # flasks and beakers, some with green or red left in them
        x, y = rng.uniform(-0.3, 0.9), rng.uniform(0.15, 0.5)
        f = Bn @ T(x, y, 0.9)
        kind = rng.random()
        if kind < 0.4:
            u.cyl((0, 0, 0), 0.07, 0.12, "AB_Vidrio", 12, M=f, rz=0.02)
            u.cyl((0, 0, 0.12), 0.02, 0.07, "AB_Vidrio", 8, M=f)
            u.cyl((0, 0, 0.002), 0.06, 0.04, rng.choice(["AB_VidrioVerde", "AB_Sangre"]), 12, M=f, rz=0.045)
        elif kind < 0.75:
            u.cyl((0, 0, 0), 0.04, rng.uniform(0.1, 0.16), "AB_Vidrio", 10, M=f)
        else:
            u.cyl((0, 0, 0), 0.045, 0.2, "AB_VidrioVerde", 10, M=f)
    R_ = Bn @ T(0.6, 0.45, 0.9)   # test-tube rack
    B(u, R_, -0.15, -0.04, 0.0, 0.15, 0.04, 0.02, "AB_Madera")
    B(u, R_, -0.15, -0.04, 0.09, 0.15, 0.04, 0.11, "AB_Madera")
    for k in range(6):
        u.cyl((-0.125 + k * 0.05, 0, 0.02), 0.012, 0.14, rng.choice(["AB_Vidrio", "AB_Sangre", "AB_VidrioVerde"]), 6, M=R_)
    B(u, Bn @ T(0.2, 0.2, 0.9) @ Rz(rng.uniform(-20, 20)), -0.11, -0.15, 0, 0.11, 0.15, 0.02, "AB_Cuero")   # the journal
    u.cyl((0, 0, 0), 0.09, 0.12, "AB_Acero", 14, M=Bn @ T(-0.25, 0.2, 0.9))   # centrifuge
    u.cyl((0, 0, 0.12), 0.09, 0.02, "AB_Negro", 14, M=Bn @ T(-0.25, 0.2, 0.9))

    # --- the instrument tray on its stand by the table: scalpels, a bone saw, forceps, syringes
    Tr = L_ @ T(4.3, 3.4, 0) @ Rz(rng.uniform(0, 30))
    u.cyl((0, 0, 0), 0.2, 0.03, "AB_Acero", 12, M=Tr)
    u.cyl((0, 0, 0.03), 0.015, 0.85, "AB_Acero", 8, M=Tr)
    B(u, Tr, -0.3, -0.2, 0.88, 0.3, 0.2, 0.9, "AB_Acero")
    B(u, Tr, -0.3, -0.2, 0.9, 0.3, -0.19, 0.93, "AB_Acero"); B(u, Tr, -0.3, 0.19, 0.9, 0.3, 0.2, 0.93, "AB_Acero")
    for k in range(4):
        B(u, Tr @ T(-0.2 + k * 0.07, 0, 0.902) @ Rz(rng.uniform(-8, 8)), -0.006, -0.14, 0, 0.006, 0.14, 0.006, "AB_Cromo")
    saw = Tr @ T(0.15, 0.0, 0.905) @ Rz(80)
    B(u, saw, -0.15, -0.002, 0, 0.12, 0.002, 0.06, "AB_Cromo")
    B(u, saw, -0.25, -0.012, 0, -0.15, 0.012, 0.03, "AB_Negro")
    for k in range(2):
        s = Tr @ T(-0.18 + k * 0.08, 0.13, 0.905) @ Rz(90)
        u.cyl((0, 0, 0), 0.012, 0.1, "AB_Vidrio", 8, M=s @ Ry(90))
        u.beam(s @ Vector((0.1, 0, 0.012)), s @ Vector((0.16, 0, 0.012)), 0.002, 0.002, "AB_Cromo")
    B(u, Tr, -0.25, -0.15, 0.9, 0.0, 0.05, 0.902, "AB_Sangre")

    # --- oxygen bottles chained in the north-east corner
    for k in range(2):
        u.cyl((0, 0, 0), 0.11, 1.35, rng.choice(["AB_TelaVerde", "AB_MetalOxidado"]), 14, M=L_ @ T(5.55 - k * 0.27, 5.4, 0))
        ell(u, L_ @ T(5.55 - k * 0.27, 5.4, 0), (0, 0, 1.35), 0.11, 1, 1, 0.6, "AB_MetalOxidado")
        u.cyl((0, 0, 1.4), 0.025, 0.1, "AB_Cromo", 8, M=L_ @ T(5.55 - k * 0.27, 5.4, 0))
    u.beam(P(5.15, 5.55, 1.0), P(5.75, 5.55, 1.0), 0.02, 0.02, "AB_Acero")

    # --- the board on the west wall: notes, diagrams, and Lucía's photograph, joined by red thread
    W_ = L_ @ T(0.05, 3.6, 0) @ Rz(-90)
    B(u, W_, -0.8, 0.0, 1.2, 0.8, 0.03, 2.2, "AB_Carton")
    B(u, W_, -0.84, -0.01, 1.16, 0.84, 0.035, 1.2, "AB_MaderaOscura")
    B(u, W_, -0.84, -0.01, 2.2, 0.84, 0.035, 2.24, "AB_MaderaOscura")
    notes = [(-0.6, 1.95), (-0.25, 2.05), (0.4, 2.0), (0.62, 1.6), (-0.55, 1.45), (0.3, 1.35), (-0.15, 1.35)]
    for x, z in notes:
        P_ = W_ @ T(x, 0.035, z) @ Ry(rng.uniform(-8, 8))
        B(u, P_, -0.1, 0, -0.13, 0.1, 0.004, 0.13, "AB_PapelViejo")
        u.cyl((0, 0, 0), 0.01, 0.01, "AB_Rojo", 6, M=W_ @ T(x, 0.04, z + 0.1) @ Rx(-90))
    B(u, W_, -0.08, 0.035, 1.56, 0.18, 0.04, 1.88, "AB_Blanco")   # her photograph, in the middle of it all
    u.photo([(0.16, 0.042, 1.58), (-0.06, 0.042, 1.58), (-0.06, 0.042, 1.86), (0.16, 0.042, 1.86)], "AB_FotoLucia", M=W_)
    for x, z in notes:
        u.beam(W_ @ Vector((0.05, 0.045, 1.72)), W_ @ Vector((x, 0.045, z + 0.1)), 0.005, 0.003, "AB_Rojo")
    # the drain under the table and blood dragged towards it
    lab_stain(u, G @ Vector((0.2, 0.0, 0.0)), 0.5, rng)
    lab_stain(u, P(4.6, 1.3, 0), 0.3, rng)
    lab_stain(u, P(5.0, 2.7, 0), 0.35, rng)

def build_mausoleum():
    """The family mausoleum: iron door, a stone altar with an empty niche (EasterEgg_Punto marks where the
    easter egg goes) and a U-shaped stair down to Julián's secret: a corridor, the hall, the experiment room
    (left as it was the night it went wrong) and the cell, its bars torn apart, with his skeleton inside."""
    x0, y0, x1, y1 = MAUS
    t, hm = 0.35, 3.0
    m = MB()
    stone, conc = "AB_Escalera", "AB_MuroSotano"
    dx0, dx1, dh = 55.05, 56.25, 2.3                                                         # doorway
    # --- the building
    wall_box(m, x0, y0, x0 + t, y1, ZG - 0.5, ZG + hm, stone)
    wall_box(m, x1 - t, y0, x1, y1, ZG - 0.5, ZG + hm, stone)
    wall_box(m, x0, y1 - t, x1, y1, ZG - 0.5, ZG + hm, stone)
    wall_box(m, x0, y0, dx0, y0 + t, ZG - 0.5, ZG + hm, stone)
    wall_box(m, dx1, y0, x1, y0 + t, ZG - 0.5, ZG + hm, stone)
    wall_box(m, dx0, y0, dx1, y0 + t, ZG + dh, ZG + hm, stone)
    m.box((x0 - 0.2, y0 - 0.2, ZG + hm), (x1 + 0.2, y1 + 0.2, ZG + hm + 0.3), "AB_Piedra")   # roof and cornice
    m.box((x0 - 0.1, y0 - 0.1, ZG + hm + 0.3), (x1 + 0.1, y1 + 0.1, ZG + hm + 0.4), "AB_Piedra")
    m.poly([(x0 + 0.3, y0 - 0.1, ZG + hm + 0.4), (x1 - 0.3, y0 - 0.1, ZG + hm + 0.4), ((x0 + x1) / 2, y0 - 0.1, ZG + hm + 1.2)], "AB_Piedra", "AB_Piedra")
    m.poly([(x0 + 0.3, y1 + 0.1, ZG + hm + 0.4), ((x0 + x1) / 2, y1 + 0.1, ZG + hm + 1.2), (x1 - 0.3, y1 + 0.1, ZG + hm + 0.4)], "AB_Piedra", "AB_Piedra")
    for s in (-1, 1):                                                                         # pitched roof
        m.poly([(x0, (y0 + y1) / 2 + s * 0, ZG + hm + 1.2), (x0 + 0.3, y0 - 0.1 if s < 0 else y1 + 0.1, ZG + hm + 0.4),
                (x1 - 0.3, y0 - 0.1 if s < 0 else y1 + 0.1, ZG + hm + 0.4), (x1, (y0 + y1) / 2, ZG + hm + 1.2)][::(1 if s > 0 else -1)], "AB_Piedra", "AB_Piedra")
    m.box(((x0 + x1) / 2 - 0.05, (y0 + y1) / 2 - 0.05, ZG + hm + 1.2), ((x0 + x1) / 2 + 0.05, (y0 + y1) / 2 + 0.05, ZG + hm + 2.0), "AB_Hierro")   # cross
    m.box(((x0 + x1) / 2 - 0.25, (y0 + y1) / 2 - 0.05, ZG + hm + 1.7), ((x0 + x1) / 2 + 0.25, (y0 + y1) / 2 + 0.05, ZG + hm + 1.8), "AB_Hierro")
    for x in (dx0 - 0.25, dx1):                                                               # pilasters and the name plate
        m.box((x, y0 - 0.12, ZG), (x + 0.25, y0, ZG + dh + 0.3), "AB_Piedra")
    m.box((dx0 - 0.25, y0 - 0.14, ZG + dh + 0.3), (dx1 + 0.25, y0, ZG + dh + 0.45), "AB_Piedra")
    m.box((56.7, y0 - 0.03, ZG + 1.9), (59.0, y0, ZG + 2.4), "AB_Oro")                        # «ALBARRÁN» plaque
    for k in range(8):
        m.box((56.85 + k * 0.26, y0 - 0.04, ZG + 2.02), (56.99 + k * 0.26, y0 - 0.03, ZG + 2.28), "AB_Hierro")
    m.box((dx0 - 0.4, y0 - 1.2, ZG - 0.1), (dx1 + 0.4, y0, ZG + 0.02), stone)                # door step
    # --- floor inside (around the stairwell) and the railing over it
    hole_x1, hole_y0 = 57.55, 25.9
    m.box((x0 + t, y0, ZG - 0.3), (x1 - t, hole_y0, ZG), "AB_Marmol")   # from the threshold in
    m.box((hole_x1, hole_y0, ZG - 0.3), (x1 - t, y1 - t, ZG), "AB_Marmol")
    rail = [((hole_x1 + 0.03, hole_y0), (hole_x1 + 0.03, y1 - t)), ((56.35, hole_y0 - 0.03), (hole_x1 + 0.03, hole_y0 - 0.03))]
    for (p, q) in rail:
        p3, q3 = Vector((*p, ZG)), Vector((*q, ZG))
        L = (q3 - p3).length
        for k in range(int(L / 0.35) + 1):
            c = p3.lerp(q3, min(1.0, k * 0.35 / L))
            m.box((c.x - 0.02, c.y - 0.02, ZG), (c.x + 0.02, c.y + 0.02, ZG + 1.0), "AB_MetalOxidado")
        m.beam(p3 + Vector((0, 0, 1.0)), q3 + Vector((0, 0, 1.0)), 0.05, 0.05, "AB_MetalOxidado")
    # --- the altar on the east side, with the empty niche where the easter egg will go
    A = T(58.6, 27.5, ZG)
    B(m, A, -0.45, -0.7, 0, 0.45, 0.7, 0.95, "AB_Marmol")
    B(m, A, -0.5, -0.75, 0.95, 0.5, 0.75, 1.02, "AB_Piedra")
    B(m, A, 0.3, -0.45, 1.02, 0.52, 0.45, 2.1, "AB_Piedra")                                  # niche frame on the wall
    B(m, A, 0.25, -0.35, 1.12, 0.3, 0.35, 2.0, "AB_Negro")
    m.poly([A @ Vector((0.24, -0.45, 2.1)), A @ Vector((0.24, 0.45, 2.1)), A @ Vector((0.24, 0, 2.45))], "AB_Piedra", "AB_Piedra")
    candles(m, A @ Vector((-0.15, -0.45, 1.02)), 4)
    candles(m, A @ Vector((-0.15, 0.45, 1.02)), 3)
    for yy in (-0.55, 0.55):                                                                  # urns with dead flowers
        m.cyl((A @ Vector((0.0, yy, 1.02))), 0.08, 0.25, "AB_Oro", 10, rz=0.11)
        for f in range(5):
            b = A @ Vector((0.0, yy, 1.27))
            m.beam(b, b + Vector((random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15), random.uniform(0.2, 0.35))), 0.01, 0.01, "AB_FollajeSeco")
    empty("EasterEgg_Punto", A @ Vector((0.0, 0.0, 1.03)), "Interactivos")
    # --- the stairwell going down: two flights in a U, walls around it
    flight(m, 54.95, 56.15, hole_y0, 28.4, ZG, ZG - 1.9)                                      # down towards the back
    m.box((54.95, 28.4, ZU), (hole_x1, y1 - t, ZG - 1.9), stone)                              # landing
    flight(m, 56.35, hole_x1, 28.4, hole_y0, ZG - 1.9, ZU)                                    # and back towards the front
    wall_box(m, 56.15, hole_y0, 56.35, 28.4, ZU, ZG, stone)                                   # between the flights
    wall_box(m, 54.55, 25.6, 54.95, y1 - 0.05, ZU - 0.3, ZG, conc)
    wall_box(m, 54.55, y1 - t, 57.85, y1 - 0.05, ZU - 0.3, ZG, conc)
    wall_box(m, hole_x1, 25.6, 57.85, y1 - 0.05, ZU - 0.3, ZG - 0.3, conc)
    wall_box(m, 54.55, 25.6, 56.35, hole_y0, ZU - 0.3, ZG - 0.3, conc)
    wall_box(m, hole_x1, 25.6, 57.85, hole_y0, ZU - 0.3, ZG - 0.3, conc)
    wall_box(m, 56.35, 25.6, hole_x1, hole_y0, ZU + 2.5, ZG - 0.3, conc)                      # lintel over the way out
    build("Mausoleo", m, "Exterior")
    gate = iron_gate_leaf(dx1 - dx0, dh)
    w = MB(); w.v = [T(dx0, y0 + t / 2, ZG) @ v for v in gate.v]; w.f = gate.f; w.m = gate.m
    build("Puerta__Mausoleo_00_0", w, "Interactivos", (dx0, y0 + t / 2, ZG))

    # --- underground: corridor, hall, experiment room, cell
    u = MB()
    zc = ZU + 3.0
    floors = [(55.65, 22.0, 58.25, 25.9), (49.7, 12.2, 62.3, 22.3), (54.55, 25.6, 57.85, 29.45)]
    for (a, b, c, d) in floors:
        u.box((a, b, ZU - 0.3), (c, d, ZU), "AB_PisoConcreto")
    for (a, b, c, d) in floors[:2]:
        u.box((a, b, zc), (c, d, zc + 0.3), conc)
    walls = [(55.65, 22.0, 55.95, 25.6), (57.95, 22.0, 58.25, 25.6), (57.85, 25.6, 58.25, 25.9),       # corridor
             (49.7, 22.0, 55.95, 22.3), (57.95, 22.0, 62.3, 22.3), (49.7, 19.0, 50.0, 20.05), (49.7, 21.25, 50.0, 22.3), (62.0, 19.0, 62.3, 22.3),   # hall
             (49.7, 18.7, 52.5, 19.0), (54.0, 18.7, 58.5, 19.0), (60.0, 18.7, 62.3, 19.0),
             (49.7, 12.2, 50.0, 18.7), (49.7, 12.2, 62.3, 12.5), (56.0, 12.5, 56.5, 18.7), (62.0, 12.5, 62.3, 18.7)]
    for (a, b, c, d) in walls:
        u.box((a, b, ZU), (c, d, zc), conc)
    for (a, c) in ((52.5, 54.0), (58.5, 60.0)):                                               # lintels over the doorways
        u.box((a, 18.7, ZU + 2.4), (c, 19.0, zc), conc)
    u.box((49.7, 20.05, ZU + 2.4), (50.0, 21.25, zc), conc)                                   # ... and the one into the cells
    build_cells(u, conc, zc)
    for k in range(5):                                                                        # pipes and cables along the hall
        u.beam((50.0, 21.8 - k * 0.08, zc - 0.15 - k * 0.04), (62.0, 21.8 - k * 0.08, zc - 0.15 - k * 0.04), 0.05, 0.05, random.choice(["AB_MetalOxidado", "AB_Negro"]))
    # the hall: a desk with papers, a filing cabinet, crates under sheets
    D_ = T(51.5, 21.2, ZU) @ Rz(180)
    desk(u, D_, 1.4, 0.7)
    office_chair(u, T(51.5, 20.3, ZU) @ Rz(10))
    filing_cabinet(u, T(61.6, 20.5, ZU) @ Rz(90))
    sheet_covered(u, (60.4, 21.3, ZU), (1.0, 0.8, 0.9), 8)
    for k in range(14):
        p = (random.uniform(50.5, 61.5), random.uniform(19.3, 21.7), ZU + 0.002)
        B(u, T(*p) @ Rz(random.uniform(0, 180)), -0.1, -0.14, 0, 0.1, 0.14, 0.002, "AB_Sabana")
    # the experiment room, abandoned the night it went wrong
    L_ = T(50.0, 13.0, ZU)
    G = L_ @ T(3.0, 2.5, 0) @ Rz(8)
    for x in (-0.95, 0.95):
        for y in (-0.35, 0.35):
            u.cyl((x, y, 0), 0.025, 0.85, "AB_Acero", 6, M=G)
    B(u, G, -1.0, -0.4, 0.78, 1.0, 0.4, 0.85, "AB_Acero")
    B(u, G, -0.98, -0.37, 0.85, 0.98, 0.37, 0.93, "AB_Sabana")
    for x in (-0.6, 0.0, 0.6):                                                                # straps snapped from inside
        B(u, G, x - 0.05, 0.36, 0.3, x + 0.05, 0.42, 0.93, "AB_Cuero")
        B(u, G, x - 0.05, -0.42, 0.45, x + 0.05, -0.36, 0.93, "AB_Cuero")
    sheet_covered(u, (53.6, 16.6, ZU), (1.2, 0.8, 0.12), 30)                                  # the sheet, on the floor
    u.beam(L_ @ Vector((1.2, 3.6, 0.05)), L_ @ Vector((2.9, 3.9, 0.05)), 0.03, 0.03, "AB_Cromo")   # the IV stand, knocked over
    B(u, L_ @ T(3.0, 3.95, 0), -0.08, -0.06, 0, 0.08, 0.06, 0.04, "AB_Vidrio")
    Y = L_ @ T(4.7, 1.0, 0) @ Rz(70) @ Matrix.Rotation(math.radians(90), 4, 'X') @ T(0, -0.45, 0)
    table(u, Y, 0.8, 0.5, 0.9, "AB_Acero")                                                    # the tray table, on its side
    for k in range(9):
        B(u, T(50.0 + random.uniform(3.5, 5.6), 13.0 + random.uniform(0.4, 2.2), ZU + 0.003) @ Rz(random.uniform(0, 180)), -0.01, -0.12, 0, 0.01, 0.12, 0.01, "AB_Cromo")
    toppled_chair(u, (55.0, 17.4, ZU), 40)
    K = L_ @ T(0.0, 1.0, 0) @ Rz(-90)
    shelf_metal(u, K, 1.6, 2.0, boxes=False)
    for z in (0.63, 1.13, 1.63):
        for k in range(5):
            if random.random() < 0.55:
                u.cyl((-0.6 + k * 0.3, 0.25, z), 0.07, 0.25, random.choice(["AB_VidrioVerde", "AB_Vidrio"]), 8, M=K)
    for k in range(30):                                                                       # broken jars
        p = L_ @ Vector((random.uniform(0.4, 1.6), random.uniform(0.2, 2.2), 0.003))
        B(u, T(*p) @ Rz(random.uniform(0, 180)), -0.03, -0.02, 0, 0.03, 0.02, 0.005, random.choice(["AB_VidrioVerde", "AB_Vidrio"]))
    for k in range(6):
        blood_splat(u, L_ @ Vector((random.uniform(1.5, 5.0), random.uniform(0.6, 5.0), 0)), random.uniform(0.15, 0.4))
    B(u, L_, 2.0, -0.5, 0.6, 3.6, -0.49, 1.6, "AB_Sangre")                                     # the writing on the back wall
    B(u, L_, 2.05, -0.49, 0.65, 3.55, -0.485, 1.55, "AB_Sabana")
    for k in range(7):
        B(u, L_, 2.15 + k * 0.2, -0.485, 0.75 + (k % 2) * 0.1, 2.2 + k * 0.2, -0.48, 1.45, "AB_Sangre")
    experiment_lab(u, L_, random.Random(7100))   # its machines and instruments (own random: the rest stays put)
    # the cell: the bars torn apart from inside, and Julián
    cy = 15.5
    for k in range(19):
        x = 56.65 + k * 0.29
        if 58.3 < x < 60.2:
            if random.random() < 0.6:   # ripped out at the bottom, hanging from the ceiling bent outwards
                a = Vector((x, cy, ZU + 3.0)); b = Vector((x + random.uniform(-0.1, 0.1), cy + 0.05, ZU + 2.45))
                c = b + Vector((random.uniform(-0.25, 0.25), random.uniform(0.5, 0.9), -random.uniform(0.15, 0.35)))
                u.beam(a, b, 0.05, 0.05, "AB_MetalOxidado"); u.beam(b, c, 0.05, 0.05, "AB_MetalOxidado")
                u.cyl((x, cy, ZU), 0.03, random.uniform(0.05, 0.25), "AB_MetalOxidado", 6)   # the snapped stump
            else:               # torn off, lying in the room
                p = Vector((random.uniform(57.5, 61.0), random.uniform(16.2, 18.4), ZU + 0.03))
                ang = random.uniform(0, math.pi)
                u.beam(p, p + Vector((math.cos(ang) * 2.6, math.sin(ang) * 0.8, 0.02)), 0.05, 0.05, "AB_MetalOxidado")
            continue
        u.cyl((x, cy, ZU), 0.025, 3.0, "AB_MetalOxidado", 6)
    for (a, b) in ((56.5, 58.2), (60.3, 62.0)):                                               # the cross rails, broken
        for zz in (1.0, 2.6):
            u.box((a, cy - 0.04, ZU + zz), (b, cy + 0.04, ZU + zz + 0.06), "AB_MetalOxidado")
    u.beam((58.2, cy, ZU + 1.03), (58.6, cy + 0.6, ZU + 1.5), 0.06, 0.06, "AB_MetalOxidado")
    u.beam((60.3, cy, ZU + 2.63), (59.8, cy + 0.7, ZU + 2.2), 0.06, 0.06, "AB_MetalOxidado")
    for k in range(4):                                                                        # chains and their open cuffs
        chain(u, (56.5, 12.95 + k * 0.6, ZU + 1.8), 10 + k % 2 * 4)
        shackle(u, (56.75 + random.uniform(0, 0.3), 12.95 + k * 0.6 + random.uniform(-0.1, 0.1), ZU), random.uniform(0, 360))
    for k in range(20):                                                                       # claw marks
        x = random.uniform(56.8, 61.7); z = random.uniform(0.5, 2.6)
        u.beam((x, 12.505, ZU + z), (x + random.uniform(-0.2, 0.2), 12.505, ZU + z - random.uniform(0.3, 0.8)), 0.025, 0.006, "AB_Negro")
    for k in range(6):
        blood_splat(u, (random.uniform(56.8, 61.6), random.uniform(12.8, 18.4), ZU), random.uniform(0.15, 0.45))
    blood_splat(u, (61.4, 14.3, ZU), 0.5)   # where he bled out
    skeleton(u, T(61.75, 14.2, ZU) @ Rz(90))                                                  # against the east wall, inside the cage
    note = MB()                                                                               # his last note, in his right hand
    NM = T(61.75, 14.2, ZU) @ Rz(90) @ T(0.1, 0.5, 0.2) @ Rz(-30) @ Rx(-15)
    for k in range(3):   # a crumpled sheet: three slightly bent panels
        B(note, NM @ Rx(random.uniform(-12, 12)), -0.07 + k * 0.047, -0.05, 0, -0.023 + k * 0.047, 0.05, 0.003, "AB_Sabana")
    build("Documento__nota_julian", note, "Interactivos", NM @ Vector((0, 0, 0)))
    build("Subterraneo", u, "Estructura")
    for name, pos, energy, colr in (("Luz_Laboratorio", (53.0, 15.75, ZU + 2.6), 45, (0.75, 1.0, 0.8)),
                                    ("Luz_Celda", (59.25, 15.75, ZU + 2.6), 35, (1.0, 0.45, 0.3)),
                                    ("Luz_Antesala", (56.0, 20.5, ZU + 2.6), 20, (0.8, 0.85, 1.0)),
                                    ("Luz_Celdas", (45.85, 20.6, ZU + 2.6), 16, (1.0, 0.5, 0.35)),
                                    ("Luz_Mausoleo", (58.4, 27.5, ZG + 1.6), 12, (1.0, 0.6, 0.3))):
        ld = bpy.data.lights.new(name, 'POINT')
        ld.energy = energy; ld.color = colr; ld.shadow_soft_size = 0.2
        lo = bpy.data.objects.new(name, ld)
        lo.location = pos
        coll("Iluminacion").objects.link(lo)

build_cctv_sets()
build_mausoleum()
build("Escaleras", build_stairs(), "Estructura")
build("Rampas", build_ramps(), "Estructura")
frames, glass = build_frames_and_glass()
build("Marcos", frames, "Estructura")
build("Vidrios", glass, "Estructura")
build("Techo", build_roof(), "Estructura")
place_doors()

rooms = {}
for key in ROOMS:
    room_ = Room(key)
    furnish(room_)
    place_story_and_resources(room_)   # before fill() so they get wall space
    fill(room_)
    if room_.kind == "atico":
        attic_extras(room_)        # own random: the rest of the house stays as it was
    elif room_.kind == "musica":
        music_extras(room_)
    if room_.kind != "escalera":
        spawn_points(room_)
    rooms[key] = room_
    build(f"Muebles_{LEVEL_NAME[key[0]]}_{key[1]}", room_.mb, "Muebles")

for (L, name) in ROOMS:
    if name not in LIT:
        continue
    colr, energy = LIT[name]
    c = rooms[(L, name)].centre()
    ld = bpy.data.lights.new(f"Luz_{name}", 'POINT')
    ld.energy = energy; ld.color = colr; ld.shadow_soft_size = 0.2
    lo = bpy.data.objects.new(f"Luz_{name}", ld)
    lo.location = (c.x, c.y, c.z + CEIL - 0.5)
    coll("Iluminacion").objects.link(lo)

for name, key in KEYS.items():
    r = next(v for k, v in rooms.items() if k[1] == name)
    p = r.key_spot if r.key_spot is not None else r.centre() + Vector((0.5, 0.5, 0))
    build(f"Llave__{key}", key_mesh(p + Vector((0, 0, 0.005))), "Interactivos", p)

build_exterior()
empty("Spawn_Jugador", (20, -32, -0.55))
empty("Spawn_Monstruo", (30.0, 11.5, 0.02))   # east end of the ground-floor hall
for k, (x, y) in enumerate(((5, -12), (35, -12), (-8, 8), (48, 4), (10, -24), (30, -24), (-8, 30), (20, 36))):
    empty(f"Aparicion__Exterior_{k}", (x, y, -0.55))   # the garden: it watches you arrive
empty("Centro_Casa", (20, 13, 0))

sun = bpy.data.lights.new("Luna", 'SUN'); sun.energy = 0.3; sun.color = (0.55, 0.65, 1.0)
so = bpy.data.objects.new("Luna", sun); so.rotation_euler = (math.radians(50), 0, math.radians(30))
coll("Iluminacion").objects.link(so)
world = bpy.data.worlds.new("Noche"); world.use_nodes = True
scene.world = world
nt = world.node_tree
nt.nodes.clear()
bg = nt.nodes.new("ShaderNodeBackground"); wout = nt.nodes.new("ShaderNodeOutputWorld")
nt.links.new(bg.outputs[0], wout.inputs[0])
bg.inputs[0].default_value = (0.01, 0.012, 0.02, 1)
cam = bpy.data.objects.new("Camara", bpy.data.cameras.new("Camara"))
cam.location = (60, -45, 28); cam.rotation_euler = (math.radians(62), 0, math.radians(48))
scene.collection.objects.link(cam); scene.camera = cam

check_clearance()
n_hide = len([o for o in bpy.data.objects if o.name.startswith("Escondite__")])
n_door = len([o for o in bpy.data.objects if o.name.startswith("Puerta__")])
n_faces = sum(len(o.data.polygons) for o in bpy.data.objects if o.type == 'MESH')
print(f"MANSION rooms={len(ROOMS)} doors={n_door} hiding={n_hide} keys={len(KEYS)} faces={n_faces} objects={len(bpy.data.objects)}")
bpy.ops.wm.save_as_mainfile(filepath=OUT)
bpy.ops.file.make_paths_relative()
bpy.ops.wm.save_mainfile()
print("SAVED", OUT)
