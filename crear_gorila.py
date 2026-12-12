# Gorila low-poly fiel a la hoja de referencia (proporciones medidas en la imagen,
# cara y pecho proyectados desde la propia imagen, contorno negro).
# Uso: blender --background --python crear_gorila.py -- <carpeta_salida> <imagen_referencia>
import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.getcwd()
REF = os.path.abspath(argv[1]) if len(argv) > 1 else os.path.join(OUT, "referencia.webp")

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

img = bpy.data.images.load(REF)
img.pack()
IW, IH = img.size
SX, SY = IW / 1536.0, IH / 1024.0          # medidas tomadas sobre 1536x1024
px = list(img.pixels)

def sample(x, y, r=4):
    acc = [0, 0, 0]; n = 0
    for dx in range(-r, r + 1):
        for dy in range(-r, r + 1):
            ix, iy = int((x + dx) * SX), IH - 1 - int((y + dy) * SY)
            i = (iy * IW + ix) * 4
            for k in range(3): acc[k] += px[i + k]
            n += 1
    lin = lambda c: c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return tuple(lin(a / n) for a in acc)

# --- materiales ---
# ESTILO "suave": superficies suaves, contorno negro, cara y pecho tomados de la hoja de referencia
# ESTILO "facetado": low-poly con caras planas, pelaje de manchas y cara modelada con ojos abiertos
ESTILO = argv[2] if len(argv) > 2 else "suave"
COLOR = argv[3] if len(argv) > 3 else "negro"          # negro, morado, verde... o "todos"
TODOS = COLOR == "todos"                                # genera todos los colores de una vez
if TODOS: COLOR = "negro"
SIN_PIERNAS = "sinpiernas" in argv[4:]                  # version "jugador": sin piernas, como el gorila original
SUF = ("" if COLOR == "negro" else f"_{COLOR}") + ("_jugador" if SIN_PIERNAS else "")   # gorila.blend / gorila_morado.blend / gorila_jugador.blend
SUAVE = ESTILO == "suave"
DET = 2 if SUAVE else 1     # multiplicador de detalle de la malla
CONTORNO = SUAVE            # borde negro alrededor de la silueta

# colores de pelaje (lineales) para variantes
COLORES = {
    "negro":  sample(95, 560) if SUAVE else (0.022, 0.022, 0.026),
    "morado": (0.20, 0.035, 0.55),
    "verde":  (0.30, 0.62, 0.04),
    "azul":   (0.02, 0.08, 0.70),
    "rojo":   (0.60, 0.03, 0.02),
    "naranja": (0.85, 0.25, 0.02),
    "rosa":   (0.85, 0.22, 0.42),
    "cafe":   (0.16, 0.065, 0.025),
}

def _tonos(rgb, mult):
    return [tuple(min(1, c * k) for c in rgb) + (1,) for k in mult]

def mat_color(name, rgb, pelaje=False, escala=5.0, lo=0.6, hi=1.45):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = 0.9
    b.inputs["Specular IOR Level"].default_value = 0.2
    m.diffuse_color = (*rgb, 1)
    if pelaje and SUAVE:   # variacion de color: manchas claras/oscuras + ruido fino, con relieve
        tc = nt.nodes.new("ShaderNodeTexCoord")
        nz = nt.nodes.new("ShaderNodeTexNoise")
        nz.inputs["Scale"].default_value = 9.0
        nz.inputs["Detail"].default_value = 6.0
        nz.inputs["Roughness"].default_value = 0.65
        vo = nt.nodes.new("ShaderNodeTexVoronoi")              # manchas grandes de tono
        vo.inputs["Scale"].default_value = 3.2
        bw = nt.nodes.new("ShaderNodeRGBToBW")
        mezcla = nt.nodes.new("ShaderNodeMath"); mezcla.operation = 'MULTIPLY_ADD'
        mezcla.inputs[1].default_value = 0.55                  # peso de las manchas
        nt.links.new(tc.outputs["Object"], vo.inputs["Vector"])
        nt.links.new(vo.outputs["Color"], bw.inputs["Color"])
        nt.links.new(bw.outputs["Val"], mezcla.inputs[0])
        ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.name = "Tonos"
        m["mult"] = (0.5, 1.75)
        ramp.color_ramp.elements[0].position = 0.45
        ramp.color_ramp.elements[1].position = 0.95
        for e, col in zip(ramp.color_ramp.elements, _tonos(rgb, m["mult"])): e.color = col
        nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
        nt.links.new(nz.outputs["Fac"], mezcla.inputs[2])      # ruido fino + 0.55 * manchas
        nt.links.new(mezcla.outputs["Value"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.15
        nt.links.new(nz.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
        b.inputs["Roughness"].default_value = 0.85
    elif pelaje:   # manchas tipo camuflaje (celdas de voronoi en 3 tonos)
        tc = nt.nodes.new("ShaderNodeTexCoord")
        vo = nt.nodes.new("ShaderNodeTexVoronoi")
        vo.inputs["Scale"].default_value = escala
        nz = nt.nodes.new("ShaderNodeTexNoise")        # deforma las celdas para que no sean regulares
        nz.inputs["Scale"].default_value = 3.0
        mixv = nt.nodes.new("ShaderNodeVectorMath"); mixv.operation = 'ADD'
        nt.links.new(tc.outputs["Object"], mixv.inputs[0])
        nt.links.new(nz.outputs["Color"], mixv.inputs[1])
        nt.links.new(mixv.outputs["Vector"], vo.inputs["Vector"])
        bw = nt.nodes.new("ShaderNodeRGBToBW")
        nt.links.new(vo.outputs["Color"], bw.inputs["Color"])
        ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.name = "Tonos"
        cr = ramp.color_ramp; cr.interpolation = 'CONSTANT'
        cr.elements[0].position = 0.0; cr.elements[1].position = 0.33
        cr.elements.new(0.70)
        m["mult"] = (lo, 1.0, hi)
        for e, col in zip(cr.elements, _tonos(rgb, m["mult"])): e.color = col
        nt.links.new(bw.outputs["Val"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    return m

# --- textura de la hoja re-coloreada: el pelo negro de la cara/pecho toma el color del pelaje ---
import numpy as np
_BASE = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
_LUM = _BASE[:, :3].mean(axis=1)
def _box(a, r):                                    # desenfoque de caja rapido (sumas acumuladas)
    for ax in (0, 1):
        pad = [(0, 0), (0, 0)]; pad[ax] = (r + 1, r)
        c = np.cumsum(np.pad(a, pad, mode='edge'), axis=ax)
        a = (np.take(c, range(2 * r + 1, c.shape[ax]), axis=ax)
             - np.take(c, range(0, c.shape[ax] - 2 * r - 1), axis=ax)) / (2 * r + 1)
    return a
_oscuro = np.clip((0.32 - _LUM) / 0.12, 0.0, 1.0)  # 1 = pixel oscuro
# Solo es "pelo" lo oscuro que esta rodeado de oscuro: las ojeras, ojos, nariz y boca
# quedan dentro de la cara gris y conservan su color original.
_vecindad = _box(_box(_LUM.reshape(IH, IW), 18), 18).ravel()
# Zonas protegidas (coordenadas de la hoja 1536x1024): la placa de la cara conserva
# ojeras, ojos, nariz y boca con su color original.
_yy, _xx = np.mgrid[0:IH, 0:IW]
_xx = _xx / SX; _yy = (IH - 1 - _yy) / SY                     # filas de Blender van de abajo a arriba
_proteger = np.zeros((IH, IW), dtype=bool)
for cx, cy, rx, ry in ((1237, 230, 142, 62),               # ojos y ojeras (primer plano)
                       (1237, 372, 88, 96),                 # nariz y boca (primer plano)
                       (320, 165, 82, 64),                  # cara en la vista frontal
                       (705, 140, 32, 55)):                 # cara en la vista lateral
    _proteger |= ((_xx - cx) / rx) ** 2 + ((_yy - cy) / ry) ** 2 <= 1.0
_FAC = (_oscuro * np.clip((0.30 - _vecindad) / 0.08, 0.0, 1.0) * ~_proteger.ravel())[:, None]
img_t = bpy.data.images.new("Textura_color", IW, IH, alpha=True)

def _to_srgb(c):
    return c * 12.92 if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055

def tenir_textura(rgb):
    ref = np.array([_to_srgb(c) for c in COLORES["negro"]], dtype=np.float32)
    fur = np.array([_to_srgb(c) for c in rgb], dtype=np.float32)
    k = fur / np.maximum(ref, 1e-4)
    out = _BASE.copy()
    out[:, :3] = _BASE[:, :3] * (1 - _FAC) + np.clip(_BASE[:, :3] * k, 0, 1) * _FAC
    img_t.pixels.foreach_set(out.ravel())
    img_t.update()

def set_pelo(rgb):
    tenir_textura(rgb)
    for m, k in ((M_PELO, 1.0), (M_MUNECA, 0.8)):
        r = tuple(c * k for c in rgb)
        for e, col in zip(m.node_tree.nodes["Tonos"].color_ramp.elements, _tonos(r, m["mult"])):
            e.color = col
        m.diffuse_color = (*r, 1)

def mat_tex(name, rgb):
    m = mat_color(name, rgb)
    nt = m.node_tree
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img_t; t.interpolation = 'Cubic'
    nt.links.new(t.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    nt.nodes.active = t
    return m

PELO_RGB = COLORES["negro"]
M_PELO    = mat_color("Pelo", PELO_RGB, True)
M_MUNECA  = mat_color("Muneca", tuple(c * 0.8 for c in PELO_RGB), True)
M_PIEL    = mat_color("Piel", (0.13, 0.13, 0.135), True, 9.0, 0.8, 1.3)     # cara gris
M_PECHO   = mat_color("Pecho", (0.12, 0.12, 0.125), True, 7.0, 0.7, 1.6)    # pecho gris moteado
M_OJO     = mat_color("Ojo", (0.85, 0.85, 0.85))
M_IRIS    = mat_color("Iris", (0.03, 0.03, 0.035))
M_NEGRO   = mat_color("Negro", (0.004, 0.004, 0.004))
for _m in (M_OJO, M_IRIS):
    _m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.25
if SUAVE:   # cara y pecho proyectados desde la hoja de referencia
    M_CARA, M_CUERPO = mat_tex("Cara", PELO_RGB), mat_tex("Cuerpo", PELO_RGB)
else:       # todo modelado
    M_CARA, M_CUERPO = M_PELO, M_PELO
M_LINEA   = mat_color("Contorno", (0, 0, 0))
M_LINEA.use_backface_culling = True
_b = M_LINEA.node_tree.nodes["Principled BSDF"]
_b.inputs["Roughness"].default_value = 1.0
_b.inputs["Specular IOR Level"].default_value = 0.0
set_pelo(COLORES[COLOR])                   # color elegido (pelaje + textura de cara/pecho)

parts = []
CUR_BONE = "Torso"          # cada pieza queda pesada al 100% a este hueso
def add(o, mats):
    for m in mats: o.data.materials.append(m)
    vg = o.vertex_groups.new(name=CUR_BONE)
    vg.add(range(len(o.data.vertices)), 1.0, 'REPLACE')
    parts.append(o); return o

# Escala: 1 unidad = 200 px de la vista frontal; centro x=320, punta de dedos y=810
def P(x, y, depth=0.0):
    return Vector(((x - 320) / 200, depth, (810 - y) / 200))

def ellipsoid(c, r, mats, seg=10, rings=8, taper=None, front_flat=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg * DET, ring_count=rings * DET, location=c)
    o = bpy.context.object
    for v in o.data.vertices:
        f = taper((v.co.z + 1) / 2) if taper else 1.0
        v.co.x *= f
        if front_flat and v.co.y < 0:       # pecho mas plano por delante
            v.co.y *= front_flat
    o.scale = r
    return add(o, mats)

def ico(c, r, mats, sub=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub + DET - 1, location=c)
    o = bpy.context.object
    for v in o.data.vertices:             # coronilla ligeramente puntiaguda
        if v.co.z > 0.5:
            v.co.z += 0.07 * (v.co.z - 0.5) ** 2 * 4 * max(0.0, 1 - abs(v.co.y + 0.1))
    o.scale = r
    return add(o, mats)

def limb(a, b, r1, r2, mats, verts=8):
    a, b = Vector(a), Vector(b); d = b - a
    bpy.ops.mesh.primitive_cone_add(vertices=verts * DET, radius1=r1, radius2=r2,
                                    depth=d.length, location=(a + b) / 2)
    o = bpy.context.object
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    return add(o, mats)

def muscle(a, b, r1, r2, mats, bulge=0.10, flat=1.0, rings=10, segs=12):
    """Tubo organico continuo: radio r1->r2 con abultamiento central y puntas redondeadas."""
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    segs *= DET; rings *= DET
    verts, faces = [], []
    cap = 0.35                                   # fraccion del radio usada en las puntas
    for i in range(rings + 1):
        t = i / rings
        r = (r1 + (r2 - r1) * t) * (1 + bulge * math.sin(math.pi * t))
        for j in range(segs):
            ang = 2 * math.pi * j / segs
            verts.append((r * math.cos(ang), r * flat * math.sin(ang), (t - 0.5) * L))
    for i in range(rings):
        for j in range(segs):
            k0 = i * segs + j; k1 = i * segs + (j + 1) % segs
            faces.append((k0, k1, k1 + segs, k0 + segs))
    for end, zsign, rr in ((0, -1, r1), (rings, 1, r2)):   # tapas abombadas
        c = len(verts); verts.append((0, 0, zsign * (L / 2 + rr * cap)))
        base = end * segs
        for j in range(segs):
            q = (base + j, base + (j + 1) % segs, c)
            faces.append(q if zsign > 0 else q[::-1])
    me_ = bpy.data.meshes.new("tubo"); me_.from_pydata(verts, [], faces)
    me_.update()
    o = bpy.data.objects.new("tubo", me_); scene.collection.objects.link(o)
    o.location = (a + b) / 2
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = d.to_track_quat('Z', 'Y')
    me_.uv_layers.new(name="UVMap")
    return add(o, mats)

def box(c, r, mats):
    bpy.ops.mesh.primitive_cube_add(location=c)
    o = bpy.context.object; o.scale = r
    return add(o, mats)

# --- torso: trapecio redondeado, mas ancho arriba (vista frontal x205-440, y200-495) ---
CUR_BONE = "Torso"
ellipsoid(P(320, 345, 0.03), (0.70, 0.46, 0.76), [M_CUERPO], 12, 8,
          taper=lambda t: 0.80 + 0.24 * t, front_flat=0.78)
if not SUAVE:
    ellipsoid((0, -0.25, 2.12), (0.44, 0.16, 0.50), [M_PECHO], 10, 8)     # pecho gris moteado
CUR_BONE = "Pecho"
ellipsoid(P(320, 232, 0.09), (0.78, 0.32, 0.22), [M_PELO])               # trapecios: unen hombros y cuello

# --- cabeza (adelantada como en la vista lateral) ---
# (mas atras y mas abajo que antes para que se asiente sobre los hombros)
HEAD_C = Vector((0, -0.10, 3.34))         # subida hasta la linea marcada, derecha sobre el cuello
HEAD_R = Vector((0.475, 0.44, 0.535))
CUR_BONE = "Cabeza"
ico(HEAD_C, HEAD_R, [M_CARA])
ellipsoid((0, 0.12, 3.0), (0.36, 0.30, 0.30), [M_PELO], 10, 8)   # cuello: detras de la cara, no tapa boca

# --- cara modelada (ojos abiertos, como la segunda referencia) ---
def flat_disc(c, rx, rz, depth, mats):
    return ellipsoid(c, (rx, depth, rz), mats, 12, 6)

if not SUAVE:
    ellipsoid((0, -0.56, 3.17), (0.33, 0.17, 0.42), [M_PIEL], 10, 8)        # placa de la cara (grande)
    ellipsoid((0, -0.47, 3.50), (0.40, 0.22, 0.09), [M_PELO], 10, 6)        # ceja / frente
    ellipsoid((0, -0.69, 3.02), (0.17, 0.10, 0.15), [M_PIEL], 10, 6)        # hocico
    for sx in (-1, 1):
        x = 0.13 * sx
        flat_disc((x, -0.690, 3.33), 0.108, 0.100, 0.03, [M_NEGRO])           # contorno del ojo
        flat_disc((x, -0.708, 3.33), 0.088, 0.082, 0.025, [M_OJO])            # blanco
        flat_disc((x * 0.97, -0.727, 3.325), 0.062, 0.064, 0.02, [M_IRIS])    # pupila
        flat_disc((x * 0.97 + 0.02, -0.743, 3.35), 0.015, 0.015, 0.008, [M_OJO])  # brillo
        ellipsoid((0.04 * sx, -0.79, 3.08), (0.022, 0.012, 0.014), [M_NEGRO], 6, 4)  # fosa nasal
    box((0, -0.765, 2.95), (0.06, 0.01, 0.008), [M_NEGRO])                  # boca

# --- brazos (medidos en la vista frontal); +X = lado .L del personaje ---
JOINTS = {}
for s, side in ((1, "L"), (-1, "R")):
    def Q(x, y, d=0.0):
        p = P(x, y, d); p.x = abs(p.x) * s; return p
    hombro, codo = Q(176, 292, 0.02), Q(130, 445, -0.02)
    muneca = Q(134, 700, -0.15)
    palma = muneca + Vector((0, -0.03, -0.15))
    # tres dedos juntos, uno al lado del otro, ligeramente curvados hacia delante
    dedos = []
    # suave: mano abierta y plana, 3 dedos largos separados en abanico + pulgar
    # facetado: dedos largos juntos
    sep, l_mid, l_lado, l_punta, abre = ((0.15, 0.27, 0.23, 0.18, 0.9) if SUAVE
                                         else (0.17, 0.30, 0.26, 0.20, 0.12))
    for k, dx in enumerate((-sep, 0.0, sep)):
        largo = l_mid if dx == 0 else l_lado
        base = palma + Vector((dx * s, -0.02, -0.13 if SUAVE else -0.09))
        mid = base + Vector((dx * abre * s, -0.03, -largo))
        tip = mid + Vector((dx * abre * 0.7 * s, -0.05 if SUAVE else -0.09, -l_punta))
        dedos.append((base, mid, tip))
    pulgar = None
    CON_PULGAR = False          # la mano lleva solo 3 dedos
    if SUAVE and CON_PULGAR:    # pulgar hacia el lado de dentro, abierto
        pb0 = palma + Vector((-0.22 * s, -0.05, -0.02))
        pm = pb0 + Vector((-0.13 * s, -0.06, -0.11))
        pt = pm + Vector((-0.07 * s, -0.05, -0.11))
        pulgar = (pb0, pm, pt)
    JOINTS[side] = dict(hombro=hombro, codo=codo, muneca=muneca, mano=palma, dedos=dedos,
                        pulgar=pulgar)

    i0 = len(parts)
    CUR_BONE = f"Brazo.{side}"
    r_del = 0.33 if SUAVE else 0.35                     # suave: hombro del mismo grosor que el brazo
    ellipsoid(hombro + Vector((0, 0, -0.02 if SUAVE else 0)), (r_del + 0.02, r_del + 0.01, r_del),
              [M_PELO], 8, 6)                                               # deltoide pegado al torso
    muscle(hombro + Vector((-0.02 * s, 0, -0.08)), codo, 0.33, 0.29, [M_PELO], 0.12)  # brazo
    CUR_BONE = f"Antebrazo.{side}"
    ellipsoid(codo, (0.29, 0.29, 0.29), [M_PELO], 8, 6)                     # codo (dentro)
    muscle(codo + Vector((0, 0, -0.03)), Q(132, 650, -0.12), 0.30, 0.27, [M_PELO], 0.14, 0.95)  # antebrazo
    r_mu = (0.27, 0.255) if SUAVE else (0.285, 0.26)    # suave: muneca al ras, sin escalon
    muscle(Q(132, 645, -0.12), muneca, *r_mu, [M_MUNECA], 0.0, 1.0, 2)     # muneca
    CUR_BONE = f"Mano.{side}"
    ellipsoid(palma + Vector((0, 0, -0.03 if SUAVE else 0)),
              (0.29, 0.12, 0.22) if SUAVE else (0.27, 0.19, 0.17), [M_PELO], 8, 6)   # palma (plana)
    if SUAVE:
        # brazo liso: hombro, brazo, codo, antebrazo, muneca y palma fundidos en una sola
        # superficie continua (sin escalones ni costuras), con pesos mezclados en codo y muneca
        piezas = parts[i0:]; del parts[i0:]
        bpy.ops.object.select_all(action='DESELECT')
        for o in piezas: o.select_set(True)
        bpy.context.view_layer.objects.active = piezas[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        bpy.ops.object.join()
        brazo = bpy.context.object
        rm = brazo.modifiers.new("Fundir", 'REMESH')
        rm.mode = 'VOXEL'; rm.voxel_size = 0.022
        bpy.ops.object.modifier_apply(modifier=rm.name)
        sm = brazo.modifiers.new("Alisar", 'SMOOTH')
        sm.factor = 0.8; sm.iterations = 30
        bpy.ops.object.modifier_apply(modifier=sm.name)
        bm_ = brazo.data
        bm_.materials.clear(); bm_.materials.append(M_PELO); bm_.materials.append(M_MUNECA)
        if not bm_.uv_layers: bm_.uv_layers.new(name="UVMap")
        brazo.vertex_groups.clear()
        g_b = brazo.vertex_groups.new(name=f"Brazo.{side}")
        g_a = brazo.vertex_groups.new(name=f"Antebrazo.{side}")
        g_m = brazo.vertex_groups.new(name=f"Mano.{side}")
        eje = (muneca - codo); L = eje.length; eje = eje / L
        clamp = lambda x: max(0.0, min(1.0, x))
        for v in bm_.vertices:
            d = (v.co - codo).dot(eje)                   # distancia a lo largo del antebrazo
            w_m = clamp((d - L + 0.02) / 0.10)           # palma
            w_a = clamp((d + 0.12) / 0.24) * (1 - w_m)   # mezcla suave en el codo
            w_b = 1 - w_a - w_m
            for g, w in ((g_b, w_b), (g_a, w_a), (g_m, w_m)):
                if w > 0.001: g.add([v.index], w, 'REPLACE')
        d0 = (Q(132, 645, -0.12) - codo).dot(eje)        # banda oscura de la muneca
        for p in bm_.polygons:
            d = (p.center - codo).dot(eje)
            p.material_index = 1 if d0 <= d <= L + 0.01 else 0
        parts.append(brazo)
    r_d = 0.078 if SUAVE else 0.088
    for k, (base, mid, tip) in enumerate(dedos, 1):
        CUR_BONE = f"Dedo{k}.{side}"
        muscle(base, mid, r_d, r_d * 0.93, [M_PELO], 0.06, 1.0, 3, 8)        # falange
        CUR_BONE = f"Dedo{k}_punta.{side}"
        muscle(mid, tip, r_d * 0.93, r_d * 0.8, [M_PELO], 0.04, 1.0, 3, 8)   # punta
    if pulgar:
        CUR_BONE = f"Pulgar.{side}"
        muscle(pulgar[0], pulgar[1], 0.085, 0.078, [M_PELO], 0.06, 1.0, 3, 8)
        CUR_BONE = f"Pulgar_punta.{side}"
        muscle(pulgar[1], pulgar[2], 0.078, 0.065, [M_PELO], 0.04, 1.0, 3, 8)

# --- piernas: cortas, gruesas y un poco arqueadas, con pie y dedos; apoyan en el suelo ---
PIERNAS = {}
for s, side in (() if SIN_PIERNAS else ((1, "L"), (-1, "R"))):
    cadera = Vector((0.33 * s, 0.05, 1.78))
    rodilla = Vector((0.46 * s, -0.10, 0.95))
    tobillo = Vector((0.42 * s, 0.0, 0.26))
    punta = Vector((0.44 * s, -0.42, 0.08))
    PIERNAS[side] = dict(cadera=cadera, rodilla=rodilla, tobillo=tobillo, punta=punta)
    i0 = len(parts)
    CUR_BONE = f"Pierna.{side}"
    ellipsoid(cadera, (0.33, 0.32, 0.30), [M_PELO], 8, 6)                   # nalga/cadera
    muscle(cadera, rodilla, 0.30, 0.25, [M_PELO], 0.12)                     # muslo
    CUR_BONE = f"Espinilla.{side}"
    ellipsoid(rodilla, (0.25, 0.25, 0.25), [M_PELO], 8, 6)                  # rodilla
    muscle(rodilla, tobillo, 0.25, 0.19, [M_PELO], 0.16)                    # pantorrilla
    CUR_BONE = f"Pie.{side}"
    ellipsoid(Vector((0.43 * s, -0.17, 0.11)), (0.22, 0.36, 0.12), [M_PELO], 8, 6)   # pie
    for dx in (-0.12, 0.0, 0.12):                                                     # dedos del pie
        ellipsoid(Vector((0.43 * s + dx, -0.48, 0.08)), (0.065, 0.09, 0.07), [M_PELO], 8, 6)
    if SUAVE:   # pierna lisa, igual que los brazos: una sola superficie con pesos mezclados
        piezas = parts[i0:]; del parts[i0:]
        bpy.ops.object.select_all(action='DESELECT')
        for o in piezas: o.select_set(True)
        bpy.context.view_layer.objects.active = piezas[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        bpy.ops.object.join()
        pierna = bpy.context.object
        rm = pierna.modifiers.new("Fundir", 'REMESH'); rm.mode = 'VOXEL'; rm.voxel_size = 0.022
        bpy.ops.object.modifier_apply(modifier=rm.name)
        sm = pierna.modifiers.new("Alisar", 'SMOOTH'); sm.factor = 0.8; sm.iterations = 25
        bpy.ops.object.modifier_apply(modifier=sm.name)
        pm_ = pierna.data
        pm_.materials.clear(); pm_.materials.append(M_PELO)
        if not pm_.uv_layers: pm_.uv_layers.new(name="UVMap")
        pierna.vertex_groups.clear()
        g_p = pierna.vertex_groups.new(name=f"Pierna.{side}")
        g_e = pierna.vertex_groups.new(name=f"Espinilla.{side}")
        g_f = pierna.vertex_groups.new(name=f"Pie.{side}")
        eje = (tobillo - rodilla); L = eje.length; eje = eje / L
        clamp = lambda x: max(0.0, min(1.0, x))
        for v in pm_.vertices:
            d = (v.co - rodilla).dot(eje)
            w_f = clamp((0.30 - v.co.z) / 0.10)                  # pie (abajo del tobillo)
            w_e = clamp((d + 0.12) / 0.24) * (1 - w_f)           # mezcla suave en la rodilla
            w_p = 1 - w_e - w_f
            for g, w in ((g_p, w_p), (g_e, w_e), (g_f, w_f)):
                if w > 0.001: g.add([v.index], w, 'REPLACE')
        parts.append(pierna)

# --- unir ---
bpy.ops.object.select_all(action='DESELECT')
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
gor = bpy.context.object
gor.name = gor.data.name = "Gorila"
gor["cabeza_tope"] = HEAD_C.z + HEAD_R.z      # lo usa animar_hablar.py para ubicar boca y ojos
gor["cabeza_ancho"] = HEAD_R.x
me = gor.data
for m in (M_MUNECA, M_LINEA):
    if m.name not in me.materials: me.materials.append(m)
idx = {m.name: i for i, m in enumerate(me.materials)}

# --- proyeccion de textura desde la imagen (solo caras que miran al frente) ---
while len(me.uv_layers) > 1: me.uv_layers.remove(me.uv_layers[-1])
uv = me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap")
for l in uv.data: l.uv = (0.02, 0.98)     # zona de fondo/pelo del atlas
def to_uv(x, y): return ((x) / 1536, 1 - (y) / 1024)

CHEST_KX = 1.22                          # placa del pecho centrada en la parte frontal
def uv_cuerpo(co):                       # vista frontal (panel izquierdo)
    return to_uv(298 + co.x * 200 * CHEST_KX, 810 - co.z * 200)   # 298 = centro real de la placa

def es_pecho(poly):
    c = poly.center
    return poly.normal.y < -0.2 and abs(c.x) < 0.47 and c.z > 1.62

FACE_S = 405 / (2 * HEAD_R.x)            # primer plano: cabeza x1035-1440, tope y10
def uv_cara(co):
    return to_uv(1237 + co.x * FACE_S, 10 + (HEAD_C.z + HEAD_R.z - co.z) * FACE_S)

SIDE_S = 210                             # vista lateral: cabeza x680-865, tope y18
def uv_cara_lado(co):
    return to_uv(772 + (co.y - HEAD_C.y) * SIDE_S, 18 + (HEAD_C.z + HEAD_R.z - co.z) * SIDE_S)

for poly in me.polygons:
    name = me.materials[poly.material_index].name
    if name not in ("Cara", "Cuerpo"): continue
    if name == "Cuerpo" and not es_pecho(poly):
        poly.material_index = idx["Pelo"]; continue
    if name == "Cara" and poly.normal.y > -0.35:
        fn = uv_cara_lado                   # lados/nuca de la cabeza: vista lateral
    else:
        fn = uv_cara if name == "Cara" else uv_cuerpo
    for li in poly.loop_indices:
        uv.data[li].uv = fn(me.vertices[me.loops[li].vertex_index].co)

# sombreado plano: caras facetadas como el gorila del juego
if SUAVE:   # suave conservando aristas marcadas
    try:
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    except Exception:
        bpy.ops.object.shade_smooth()
else:       # caras planas
    bpy.ops.object.shade_flat()

# --- contorno negro opcional (casco invertido) ---
sol = gor.modifiers.new("Contorno", 'SOLIDIFY')
sol.thickness = 0.035; sol.offset = 1
sol.use_flip_normals = True; sol.use_rim = False
sol.material_offset = idx["Contorno"]
sol.show_viewport = sol.show_render = CONTORNO

# --- esqueleto (armature) ---
arm_data = bpy.data.armatures.new("Esqueleto")
arm = bpy.data.objects.new("Esqueleto", arm_data)
scene.collection.objects.link(arm)
arm.show_in_front = True
arm_data.display_type = 'OCTAHEDRAL'
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active = arm
arm.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones

def bone(name, head, tail, parent=None, connect=False):
    b = eb.new(name); b.head = Vector(head); b.tail = Vector(tail)
    if parent: b.parent = eb[parent]; b.use_connect = connect
    return b

bone("Raiz", (0, 0, 0), (0, 0.6, 0))
bone("Torso", (0, 0, 1.65), (0, 0, 2.65), "Raiz")
bone("Pecho", (0, 0, 2.65), (0, -0.05, 3.0), "Torso", True)
bone("Cabeza", (0, HEAD_C.y * 0.4, 2.92), (0, HEAD_C.y, HEAD_C.z + HEAD_R.z), "Pecho")
bone("Cadera", (0, 0.05, 1.65), (0, 0.05, 1.95), "Raiz")
for side, J in PIERNAS.items():
    bone(f"Pierna.{side}", J["cadera"], J["rodilla"], "Cadera")
    bone(f"Espinilla.{side}", J["rodilla"], J["tobillo"], f"Pierna.{side}", True)
    bone(f"Pie.{side}", J["tobillo"], J["punta"], f"Espinilla.{side}", True)
for side, J in JOINTS.items():
    sx = 1 if side == "L" else -1
    bone(f"Hombro.{side}", (0.15 * sx, 0, 2.85), J["hombro"], "Pecho")
    bone(f"Brazo.{side}", J["hombro"], J["codo"], f"Hombro.{side}", True)
    bone(f"Antebrazo.{side}", J["codo"], J["muneca"], f"Brazo.{side}", True)
    bone(f"Mano.{side}", J["muneca"], J["mano"], f"Antebrazo.{side}", True)
    for k, (base, mid, tip) in enumerate(J["dedos"], 1):
        bone(f"Dedo{k}.{side}", base, mid, f"Mano.{side}")
        bone(f"Dedo{k}_punta.{side}", mid, tip, f"Dedo{k}.{side}", True)
    if J["pulgar"]:
        bone(f"Pulgar.{side}", J["pulgar"][0], J["pulgar"][1], f"Mano.{side}")
        bone(f"Pulgar_punta.{side}", J["pulgar"][1], J["pulgar"][2], f"Pulgar.{side}", True)
bpy.ops.object.mode_set(mode='OBJECT')

gor.parent = arm
am = gor.modifiers.new("Esqueleto", 'ARMATURE')
am.object = arm
while gor.modifiers[0] != am:                 # deformar antes del contorno
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = gor
    bpy.ops.object.modifier_move_up(modifier=am.name)

# --- referencia en el visor ---
bpy.ops.object.empty_add(type='IMAGE', location=(0, 4, 2), rotation=(math.radians(90), 0, 0))
e = bpy.context.object; e.name = "Referencia"; e.data = img
e.empty_display_size = 6; e.hide_render = True

# --- camara y render ---
w = bpy.data.worlds.new("Mundo"); scene.world = w
bpy.ops.object.camera_add()
cam = bpy.context.object; scene.camera = cam
cam.data.lens = 70
tgt = bpy.data.objects.new("Objetivo", None); scene.collection.objects.link(tgt)
tgt.location = (0, 0, 2.0)
cam.constraints.new('TRACK_TO').target = tgt

# EEVEE con iluminacion de estudio (luz principal, relleno y contraluz)
scene.render.engine = 'BLENDER_EEVEE'
ee = scene.eevee
ee.taa_render_samples = 64
for attr, val in (("use_shadows", True), ("use_raytracing", True), ("use_gtao", True)):
    if hasattr(ee, attr): setattr(ee, attr, val)
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (*sample(700, 950), 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 2.0 if SUAVE else 1.0
LUZ = 1.75 if SUAVE else 1.0
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.render.resolution_x, scene.render.resolution_y = 1200, 1350
scene.render.film_transparent = False

def area_light(name, loc, energy, size):
    d = bpy.data.lights.new(name, 'AREA'); d.energy = energy; d.size = size
    o = bpy.data.objects.new(name, d); scene.collection.objects.link(o)
    o.location = loc
    c = o.constraints.new('TRACK_TO'); c.target = tgt
    return o
area_light("Luz_principal", (5, -7, 7), 1500 * LUZ, 5)
area_light("Luz_relleno", (-7, -5, 3), 550 * LUZ, 6)
area_light("Contraluz", (0, 7, 6), 1200 * LUZ, 4)

# el visor tambien se ve con material al abrir el archivo
sh = scene.display.shading
sh.color_type = 'TEXTURE'

for name, loc in ((f"vista_frente{SUF}.png", (0, -13, 2.2)),
                  (f"vista_lado{SUF}.png", (-13, -0.2, 2.2)),
                  (f"vista_3-4{SUF}.png", (7.5, -10.5, 3.0))):
    cam.location = loc
    scene.render.filepath = os.path.join(OUT, name)
    bpy.ops.render.render(write_still=True)

# --- pose de prueba para comprobar el rig ---
arm.hide_render = True
pb = arm.pose.bones
for b in pb: b.rotation_mode = 'XYZ'
# pose "volando" como en la segunda referencia: un brazo arriba, el otro hacia delante
def apuntar(brazo, antebrazo, d1, d2):
    """Orienta brazo y antebrazo hacia direcciones del mundo (la armature esta en el origen)."""
    b1, b2 = arm.data.bones[brazo], arm.data.bones[antebrazo]
    R1, R2 = b1.matrix_local.to_3x3(), b2.matrix_local.to_3x3()
    v1 = (b1.tail_local - b1.head_local).normalized()      # direcciones en espacio de armature
    v2 = (b2.tail_local - b2.head_local).normalized()
    q1 = v1.rotation_difference(Vector(d1).normalized())
    pb[brazo].rotation_mode = pb[antebrazo].rotation_mode = 'QUATERNION'
    pb[brazo].rotation_quaternion = (R1.inverted() @ q1.to_matrix() @ R1).to_quaternion()
    cur = q1 @ v2
    extra = cur.rotation_difference(Vector(d2).normalized())
    loc = q1.inverted() @ extra @ q1
    pb[antebrazo].rotation_quaternion = (R2.inverted() @ loc.to_matrix() @ R2).to_quaternion()

apuntar("Brazo.R", "Antebrazo.R", (-0.75, -0.15, 0.65), (-0.45, -0.25, 0.85))   # brazo arriba
apuntar("Brazo.L", "Antebrazo.L", (0.65, -0.45, -0.45), (0.45, -0.85, -0.15))   # brazo al frente
pb["Cabeza"].rotation_euler = (math.radians(-6), 0, math.radians(-10))
for k in (1, 2, 3):
    pb[f"Dedo{k}_punta.L"].rotation_euler = (math.radians(20), 0, 0)
cam.location = (2.5, -12.5, 2.9)
cam.data.lens = 55
tgt.location = (0, 0, 2.6)
scene.render.filepath = os.path.join(OUT, f"vista_pose{SUF}.png")
bpy.ops.render.render(write_still=True)
if COLOR == "negro":
    for nombre in ("morado", "verde"):   # variantes de color, misma pose
        set_pelo(COLORES[nombre])
        scene.render.filepath = os.path.join(OUT, f"vista_{nombre}.png")
        bpy.ops.render.render(write_still=True)
set_pelo(COLORES[COLOR])
img_t.pack()                             # guarda la textura coloreada dentro del .blend
tgt.location = (0, 0, 2.0)
cam.data.lens = 70
for b in pb:
    b.rotation_mode = 'XYZ'
    b.rotation_euler = (0, 0, 0); b.location = (0, 0, 0)
    b.rotation_quaternion = (1, 0, 0, 0)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"gorila{SUF}.blend"))

bpy.ops.object.select_all(action='DESELECT')
gor.select_set(True); arm.select_set(True)
bpy.context.view_layer.objects.active = arm
sol.show_viewport = False
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, f"gorila{SUF}.glb"), use_selection=True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"gorila{SUF}.fbx"), use_selection=True,
                         use_mesh_modifiers=False, add_leaf_bones=False,
                         path_mode='COPY', embed_textures=True)
if TODOS:
    # cada color: su .blend/.glb/.fbx y un render 3/4; al final una lamina con todos
    sol.show_viewport = True
    cam.location = (7.5, -10.5, 3.0); cam.data.lens = 70; tgt.location = (0, 0, 2.0)
    scene.render.resolution_x, scene.render.resolution_y = 600, 700
    vistas = []
    for nombre, rgb in COLORES.items():
        set_pelo(rgb); img_t.pack()
        if nombre != "negro":
            bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"gorila_{nombre}.blend"), copy=True)
            sol.show_viewport = False
            bpy.ops.object.select_all(action='DESELECT')
            gor.select_set(True); arm.select_set(True)
            bpy.context.view_layer.objects.active = arm
            bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, f"gorila_{nombre}.glb"), use_selection=True)
            bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"gorila_{nombre}.fbx"), use_selection=True,
                                     use_mesh_modifiers=False, add_leaf_bones=False,
                                     path_mode='COPY', embed_textures=True)
            sol.show_viewport = True
        ruta = os.path.join(OUT, f"color_{nombre}.png")
        scene.render.filepath = ruta
        bpy.ops.render.render(write_still=True)
        vistas.append(ruta)
    # lamina 4 x 2
    cols = 4
    ims = [np.array(bpy.data.images.load(r).pixels[:], dtype=np.float32).reshape(700, 600, 4) for r in vistas]
    while len(ims) % cols: ims.append(np.zeros_like(ims[0]))
    filas = [np.concatenate(ims[i:i + cols], axis=1) for i in range(0, len(ims), cols)]
    hoja = np.concatenate(filas[::-1], axis=0)              # filas de Blender van de abajo a arriba
    lam = bpy.data.images.new("Colores", hoja.shape[1], hoja.shape[0], alpha=True)
    lam.pixels.foreach_set(hoja.ravel())
    lam.filepath_raw = os.path.join(OUT, "colores.png"); lam.file_format = 'PNG'; lam.save()
    set_pelo(COLORES["negro"])
print("LISTO:", OUT)
