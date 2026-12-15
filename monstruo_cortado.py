# Monstruo partido a la mitad (corte de lado, por el centro del cuerpo) animado.
# blender -b Unity/Monstruo.blend --python monstruo_cortado.py -- <caminar|correr|agarrar> <salida.mp4> <Jugador.blend> [cuadro_prueba]
import bpy, sys, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
MODO, SALIDA, JUGADOR = argv[0], argv[1], argv[2]
PRUEBA = int(argv[3]) if len(argv) > 3 else 0
sc = bpy.context.scene
FPS = 30
arm = bpy.data.objects["Monstruo"]

# ---------------------------------------------------------------- corte (en el material: rápido)
# la mitad cercana (x > 0) se vuelve invisible; por dentro se ven las caras de atrás del cuerpo, pintadas
# de rojo carne, así el corte parece macizo
ROJO = (0.22, 0.012, 0.018)
def cortar(m, rellenar):
    if m is None or getattr(m, "_cortado", False): return
    m.use_nodes = True; nt = m.node_tree
    out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output), None) or next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    if not out.inputs["Surface"].links: return
    orig = out.inputs["Surface"].links[0].from_socket
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Position"], sep.inputs[0])
    mayor = nt.nodes.new("ShaderNodeMath"); mayor.operation = 'GREATER_THAN'; mayor.inputs[1].default_value = 0.0
    nt.links.new(sep.outputs["X"], mayor.inputs[0])
    sh = orig
    if rellenar:
        em = nt.nodes.new("ShaderNodeBsdfPrincipled")
        em.inputs["Base Color"].default_value = (*ROJO, 1); em.inputs["Roughness"].default_value = 0.35
        em.inputs["Emission Color"].default_value = (*ROJO, 1); em.inputs["Emission Strength"].default_value = 0.6
        mx = nt.nodes.new("ShaderNodeMixShader")
        nt.links.new(geo.outputs["Backfacing"], mx.inputs[0]); nt.links.new(orig, mx.inputs[1]); nt.links.new(em.outputs[0], mx.inputs[2])
        sh = mx.outputs[0]
        m.use_backface_culling = False
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mx2 = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(mayor.outputs[0], mx2.inputs[0]); nt.links.new(sh, mx2.inputs[1]); nt.links.new(tr.outputs[0], mx2.inputs[2])
    nt.links.new(mx2.outputs[0], out.inputs["Surface"])
    if hasattr(m, "surface_render_method"): m.surface_render_method = 'DITHERED'
    else: m.blend_method = 'CLIP'
    if hasattr(m, "use_transparency_overlap"): pass

hechos = set()
for o in list(arm.children):
    if o.type != 'MESH': continue
    for s in o.material_slots:
        if s.material and s.material.name not in hechos:
            hechos.add(s.material.name)
            cortar(s.material, rellenar=s.material.name not in ("Contorno",))

# ---------------------------------------------------------------- animación
def tira(obj, accion, inicio, repetir=1, escala=1.0, pista="A"):
    ad = obj.animation_data or obj.animation_data_create()
    ad.action = None
    tr = ad.nla_tracks.get(pista) or ad.nla_tracks.new(); tr.name = pista
    act = bpy.data.actions[accion]
    s = tr.strips.new(accion, int(inicio), act)
    s.action_frame_start, s.action_frame_end = act.frame_range[0], act.frame_range[1]
    s.repeat = repetir; s.scale = escala
    return s

velocidad = 0.0
if MODO == "caminar":
    s = tira(arm, "Caminar", 1, repetir=7); fin = int(s.frame_end); velocidad = 3.57   # unidades de Blender/s (pie apoyado)
elif MODO == "correr":
    s = tira(arm, "Correr", 1, repetir=10); fin = int(s.frame_end); velocidad = 8.73
else:
    tira(arm, "Idle", 1, pista="Idle")
    s1 = bpy.data.objects["Monstruo"].animation_data.nla_tracks["Idle"].strips[0]
    s1.action_frame_end = 31
    s = tira(arm, "Agarrar", 31, pista="Agarrar")
    fin = int(s.frame_end) + 60

    # el jugador (gorila pequeño), traído de Jugador.blend
    with bpy.data.libraries.load(JUGADOR, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n in ("Jugador", "Jugador_Cuerpo")]
        dst.actions = [n for n in src.actions]
    for o in dst.objects: sc.collection.objects.link(o)
    jug = bpy.data.objects["Jugador"]
    jug.scale = (0.5, 0.5, 0.5); jug.rotation_euler = (0, 0, math.pi)   # mira al monstruo
    jad = jug.animation_data or jug.animation_data_create()
    jad.action = None
    # pose: Idle del jugador hasta que lo agarra y luego Caer (patalea) en bucle
    agarre = 31 + 17
    idle_j = bpy.data.actions.get("Idle.001") or bpy.data.actions["Idle"]
    caer_j = bpy.data.actions["Caer"]
    tr = jad.nla_tracks.new(); tr.name = "Pose"
    a = tr.strips.new("idle", 1, idle_j); a.action_frame_end = idle_j.frame_range[0] + agarre - 3
    b = tr.strips.new("caer", agarre - 1, caer_j)
    b.repeat = max(1.0, (fin - agarre + 2) / (caer_j.frame_range[1] - caer_j.frame_range[0]))
    # movimiento: de pie delante; cuando se cierran las manos lo sube hasta su pecho
    for f, z, y in ((1, 0.0, -1.95), (agarre - 2, 0.0, -1.95), (agarre + 5, 0.95, -1.62), (fin, 0.95, -1.62)):
        jug.location = (0, y, z); jug.keyframe_insert("location", frame=f)

# ---------------------------------------------------------------- suelo que se mueve (camina en el sitio)
bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0))
suelo = bpy.context.object; suelo.scale = (12, 400, 1)
ms = bpy.data.materials.new("Suelo"); ms.use_nodes = True; nt = ms.node_tree
chk = nt.nodes.new("ShaderNodeTexChecker"); chk.inputs["Scale"].default_value = 1.0
chk.inputs["Color1"].default_value = (0.025, 0.025, 0.03, 1); chk.inputs["Color2"].default_value = (0.05, 0.05, 0.055, 1)
tc = nt.nodes.new("ShaderNodeTexCoord")
nt.links.new(tc.outputs["Object"], chk.inputs["Vector"])
nt.links.new(chk.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.8
suelo.data.materials.append(ms)
# coordenadas de objeto escaladas: un cuadro de 1 m
mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (12, 400, 1)
nt.links.new(tc.outputs["Object"], mp.inputs["Vector"]); nt.links.new(mp.outputs["Vector"], chk.inputs["Vector"])
if velocidad:
    bpy.context.preferences.edit.keyframe_new_interpolation_type = 'LINEAR'
    suelo.location.y = 0; suelo.keyframe_insert("location", index=1, frame=1)
    suelo.location.y = velocidad * (fin - 1) / FPS; suelo.keyframe_insert("location", index=1, frame=fin)

# ---------------------------------------------------------------- luz, cámara, mundo
w = bpy.data.worlds.new("Fondo"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.02, 0.02, 0.025, 1)
w.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.0
def luz(nombre, tipo, pos, energia, color=(1, 1, 1), tam=3):
    l = bpy.data.lights.new(nombre, tipo); l.energy = energia; l.color = color
    if tipo == 'AREA': l.size = tam
    o = bpy.data.objects.new(nombre, l); sc.collection.objects.link(o); o.location = pos
    o.rotation_euler = (Vector((0, 0, 1.5)) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
luz("Principal", 'AREA', (7, 3, 6), 450, (1, 0.95, 0.9), 4)
luz("Relleno", 'AREA', (6, -6, 3), 220, (0.75, 0.85, 1), 4)
luz("Contra", 'AREA', (-4, 2, 6), 500, (1, 0.6, 0.5), 3)

cd = bpy.data.cameras.new("Cam"); cd.lens = 42 if MODO == "agarrar" else 55
cam = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(cam); sc.camera = cam
centro = Vector((0, -0.9 if MODO == "agarrar" else -1.0, 1.55))
cam.location = centro + Vector((10.5, 2.2 if MODO == "agarrar" else 1.2, 1.4))
cam.rotation_euler = (centro - cam.location).to_track_quat('-Z', 'Y').to_euler()

# ---------------------------------------------------------------- render
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items.keys() else 'BLENDER_EEVEE_NEXT'
if hasattr(sc, "eevee"):
    sc.eevee.taa_render_samples = 32
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 1280, 720, 100
sc.render.fps = FPS
sc.frame_start, sc.frame_end = 1, fin
sc.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
if PRUEBA:
    sc.render.image_settings.file_format = 'PNG'
    sc.frame_set(PRUEBA); sc.render.filepath = SALIDA
    bpy.ops.render.render(write_still=True)
    print("PRUEBA LISTA", SALIDA, "fin", fin)
else:
    if hasattr(sc.render.image_settings, 'media_type'): sc.render.image_settings.media_type = 'VIDEO'
    sc.render.image_settings.file_format = 'FFMPEG'
    ff = sc.render.ffmpeg; ff.format = 'MPEG4'; ff.codec = 'H264'; ff.constant_rate_factor = 'HIGH'; ff.audio_codec = 'NONE'
    sc.render.filepath = SALIDA
    bpy.ops.render.render(animation=True)
    print("VIDEO LISTO", SALIDA, fin, "cuadros")
