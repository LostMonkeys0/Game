# Anima al gorila hablando con cansancio: boca que habla lento, parpadeos pesados,
# suspiro y un bostezo. Parte de gorila.blend (generado por crear_gorila.py).
# Uso:
#   blender --background gorila.blend --python animar_hablar.py -- <carpeta> [prueba]
#   blender --background gorila.blend --python animar_hablar.py -- <carpeta> todos
#     "todos": junta los 8 colores (gorila_<color>.blend) en una escena, cada uno
#     hablando con su propio ritmo, y el bostezo se va contagiando de uno a otro.
import bpy, sys, os, math, random
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.getcwd()
MODO = argv[1] if len(argv) > 1 else ""
SOLO_PRUEBA = MODO == "prueba"
TODOS = MODO == "todos"

scene = bpy.context.scene
cam = scene.camera
tgt = bpy.data.objects["Objetivo"]
FPS, FIN = 24, 192
scene.render.fps = FPS

def material(nombre, rgb, rough=0.6, spec=0.5):
    m = bpy.data.materials.new(nombre); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Specular IOR Level"].default_value = spec
    m.diffuse_color = (*rgb, 1)
    return m

M_BOCA = material("Boca_interior", (0.012, 0.003, 0.003), 0.5, 0.2)
M_LENGUA = material("Lengua", (0.32, 0.045, 0.06), 0.45, 0.35)
M_PARPADO = material("Parpado", (0.072, 0.072, 0.074), 0.9, 0.2)   # mismo gris que la piel de la cara en el render
M_LINEA_OJO = material("Linea_ojo", (0.006, 0.006, 0.006), 1.0, 0.0)
M_DIENTE = material("Diente", (0.85, 0.83, 0.75), 0.35, 0.3)
M_ENCIA = material("Encia", (0.22, 0.015, 0.025), 0.5, 0.3)
M_LABIO = material("Labio", (0.008, 0.004, 0.004), 0.7, 0.2)
M_SURCO = material("Surco_lengua", (0.05, 0.006, 0.01), 0.6, 0.2)
M_BABA = material("Baba", (0.45, 0.45, 0.5), 0.05, 0.6)
M_BABA.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = 0.55   # hilos medio transparentes
M_BABA.surface_render_method = 'BLENDED'
M_VENA = material("Vena", (0.45, 0.01, 0.012), 0.5, 0.2)
M_OJO_BLANCO = material("Ojo_blanco", (0.85, 0.85, 0.85), 0.3, 0.3)
M_PUPILA = material("Pupila", (0.01, 0.01, 0.012), 0.2, 0.4)
M_BRILLO = material("Brillo_ojo", (1, 1, 1), 0.1, 0.2)
M_BRILLO.node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (1, 1, 1, 1)
M_BRILLO.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 1.5
RINGS, SEGS = 6, 32

def elipse(rx, rz, cz=0.0):
    return lambda r, t: (rx * r * math.cos(t), cz + rz * r * math.sin(t))

def orientar(loc, nor):
    """Matriz con Y local = -normal (hacia dentro), X = mundo X, Z = hacia arriba sobre la cara."""
    y = -nor
    x = Vector((1, 0, 0)); x = (x - y * x.dot(y)).normalized()
    z = x.cross(y)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = loc + nor * 0.012
    return m


def animar(gor, arm, D=0, rnd=None, bostezo_extra=0):
    """Crea boca/lengua/parpados para este gorila y le pone la animacion, desplazada D fotogramas.
    El gorila y su esqueleto tienen que estar en reposo y en el origen al llamar."""
    rnd = rnd or random.Random(0)
    me = gor.data
    bvh = BVHTree.FromPolygons([v.co for v in me.vertices], [p.vertices for p in me.polygons])
    FACE_S = 405 / (2 * gor.get("cabeza_ancho", 0.475))   # misma escala que la proyeccion de la cara
    TOPE = gor.get("cabeza_tope", 3.835)

    def punto_cara(px, py):
        x = (px - 1237) / FACE_S
        z = TOPE - (py - 10) / FACE_S
        loc, nor, _, _ = bvh.ray_cast(Vector((x, -3.0, z)), Vector((0, 1, 0)))
        return loc, nor.normalized()

    def _pegar(C, X, Z, n, a, b, off):
        p = C + X * a + Z * b
        hit, _, _, _ = bvh.ray_cast(p + n * 0.5, -n)
        return (hit if hit is not None else p) + n * off

    ENV = {}     # envolvente lisa por delante de barbilla-cuello-pecho (se rellena mas abajo)

    def _pegar_frente(C, a, b, off):
        """Proyeccion de frente (para la boca grande que baja de la cara al pecho).
        Donde el cuerpo se hunde (entre barbilla y pecho) la boca no se mete en el hueco:
        sigue una superficie lisa por delante, asi no aparece la raya que la cortaba."""
        x, z = C.x + a, C.z + b
        hit, nor, _, _ = bvh.ray_cast(Vector((x, -3.0, z)), Vector((0, 1, 0)))
        if ENV:
            t = max(0.0, min(1.0, (z - ENV["z0"]) / (ENV["z1"] - ENV["z0"])))
            y_liso = ENV["y0"] + (ENV["y1"] - ENV["y0"]) * t + 1.3 * a * a
            if hit is None or y_liso < hit.y:
                return Vector((x, y_liso - off, z))
        if hit is None: return Vector((x, C.y, z))
        return hit + nor.normalized() * off

    def parche(nombre, mat, loc, n, forma_cerrada, forma_abierta, off, max_val=1.0, mat_linea=None,
               frente=False, hueso="Cabeza"):
        """Lamina pegada a la cara; shape key 'Abrir' pasa de cerrada a abierta."""
        m = orientar(loc, n)
        X, Z = m.col[0].xyz, m.col[2].xyz
        pegar = (lambda a, b: _pegar_frente(loc, a, b, off)) if frente else \
                (lambda a, b: _pegar(loc, X, Z, n, a, b, off))
        def verts(forma):
            vs = [pegar(*forma(0.0, 0.0))]
            for i in range(1, RINGS + 1):
                for j in range(SEGS):
                    vs.append(pegar(*forma(i / RINGS, 2 * math.pi * j / SEGS)))
            return vs
        faces = [(0, 1 + j, 1 + (j + 1) % SEGS) for j in range(SEGS)]
        for i in range(RINGS - 1):
            a0, a1 = 1 + i * SEGS, 1 + (i + 1) * SEGS
            for j in range(SEGS):
                j2 = (j + 1) % SEGS
                faces.append((a0 + j, a1 + j, a1 + j2, a0 + j2))
        me_ = bpy.data.meshes.new(nombre)
        me_.from_pydata(verts(forma_cerrada), [], faces)
        me_.update()
        if me_.polygons[0].normal.dot(n) < 0:
            me_.flip_normals()
        o = bpy.data.objects.new(nombre, me_); scene.collection.objects.link(o)
        me_.materials.append(mat)
        for p in me_.polygons: p.use_smooth = True
        if mat_linea:   # borde inferior oscuro = linea del ojo cerrado
            me_.materials.append(mat_linea)
            borde0 = SEGS + (RINGS - 2) * SEGS
            for j in range(SEGS):
                if math.sin(2 * math.pi * (j + 0.5) / SEGS) < -0.15:
                    me_.polygons[borde0 + j].material_index = 1
        o.shape_key_add(name="Basis")
        k = o.shape_key_add(name="Abrir"); k.slider_max = max_val
        for kv, co in zip(k.data, verts(forma_abierta)): kv.co = co
        o.parent = arm; o.parent_type = 'BONE'; o.parent_bone = hueso
        bpy.context.view_layer.update()
        o.matrix_world = Matrix.Identity(4)          # la malla ya esta en coordenadas de mundo
        return o

    # boca (en la hoja: centro x1237, y402) y parpados (ojos medidos en x1163/1313, y234)
    loc_b, nor_b = punto_cara(1237, 402)
    # BOCA GRANDE, siempre abierta: baja desde debajo de la nariz hasta el pecho.
    # Basis = abierta; la shape key "Abrir" la abre todavia mas (al hablar / bostezar).
    BOCA0 = (0.17, 0.25, -0.13)     # semiancho, semialto, centro (relativo a la barbilla)
    BOCA1 = (0.19, 0.30, -0.16)
    # envolvente: recta entre la parte de arriba de la boca (cara) y la de abajo (pecho)
    _zt = loc_b.z + BOCA1[2] + BOCA1[1] + 0.06; _zb = loc_b.z + BOCA1[2] - BOCA1[1] - 0.06
    _ht = bvh.ray_cast(Vector((loc_b.x, -3.0, _zt)), Vector((0, 1, 0)))[0]
    _hb = bvh.ray_cast(Vector((loc_b.x, -3.0, _zb)), Vector((0, 1, 0)))[0]
    if _ht is not None and _hb is not None:
        ENV.update(z0=_zt, z1=_zb, y0=_ht.y, y1=_hb.y)
    def elipse_boca(dims, extra=0.0):
        A, B, cz = dims
        return lambda r, t: ((A + extra) * r * math.cos(t), cz + (B + extra) * r * math.sin(t))
    # la boca abarca cara y pecho: va pegada al hueso del pecho para no hundirse al mover la cabeza
    def borde_irregular(dims, extra, amp, n_ondas, fase):
        """Elipse con el borde ondulado (labios carnosos, no un ovalo perfecto)."""
        A, B, cz = dims
        def f(r, t):
            k = 1 + amp * math.sin(n_ondas * t + fase) + amp * 0.5 * math.sin(2.3 * n_ondas * t)
            return ((A + extra) * k * r * math.cos(t), cz + (B + extra) * k * r * math.sin(t))
        return f

    def mat_garganta(dims):
        """Interior con degradado: negro en el fondo de la garganta, rojo oscuro hacia los bordes."""
        A, B, cz = dims
        m = material("Garganta", (0.05, 0.004, 0.004), 0.55, 0.25)
        nt = m.node_tree; b = nt.nodes["Principled BSDF"]
        tc = nt.nodes.new("ShaderNodeTexCoord")
        esc = nt.nodes.new("ShaderNodeVectorMath"); esc.operation = 'MULTIPLY'
        esc.inputs[1].default_value = (B / A, 0.0, 1.0)
        cen = nt.nodes.new("ShaderNodeVectorMath"); cen.operation = 'SUBTRACT'
        cen.inputs[1].default_value = (loc_b.x * B / A, 0.0, loc_b.z + cz + 0.04)
        lar = nt.nodes.new("ShaderNodeVectorMath"); lar.operation = 'LENGTH'
        div = nt.nodes.new("ShaderNodeMath"); div.operation = 'DIVIDE'; div.inputs[1].default_value = B
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        cr = ramp.color_ramp
        cr.elements[0].position = 0.0; cr.elements[0].color = (0.0, 0.0, 0.0, 1)
        cr.elements[1].position = 1.0; cr.elements[1].color = (0.13, 0.008, 0.012, 1)
        e = cr.elements.new(0.55); e.color = (0.012, 0.001, 0.002, 1)
        L = nt.links.new
        L(tc.outputs["Object"], esc.inputs[0]); L(esc.outputs[0], cen.inputs[0])
        L(cen.outputs[0], lar.inputs[0]); L(lar.outputs["Value"], div.inputs[0])
        L(div.outputs[0], ramp.inputs["Fac"]); L(ramp.outputs["Color"], b.inputs["Base Color"])
        return m

    labio = parche("Labio", M_LABIO, loc_b, nor_b, borde_irregular(BOCA0, 0.045, 0.035, 5, 0.7),
                   borde_irregular(BOCA1, 0.045, 0.035, 5, 0.7), 0.0022, 2.0, frente=True, hueso="Torso")
    encia = parche("Encia", M_ENCIA, loc_b, nor_b, borde_irregular(BOCA0, 0.026, 0.03, 7, 1.9),
                   borde_irregular(BOCA1, 0.026, 0.03, 7, 1.9), 0.0030, 2.0, frente=True, hueso="Torso")
    boca = parche("Boca", mat_garganta(BOCA0), loc_b, nor_b, elipse_boca(BOCA0), elipse_boca(BOCA1), 0.0065, 2.0,
                  frente=True, hueso="Torso")
    # lengua: forma de lengua (mas ancha atras, punta redonda) con surco central
    def lengua_f(dims, surco=False):
        A, B, cz = dims
        def f(r, t):
            x, z = math.cos(t), math.sin(t)
            ancho = A * (0.62 if not surco else 0.04)
            alto = B * (0.30 if not surco else 0.22)
            z2 = z * (1 + 0.25 * (z < 0))
            return (ancho * r * x * (1 - 0.15 * z), cz - B * 0.52 + alto * r * z2)
        return f
    lengua = parche("Lengua", M_LENGUA, loc_b, nor_b, lengua_f(BOCA0), lengua_f(BOCA1), 0.0090, 2.0,
                    frente=True, hueso="Torso")
    surco = parche("Lengua_surco", M_SURCO, loc_b, nor_b, lengua_f(BOCA0, True), lengua_f(BOCA1, True),
                   0.0097, 2.0, frente=True, hueso="Torso")
    # babas: hilos que cuelgan entre los dientes de arriba y los de abajo
    babas = []
    for xb, comba in ():           # desactivadas: se veian como cuchillas blancas
        def baba(dims, xb=xb, comba=comba):
            A, B, cz = dims
            h = math.sqrt(max(0.0, 1 - (xb / A) ** 2))
            S = (xb, cz + B * h * 0.78); E = (xb + comba * 0.5, cz - B * h * 0.72)
            def f(r, t):
                u = (1 - math.cos(t)) / 2
                grosor = 0.0016 * (0.5 + 1.0 * math.sin(math.pi * u) ** 0.5) * r * math.sin(t)
                x = S[0] + (E[0] - S[0]) * u + comba * math.sin(math.pi * u) + grosor
                return (x, S[1] + (E[1] - S[1]) * u)
            return f
        babas.append(parche("Baba", M_BABA, loc_b, nor_b, baba(BOCA0), baba(BOCA1), 0.0105, 2.0,
                            frente=True, hueso="Torso"))

    def forma_poligono(pts):
        """Convierte un poligono convexo en forma(r, t) para parche()."""
        cx = sum(p[0] for p in pts) / len(pts); cz = sum(p[1] for p in pts) / len(pts)
        lados = [(pts[i], pts[(i + 1) % len(pts)]) for i in range(len(pts))]
        largos = [math.dist(a, b) for a, b in lados]; per = sum(largos)
        def f(r, t):
            s = (t / (2 * math.pi)) % 1.0 * per
            for (a, b), L in zip(lados, largos):
                if s <= L or L == largos[-1] and (a, b) == lados[-1]:
                    u = s / L if L else 0
                    x, z = a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u
                    return (cx + (x - cx) * r, cz + (z - cz) * r)
                s -= L
            return (cx, cz)
        return f

    def diente_tri(dims, ang, ancho, largo):
        """Triangulo afilado con la base en el borde de la boca, apuntando hacia dentro."""
        A, B, cz = dims
        E = (A * math.cos(ang), cz + B * math.sin(ang))
        T = (-A * math.sin(ang), B * math.cos(ang)); lt = math.hypot(*T); T = (T[0] / lt, T[1] / lt)
        N = (-math.cos(ang) / A, -math.sin(ang) / B); ln = math.hypot(*N); N = (N[0] / ln, N[1] / ln)
        E = (E[0] - N[0] * 0.008, E[1] - N[1] * 0.008)            # que la base quede metida en la encia
        return [(E[0] - T[0] * ancho, E[1] - T[1] * ancho), (E[0] + T[0] * ancho, E[1] + T[1] * ancho),
                (E[0] + N[0] * largo, E[1] + N[1] * largo)]

    # dientes afilados en filas arriba y abajo + 4 colmillos largos
    dientes = []
    filas = []
    for k in range(9):
        a = math.radians(32 + k * (116 / 8)); filas.append(("sup", a, 0.017, 0.045))
        filas.append(("inf", -a, 0.016, 0.04))
    for a in (58, 122):
        filas.append(("colmillo_sup", math.radians(a), 0.026, 0.12))
        filas.append(("colmillo_inf", -math.radians(a + (6 if a < 90 else -6)), 0.022, 0.09))
    for i, (tipo, ang, w, L) in enumerate(filas):
        off = 0.0125 if "colmillo" in tipo else 0.0115
        if "colmillo" not in tipo:     # dientes desparejos: unos mas largos, otros mas cortos
            L *= rnd.uniform(0.7, 1.35); w *= rnd.uniform(0.85, 1.15)
            ang += math.radians(rnd.uniform(-3, 3))
        dientes.append(parche(f"Diente_{tipo}_{i}", M_DIENTE, loc_b, nor_b,
                              forma_poligono(diente_tri(BOCA0, ang, w, L)),
                              forma_poligono(diente_tri(BOCA1, ang, w, L)), off, 2.0, frente=True,
                              hueso="Torso"))
    RX_OJO, RZ_OJO = 50 / FACE_S, 31 / FACE_S
    # ojos blancos: blanco del ojo + pupila (mirando un poco abajo, cansado) + brillo
    ojos_obj = []
    for px in (1163, 1313):
        loc_o, nor_o = punto_cara(px, 234)
        fijo = lambda f: (f, f)
        # ojos totalmente blancos (sin pupila ni brillo), solo con venas
        forma = elipse(RX_OJO * 0.86, RZ_OJO * 0.84)
        ojos_obj.append(parche(f"Ojo_Blanco_{px}", M_OJO_BLANCO, loc_o, nor_o, forma, forma, 0.0030))
        # venas rojas: salen del borde del blanco hacia la pupila, onduladas y con ramitas
        rx, rz = RX_OJO * 0.86, RZ_OJO * 0.84
        def vena(S, E, ancho, amp, frec, fase):
            dx, dz = E[0] - S[0], E[1] - S[1]; L = math.hypot(dx, dz) or 1
            px_, pz_ = -dz / L, dx / L
            def f(r, t):
                u = (1 - math.cos(t)) / 2
                lado = math.sin(t) * r * ancho * (1 - 0.75 * u)
                ond = amp * math.sin(u * frec * math.pi + fase)
                return (S[0] + dx * u + px_ * (lado + ond), S[1] + dz * u + pz_ * (lado + ond))
            return f
        for v in range(8):
            phi = rnd.uniform(0, 2 * math.pi)
            if abs(math.sin(phi)) > 0.9: phi += 0.6        # menos arriba/abajo (ahi tapa el parpado)
            S = (rx * 0.97 * math.cos(phi), rz * 0.97 * math.sin(phi))
            k = rnd.uniform(0.15, 0.45)                    # sin pupila: las venas llegan mas al centro
            E = (S[0] * k, S[1] * k)
            f = vena(S, E, 0.0032, 0.004, rnd.uniform(2, 4), rnd.uniform(0, 6))
            ojos_obj.append(parche(f"Vena_{px}_{v}", M_VENA, loc_o, nor_o, f, f, 0.0034))
            M_ = ((S[0] + E[0]) / 2, (S[1] + E[1]) / 2)        # ramita desde la mitad
            g = rnd.choice((-1, 1)) * rnd.uniform(0.5, 0.9)
            Eb = (M_[0] + (E[1] - S[1]) * 0.35 * g * 0.5 + (E[0] - S[0]) * 0.25,
                  M_[1] - (E[0] - S[0]) * 0.35 * g * 0.5 + (E[1] - S[1]) * 0.25)
            fb = vena(M_, Eb, 0.0022, 0.002, 2.5, rnd.uniform(0, 6))
            ojos_obj.append(parche(f"Vena_{px}_{v}b", M_VENA, loc_o, nor_o, fb, fb, 0.0035))
    parpados = []
    for px in (1163, 1313):
        loc_o, nor_o = punto_cara(px, 234)
        parpados.append(parche(f"Parpado.{'R' if px < 1237 else 'L'}", M_PARPADO, loc_o, nor_o,
                               elipse(RX_OJO, 0.0, RZ_OJO), elipse(RX_OJO, RZ_OJO, 0.0), 0.005,
                               mat_linea=M_LINEA_OJO))

    def key_val(o, f, v):
        kb = o.data.shape_keys.key_blocks["Abrir"]
        kb.value = v; kb.keyframe_insert("value", frame=f + D)

    def boca_abierta(f, a):
        a = max(0.0, (a - 0.05) * 0.6) if a < 1.5 else a * 0.85   # siempre abierta; hablar solo la abre mas
        for o in (boca, lengua, encia, labio, surco, *babas): key_val(o, f, a)
        for d in dientes: key_val(d, f, a)

    def ojos(f, c):
        for p in parpados: key_val(p, f, c)

    pb = arm.pose.bones
    for b in pb: b.rotation_mode = 'XYZ'
    def rot(hueso, f, x=0, y=0, z=0):
        if hueso == "Cabeza":      # la boca grande une cabeza y pecho: la cabeza casi no se mueve sola
            x, y, z = 0.0, y * 0.3, z * 0.3
        elif hueso == "Pecho":     # el pecho apenas se inclina (si no, la boca se hunde en el cuerpo)
            x, y, z = x * 0.15, y * 0.15, z * 0.15
        pb[hueso].rotation_euler = (math.radians(x), math.radians(y), math.radians(z))
        pb[hueso].keyframe_insert("rotation_euler", frame=f + D)

    def hablar(inicio, silabas):
        f = inicio
        for dur, a in silabas:
            boca_abierta(f, 0.05)
            boca_abierta(f + dur // 2, a)
            f += dur
        boca_abierta(f, 0)
        return f

    def silabas(base):   # cada gorila habla con su propio ritmo
        return [(max(4, d + rnd.randint(-1, 2)), max(0.2, min(0.85, a + rnd.uniform(-0.15, 0.15))))
                for d, a in base]

    boca_abierta(1, 0); ojos(1, 0.15)
    # 1) suspiro
    rot("Pecho", 1, 0); rot("Pecho", 14, -5); rot("Pecho", 34, 6)
    rot("Cabeza", 1, 0); rot("Cabeza", 14, -6); rot("Cabeza", 34, 10, 0, 4)
    boca_abierta(10, 0.25); boca_abierta(20, 0.35); boca_abierta(30, 0)
    ojos(12, 0.15); ojos(22, 0.55); ojos(34, 0.3)
    # 2) habla lento
    f = hablar(38, silabas([(6, .55), (5, .35), (7, .7), (6, .4), (8, .6), (5, .3), (9, .75), (6, .45)]))
    rot("Cabeza", 50, 8, 0, -3); rot("Cabeza", 66, 11, 0, 3); rot("Cabeza", f, 9, 0, 0)
    rot("Pecho", 60, 4); rot("Pecho", f, 6)
    # 3) casi se duerme
    ojos(f + 2, 0.3); ojos(f + 9, 1.0); ojos(f + 16, 1.0); ojos(f + 24, 0.3)
    rot("Cabeza", f + 16, 15, 0, 2); rot("Cabeza", f + 24, 8, 0, 0)
    f2 = hablar(f + 26, silabas([(7, .5), (6, .3), (8, .65), (7, .35), (6, .5), (9, .6)]))
    ojos(f2 - 6, 0.25); rot("Pecho", f2, 7)
    # 4) bostezo
    yb = f2 + 4 + bostezo_extra
    rot("Cabeza", yb, 9, 0, 0); rot("Cabeza", yb + 12, -12, 0, -2); rot("Cabeza", yb + 22, -12, 0, -2)
    rot("Pecho", yb + 12, -4); rot("Pecho", yb + 22, -4)
    boca_abierta(yb, 0); boca_abierta(yb + 12, 1.8); boca_abierta(yb + 22, 1.8); boca_abierta(yb + 30, 0)
    ojos(yb + 10, 0.8); ojos(yb + 24, 0.85); ojos(yb + 32, 0.35)
    fin = max(FIN, yb + 34)
    rot("Cabeza", yb + 34, 12, 0, 3); rot("Pecho", yb + 34, 7)
    boca_abierta(fin, 0); ojos(fin, 0.35)
    # brazos colgando con un vaiven leve
    for lado, s in (("L", 1), ("R", -1)):
        for k, fr in enumerate(range(1, fin + 1, 48)):
            rot(f"Brazo.{lado}", fr, 2 * (-1) ** k, 0, s * (1 + (k % 2)))
    if arm.animation_data and arm.animation_data.action:
        arm.animation_data.action.name = f"Hablar_cansado_{arm.name}"
    return dict(boca=boca, lengua=lengua, parpados=parpados, extras=dientes + ojos_obj + [encia, labio, surco, *babas],
                f=f, yb=yb, fin=fin + D)


def render_video(nombre):
    ims = scene.render.image_settings
    if hasattr(ims, "media_type"):
        ims.media_type = 'VIDEO'
    ims.file_format = 'FFMPEG'
    scene.render.ffmpeg.format = 'MPEG4'
    scene.render.ffmpeg.codec = 'H264'
    scene.render.ffmpeg.constant_rate_factor = 'HIGH'
    scene.render.filepath = os.path.join(OUT, nombre)
    bpy.ops.render.render(animation=True)


if TODOS:
    # ---------- los 8 colores juntos ----------
    COLORES = ["negro", "morado", "verde", "azul", "rojo", "naranja", "rosa", "cafe"]
    rigs = [(bpy.data.objects["Gorila"], bpy.data.objects["Esqueleto"])]
    for c in COLORES[1:]:
        ruta = os.path.join(OUT, f"gorila_{c}.blend")
        with bpy.data.libraries.load(ruta, link=False) as (src, dst):
            dst.objects = ["Gorila", "Esqueleto"]
        g, a = dst.objects
        for o in (g, a): scene.collection.objects.link(o)
        g.name, a.name = f"Gorila_{c}", f"Esqueleto_{c}"
        rigs.append((g, a))
    rigs[0][0].name, rigs[0][1].name = "Gorila_negro", "Esqueleto_negro"

    # dos filas de 4; la de atras sobre una grada para que sus caras queden encima de las etiquetas
    ALTO_GRADA = 2.3
    pos = [(-4.8, 0, 0), (-1.6, 0, 0), (1.6, 0, 0), (4.8, 0, 0),
           (-3.2, 3.6, ALTO_GRADA), (0.0, 3.6, ALTO_GRADA), (3.2, 3.6, ALTO_GRADA), (6.4, 3.6, ALTO_GRADA)]
    orden = [5, 1, 2, 6, 4, 0, 3, 7]        # negro al centro atras, etc.

    # etiquetas de rango (texto -> color de la placa); cambia aqui quien lleva cual
    ETIQUETAS = {
        "OWNER":            (0.55, 0.30, 0.0),
        "MODERATOR":        (0.0, 0.10, 0.55),
        "CONTENT CREATOR":  (0.45, 0.0, 0.20),
        "JUNIOR MODERATOR": (0.04, 0.25, 0.08),
    }
    LINEAS = {"CONTENT CREATOR": "CONTENT\nCREATOR", "JUNIOR MODERATOR": "JUNIOR\nMODERATOR"}
    ROL = {"negro": "OWNER", "azul": "MODERATOR", "morado": "MODERATOR",
           "verde": "CONTENT CREATOR", "rosa": "CONTENT CREATOR",
           "naranja": "JUNIOR MODERATOR", "rojo": "JUNIOR MODERATOR",
           "cafe": "JUNIOR MODERATOR"}

    def mat_emision(nombre, rgb, fuerza=1.0):
        m = bpy.data.materials.new(nombre); m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*rgb, 1)
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = fuerza
        m.diffuse_color = (*rgb, 1)
        return m
    M_TEXTO = mat_emision("Etiqueta_texto", (1, 1, 1), 1.5)
    M_BORDE = mat_emision("Etiqueta_borde", (0.01, 0.01, 0.01), 0.0)
    mats_placa = {t: mat_emision(f"Etiqueta_{t}", c, 0.6) for t, c in ETIQUETAS.items()}
    for m in mats_placa.values():      # placa mate, que no se queme con las luces
        m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
        m.node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = 0.0

    def etiqueta(texto, padre, altura):
        """Placa redondeada con el rango, flotando sobre la cabeza (sigue al gorila)."""
        cu = bpy.data.curves.new(f"Txt_{texto}", 'FONT')
        cu.body = LINEAS.get(texto, texto); cu.align_x = 'CENTER'; cu.align_y = 'CENTER'
        cu.size = 0.2; cu.extrude = 0.008; cu.space_line = 0.9
        t = bpy.data.objects.new(f"Etiqueta_txt_{padre.name}", cu); scene.collection.objects.link(t)
        t.data.materials.append(M_TEXTO)
        t.rotation_euler = (math.radians(90), 0, 0)
        bpy.context.view_layer.update()
        ancho = t.dimensions.x + 0.34
        alto = t.dimensions.y + 0.22
        placas = []
        for nombre, mat, extra, dy in (("borde", M_BORDE, 0.04, 0.02), ("placa", mats_placa[texto], 0.0, 0.0)):
            bpy.ops.mesh.primitive_cube_add()
            p = bpy.context.object; p.name = f"Etiqueta_{nombre}_{padre.name}"
            p.scale = (ancho / 2 + extra, 0.02, alto / 2 + extra)
            p.location = (0, dy, 0)
            bv = p.modifiers.new("Redondeo", 'BEVEL'); bv.width = 0.1 + extra; bv.segments = 6
            bv.affect = 'EDGES'
            p.data.materials.append(mat)
            placas.append(p)
        t.location = (0, -0.035, -0.01)
        for o in (t, *placas):
            o.parent = padre
            o.location = o.location + Vector((0, -0.2, altura))
        return [t, *placas]

    fin_max = FIN
    for i, (g, a) in enumerate(rigs):
        D = i * 5                            # cada uno empieza un poco despues
        res = animar(g, a, D, random.Random(i), bostezo_extra=i * 3)   # bostezo contagioso
        fin_max = max(fin_max, res["fin"])
        x, y, z = pos[orden[i]]
        a.location = (x - 0.8, y, z)
        a.rotation_euler = (0, 0, math.atan2(x - 0.8, 22) * 0.6)   # mirando un poco hacia la camara
        etiqueta(ROL[COLORES[i]], a, g.get("cabeza_tope", 3.9) + 0.5)
    scene.frame_start, scene.frame_end = 1, fin_max + 6

    # grada para la fila de atras
    bpy.ops.mesh.primitive_cube_add(location=(0.8, 3.9, ALTO_GRADA / 2))
    grada = bpy.context.object; grada.name = "Grada"
    grada.scale = (7.6, 1.6, ALTO_GRADA / 2)
    bv = grada.modifiers.new("Redondeo", 'BEVEL'); bv.width = 0.08; bv.segments = 3
    grada.data.materials.append(material("Grada", (0.012, 0.012, 0.015), 0.9, 0.1))

    # luz pareja para todo el grupo
    sol = bpy.data.lights.new("Sol_grupo", 'SUN'); sol.energy = 2.2
    so = bpy.data.objects.new("Sol_grupo", sol); scene.collection.objects.link(so)
    so.rotation_euler = (math.radians(55), 0, math.radians(25))
    cam.location = (0, -22, 6.4); cam.data.lens = 44
    tgt.location = (-0.3, 1.6, 3.4)
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.eevee.taa_render_samples = 16

    if "prueba" in argv[2:]:
        for fr in (50, 150, 210):
            scene.frame_set(fr)
            scene.render.filepath = os.path.join(OUT, f"prueba_todos_{fr:03d}.png")
            bpy.ops.render.render(write_still=True)
        print("LISTO prueba"); raise SystemExit
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "gorilas_hablando.blend"))
    render_video("gorilas_hablando.mp4")
    print("LISTO video"); raise SystemExit

if MODO in ("caminar", "correr"):
    # ---------- en dos pies, con la cara de monstruo ----------
    #   caminar: pasos con los pies, los brazos cuelgan y se ARRASTRAN por el suelo
    #   correr:  zancadas con vuelo, los brazos van LEVANTADOS por encima de la cabeza
    CORRER = MODO == "correr"
    gor = bpy.data.objects["Gorila"]; arm = bpy.data.objects["Esqueleto"]
    res = animar(gor, arm)
    arm.animation_data_clear()
    for b in arm.pose.bones:
        b.rotation_mode = 'XYZ'; b.rotation_euler = (0, 0, 0); b.location = (0, 0, 0)
    for o in [res["boca"], res["lengua"], *res["parpados"], *res["extras"]]:
        sk = o.data.shape_keys
        if sk:
            sk.animation_data_clear(); sk.key_blocks["Abrir"].value = 0.0
    for p in res["parpados"]:
        p.data.shape_keys.key_blocks["Abrir"].value = 0.22
    cam.animation_data_clear(); tgt.animation_data_clear()

    if CORRER:
        # carrera de verdad: pasos rapidos, zancadas largas, poco tiempo en el suelo y vuelo entre pasos
        T, APOYO, ZANCADA, FIN_ANIM, ALTO_PIE = 12, 0.30, 2.3, 96, 0.75
    else:
        T, APOYO, ZANCADA, FIN_ANIM, ALTO_PIE = 32, 0.62, 0.75, 120, 0.22
    FASE_PIE = {"Espinilla.L": 0.0, "Espinilla.R": 0.5}
    VEL = ZANCADA / (APOYO * T)                 # el pie apoyado no patina
    scene.frame_start, scene.frame_end = 1, FIN_ANIM

    # IK de 2 huesos: pies (muslo+espinilla) y manos (brazo+antebrazo)
    objetivos = {}
    for hueso in ("Espinilla.L", "Espinilla.R", "Antebrazo.L", "Antebrazo.R"):
        e = bpy.data.objects.new(f"IK_{hueso}", None); scene.collection.objects.link(e)
        e.empty_display_size = 0.2
        c = arm.pose.bones[hueso].constraints.new('IK'); c.target = e; c.chain_count = 2
        objetivos[hueso] = (e, arm.data.bones[hueso].tail_local.copy())

    def paso(u):
        """Pie respecto al cuerpo (delante +) y altura del arco, segun la fase."""
        if u < APOYO:
            return ZANCADA / 2 - ZANCADA * (u / APOYO), 0.0
        v = (u - APOYO) / (1 - APOYO); s = v * v * (3 - 2 * v)
        # al correr el talon sube pronto (patada hacia atras) y la rodilla adelanta
        alto = math.sin(math.pi * v) ** (0.7 if CORRER else 1.0)
        return -ZANCADA / 2 + ZANCADA * s, alto

    for fr in range(1, FIN_ANIM + 1):
        cuerpo_y = -VEL * fr
        ciclo = fr / T
        if CORRER:
            bob = 0.28 * abs(math.sin(2 * math.pi * ciclo)) - 0.06      # salta en cada zancada (vuelo)
            pitch = 16.0 + 3 * math.sin(4 * math.pi * ciclo)             # bien inclinado hacia delante
            roll = 3.5 * math.sin(2 * math.pi * ciclo)
        else:
            bob = 0.045 * math.cos(4 * math.pi * ciclo)
            pitch = 3.0
            roll = 4.0 * math.sin(2 * math.pi * ciclo)                  # se balancea de lado a lado
        arm.location = (0, cuerpo_y, 0.06 + bob); arm.keyframe_insert("location", frame=fr)
        arm.rotation_euler = (math.radians(pitch), math.radians(roll), math.radians(roll * 0.5))
        arm.keyframe_insert("rotation_euler", frame=fr)
        # pies
        for hueso, fase in FASE_PIE.items():
            e, rp = objetivos[hueso]
            rel, alto = paso((ciclo + fase) % 1.0)
            e.location = (rp.x, rp.y + cuerpo_y - rel, rp.z + ALTO_PIE * alto)
            e.keyframe_insert("location", frame=fr)
        # brazos
        for hueso, s in (("Antebrazo.L", 1), ("Antebrazo.R", -1)):
            e, rp = objetivos[hueso]
            vaiven = math.sin(2 * math.pi * ciclo + (0 if s > 0 else math.pi))
            if CORRER and s > 0:     # brazo izquierdo: abajo, colgando y balanceandose
                e.location = (rp.x + 0.05, rp.y + cuerpo_y + 0.25 * vaiven, rp.z + 0.25 + 0.08 * abs(vaiven))
            elif CORRER:             # brazo derecho: estirado al frente, a media altura, como para agarrar
                e.location = (-0.45 + 0.06 * vaiven, cuerpo_y - 1.9 - 0.12 * vaiven,
                              2.15 + 0.12 * math.sin(4 * math.pi * ciclo))
            else:        # colgando y arrastrando: siguen al cuerpo, a ras del suelo y un poco atras
                e.location = (rp.x + 0.04 * vaiven, rp.y + cuerpo_y + 0.35 + 0.1 * vaiven,
                              rp.z - 0.06 + 0.02 * abs(vaiven))
            e.keyframe_insert("location", frame=fr)

    if CORRER:   # la mano estirada abre y cierra los dedos, como queriendo agarrar algo
        pbs = arm.pose.bones
        for fr in range(1, FIN_ANIM + 1, 4):
            g = 0.5 - 0.5 * math.cos(2 * math.pi * fr / 24)        # 0 abierta .. 1 casi cerrada
            for k in (1, 2, 3):
                for nom, ang in ((f"Dedo{k}.R", 10 + 45 * g), (f"Dedo{k}_punta.R", 10 + 55 * g)):
                    pbs[nom].rotation_euler = (math.radians(ang), 0, 0)
                    pbs[nom].keyframe_insert("rotation_euler", frame=fr)
            pbs["Mano.R"].rotation_euler = (math.radians(-35), 0, 0)   # palma hacia delante
            pbs["Mano.R"].keyframe_insert("rotation_euler", frame=fr)

    # suelo de cuadros y camara que sigue al gorila de lado
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, -40, -0.02))
    suelo = bpy.context.object; suelo.name = "Suelo"
    ms = material("Suelo", (0.05, 0.05, 0.06), 0.9, 0.1); nt = ms.node_tree
    chk = nt.nodes.new("ShaderNodeTexChecker"); chk.inputs["Scale"].default_value = 100.0
    chk.inputs["Color1"].default_value = (0.06, 0.06, 0.07, 1); chk.inputs["Color2"].default_value = (0.035, 0.035, 0.04, 1)
    nt.links.new(chk.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    suelo.data.materials.append(ms)
    seguidor = bpy.data.objects.new("Seguidor", None); scene.collection.objects.link(seguidor)
    for fr in range(1, FIN_ANIM + 1):
        seguidor.location = (0, -VEL * fr, 0); seguidor.keyframe_insert("location", frame=fr)
    cam.parent = seguidor; tgt.parent = seguidor
    cam.location = (10.0, -6.5, 3.6); tgt.location = (0, -0.8 if CORRER else -0.4, 2.0 if CORRER else 1.9); cam.data.lens = 33 if CORRER else 36
    for luz in [o for o in scene.objects if o.type == 'LIGHT']:
        luz.parent = seguidor
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.eevee.taa_render_samples = 24
    nombre = "gorila_corriendo" if CORRER else "gorila_caminando"
    if "prueba" in argv[2:]:
        for fr in (8, 16, 24):
            scene.frame_set(fr)
            scene.render.filepath = os.path.join(OUT, f"prueba_{nombre}_{fr:03d}.png")
            bpy.ops.render.render(write_still=True)
        print("LISTO prueba"); raise SystemExit
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"{nombre}.blend"))
    render_video(f"{nombre}.mp4")
    print("LISTO", nombre); raise SystemExit

if MODO == "morder":
    # ---------- susto en primera persona: quieto, agarra al jugador (la camara) y lo muerde ----------
    gor = bpy.data.objects["Gorila"]; arm = bpy.data.objects["Esqueleto"]
    res = animar(gor, arm)
    arm.animation_data_clear()
    pbs = arm.pose.bones
    for b in pbs:
        b.rotation_mode = 'XYZ'; b.rotation_euler = (0, 0, 0); b.location = (0, 0, 0)
    piezas = [res["boca"], res["lengua"], *res["parpados"], *res["extras"]]
    for o in piezas:
        if o.data.shape_keys: o.data.shape_keys.animation_data_clear()
    cam.animation_data_clear(); tgt.animation_data_clear()
    FIN_ANIM = 185
    scene.render.fps = 30
    scene.frame_start, scene.frame_end = 1, FIN_ANIM
    boca_partes = [res["boca"], res["lengua"]] + [o for o in res["extras"]
                   if o.name.startswith(("Encia", "Labio", "Lengua_surco", "Diente_"))]

    def kv(objs, f, v):
        for o in objs:
            kb = o.data.shape_keys.key_blocks["Abrir"]; kb.value = v; kb.keyframe_insert("value", frame=f)

    def kp(nombre, f, x=0, y=0, z=0):
        pbs[nombre].rotation_euler = (math.radians(x), math.radians(y), math.radians(z))
        pbs[nombre].keyframe_insert("rotation_euler", frame=f)

    # el jugador: camara a la altura de la cara, mirando al gorila
    # (la camara va dentro de un vacio "Jugador" para poder lanzarlo dando vueltas;
    #  Damped Track mira al objetivo sin bloquear el giro)
    CAM_Y = -6.5
    jugador = bpy.data.objects.new("Jugador", None); scene.collection.objects.link(jugador)
    jugador.location = (0.0, CAM_Y, 3.0); jugador.rotation_mode = 'XYZ'
    for c in list(cam.constraints): cam.constraints.remove(c)
    cam.parent = jugador; cam.location = (0, 0, 0); cam.rotation_euler = (0, 0, 0); cam.data.lens = 32
    dt = cam.constraints.new('DAMPED_TRACK'); dt.target = tgt; dt.track_axis = 'TRACK_NEGATIVE_Z'
    tgt.location = (0.0, 0.0, 2.9)
    def kj(f, loc=None, rol=None):
        if loc is not None: jugador.location = loc; jugador.keyframe_insert("location", frame=f)
        if rol is not None:
            jugador.rotation_euler = (0, math.radians(rol), 0); jugador.keyframe_insert("rotation_euler", frame=f)
    def kt(f, loc):
        tgt.location = loc; tgt.keyframe_insert("location", frame=f)
    kj(1, (0.0, CAM_Y, 3.0), 0); kj(106, (0.0, CAM_Y, 3.0), 0)
    kt(1, (0.0, 0.0, 2.9)); kt(80, (0.0, -2.0, 2.95)); kt(106, (0.0, -3.0, 3.0))

    # IK en las manos para estirar los brazos hacia el jugador
    ik = {}
    for lado, s in (("L", 1), ("R", -1)):
        e = bpy.data.objects.new(f"IK_mano.{lado}", None); scene.collection.objects.link(e)
        c = pbs[f"Antebrazo.{lado}"].constraints.new('IK'); c.target = e; c.chain_count = 2
        ik[lado] = (e, arm.data.bones[f"Antebrazo.{lado}"].tail_local.copy(), s)

    # 1) quieto, respirando, mirando fijo (1-40)
    for f in range(1, 45, 4):
        r = math.sin(f / 40 * 2 * math.pi * 1.5)
        arm.location = (0, 0, 0.03 * r); arm.keyframe_insert("location", frame=f)
        arm.rotation_euler = (0, 0, 0); arm.keyframe_insert("rotation_euler", frame=f)
        kv(boca_partes, f, 0.15 + 0.12 * (r + 1) / 2)          # la boca "respira"
    kv(res["parpados"], 1, 0.22); kv(res["parpados"], 40, 0.22)
    kv(res["parpados"], 50, 0.0)                               # abre bien los ojos
    for lado, (e, rp, s) in ik.items():
        e.location = rp; e.keyframe_insert("location", frame=1); e.keyframe_insert("location", frame=40)
        for k in (1, 2, 3):
            kp(f"Dedo{k}.{lado}", 1, 0); kp(f"Dedo{k}.{lado}", 52, 0)
            kp(f"Dedo{k}_punta.{lado}", 1, 0); kp(f"Dedo{k}_punta.{lado}", 52, 0)

    # 2) AGARRE NUEVO: las manos entran por los dos lados, con las palmas hacia dentro,
    #    se cierran sobre el jugador (como sujetandolo de los hombros) y lo jalan hacia la boca
    TIRON = 1.3                                         # cuanto jala al jugador hacia el
    kj(66, (0.0, CAM_Y, 3.0), 0); kj(88, (0.0, CAM_Y + TIRON, 2.95), 0); kj(106, (0.0, CAM_Y + TIRON, 2.95), 0)
    for lado, (e, rp, s) in ik.items():
        e.location = (1.35 * s, -2.6, 2.3); e.keyframe_insert("location", frame=50)          # abre los brazos a los lados
        e.location = (1.25 * s, CAM_Y + 1.3, 2.75); e.keyframe_insert("location", frame=60)  # rodea al jugador
        e.location = (0.72 * s, CAM_Y + 1.0, 2.75); e.keyframe_insert("location", frame=66)  # aprieta
        e.location = (0.72 * s, CAM_Y + 1.0 + TIRON, 2.7); e.keyframe_insert("location", frame=88)   # lo jala
        e.location = (0.74 * s, CAM_Y + 1.05 + TIRON, 2.72); e.keyframe_insert("location", frame=106)
        # palma mirando hacia dentro (hacia el jugador)
        kp(f"Mano.{lado}", 44, 0, 0, 0); kp(f"Mano.{lado}", 58, 20, 75 * s, 0); kp(f"Mano.{lado}", 110, 20, 75 * s, 0)
        kp(f"Mano.{lado}", 118, 0, 0, 0)
        for k in (1, 2, 3):                                     # dedos abiertos al venir, cerrados al apretar
            kp(f"Dedo{k}.{lado}", 58, -10); kp(f"Dedo{k}_punta.{lado}", 58, -5)
            kp(f"Dedo{k}.{lado}", 66, 70); kp(f"Dedo{k}_punta.{lado}", 66, 80)
            kp(f"Dedo{k}.{lado}", 110, 70); kp(f"Dedo{k}_punta.{lado}", 110, 80)
            kp(f"Dedo{k}.{lado}", 116, 0); kp(f"Dedo{k}_punta.{lado}", 116, 0)   # lo suelta
    arm.location = (0, -0.4, 0.05); arm.keyframe_insert("location", frame=60)
    arm.rotation_euler = (math.radians(6), 0, 0); arm.keyframe_insert("rotation_euler", frame=60)

    # 3) lo acerca y abre la boca al maximo (66-90)
    kv(boca_partes, 44, 0.25); kv(boca_partes, 62, 0.6)
    kv(boca_partes, 84, 2.0); kv(boca_partes, 90, 2.0)
    arm.location = (0, -1.2, 0.15); arm.keyframe_insert("location", frame=74)
    arm.location = (0, -3.5, 0.40); arm.keyframe_insert("location", frame=90)   # boca a la altura de los ojos
    arm.rotation_euler = (math.radians(14), 0, 0); arm.keyframe_insert("rotation_euler", frame=90)
    # 4) MORDIDA: cierra la boca de golpe (90-96), sacude y vuelve a morder
    kv(boca_partes, 95, 0.05); kv(boca_partes, 101, 1.4); kv(boca_partes, 106, 0.0)
    arm.location = (0, -3.85, 0.36); arm.keyframe_insert("location", frame=95)
    arm.location = (0, -3.65, 0.40); arm.keyframe_insert("location", frame=101)
    arm.location = (0, -3.9, 0.36); arm.keyframe_insert("location", frame=106)

    # 5) LO TIRA: gira el cuerpo y lanza al jugador hacia un lado (106-118)
    arm.rotation_euler = (math.radians(14), 0, 0); arm.keyframe_insert("rotation_euler", frame=106)
    arm.rotation_euler = (math.radians(6), 0, math.radians(-30)); arm.keyframe_insert("rotation_euler", frame=114)
    arm.rotation_euler = (0, 0, math.radians(-10)); arm.keyframe_insert("rotation_euler", frame=124)
    for lado, (e, rp, s) in ik.items():          # brazos: barren hacia un lado a media altura (sin subirlos)
        e.location = (0.86 * s + 1.4, CAM_Y + 1.6 + TIRON, 2.5); e.keyframe_insert("location", frame=114)
        e.location = (rp.x, rp.y - 3.0, rp.z + 0.1); e.keyframe_insert("location", frame=128)   # vuelven abajo
    # el jugador sale volando dando vueltas y cae al suelo de lado
    kj(110, (0.6, CAM_Y + TIRON - 0.6, 3.4), 40)
    kj(122, (3.6, CAM_Y - 4.5, 5.2), 330)
    kj(134, (6.0, CAM_Y - 8.5, 0.35), 700)
    kj(138, (6.3, CAM_Y - 9.2, 0.7), 725)
    kj(144, (6.5, CAM_Y - 9.6, 0.3), 734)
    kj(FIN_ANIM, (6.5, CAM_Y - 9.6, 0.3), 734)   # queda tirado, con la vista un poco ladeada
    kt(116, (2.0, -6.0, 6.0)); kt(126, (8.0, -16.0, 1.0))          # la vista da vueltas (cielo, suelo...)
    kt(136, (2.0, -6.0, 1.2)); kt(146, (0.0, -4.0, 2.6))           # tirado en el suelo, mira al gorila
    # 6) el gorila ruge (con los brazos ABAJO, colgando) y se acerca (146-185)
    arm.location = (0, -3.6, 0.32); arm.keyframe_insert("location", frame=118)
    arm.location = (0, -4.0, 0.05); arm.keyframe_insert("location", frame=146)
    arm.rotation_euler = (math.radians(-6), 0, 0); arm.keyframe_insert("rotation_euler", frame=150)
    for lado, (e, rp, s) in ik.items():          # manos a ras del suelo, siguiendo al cuerpo
        e.location = (rp.x, rp.y - 4.0, rp.z + 0.05); e.keyframe_insert("location", frame=146)
        e.location = (rp.x + 0.05 * s, rp.y - 4.0, rp.z + 0.08); e.keyframe_insert("location", frame=166)
        e.location = (rp.x, rp.y - 7.0, rp.z + 0.05); e.keyframe_insert("location", frame=FIN_ANIM)
    kv(boca_partes, 118, 0.3); kv(boca_partes, 146, 0.4); kv(boca_partes, 154, 2.0); kv(boca_partes, 170, 2.0)
    kv(boca_partes, FIN_ANIM, 1.0)
    arm.location = (0, -4.0, 0.05); arm.keyframe_insert("location", frame=166)
    arm.location = (0, -7.0, 0.05); arm.keyframe_insert("location", frame=FIN_ANIM)
    arm.rotation_euler = (math.radians(10), 0, 0); arm.keyframe_insert("rotation_euler", frame=FIN_ANIM)
    kt(FIN_ANIM, (0.0, -7.0, 2.8))

    # temblor de camara: al agarrarlo, al morderlo, al caer y con el rugido
    rnd = random.Random(7)
    for f in list(range(60, 108, 2)) + list(range(134, 146, 2)) + list(range(152, 172, 2)):
        fuerza = 0.03 if f < 90 else (0.09 if f < 108 else 0.05)
        cam.location = (rnd.uniform(-fuerza, fuerza), rnd.uniform(-fuerza, fuerza) * 0.5, rnd.uniform(-fuerza, fuerza))
        cam.keyframe_insert("location", frame=f)
    for f in (108, 132, 146, 172):
        cam.location = (0, 0, 0); cam.keyframe_insert("location", frame=f)

    # suelo (para que se note el vuelo y la caida)
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, -20, -0.02))
    suelo = bpy.context.object; suelo.name = "Suelo"
    ms = material("Suelo", (0.05, 0.05, 0.06), 0.9, 0.1); nts = ms.node_tree
    chk = nts.nodes.new("ShaderNodeTexChecker"); chk.inputs["Scale"].default_value = 100.0
    chk.inputs["Color1"].default_value = (0.06, 0.06, 0.07, 1); chk.inputs["Color2"].default_value = (0.03, 0.03, 0.035, 1)
    nts.links.new(chk.outputs["Color"], nts.nodes["Principled BSDF"].inputs["Base Color"])
    suelo.data.materials.append(ms)

    # destello rojo en la mordida y despues negro
    bpy.ops.mesh.primitive_plane_add(size=1.0)
    velo = bpy.context.object; velo.name = "Destello"
    velo.parent = cam; velo.location = (0, 0, -0.2); velo.rotation_euler = (0, 0, 0)
    velo.scale = (0.5, 0.3, 1)
    mv = material("Destello", (0, 0, 0), 1.0, 0.0)
    bv = mv.node_tree.nodes["Principled BSDF"]
    mv.surface_render_method = 'BLENDED'
    def k_velo(f, color, alfa, emi):
        bv.inputs["Emission Color"].default_value = (*color, 1); bv.inputs["Emission Color"].keyframe_insert("default_value", frame=f)
        bv.inputs["Emission Strength"].default_value = emi; bv.inputs["Emission Strength"].keyframe_insert("default_value", frame=f)
        bv.inputs["Alpha"].default_value = alfa; bv.inputs["Alpha"].keyframe_insert("default_value", frame=f)
    k_velo(1, (0.8, 0, 0), 0.0, 0.0); k_velo(94, (0.8, 0, 0), 0.0, 0.0)
    k_velo(96, (0.9, 0, 0), 0.75, 1.2); k_velo(100, (0.6, 0, 0), 0.25, 0.8)
    k_velo(103, (0.9, 0, 0), 0.7, 1.2); k_velo(112, (0.8, 0, 0), 0.0, 0.0)
    k_velo(134, (0.8, 0, 0), 0.0, 0.0); k_velo(135, (0.9, 0, 0), 0.5, 1.0); k_velo(140, (0.8, 0, 0), 0.0, 0.0)  # golpe al caer
    k_velo(170, (0, 0, 0), 0.0, 0.0); k_velo(182, (0, 0, 0), 1.0, 0.0)                                    # fundido a negro
    velo.data.materials.append(mv)

    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.eevee.taa_render_samples = 24
    if "prueba" in argv[2:]:
        for fr in (86, 90, 95):
            scene.frame_set(fr)
            scene.render.filepath = os.path.join(OUT, f"prueba_mordida_{fr:03d}.png")
            bpy.ops.render.render(write_still=True)
        print("LISTO prueba"); raise SystemExit
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "gorila_mordida.blend"))
    render_video("gorila_mordida.mp4")
    print("LISTO mordida"); raise SystemExit

if MODO == "foto":
    # ---------- imagen fija: sin animacion, todo en reposo ----------
    gor = bpy.data.objects["Gorila"]; arm = bpy.data.objects["Esqueleto"]
    res = animar(gor, arm)
    arm.animation_data_clear()
    for b in arm.pose.bones:
        b.rotation_mode = 'XYZ'; b.rotation_euler = (0, 0, 0); b.location = (0, 0, 0)
    piezas = [res["boca"], res["lengua"], *res["parpados"], *res["extras"]]
    for o in piezas:
        sk = o.data.shape_keys
        if sk:
            sk.animation_data_clear()
            sk.key_blocks["Abrir"].value = 0.0
    for p in res["parpados"]:
        p.data.shape_keys.key_blocks["Abrir"].value = 0.22      # mirada pesada
    scene.frame_set(1)
    scene.eevee.taa_render_samples = 64
    cam.animation_data_clear(); tgt.animation_data_clear()
    for nombre, cam_loc, tgt_loc, lens, res_xy in (
            ("gorila_monstruo.png", (2.2, -13.5, 2.6), (0, 0, 2.0), 70, (1200, 1350)),
            ("gorila_monstruo_cara.png", (0.7, -6.0, 3.3), (0, -0.2, 3.0), 70, (1200, 1350))):
        cam.location = cam_loc; tgt.location = tgt_loc; cam.data.lens = lens
        scene.render.resolution_x, scene.render.resolution_y = res_xy
        scene.render.filepath = os.path.join(OUT, nombre)
        bpy.ops.render.render(write_still=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "gorila_monstruo.blend"))
    print("LISTO foto"); raise SystemExit

# ---------- un solo gorila ----------
gor = bpy.data.objects["Gorila"]
arm = bpy.data.objects["Esqueleto"]
scene.frame_start, scene.frame_end = 1, FIN
res = animar(gor, arm)
f, yb = res["f"], res["yb"]
boca, lengua, parpados = res["boca"], res["lengua"], res["parpados"]
if arm.animation_data and arm.animation_data.action:
    arm.animation_data.action.name = "Hablar_cansado"

# camara: empieza de cuerpo entero (se ven las piernas), se acerca mientras habla
# y queda cerca de la cara en el bostezo (se ven los dientes)
scene.render.resolution_x, scene.render.resolution_y = 900, 1012
scene.eevee.taa_render_samples = 24
cam.data.lens = 70
def plano(fr, cam_loc, tgt_loc):
    cam.location = cam_loc; cam.keyframe_insert("location", frame=fr)
    tgt.location = tgt_loc; tgt.keyframe_insert("location", frame=fr)
plano(1, (2.4, -14.5, 2.6), (0, 0, 1.95))
plano(30, (2.4, -14.5, 2.6), (0, 0, 1.95))
plano(95, (1.5, -9.5, 3.1), (0, -0.1, 2.7))
plano(yb - 6, (0.9, -6.2, 3.4), (0, -0.2, 3.15))
plano(FIN, (0.9, -6.2, 3.4), (0, -0.2, 3.15))

if SOLO_PRUEBA:      # fotogramas sueltos para revisar
    # con la camara animada: cuerpo entero, hablando, ojos cerrados, bostezo de cerca
    for fr in (10, 47, f + 12, yb - 10, yb + 16):
        scene.frame_set(fr)
        scene.render.filepath = os.path.join(OUT, f"prueba_{fr:03d}.png")
        bpy.ops.render.render(write_still=True)
    print("LISTO prueba"); raise SystemExit

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "gorila_hablando.blend"))

bpy.ops.object.select_all(action='DESELECT')
for o in (gor, arm, boca, lengua, *parpados, *res["extras"]): o.select_set(True)
bpy.context.view_layer.objects.active = arm
gor.modifiers["Contorno"].show_viewport = False
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, "gorila_hablando.glb"), use_selection=True,
                          export_animations=True)
gor.modifiers["Contorno"].show_viewport = True
render_video("gorila_hablando.mp4")
print("LISTO video")
