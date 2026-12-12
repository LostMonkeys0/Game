# Junta las 4 animaciones de etiquetas en un solo video 1920x1080 (cuadricula 2x2), todas a la vez.
# Uso: blender --background --python juntar_etiquetas.py -- <carpeta> [prueba]
import bpy, sys, os

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.getcwd()
PRUEBA = "prueba" in argv[1:]

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.fps = 30
sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
sc.render.resolution_percentage = 100
sc.view_settings.view_transform = 'Standard'      # que no lave los colores de los videos originales
ed = sc.sequence_editor_create()
tiras = ed.strips if hasattr(ed, "strips") else ed.sequences

# fondo oscuro igual al de los videos
fondo = tiras.new_effect(name="Fondo", type='COLOR', channel=1, frame_start=1, length=150) \
    if "length" in tiras.new_effect.__doc__ else tiras.new_effect(name="Fondo", type='COLOR', channel=1, frame_start=1, frame_end=151)
fondo.color = (0.02, 0.02, 0.025)

POS = [("owner", -480, 270), ("moderator", 480, 270), ("content_creator", -480, -270), ("junior_moderator", 480, -270)]
fin = 1
for i, (nombre, ox, oy) in enumerate(POS):
    s = tiras.new_movie(name=nombre, filepath=os.path.join(OUT, f"etiqueta_{nombre}.mp4"), channel=2 + i, frame_start=1)
    s.transform.scale_x = s.transform.scale_y = 0.75          # 1280x720 -> 960x540
    s.transform.offset_x, s.transform.offset_y = ox, oy
    if hasattr(s, "fit_method"): s.fit_method = 'ORIGINAL'
    fin = max(fin, s.frame_final_end)
sc.frame_start, sc.frame_end = 1, fin - 1
fondo.frame_final_end = fin

ims = sc.render.image_settings
if PRUEBA:
    sc.frame_set(110)
    sc.render.filepath = os.path.join(OUT, "prueba_4etiquetas.png")
    bpy.ops.render.render(write_still=True)
    print("LISTO prueba"); raise SystemExit
if hasattr(ims, "media_type"): ims.media_type = 'VIDEO'
ims.file_format = 'FFMPEG'
sc.render.ffmpeg.format = 'MPEG4'; sc.render.ffmpeg.codec = 'H264'
sc.render.ffmpeg.constant_rate_factor = 'HIGH'
sc.render.filepath = os.path.join(OUT, "etiquetas_4_juntas.mp4")
bpy.ops.render.render(animation=True)
print("LISTO video")
