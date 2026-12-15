# blender -b --factory-startup --python armar_video.py -- <carpeta cuadros> <tomas.txt> <salida.mp4>
import bpy, sys, os
argv = sys.argv[sys.argv.index("--") + 1:]
CUADROS, TOMAS, SALIDA = argv
FPS = 30
archivos = sorted(f for f in os.listdir(CUADROS) if f.endswith(".jpg"))
n = len(archivos)
sc = bpy.context.scene
sc.render.fps = FPS
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 1280, 720, 100
sc.frame_start, sc.frame_end = 1, n
ed = sc.sequence_editor_create()
coleccion = ed.strips if hasattr(ed, "strips") else ed.sequences
img = coleccion.new_image("juego", os.path.join(CUADROS, archivos[0]), 1, 1)
for f in archivos[1:]: img.elements.append(f)
img.frame_final_duration = n

tomas = []
for linea in open(TOMAS, encoding="utf-8"):
    if "\t" in linea:
        c, t = linea.rstrip("\n").split("\t", 1); tomas.append((int(c), t))
for i, (c, t) in enumerate(tomas):
    ini = c + 1; fin = min(n, ini + FPS * 3)               # cada título se ve 3 s al empezar su toma
    if ini >= n: continue
    tx = coleccion.new_effect(name="t%d" % i, type='TEXT', channel=2, frame_start=ini, length=fin - ini)
    tx.text = t; tx.font_size = 46; tx.color = (1, 1, 1, 1)
    tx.use_shadow = True; tx.location = (0.04, 0.07); tx.anchor_x = 'LEFT'; tx.anchor_y = 'BOTTOM'
    tx.blend_type = 'ALPHA_OVER'

if hasattr(sc.render.image_settings, 'media_type'): sc.render.image_settings.media_type = 'VIDEO'
sc.render.image_settings.file_format = 'FFMPEG'
ff = sc.render.ffmpeg
ff.format = 'MPEG4'; ff.codec = 'H264'; ff.constant_rate_factor = 'HIGH'; ff.ffmpeg_preset = 'GOOD'
wav = os.path.join(os.path.dirname(TOMAS), 'audio.wav')
if os.path.exists(wav):
    snd = coleccion.new_sound('audio', wav, 3, 1)
    ff.audio_codec = 'AAC'; ff.audio_bitrate = 192; ff.audio_mixrate = 48000; ff.audio_channels = 'STEREO'
    print('AUDIO', wav, snd.frame_final_duration, 'cuadros')
else:
    ff.audio_codec = 'NONE'
sc.render.filepath = SALIDA
bpy.ops.render.render(animation=True)
print("VIDEO LISTO", SALIDA, n, "cuadros", [t for _, t in tomas])
