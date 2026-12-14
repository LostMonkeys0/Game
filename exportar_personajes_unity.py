# Prepara los gorilas para Unity: animaciones con nombre (horneadas a huesos), malla limpia, FBX.
# Uso:
#   blender --background gorila_monstruo.blend --python exportar_personajes_unity.py -- <carpeta> monstruo
#   blender --background gorila_jugador.blend  --python exportar_personajes_unity.py -- <carpeta> jugador
# Salida: Unity/Monstruo.fbx (+ Unity/Monstruo.blend) o Unity/Jugador.fbx (+ .blend) y Unity/previa_<tipo>.png
import bpy, sys, os, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["."]
OUT = os.path.abspath(argv[0]); TIPO = argv[1] if len(argv) > 1 else "monstruo"
U = os.path.join(OUT, "Unity"); os.makedirs(U, exist_ok=True)
MONSTRUO = TIPO == "monstruo"
NOMBRE = "Monstruo" if MONSTRUO else "Jugador"
ESCALA = 0.55 if MONSTRUO else 0.5          # el mismo tamano que en el mapa (monstruo ~2.2 m, jugador ~1.7 m)
scene = bpy.context.scene
scene.render.fps = 30

# ------------------------------------------------------------------ limpiar la escena
for o in list(bpy.data.objects):
    if o.type in ('CAMERA', 'LIGHT') or o.name in ("Objetivo", "Referencia", "Suelo"):
        bpy.data.objects.remove(o)
ARM = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
ARM.name = NOMBRE; ARM.data.name = NOMBRE + "_Esqueleto"
ARM.animation_data_clear()
for o in bpy.data.objects:
    for c in list(o.constraints): o.constraints.remove(c)

# piezas emparentadas a un hueso (boca, dientes, ojos, venas) -> mallas con peso al hueso (Unity las mueve con el esqueleto)
bpy.context.view_layer.update()
sueltas = []
for o in [o for o in bpy.data.objects if o.type == 'MESH' and o.parent == ARM and o.parent_type == 'BONE']:
    hueso = o.parent_bone; mw = o.matrix_world.copy()
    o.parent = None; o.matrix_world = mw
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if o.data.shape_keys: bpy.ops.object.shape_key_remove(all=True, apply_mix=True)   # boca fija abierta
    vg = o.vertex_groups.new(name=hueso); vg.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
    sueltas.append(o)
# unir todo lo que no tiene shape keys en una sola malla de detalles
sin_sk = [o for o in sueltas if not o.data.shape_keys]
con_sk = [o for o in sueltas if o.data.shape_keys]
if sin_sk:
    bpy.ops.object.select_all(action='DESELECT')
    for o in sin_sk: o.select_set(True)
    bpy.context.view_layer.objects.active = sin_sk[0]
    bpy.ops.object.join(); sin_sk[0].name = NOMBRE + "_Detalles"
    con_sk.append(sin_sk[0])
for o in con_sk:
    o.parent = ARM; o.matrix_parent_inverse = ARM.matrix_world.inverted()
    m = o.modifiers.new("Esqueleto", 'ARMATURE'); m.object = ARM
CUERPO = next(o for o in bpy.data.objects if o.type == 'MESH' and o.name == "Gorila")
CUERPO.name = NOMBRE + "_Cuerpo"

# punto de camara para la primera persona del jugador / punto de mordida del monstruo
cab = ARM.data.bones["Cabeza"]
ojos = bpy.data.objects.new("PuntoCamara" if not MONSTRUO else "PuntoBoca", None); scene.collection.objects.link(ojos)
ojos.parent = ARM; ojos.parent_type = 'BONE'; ojos.parent_bone = "Cabeza"
bpy.context.view_layer.update()
ojos.matrix_world = Matrix.Translation(ARM.matrix_world @ Vector((0, -0.55, cab.head_local.z + 0.25 if not MONSTRUO else cab.head_local.z - 0.35)))
ojos.empty_display_size = 0.2

# ------------------------------------------------------------------ rig auxiliar (IK) para animar
pb = ARM.pose.bones
for b in pb: b.rotation_mode = 'QUATERNION'; b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
CON_PIERNAS = "Espinilla.L" in pb
ik = {}
for h in (("Espinilla.L", "Espinilla.R") if CON_PIERNAS else ()) + ("Antebrazo.L", "Antebrazo.R"):
    e = bpy.data.objects.new("IK_" + h, None); scene.collection.objects.link(e); e.parent = ARM
    c = pb[h].constraints.new('IK'); c.target = e; c.chain_count = 2
    ik[h] = (e, ARM.data.bones[h].tail_local.copy())
# los pies quedan paralelos al suelo (como en reposo) aunque la pierna se incline: asi la punta no se mete en el suelo
planos = []; nivel_manos = []
for h in (("Pie.L", "Pie.R", "Mano.L", "Mano.R") if CON_PIERNAS and "Pie.L" in pb else ()):
    e = bpy.data.objects.new("Plano_" + h, None); scene.collection.objects.link(e); e.parent = ARM
    e.rotation_mode = 'QUATERNION'; e.rotation_quaternion = ARM.data.bones[h].matrix_local.to_quaternion()
    c = pb[h].constraints.new('COPY_ROTATION'); c.target = e
    c.target_space = 'WORLD'; c.owner_space = 'WORLD'; c.mix_mode = 'REPLACE'
    planos.append(e)
    if h.startswith("Mano"): nivel_manos.append(c)     # las manos solo se nivelan apoyadas (caminar/correr)
def q_rest(nombre):
    return ARM.data.bones[nombre].matrix_local.to_quaternion()
def girar(nombre, rx=0.0, ry=0.0, rz=0.0, f=1):
    """gira el hueso en ejes del esqueleto (X: inclinar adelante +, Z: mirar a los lados), grados"""
    r = Matrix.Rotation(math.radians(rz), 3, 'Z') @ Matrix.Rotation(math.radians(ry), 3, 'Y') @ Matrix.Rotation(math.radians(rx), 3, 'X')
    qr = q_rest(nombre)
    q = qr.inverted() @ r.to_quaternion() @ qr
    pb[nombre].rotation_quaternion = q; pb[nombre].keyframe_insert("rotation_quaternion", frame=f)
def subir(z, f, y=0.0):
    qr = q_rest("Raiz")
    pb["Raiz"].location = qr.inverted() @ Vector((0, y, z)); pb["Raiz"].keyframe_insert("location", frame=f)
def poner(h, pos, f):
    e, _ = ik[h]; e.location = pos; e.keyframe_insert("location", frame=f)
def suave(u): u = min(1.0, max(0.0, u)); return u * u * (3 - 2 * u)

# ------------------------------------------------------------------ animaciones (en el sitio, mirando a -Y)
ANIMS = {}
def nueva(nombre, n, ciclo=True):
    ANIMS[nombre] = (n, ciclo)

# alturas para que nada atraviese el suelo (los dedos cuelgan ~0.79 por debajo de la muneca)
MUNECA_SUELO = 0.75      # muneca de una mano apoyada: los nudillos tocan el suelo
SUELO_PIE = 0.0          # con el pie paralelo al suelo, la planta ya apoya a la altura del tobillo de reposo
SUBE_MANO = 0.25         # manos colgando (idle, rugir): que los dedos no se metan en el suelo

def paso(v, base, ap, zan, levanta):
    """apoyo (se arrastra hacia atras, +Y, a velocidad constante) y vuelo (se levanta y vuelve adelante)"""
    if v < ap: rel, al = zan / 2 - zan * v / ap, 0.0
    else:
        w = (v - ap) / (1 - ap); rel, al = -zan / 2 + zan * suave(w), math.sin(math.pi * w) ** 0.7
    return base + Vector((0, -rel, levanta * al))

def anim_monstruo(nombre, n, fr):
    t = fr - 1; u = t / n; s2 = math.sin(2 * math.pi * u)
    rpL = ik["Antebrazo.L"][1]; rpR = ik["Antebrazo.R"][1]
    pie = {k: ik[k][1] for k in ("Espinilla.L", "Espinilla.R")}
    pitch = roll = yaw = 0.0; pecho = (0, 0, 0); cabeza = (0, 0, 0); bob = 0.0
    manos = {"L": rpL + Vector((0, 0, SUBE_MANO)), "R": rpR + Vector((0, 0, SUBE_MANO))}
    pies = {k: v + Vector((0, 0, SUELO_PIE * 0.7)) for k, v in pie.items()}
    if nombre == "Idle":                         # respira, mira alrededor, brazos colgando
        bob = 0.03 * s2; pecho = (-3 * s2, 0, 0); cabeza = (2 * s2, 0, 10 * math.sin(2 * math.pi * u + 1))
        pitch = 6
        manos["L"] = rpL + Vector((0.05, -0.35, SUBE_MANO + 0.05 * s2)); manos["R"] = rpR + Vector((-0.05, -0.35, SUBE_MANO - 0.05 * s2))
    elif nombre in ("Caminar", "Correr"):
        # a cuatro patas: mano I, pie I, mano D, pie D (un apoyo cada cuarto de ciclo, como los pasos en Unity).
        # manos y pies apoyados se arrastran a la misma velocidad: sin patinar.
        corre = nombre == "Correr"
        AP, ZAN, ALTO, ALTO_M = (0.38, 2.1, 0.5, 0.65) if corre else (0.6, 2.0, 0.32, 0.4)
        for k, fase in (("Espinilla.L", 0.75), ("Espinilla.R", 0.25)):
            pies[k] = paso((u + fase) % 1.0, pie[k] + Vector((0, 0, SUELO_PIE)), AP, ZAN, ALTO)
        for lado, fase in (("L", 0.0), ("R", 0.5)):
            rp = rpL if lado == "L" else rpR
            base = Vector((rp.x * 1.15, rp.y - (1.05 if corre else 0.95), MUNECA_SUELO))
            manos[lado] = paso((u + fase) % 1.0, base, AP, ZAN, ALTO_M)
        if corre:
            bob = -0.22 + 0.16 * abs(math.sin(2 * math.pi * u)); pitch = 24 + 3 * math.sin(4 * math.pi * u)
            roll = 3.5 * s2; yaw = 4 * s2; cabeza = (-16, 0, 0)
        else:
            bob = -0.18 + 0.05 * abs(math.sin(2 * math.pi * u)); pitch = 22; roll = 3 * s2; yaw = 5 * s2
            cabeza = (-14, 0, 0)
    elif nombre == "Agarrar":                    # abre los brazos y los cierra al frente
        k1 = suave(t / (n * 0.45)); k2 = suave((t - n * 0.45) / (n * 0.25))
        pitch = 4 + 18 * k2
        for lado, s in (("L", 1), ("R", -1)):
            abierto = Vector((1.7 * s, -0.7, 2.4)); cerrado = Vector((0.35 * s, -1.6, 2.0))
            rp = (rpL if s > 0 else rpR) + Vector((0, 0, SUBE_MANO))
            manos[lado] = rp.lerp(abierto, k1).lerp(cerrado, k2)
        cabeza = (-6 * k2, 0, 0)
    elif nombre == "Morder":                     # sujeta y lanza la mordida
        k = math.sin(math.pi * min(1.0, t / (n * 0.6))) ** 2
        pitch = 8 + 28 * k; bob = -0.1 * k; pecho = (6 * k, 0, 0); cabeza = (12 * k, 0, 0)
        for lado, s in (("L", 1), ("R", -1)):
            manos[lado] = Vector((0.4 * s, -1.5 - 0.3 * k, 2.0 - 0.3 * k))
    elif nombre == "Lanzar":                     # tira al jugador hacia un lado
        k1 = suave(t / (n * 0.35)); k2 = suave((t - n * 0.35) / (n * 0.3))
        yaw = 25 * k1 - 60 * k2; pitch = 10 + 8 * k1 - 10 * k2
        manos["L"] = Vector((0.4, -1.5, 2.0)).lerp(Vector((0.9, -1.0, 2.6)), k1).lerp(Vector((-1.4, -0.9, 2.9)), k2)
        manos["R"] = Vector((-0.4, -1.5, 2.0)).lerp(Vector((-0.6, -1.0, 2.6)), k1).lerp(Vector((-1.7, 0.2, 3.2)), k2)
    elif nombre == "Rugir":                      # brazos abajo, pecho afuera, cabeza arriba
        k = suave(t / (n * 0.25)) * (1 - suave((t - n * 0.8) / (n * 0.2)))
        tiembla = 2.5 * math.sin(t * 2.1) * k
        pitch = -6 * k; pecho = (-10 * k, 0, tiembla); cabeza = (-18 * k, tiembla, 0); roll = tiembla * 0.5
        for lado, s in (("L", 1), ("R", -1)):
            rp = rpL if s > 0 else rpR
            manos[lado] = rp + Vector((0.45 * s * k, 0.1 * k, SUBE_MANO))
    subir(bob, fr)
    for c in nivel_manos:
        c.influence = 1.0 if nombre in ("Caminar", "Correr") else 0.0
        c.keyframe_insert("influence", frame=fr)
    girar("Raiz", pitch, roll, yaw, fr); girar("Pecho", *pecho, f=fr); girar("Cabeza", *cabeza, f=fr)
    poner("Antebrazo.L", manos["L"], fr); poner("Antebrazo.R", manos["R"], fr)
    for k in pies: poner(k, pies[k], fr)

def anim_jugador(nombre, n, fr):
    t = fr - 1; u = t / n; s2 = math.sin(2 * math.pi * u)
    rpL = ik["Antebrazo.L"][1]; rpR = ik["Antebrazo.R"][1]
    pitch = roll = yaw = 0.0; bob = 0.08; cabeza = (0, 0, 0)
    manos = {"L": rpL.copy(), "R": rpR.copy()}
    if nombre == "Idle":
        bob = 0.08 + 0.03 * s2; cabeza = (2 * s2, 0, 8 * math.sin(2 * math.pi * u + 1))
        manos["L"] = rpL + Vector((0.1, -0.3, 0)); manos["R"] = rpR + Vector((-0.1, -0.3, 0))
    elif nombre == "Correr":                       # corre con los brazos
        AP, Z = 0.5, 1.3
        bob = 0.08 + 0.16 * abs(s2); pitch = 5; roll = 5 * s2
        for lado, fase in (("L", 0.0), ("R", 0.5)):
            v = (u + fase) % 1.0; rp = rpL if lado == "L" else rpR
            if v < AP: rel, al = Z / 2 - Z * v / AP, 0.0
            else:
                w = (v - AP) / (1 - AP); rel, al = -Z / 2 + Z * suave(w), math.sin(math.pi * w)
            manos[lado] = Vector((rp.x * 0.85, rp.y - 1.0 - rel, rp.z + 0.9 * al))
    elif nombre == "Caer":                          # lo atrapan: cae de espaldas
        k = suave(t / (n * 0.6)); bob = 0.08 - 0.9 * k; pitch = 5 - 70 * k; roll = 10 * k
        for lado, s in (("L", 1), ("R", -1)):
            rp = rpL if s > 0 else rpR
            manos[lado] = rp.lerp(Vector((rp.x * 1.3, -0.6, 3.6)), k)
    subir(bob, fr)
    girar("Raiz", pitch, roll, yaw, fr); girar("Cabeza", *cabeza, f=fr)
    poner("Antebrazo.L", manos["L"], fr); poner("Antebrazo.R", manos["R"], fr)

if MONSTRUO:
    lista = [("Idle", 60, True), ("Caminar", 28, True), ("Correr", 19, True), ("Agarrar", 30, False),
             ("Morder", 24, False), ("Lanzar", 30, False), ("Rugir", 60, False)]
    animar = anim_monstruo
else:
    lista = [("Idle", 60, True), ("Correr", 24, True), ("Caer", 24, False)]
    animar = anim_jugador

bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active = ARM; ARM.select_set(True)
hechas = []
for nombre, n, ciclo in lista:
    # claves de entrada (IK + huesos del cuerpo)
    ARM.animation_data_create(); ARM.animation_data.action = None
    for e, _ in ik.values(): e.animation_data_clear()
    for b in pb: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
    ultimo = n + 1 if ciclo else n           # en los ciclos, el ultimo fotograma = el primero (bucle perfecto)
    for fr in range(1, ultimo + 1):
        animar_fr = ((fr - 1) % n) + 1 if ciclo else fr
        animar(nombre, n, animar_fr)
        # las claves se insertaron en animar_fr; si es el cierre del ciclo, copiarlas a fr
        if animar_fr != fr:
            for b in pb:
                b.keyframe_insert("rotation_quaternion", frame=fr); b.keyframe_insert("location", frame=fr)
            for e, _ in ik.values(): e.keyframe_insert("location", frame=fr)
    entrada = ARM.animation_data.action
    # hornear a los huesos (FK puro, lo que Unity lee)
    bpy.ops.object.mode_set(mode='POSE')
    for b in pb:
        try: b.select = True
        except AttributeError: b.bone.select = True
    bpy.ops.nla.bake(frame_start=1, frame_end=ultimo, only_selected=True, visual_keying=True,
                     clear_constraints=False, use_current_action=False, bake_types={'POSE'})
    bpy.ops.object.mode_set(mode='OBJECT')
    act = ARM.animation_data.action; act.name = nombre; act.use_fake_user = True
    if entrada and entrada != act: bpy.data.actions.remove(entrada)
    for e, _ in ik.values():
        if e.animation_data and e.animation_data.action: bpy.data.actions.remove(e.animation_data.action)
    hechas.append((nombre, act, ultimo))
    print("ANIM", nombre, ultimo, "fotogramas")

# quitar el rig auxiliar
for b in pb:
    for c in list(b.constraints): b.constraints.remove(c)
for e, _ in ik.values(): bpy.data.objects.remove(e)
for e in planos: bpy.data.objects.remove(e)

# guardar las animaciones en pistas NLA (asi el FBX trae cada una como un clip con su nombre)
ARM.animation_data.action = None
for nombre, act, ultimo in hechas:
    tr = ARM.animation_data.nla_tracks.new(); tr.name = nombre
    st = tr.strips.new(nombre, 1, act); st.name = nombre
for b in pb: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)

# ------------------------------------------------------------------ previa: una hoja con poses de cada animacion
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.light = 'STUDIO'; scene.display.shading.color_type = 'SINGLE'; scene.display.shading.single_color = (0.55, 0.5, 0.45)
scene.render.resolution_x, scene.render.resolution_y = 480, 480
cam = bpy.data.objects.new("CamPrevia", bpy.data.cameras.new("CamPrevia")); scene.collection.objects.link(cam)
cam.location = (-7.5, -7.5, 3.4); cam.data.lens = 85
d = Vector((0, 0, 2.0)) - cam.location; cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam
previas = []
for nombre, act, ultimo in hechas:
    ARM.animation_data.action = act
    for i, fr in enumerate((1, max(1, ultimo // 3), max(1, 2 * ultimo // 3))):
        scene.frame_set(fr)
        p = os.path.join(U, f"_p_{NOMBRE}_{nombre}_{i}.png"); scene.render.filepath = p
        bpy.ops.render.render(write_still=True); previas.append((nombre, p))
ARM.animation_data.action = None
bpy.data.objects.remove(cam)
# montar la hoja
import numpy as np
cols = 3; filas = len(hechas)
hoja = np.ones((filas * 480, cols * 480, 4), dtype=np.float32)
for k, (nombre, p) in enumerate(previas):
    im = bpy.data.images.load(p); a = np.array(im.pixels[:], dtype=np.float32).reshape(480, 480, 4)
    r, c = k // cols, k % cols
    hoja[(filas - 1 - r) * 480:(filas - r) * 480, c * 480:(c + 1) * 480] = a
    bpy.data.images.remove(im); os.remove(p)
img = bpy.data.images.new("hoja", cols * 480, filas * 480, alpha=True); img.pixels = hoja.ravel()
img.filepath_raw = os.path.join(U, f"previa_{NOMBRE}.png"); img.file_format = 'PNG'; img.save()

# ------------------------------------------------------------------ exportar
scene.frame_set(1)
for tr in list(ARM.animation_data.nla_tracks): ARM.animation_data.nla_tracks.remove(tr)
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.objects:
    if o.type in ('ARMATURE', 'MESH', 'EMPTY'): o.select_set(True)
bpy.context.view_layer.objects.active = ARM
bpy.ops.export_scene.fbx(filepath=os.path.join(U, NOMBRE + ".fbx"), use_selection=True,
                         object_types={'ARMATURE', 'MESH', 'EMPTY'}, global_scale=ESCALA,
                         apply_scale_options='FBX_SCALE_ALL', use_mesh_modifiers=True,
                         mesh_smooth_type='FACE', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                         path_mode='COPY', embed_textures=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(U, NOMBRE + ".blend"))
print("LISTO", NOMBRE, [h[0] for h in hechas])

# ------------------------------------------------------------------ manos para VR (solo el jugador)
# Mano_L y Mano_R: antebrazo + mano + dedos, sin esqueleto, con el origen en la muneca.
# En Unity se ponen como hijas de los mandos (LeftHand / RightHand Controller).
if not MONSTRUO:
    import bmesh
    manos = []
    for lado in ("L", "R"):
        o = CUERPO.copy(); o.data = CUERPO.data.copy(); o.name = f"Mano_{lado}"; o.data.name = f"Mano_{lado}"
        scene.collection.objects.link(o); o.parent = None; o.matrix_world = ARM.matrix_world.copy()
        for m in [m for m in o.modifiers if m.type == 'ARMATURE']: o.modifiers.remove(m)
        nv = {g.index: g.name for g in o.vertex_groups}
        bm = bmesh.new(); bm.from_mesh(o.data); dl = bm.verts.layers.deform.verify()
        fuera = []
        for v in bm.verts:
            w = v[dl]; n = nv.get(max(w.items(), key=lambda kv: kv[1])[0], "") if w else ""
            if not (n.startswith(("Antebrazo", "Mano", "Dedo")) and n.endswith("." + lado)): fuera.append(v)
        bmesh.ops.delete(bm, geom=fuera, context='VERTS'); bm.to_mesh(o.data); bm.free()
        o.vertex_groups.clear()
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        muneca = ARM.matrix_world @ ARM.data.bones[f"Mano.{lado}"].head_local
        bpy.context.scene.cursor.location = muneca
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        o.location = (0.6 if lado == "L" else -0.6, 0, 0)
        manos.append(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in manos: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(U, "Manos_VR.fbx"), use_selection=True, object_types={'MESH'},
                             global_scale=ESCALA, apply_scale_options='FBX_SCALE_ALL', use_mesh_modifiers=True,
                             mesh_smooth_type='FACE', bake_anim=False, path_mode='COPY', embed_textures=True)
    print("LISTO Manos_VR", [len(o.data.vertices) for o in manos])
