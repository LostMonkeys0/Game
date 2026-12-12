# Animacion de las 4 etiquetas de rango, sin personajes.
# Cada etiqueta entra con un "pop" (crece, se pasa un poco y se asienta), brilla y luego flota.
# Uso: blender --background --python animar_etiquetas.py -- <carpeta_salida> [prueba]
# Salidas: etiquetas.mp4 (fondo oscuro) y etiquetas_transparente.webm (fondo transparente)
import bpy, sys, os, math

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.getcwd()
PRUEBA = "prueba" in argv[1:]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

ETIQUETAS = [   # texto, color de la placa (lineal)
    ("OWNER",            (0.55, 0.30, 0.00)),
    ("MODERATOR",        (0.00, 0.10, 0.55)),
    ("CONTENT CREATOR",  (0.45, 0.00, 0.20)),
    ("JUNIOR MODERATOR", (0.04, 0.25, 0.08)),
]
FPS, FIN = 30, 150
scene.render.fps = FPS
scene.frame_start, scene.frame_end = 1, FIN

def mat(nombre, rgb, emision=0.0):
    m = bpy.data.materials.new(nombre); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Emission Color"].default_value = (*rgb, 1)
    b.inputs["Emission Strength"].default_value = emision
    b.inputs["Roughness"].default_value = 0.6
    return m

M_TEXTO = mat("Texto", (1, 1, 1), 1.4)
M_BORDE = mat("Borde", (0.01, 0.01, 0.01))

def caja(nombre, ancho, alto, prof, radio, material, padre, y=0.0):
    bpy.ops.mesh.primitive_cube_add()
    o = bpy.context.object; o.name = nombre
    o.scale = (ancho / 2, prof, alto / 2)
    bpy.ops.object.transform_apply(scale=True)
    bv = o.modifiers.new("Redondeo", 'BEVEL'); bv.width = radio; bv.segments = 8; bv.affect = 'EDGES'
    o.data.materials.append(material)
    o.parent = padre; o.location = (0, y, 0)
    return o

ALTO_FILA = 1.25
for i, (texto, color) in enumerate(ETIQUETAS):
    raiz = bpy.data.objects.new(f"Etiqueta_{texto}", None); scene.collection.objects.link(raiz)
    z0 = (len(ETIQUETAS) - 1) / 2 * ALTO_FILA - i * ALTO_FILA
    raiz.location = (0, 0, z0)

    cu = bpy.data.curves.new(f"Txt_{texto}", 'FONT')
    cu.body = texto; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'
    cu.size = 0.5; cu.extrude = 0.015
    t = bpy.data.objects.new(f"Texto_{texto}", cu); scene.collection.objects.link(t)
    t.data.materials.append(M_TEXTO)
    t.rotation_euler = (math.radians(90), 0, 0)
    t.parent = raiz; t.location = (0, -0.07, -0.02)
    bpy.context.view_layer.update()
    ancho, alto = t.dimensions.x + 0.8, 0.85

    m_placa = mat(f"Placa_{texto}", color, 0.6)
    caja(f"Borde_{texto}", ancho + 0.12, alto + 0.12, 0.04, 0.26, M_BORDE, raiz, 0.03)
    caja(f"Placa_{texto}", ancho, alto, 0.05, 0.22, m_placa, raiz)

    # --- animacion ---
    f0 = 8 + i * 14                      # entran una tras otra
    raiz.scale = (0, 0, 0); raiz.keyframe_insert("scale", frame=1)
    raiz.keyframe_insert("scale", frame=f0)
    for df, s in ((7, 1.18), (11, 0.94), (15, 1.0)):
        raiz.scale = (s, s, s); raiz.keyframe_insert("scale", frame=f0 + df)
    raiz.rotation_euler = (0, math.radians(-6), 0); raiz.keyframe_insert("rotation_euler", frame=f0)
    raiz.rotation_euler = (0, math.radians(3), 0); raiz.keyframe_insert("rotation_euler", frame=f0 + 8)
    raiz.rotation_euler = (0, 0, 0); raiz.keyframe_insert("rotation_euler", frame=f0 + 15)
    # destello: la placa se ilumina al llegar
    b = m_placa.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"]
    for df, e in ((0, 0.6), (7, 2.6), (18, 0.6)):
        b.default_value = e; b.keyframe_insert("default_value", frame=f0 + df)
    # flotar suave despues de entrar (desfasado por etiqueta)
    for k, fr in enumerate(range(f0 + 15, FIN + 1, 20)):
        raiz.location = (0, 0, z0 + (0.05 if k % 2 else -0.05) * (1 if i % 2 else -1))
        raiz.keyframe_insert("location", frame=fr)
    # un segundo brillo suave a mitad
    b.default_value = 0.6; b.keyframe_insert("default_value", frame=95 + i * 6)
    b.default_value = 1.6; b.keyframe_insert("default_value", frame=101 + i * 6)
    b.default_value = 0.6; b.keyframe_insert("default_value", frame=109 + i * 6)

# --- camara ortografica de frente, luz y fondo ---
cam_d = bpy.data.cameras.new("Camara"); cam_d.type = 'ORTHO'; cam_d.ortho_scale = 7.2
cam = bpy.data.objects.new("Camara", cam_d); scene.collection.objects.link(cam)
cam.location = (0, -10, 0); cam.rotation_euler = (math.radians(90), 0, 0)
scene.camera = cam
luz = bpy.data.lights.new("Luz", 'AREA'); luz.energy = 400; luz.size = 8
lo = bpy.data.objects.new("Luz", luz); scene.collection.objects.link(lo)
lo.location = (2, -6, 4); lo.rotation_euler = (math.radians(55), 0, math.radians(18))
w = bpy.data.worlds.new("Fondo"); scene.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.02, 0.025, 1)

scene.render.engine = 'BLENDER_EEVEE'
scene.eevee.taa_render_samples = 32
scene.view_settings.view_transform = 'Standard'
scene.render.resolution_x, scene.render.resolution_y = 1080, 1080

if PRUEBA:
    for fr in (16, 40, 100):
        scene.frame_set(fr)
        scene.render.filepath = os.path.join(OUT, f"prueba_etiquetas_{fr:03d}.png")
        bpy.ops.render.render(write_still=True)
    print("LISTO prueba"); raise SystemExit

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "etiquetas.blend"))

def video(nombre, transparente):
    r = scene.render
    r.film_transparent = transparente
    ims = r.image_settings
    if hasattr(ims, "media_type"):
        ims.media_type = 'VIDEO'
    ims.file_format = 'FFMPEG'
    if transparente:   # WebM VP9 con canal alfa (para ponerlo encima de otro video)
        r.ffmpeg.format = 'WEBM'; r.ffmpeg.codec = 'WEBM'; ims.color_mode = 'RGBA'
    else:
        r.ffmpeg.format = 'MPEG4'; r.ffmpeg.codec = 'H264'; ims.color_mode = 'RGB'
    r.ffmpeg.constant_rate_factor = 'HIGH'
    r.filepath = os.path.join(OUT, nombre)
    bpy.ops.render.render(animation=True)

video("etiquetas.mp4", False)
video("etiquetas_transparente.webm", True)
print("LISTO video")
