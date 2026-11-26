import bpy, bmesh, math
from mathutils import Matrix

rig = bpy.data.objects["Rig"]

def wire_shape(name, rings):
    """Wire-only mesh (edges, no faces) to use as a bone custom shape."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    for rot in rings:
        res = bmesh.ops.create_circle(bm, cap_ends=False, segments=24, radius=1.0)
        bmesh.ops.rotate(bm, verts=res["verts"], cent=(0, 0, 0),
                         matrix=Matrix.Rotation(math.radians(rot[1]), 3, rot[0]))
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.get(name) or bpy.data.objects.new(name, me)
    ob.data = me
    return ob

sphere = wire_shape("WGT_Polo", [("X", 0), ("X", 90), ("Y", 90)])
ring = wire_shape("WGT_IK", [("X", 90)])

for pb in rig.pose.bones:
    if pb.name.startswith("Pole_"):
        pb.custom_shape = sphere
        pb.custom_shape_scale_xyz = (0.5, 0.5, 0.5)
        pb.color.palette = 'THEME09'
    elif pb.name.startswith("IK_"):
        pb.custom_shape = ring
        pb.custom_shape_scale_xyz = (1.2, 1.2, 1.2)
        pb.color.palette = 'THEME01'

print("OK", [pb.name for pb in rig.pose.bones if pb.custom_shape])
