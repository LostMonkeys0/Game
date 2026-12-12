# Una animacion por etiqueta, cada una con su propio estilo y muchos efectos:
#   comunes: rayos de luz girando detras, onda expansiva al llegar, explosion de confeti,
#            letras que entran una por una y saltan en ola, brillo que recorre la placa
#   OWNER            corona con gemas que cae y rebota, estrella que gira, lluvia de destellos dorados
#   MODERATOR        escudo que entra girando y lanza anillos de energia, barrido de escaneo
#   CONTENT CREATOR  boton "play" que rebota, punto REC parpadeando, corazones que suben
#   JUNIOR MODERATOR galon que se dibuja, flechas de "subir de nivel" que suben
# Uso: blender --background --python animar_etiquetas_especiales.py -- <carpeta> [prueba] [solo=<nombre>]
# Salidas: etiqueta_<nombre>.mp4 (fondo oscuro) y etiqueta_<nombre>_transparente.webm
import bpy, sys, os, math, random

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.getcwd()
PRUEBA = "prueba" in argv[1:]
SOLO = next((a.split("=", 1)[1] for a in argv[1:] if a.startswith("solo=")), None)
FPS, FIN = 30, 150


# ---------------- materiales ----------------
def mat(nombre, rgb, emision=0.0, rough=0.5, metal=0.0, alfa=False):
    m = bpy.data.materials.new(nombre); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Emission Color"].default_value = (*rgb, 1)
    b.inputs["Emission Strength"].default_value = emision
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if alfa:
        for attr, val in (("surface_render_method", 'BLENDED'), ("blend_method", 'BLEND')):
            if hasattr(m, attr):
                try: setattr(m, attr, val)
                except Exception: pass
    return m

def key_alfa(m, f, a):
    s = m.node_tree.nodes["Principled BSDF"].inputs["Alpha"]
    s.default_value = a; s.keyframe_insert("default_value", frame=f)

def key_emision(m, f, e):
    s = m.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"]
    s.default_value = e; s.keyframe_insert("default_value", frame=f)

def mat_placa(nombre, rgb, base=0.6):
    """Placa con un brillo diagonal que se puede pasar de lado a lado (nodo 'Brillo')."""
    m = mat(nombre, rgb, base, 0.45)
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    diag = nt.nodes.new("ShaderNodeMath"); diag.operation = 'MULTIPLY_ADD'
    diag.inputs[1].default_value = 0.35
    pos = nt.nodes.new("ShaderNodeValue"); pos.name = "Brillo"; pos.outputs[0].default_value = -1.0
    resta = nt.nodes.new("ShaderNodeMath"); resta.operation = 'SUBTRACT'
    absn = nt.nodes.new("ShaderNodeMath"); absn.operation = 'ABSOLUTE'
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = 0.0; mr.inputs["From Max"].default_value = 0.06
    mr.inputs["To Min"].default_value = 3.5; mr.inputs["To Max"].default_value = 0.0
    suma = nt.nodes.new("ShaderNodeMath"); suma.operation = 'ADD'
    suma.inputs[1].default_value = base
    L = nt.links.new
    L(tc.outputs["Generated"], sep.inputs[0])
    L(sep.outputs["Z"], diag.inputs[0]); L(sep.outputs["X"], diag.inputs[2])
    L(diag.outputs[0], resta.inputs[0]); L(pos.outputs[0], resta.inputs[1])
    L(resta.outputs[0], absn.inputs[0]); L(absn.outputs[0], mr.inputs["Value"])
    L(mr.outputs["Result"], suma.inputs[0]); L(suma.outputs[0], b.inputs["Emission Strength"])
    b.inputs["Emission Color"].default_value = tuple(min(1, c * 1.5) for c in rgb) + (1,)
    return m

def brillo(m, f, duracion=18):
    v = m.node_tree.nodes["Brillo"].outputs[0]
    v.default_value = -0.4; v.keyframe_insert("default_value", frame=f)
    v.default_value = 1.5; v.keyframe_insert("default_value", frame=f + duracion)


# ---------------- geometria ----------------
def link(o, padre=None):
    bpy.context.scene.collection.objects.link(o)
    if padre: o.parent = padre
    return o

def vacio(nombre, padre=None, loc=(0, 0, 0)):
    e = link(bpy.data.objects.new(nombre, None), padre); e.location = loc
    return e

def caja(nombre, ancho, alto, prof, radio, material, padre, loc=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add()
    o = bpy.context.object; o.name = nombre
    o.scale = (ancho / 2, prof, alto / 2)
    bpy.ops.object.transform_apply(scale=True)
    bv = o.modifiers.new("Redondeo", 'BEVEL'); bv.width = radio; bv.segments = 8; bv.affect = 'EDGES'
    o.data.materials.append(material)
    o.parent = padre; o.location = loc
    return o

def poligono(nombre, pts, prof, material, padre, loc=(0, 0, 0), bisel=0.02):
    """Figura plana (puntos x,z) extruida; la cara mira a la camara (-Y)."""
    n = len(pts)
    vs = [(x, -prof / 2, z) for x, z in pts] + [(x, prof / 2, z) for x, z in pts]
    caras = [tuple(range(n))[::-1], tuple(range(n, 2 * n))]
    caras += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    me = bpy.data.meshes.new(nombre); me.from_pydata(vs, [], caras); me.update()
    o = link(bpy.data.objects.new(nombre, me), padre); o.location = loc
    me.materials.append(material)
    if bisel:
        bv = o.modifiers.new("Bisel", 'BEVEL'); bv.width = bisel; bv.segments = 3
    return o

def pts_estrella(r, puntas=4, interior=0.28):
    pts = []
    for k in range(puntas * 2):
        a = math.pi / 2 + k * math.pi / puntas
        rr = r if k % 2 == 0 else r * interior
        pts.append((rr * math.cos(a), rr * math.sin(a)))
    return pts

def pts_corazon(r):
    return [(r * 16 * math.sin(t) ** 3 / 16,
             r * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) / 16)
            for t in [k * 2 * math.pi / 28 for k in range(28)]]

def pts_flecha(r):
    return [(0, r), (r * 0.8, 0), (r * 0.32, 0), (r * 0.32, -r), (-r * 0.32, -r), (-r * 0.32, 0), (-r * 0.8, 0)]

def anillo(nombre, material, padre, loc, radio=0.5, grosor=0.04):
    bpy.ops.mesh.primitive_torus_add(major_radius=radio, minor_radius=grosor,
                                     major_segments=48, minor_segments=8, rotation=(math.radians(90), 0, 0))
    o = bpy.context.object; o.name = nombre; o.data.materials.append(material)
    o.parent = padre; o.location = loc
    return o

def key(o, f, loc=None, rot=None, esc=None):
    if loc is not None: o.location = loc; o.keyframe_insert("location", frame=f)
    if rot is not None:
        o.rotation_euler = tuple(math.radians(a) for a in rot); o.keyframe_insert("rotation_euler", frame=f)
    if esc is not None:
        s = esc if isinstance(esc, tuple) else (esc, esc, esc)
        o.scale = s; o.keyframe_insert("scale", frame=f)


# ---------------- efectos comunes ----------------
def letras_animadas(cadena, tam, material, padre, x_centro, f_entra, olas=(70, 115)):
    """Cada letra es un objeto: entran una por una con rebote y luego saltan en ola."""
    def ancho(s):
        cu = bpy.data.curves.new("medir", 'FONT'); cu.body = s; cu.size = tam
        o = link(bpy.data.objects.new("medir", cu)); bpy.context.view_layer.update()
        w = o.dimensions.x; bpy.data.objects.remove(o); bpy.data.curves.remove(cu)
        return w
    total = ancho(cadena)
    letras = []
    for i, ch in enumerate(cadena):
        if ch == " ": continue
        derecha = ancho(cadena[:i + 1]); w = ancho(ch)
        x = x_centro - total / 2 + derecha - w / 2
        cu = bpy.data.curves.new(f"Letra_{i}", 'FONT')
        cu.body = ch; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.size = tam; cu.extrude = 0.015
        t = link(bpy.data.objects.new(f"Letra_{i}_{ch}", cu), padre)
        t.data.materials.append(material)
        t.rotation_euler = (math.radians(90), 0, 0)
        loc = (x, -0.07, -0.02)
        f = f_entra + len(letras) * 2
        key(t, 1, loc=loc, esc=0); key(t, f, esc=0)
        key(t, f + 4, esc=1.35, loc=(x, -0.07, 0.12)); key(t, f + 8, esc=0.9, loc=loc); key(t, f + 11, esc=1.0)
        for fo in olas:                  # ola de saltos
            g = fo + len(letras) * 2
            key(t, g, loc=loc); key(t, g + 4, loc=(x, -0.07, 0.16)); key(t, g + 8, loc=loc)
        letras.append(t)
    return total, letras

def rayos(color, padre, z=0.0, n=14, largo=4.5, f_on=10):
    """Abanico de rayos de luz que gira lento detras de la etiqueta."""
    m = mat("Rayos", color, 0.55, rough=1.0, alfa=True)
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0, 0, 0, 1)      # solo luz propia, que la lampara no los queme
    b.inputs["Specular IOR Level"].default_value = 0.0
    centro = vacio("Rayos", padre, (0, 0.6, z))
    for k in range(n):
        a = k * 2 * math.pi / n; d = math.pi / n * 0.45
        pts = [(0, 0), (largo * math.cos(a - d), largo * math.sin(a - d)), (largo * math.cos(a + d), largo * math.sin(a + d))]
        poligono(f"Rayo{k}", pts, 0.01, m, centro, bisel=0)
    key_alfa(m, 1, 0.0); key_alfa(m, f_on, 0.0); key_alfa(m, f_on + 8, 0.45); key_alfa(m, f_on + 22, 0.2)
    key_alfa(m, FIN - 20, 0.18); key_alfa(m, FIN, 0.14)
    key(centro, 1, rot=(0, 0, 0)); key(centro, FIN, rot=(0, 120, 0))
    key(centro, 1, esc=0.2); key(centro, f_on, esc=0.2); key(centro, f_on + 14, esc=1.0)
    for fc in centro.animation_data.action.fcurves if centro.animation_data.action and hasattr(centro.animation_data.action, "fcurves") else []:
        if fc.data_path == "rotation_euler":
            for p in fc.keyframe_points: p.interpolation = 'LINEAR'
    return centro

def onda(color, padre, f, loc=(0, 0.1, 0), escala_final=3.2):
    """Onda expansiva: un anillo que crece y se desvanece."""
    m = mat("Onda", color, 3.0, alfa=True)
    o = anillo("Onda", m, padre, loc, 0.5, 0.05)
    key(o, 1, esc=0); key(o, f, esc=0.3); key(o, f + 16, esc=escala_final)
    key_alfa(m, f, 1.0); key_alfa(m, f + 16, 0.0)
    return o

def confeti(colores, padre, f, n, rnd, fuerza=2.6, origen=(0, -0.3, 0)):
    """Explosion de confeti desde el centro, con gravedad y giro."""
    mats = [mat(f"Confeti{k}", c, 1.5) for k, c in enumerate(colores)]
    for k in range(n):
        forma = rnd.choice(("cuadro", "estrella"))
        tam = rnd.uniform(0.05, 0.1)
        pts = pts_estrella(tam * 1.4) if forma == "estrella" else [(-tam, -tam * 0.6), (tam, -tam * 0.6), (tam, tam * 0.6), (-tam, tam * 0.6)]
        o = poligono(f"Confeti{k}", pts, 0.01, mats[k % len(mats)], padre, origen, bisel=0)
        a = rnd.uniform(0, 2 * math.pi); v = rnd.uniform(0.5, 1.0) * fuerza
        dx, dz = math.cos(a) * v * 1.4, math.sin(a) * v
        x0, y0, z0 = origen
        key(o, 1, loc=origen, esc=0); key(o, f, loc=origen, esc=0, rot=(0, 0, 0))
        key(o, f + 8, loc=(x0 + dx * 0.7, y0, z0 + dz * 0.7 + 0.2), esc=1.0, rot=(rnd.uniform(-90, 90), rnd.uniform(0, 180), 0))
        key(o, f + 26, loc=(x0 + dx, y0, z0 + dz - 1.4), esc=0.8, rot=(rnd.uniform(-360, 360), rnd.uniform(180, 540), 0))
        key(o, f + 34, loc=(x0 + dx * 1.05, y0, z0 + dz - 2.2), esc=0)

def destellos(material, padre, ancho, alto, n, rnd, desde, hasta):
    for k in range(n):
        x = rnd.uniform(-ancho / 2 - 0.3, ancho / 2 + 0.3)
        z = rnd.choice((-1, 1)) * rnd.uniform(alto / 2 + 0.05, alto / 2 + 0.6)
        s = poligono(f"Destello{k}", pts_estrella(rnd.uniform(0.09, 0.18)), 0.02, material, padre, (x, -0.2, z), bisel=0)
        f = rnd.randint(desde, hasta)
        key(s, 1, esc=0); key(s, f, esc=0, rot=(0, 0, 0))
        key(s, f + 6, esc=1.0, rot=(0, 45, 0)); key(s, f + 13, esc=0, rot=(0, 90, 0))

def suben(pts_fn, materiales, padre, ancho, n, rnd, desde, hasta, tam=(0.12, 0.2), altura=2.4):
    """Figuras que suben flotando y se desvanecen (corazones, flechas...)."""
    for k in range(n):
        m = materiales[k % len(materiales)]
        x = rnd.uniform(-ancho / 2, ancho / 2)
        o = poligono(f"Sube{k}", pts_fn(rnd.uniform(*tam)), 0.03, m, padre, (x, -0.25, 0), bisel=0.01)
        f = rnd.randint(desde, hasta); s = rnd.uniform(-0.3, 0.3)
        key(o, 1, esc=0, loc=(x, -0.25, 0.2)); key(o, f, esc=0, loc=(x, -0.25, 0.2), rot=(0, 0, 0))
        key(o, f + 6, esc=1.1, loc=(x + s * 0.3, -0.25, 0.6))
        key(o, f + 20, esc=1.0, loc=(x - s * 0.3, -0.25, 0.6 + altura * 0.6), rot=(0, rnd.uniform(-20, 20), 0))
        key(o, f + 30, esc=0, loc=(x + s, -0.25, 0.6 + altura))

def flotar(o, desde, amp=0.05, paso=20):
    for k, f in enumerate(range(desde, FIN + 1, paso)):
        key(o, f, loc=(o.location.x, 0, amp if k % 2 else -amp))


# ---------------- escena comun ----------------
def escena_nueva():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.fps = FPS; sc.frame_start, sc.frame_end = 1, FIN
    cam_d = bpy.data.cameras.new("Camara"); cam_d.type = 'ORTHO'; cam_d.ortho_scale = 7.0
    cam = link(bpy.data.objects.new("Camara", cam_d))
    cam.location = (0, -10, 0.3); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.camera = cam
    luz = bpy.data.lights.new("Luz", 'AREA'); luz.energy = 450; luz.size = 8
    lo = link(bpy.data.objects.new("Luz", luz))
    lo.location = (2, -6, 4); lo.rotation_euler = (math.radians(55), 0, math.radians(18))
    w = bpy.data.worlds.new("Fondo"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.02, 0.025, 1)
    sc.render.engine = 'BLENDER_EEVEE'
    sc.eevee.taa_render_samples = 16
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    return sc

M = {}
def materiales_comunes():
    M["texto"] = mat("Texto", (1, 1, 1), 1.4)
    M["borde"] = mat("Borde", (0.01, 0.01, 0.01))
    M["blanco"] = mat("Blanco", (1, 1, 1), 3.0)

def base_etiqueta(nombre, color, raiz, f_letras, ancho_icono=0.9):
    """Placa + borde + letras animadas. Devuelve (material placa, ancho, alto, x del icono)."""
    tam = 0.5
    cu = bpy.data.curves.new("medir", 'FONT'); cu.body = nombre; cu.size = tam
    o = link(bpy.data.objects.new("medir", cu)); bpy.context.view_layer.update()
    w_txt = o.dimensions.x; bpy.data.objects.remove(o)
    ancho, alto = w_txt + 0.8 + ancho_icono, 0.9
    letras_animadas(nombre, tam, M["texto"], raiz, ancho_icono / 2, f_letras)
    mp = mat_placa(f"Placa_{nombre}", color)
    caja("Borde", ancho + 0.12, alto + 0.12, 0.04, 0.26, M["borde"], raiz, (0, 0.03, 0))
    caja("Placa", ancho, alto, 0.05, 0.22, mp, raiz)
    bpy.context.scene.camera.data.ortho_scale = max(7.0, ancho * 1.5)
    return mp, ancho, alto, -ancho / 2 + 0.25 + ancho_icono / 2


# ---------------- cada etiqueta ----------------
def owner():
    escena = vacio("Escena")
    raiz = vacio("OWNER", escena)
    oro = (0.55, 0.30, 0.0)
    rnd = random.Random(1)
    mp, ancho, alto, xi = base_etiqueta("OWNER", oro, raiz, 24)
    m_oro = mat("Oro", (1.0, 0.62, 0.08), 0.25, 0.25, 1.0)
    m_gema = mat("Gema", (0.9, 0.05, 0.1), 1.5, 0.1)
    m_estrella = mat("Estrella", (1.0, 0.85, 0.35), 1.6, 0.3)
    ic = poligono("Icono", pts_estrella(0.34), 0.02, m_estrella, raiz, (xi, -0.1, 0), bisel=0)
    corona = vacio("Corona", raiz, (0, 0, alto / 2 + 0.05))
    poligono("Corona_base", [(-0.55, 0), (0.55, 0), (0.62, 0.5), (0.3, 0.24), (0, 0.62),
                             (-0.3, 0.24), (-0.62, 0.5)], 0.12, m_oro, corona)
    for x, z in ((-0.62, 0.5), (0, 0.62), (0.62, 0.5)):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.08, location=(x, -0.02, z))
        g = bpy.context.object; g.parent = corona; g.data.materials.append(m_gema)
    # la placa cae y rebota; despues cae la corona
    key(raiz, 1, loc=(0, 0, 5)); key(raiz, 12, loc=(0, 0, -0.18))
    key(raiz, 17, loc=(0, 0, 0.12)); key(raiz, 22, loc=(0, 0, 0))
    key(raiz, 12, esc=(1.1, 1, 0.85)); key(raiz, 17, esc=(0.97, 1, 1.05)); key(raiz, 22, esc=1.0)
    key(corona, 1, loc=(0, 0, 6)); key(corona, 34, loc=(0, 0, 6))
    key(corona, 44, loc=(0, 0, alto / 2 + 0.02)); key(corona, 48, loc=(0, 0, alto / 2 + 0.2))
    key(corona, 52, loc=(0, 0, alto / 2 + 0.05))
    key(corona, 44, rot=(0, -14, 0)); key(corona, 48, rot=(0, 8, 0)); key(corona, 54, rot=(0, 0, 0))
    for f in (90, 125):        # la corona da saltitos
        key(corona, f, loc=(0, 0, alto / 2 + 0.05), rot=(0, 0, 0)); key(corona, f + 5, loc=(0, 0, alto / 2 + 0.3), rot=(0, 10, 0))
        key(corona, f + 10, loc=(0, 0, alto / 2 + 0.05), rot=(0, 0, 0))
    key(ic, 1, rot=(0, 0, 0)); key(ic, 30, rot=(0, 0, 0)); key(ic, 50, rot=(0, 360, 0))
    key(ic, 100, rot=(0, 360, 0)); key(ic, 115, rot=(0, 720, 0))
    # efectos
    rayos((1.0, 0.75, 0.2), escena, f_on=12)
    onda((1.0, 0.8, 0.3), escena, 12); onda((1.0, 0.9, 0.5), escena, 44, (0, 0.1, alto / 2 + 0.3), 2.2)
    confeti([(1, 0.8, 0.1), (1, 1, 0.6), (1, 0.4, 0.1), (1, 1, 1)], escena, 12, 40, rnd)
    destellos(mat("Destello_oro", (1, 0.9, 0.5), 3.0), escena, ancho, alto, 18, rnd, 30, FIN - 14)
    brillo(mp, 40); brillo(mp, 95)
    flotar(raiz, 60)

def moderator():
    escena = vacio("Escena")
    raiz = vacio("MODERATOR", escena)
    azul = (0.0, 0.10, 0.55)
    rnd = random.Random(2)
    mp, ancho, alto, xi = base_etiqueta("MODERATOR", azul, raiz, 22)
    m_esc = mat("Escudo", (0.75, 0.82, 1.0), 0.4, 0.3, 0.6)
    m_esc_in = mat("Escudo_in", (0.0, 0.05, 0.35), 0.4)
    esc = vacio("Escudo", raiz, (xi, -0.1, 0))
    poligono("Escudo_ext", [(-0.3, 0.33), (0.3, 0.33), (0.3, 0.05), (0, -0.36), (-0.3, 0.05)], 0.06, m_esc, esc)
    poligono("Escudo_int", [(-0.2, 0.24), (0.2, 0.24), (0.2, 0.05), (0, -0.23), (-0.2, 0.05)], 0.06, m_esc_in, esc, (0, -0.02, 0))
    poligono("Marca", [(-0.03, 0.17), (0.03, 0.17), (0.03, -0.12), (-0.03, -0.12)], 0.06, M["blanco"], esc, (0, -0.04, 0), bisel=0)
    poligono("Marca2", [(-0.12, 0.05), (0.12, 0.05), (0.12, -0.01), (-0.12, -0.01)], 0.06, M["blanco"], esc, (0, -0.04, 0), bisel=0)
    # la placa entra deslizandose desde la izquierda; el escudo gira y se planta
    key(raiz, 1, loc=(-10, 0, 0)); key(raiz, 13, loc=(0.3, 0, 0)); key(raiz, 18, loc=(-0.1, 0, 0)); key(raiz, 22, loc=(0, 0, 0))
    key(raiz, 13, esc=(0.88, 1, 1.08)); key(raiz, 18, esc=(1.04, 1, 0.97)); key(raiz, 22, esc=1.0)
    key(esc, 1, esc=0, rot=(0, 0, 0)); key(esc, 18, esc=0, rot=(0, 0, 0))
    key(esc, 30, esc=1.3, rot=(0, 0, 360)); key(esc, 36, esc=1.0, rot=(0, 0, 360))
    for f in (60, 100, 130):   # pulso + anillos de energia desde el escudo
        key(esc, f, esc=1.0); key(esc, f + 5, esc=1.22); key(esc, f + 12, esc=1.0)
        onda((0.3, 0.7, 1.0), raiz, f + 3, (xi, -0.05, 0), 2.6)
    # barrido de escaneo: una barra de luz vertical que cruza la etiqueta
    m_scan = mat("Escaneo", (0.4, 0.85, 1.0), 4.0, alfa=True)
    scan = caja("Escaneo", 0.06, alto + 0.5, 0.01, 0.0, m_scan, escena, (-ancho / 2, -0.15, 0))
    for f in (40, 85, 120):
        key(scan, f, loc=(-ancho / 2 - 0.3, -0.15, 0)); key(scan, f + 16, loc=(ancho / 2 + 0.3, -0.15, 0))
        key_alfa(m_scan, f, 0.0); key_alfa(m_scan, f + 2, 0.55); key_alfa(m_scan, f + 14, 0.55); key_alfa(m_scan, f + 16, 0.0)
    key_alfa(m_scan, 1, 0.0)
    rayos((0.3, 0.6, 1.0), escena, f_on=14)
    onda((0.4, 0.8, 1.0), escena, 13)
    confeti([(0.3, 0.6, 1), (0.8, 0.9, 1), (0.1, 0.3, 0.9), (1, 1, 1)], escena, 14, 34, rnd)
    destellos(mat("Destello_azul", (0.6, 0.85, 1), 3.0), escena, ancho, alto, 10, rnd, 30, FIN - 14)
    brillo(mp, 34, 16); brillo(mp, 110, 16)
    flotar(raiz, 60)

def content_creator():
    escena = vacio("Escena")
    raiz = vacio("CONTENT CREATOR", escena)
    rosa = (0.45, 0.0, 0.20)
    rnd = random.Random(3)
    mp, ancho, alto, xi = base_etiqueta("CONTENT CREATOR", rosa, raiz, 20)
    m_rojo = mat("Play", (0.85, 0.02, 0.03), 0.6, 0.35)
    play = vacio("Play", raiz, (xi, -0.1, 0))
    caja("Play_fondo", 0.62, 0.44, 0.04, 0.12, m_rojo, play)
    poligono("Play_triangulo", [(-0.08, 0.12), (-0.08, -0.12), (0.14, 0)], 0.04, M["blanco"], play, (0, -0.05, 0), bisel=0.01)
    m_rec = mat("Rec", (1.0, 0.0, 0.02), 4.0)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.1, location=(ancho / 2 - 0.05, -0.12, alto / 2 - 0.02))
    rec = bpy.context.object; rec.name = "Grabando"; rec.parent = raiz; rec.data.materials.append(m_rec)
    # aparece de golpe con rebote y un giro; el play salta; el REC parpadea
    key(raiz, 1, esc=0, rot=(0, 0, 0)); key(raiz, 5, esc=0, rot=(0, -20, 0))
    key(raiz, 12, esc=1.22, rot=(0, 6, 0)); key(raiz, 17, esc=0.92, rot=(0, -3, 0)); key(raiz, 22, esc=1.0, rot=(0, 0, 0))
    for f in (24, 64, 100, 128):
        key(play, f, loc=(xi, -0.1, 0), esc=1.0, rot=(0, 0, 0)); key(play, f + 5, loc=(xi, -0.1, 0.25), esc=1.15, rot=(0, 10, 0))
        key(play, f + 10, loc=(xi, -0.1, 0), esc=(1.18, 1, 0.82), rot=(0, 0, 0)); key(play, f + 14, esc=1.0)
    key(rec, 1, esc=0); key(rec, 22, esc=0); key(rec, 26, esc=1.0)
    for f in range(26, FIN + 1, 16):
        key_emision(m_rec, f, 4.0); key_emision(m_rec, f + 8, 0.0)
    rayos((1.0, 0.3, 0.7), escena, f_on=10)
    onda((1.0, 0.4, 0.8), escena, 12)
    colores = [(1, 0.3, 0.7), (0.4, 0.8, 1), (1, 0.85, 0.2), (0.6, 1, 0.5), (1, 1, 1)]
    confeti(colores, escena, 12, 50, rnd)
    corazones = [mat("Corazon1", (1, 0.15, 0.4), 2.0), mat("Corazon2", (1, 0.5, 0.75), 2.0)]
    suben(pts_corazon, corazones, escena, ancho, 16, rnd, 30, FIN - 30, (0.11, 0.18))
    destellos(mat("Destello_rosa", (1, 0.75, 0.9), 3.0), escena, ancho, alto, 10, rnd, 30, FIN - 14)
    brillo(mp, 30, 16); brillo(mp, 105, 16)
    flotar(raiz, 60, 0.04)

def junior():
    escena = vacio("Escena")
    raiz = vacio("JUNIOR MODERATOR", escena)
    verde = (0.04, 0.25, 0.08)
    rnd = random.Random(4)
    mp, ancho, alto, xi = base_etiqueta("JUNIOR MODERATOR", verde, raiz, 20)
    m_gal = mat("Galon", (0.75, 1.0, 0.7), 0.6, 0.4)
    gal = vacio("Galon", raiz, (xi, -0.1, 0.02))
    poligono("Chevron", [(-0.3, 0.16), (0, -0.08), (0.3, 0.16), (0.3, -0.04), (0, -0.28), (-0.3, -0.04)], 0.05, m_gal, gal)
    poligono("Chevron2", [(-0.3, 0.36), (0, 0.12), (0.3, 0.36), (0.3, 0.2), (0, -0.04), (-0.3, 0.2)], 0.05, m_gal, gal)
    # sube desde abajo con rebote; los galones se dibujan; "sube de nivel" a mitad
    key(raiz, 1, loc=(0, 0, -5)); key(raiz, 14, loc=(0, 0, 0.15)); key(raiz, 19, loc=(0, 0, -0.05)); key(raiz, 23, loc=(0, 0, 0))
    key(gal, 1, esc=(0, 1, 1)); key(gal, 20, esc=(0, 1, 1)); key(gal, 30, esc=(1.15, 1, 1)); key(gal, 34, esc=1.0)
    for f in (70, 115):
        key(gal, f, loc=(xi, -0.1, 0.02), esc=1.0); key(gal, f + 5, loc=(xi, -0.1, 0.22), esc=1.2)
        key(gal, f + 10, loc=(xi, -0.1, 0.02), esc=1.0)
        onda((0.5, 1.0, 0.5), raiz, f + 4, (xi, -0.05, 0), 2.2)
    rayos((0.4, 1.0, 0.45), escena, f_on=12)
    onda((0.5, 1.0, 0.5), escena, 14)
    confeti([(0.4, 1, 0.4), (0.8, 1, 0.6), (0.1, 0.7, 0.3), (1, 1, 1)], escena, 14, 30, rnd)
    flechas = [mat("Flecha1", (0.4, 1.0, 0.4), 2.2), mat("Flecha2", (0.8, 1.0, 0.5), 2.2)]
    suben(pts_flecha, flechas, escena, ancho, 14, rnd, 30, FIN - 30, (0.12, 0.2))
    brillo(mp, 36, 20); brillo(mp, 100, 20)
    flotar(raiz, 60, 0.035)


ETIQUETAS = [("owner", owner), ("moderator", moderator),
             ("content_creator", content_creator), ("junior_moderator", junior)]

def video(sc, nombre, transparente):
    r = sc.render
    r.film_transparent = transparente
    ims = r.image_settings
    if hasattr(ims, "media_type"):
        ims.media_type = 'VIDEO'
    ims.file_format = 'FFMPEG'
    if transparente:
        r.ffmpeg.format = 'WEBM'; r.ffmpeg.codec = 'WEBM'; ims.color_mode = 'RGBA'
    else:
        r.ffmpeg.format = 'MPEG4'; r.ffmpeg.codec = 'H264'; ims.color_mode = 'RGB'
    r.ffmpeg.constant_rate_factor = 'HIGH'
    r.filepath = os.path.join(OUT, nombre)
    bpy.ops.render.render(animation=True)

for nombre, construir in ETIQUETAS:
    if SOLO and nombre != SOLO: continue
    sc = escena_nueva(); materiales_comunes(); construir()
    if PRUEBA:
        for fr in (16, 50, 110):
            sc.frame_set(fr)
            sc.render.filepath = os.path.join(OUT, f"prueba_{nombre}_{fr:03d}.png")
            bpy.ops.render.render(write_still=True)
        continue
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"etiqueta_{nombre}.blend"))
    video(sc, f"etiqueta_{nombre}.mp4", False)
    video(sc, f"etiqueta_{nombre}_transparente.webm", True)
    print("HECHO", nombre)
print("LISTO")
