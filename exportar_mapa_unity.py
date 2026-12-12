# Se ejecuta DENTRO de crear_mapa.py (modo "unity"), con el mapa ya construido.
# 1) Hornea las texturas procedurales (ladrillo, paneles, azulejos...) a PNG que se repiten cada 3 m
# 2) Cambia los materiales por materiales simples con esas PNG (lo que Unity entiende)
# 3) Convierte los textos a malla y exporta: Unity/Mapa_Bunker.fbx, Unity/Mapa_Bunker.glb,
#    Unity/Mapa_Luces.fbx (solo las luces) y Unity/mapa_unity.blend
import bpy, os, math

U = os.path.join(OUT, "Unity"); TEX = os.path.join(U, "Texturas")
os.makedirs(TEX, exist_ok=True)
TILE = 3.0                     # metros que cubre cada textura (todos los patrones se repiten justo en 3 m)
RES = 1024

colecciones = [C_BUNKER, C_TECHO0, C_LAB, C_TECHO1]
mallas = [o for c in colecciones for o in c.objects]

# --- textos -> malla
bpy.ops.object.select_all(action='DESELECT')
textos = [o for o in mallas if o.type == 'FONT']
for o in textos: o.select_set(True)
if textos:
    bpy.context.view_layer.objects.active = textos[0]
    bpy.ops.object.convert(target='MESH')
mallas = [o for c in colecciones for o in c.objects if o.type == 'MESH']

# --- materiales a hornear: los que tienen textura procedural
def es_procedural(m):
    return m and m.node_tree and any(n.type in ('TEX_BRICK', 'TEX_WAVE', 'TEX_NOISE', 'TEX_VORONOI') for n in m.node_tree.nodes)
usados = {s.material for o in mallas for s in o.material_slots if s.material}
procedurales = [m for m in usados if es_procedural(m)]

scene.render.engine = 'CYCLES'
scene.cycles.samples = 4
scene.cycles.device = 'CPU'
scene.render.bake.margin = 0

# plano de horneado: UV "UVMap" en metros (lo que usa el material) y UV "Hornear" 0..1 (la imagen)
me = bpy.data.meshes.new("plano_horneado")
me.from_pydata([(0, 0, 0), (TILE, 0, 0), (TILE, TILE, 0), (0, TILE, 0)], [], [(0, 1, 2, 3)])
uv_m = me.uv_layers.new(name="UVMap"); uv_b = me.uv_layers.new(name="Hornear")
for li, (x, y) in enumerate([(0, 0), (TILE, 0), (TILE, TILE), (0, TILE)]):
    uv_m.data[li].uv = (x, y); uv_b.data[li].uv = (x / TILE, y / TILE)
uv_m.active_render = True; me.uv_layers.active = uv_b
plano = bpy.data.objects.new("plano_horneado", me); scene.collection.objects.link(plano)

nuevos = {}
for m in procedurales:
    me.materials.clear(); me.materials.append(m)
    img = bpy.data.images.new("T_" + m.name, RES, RES, alpha=False)
    nt = m.node_tree
    nodo = nt.nodes.new("ShaderNodeTexImage"); nodo.image = img
    nt.nodes.active = nodo
    bpy.ops.object.select_all(action='DESELECT'); plano.select_set(True)
    bpy.context.view_layer.objects.active = plano
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_clear=True)
    img.filepath_raw = os.path.join(TEX, f"{m.name}.png"); img.file_format = 'PNG'; img.save()
    nt.nodes.remove(nodo)
    # material simple para Unity
    b = nt.nodes["Principled BSDF"]
    nm = bpy.data.materials.new("U_" + m.name); nm.use_nodes = True
    nb = nm.node_tree.nodes["Principled BSDF"]
    ti = nm.node_tree.nodes.new("ShaderNodeTexImage"); ti.image = img
    nm.node_tree.links.new(ti.outputs["Color"], nb.inputs["Base Color"])
    nb.inputs["Roughness"].default_value = b.inputs["Roughness"].default_value
    nb.inputs["Metallic"].default_value = b.inputs["Metallic"].default_value
    nuevos[m] = nm
    print("HORNEADO", m.name)
bpy.data.objects.remove(plano)

# --- cambiar materiales y pasar las UV de metros a "1 textura = 3 m"
for o in mallas:
    for s in o.material_slots:
        if s.material in nuevos: s.material = nuevos[s.material]
    if o.data.uv_layers and o.data.users == 1:
        for d in o.data.uv_layers[0].data: d.uv = (d.uv[0] / TILE, d.uv[1] / TILE)

# --- nombres claros para Unity (y para "Generate Colliders")
O_BUNKER.name = "Bunker_Paredes_Suelos"; O_LUCES0.name = "Bunker_PanelesLuz"; O_TECHO0.name = "Bunker_Techo"
O_LAB.name = "Laberinto_Paredes_Suelos"; O_DECO.name = "Laberinto_Decoracion"; O_LUCES1.name = "Laberinto_PanelesLuz"
O_TECHO1.name = "Laberinto_Techo"

# --- puntos de aparicion (Unity los busca por nombre)
puntos = []
for nombre, pos in (("Spawn_Jugador", (*centro(7, 7), 0.05)),                 # START del laberinto, bajo la escotilla
                    ("Spawn_Monstruo", (*centro(COL_A, FILA_CHASE), 0.05))):  # pasillo de las cloacas
    e = bpy.data.objects.new(nombre, None); e.location = pos; C_LAB.objects.link(e); puntos.append(e)

scene.render.engine = 'BLENDER_EEVEE'
bpy.ops.object.select_all(action='DESELECT')
for o in mallas + puntos: o.select_set(True)
bpy.context.view_layer.objects.active = mallas[0]
bpy.ops.export_scene.fbx(filepath=os.path.join(U, "Mapa_Bunker.fbx"), use_selection=True,
                         object_types={'MESH', 'EMPTY'}, apply_scale_options='FBX_SCALE_ALL', apply_unit_scale=True,
                         bake_space_transform=True, mesh_smooth_type='FACE', path_mode='COPY', embed_textures=True)
bpy.ops.export_scene.gltf(filepath=os.path.join(U, "Mapa_Bunker.glb"), use_selection=True, export_lights=False)
# luces aparte (por si quieres usarlas; en Unity conviene hornear la iluminacion)
bpy.ops.object.select_all(action='DESELECT')
for o in C_LUCES.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(U, "Mapa_Luces.fbx"), use_selection=True, object_types={'LIGHT'},
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(U, "mapa_unity.blend"))
print("LISTO unity mapa", len(procedurales), "texturas,", len(mallas), "mallas")
