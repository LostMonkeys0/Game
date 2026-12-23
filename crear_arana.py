# La araña de las minas: cuerpo negro, cabeza partida, boca vertical con dientes hasta el pecho y diez patas.
# Hecha a partir de la lámina de referencia (frente, lado, atrás, arriba y detalle).
# blender -b --factory-startup --python crear_arana.py -- <carpeta de salida>
#   -> Arana.fbx (malla, esqueleto, forma "Abrir" y 7 animaciones), Arana_pelo.png, Arana_pecho.png y previa_Arana.png
# Medidas en metros. En Blender mira hacia -Y; aquí se escribe (x, f, z) con f = hacia delante.
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix, Quaternion, Euler

SALIDA = sys.argv[sys.argv.index("--") + 1]
os.makedirs(SALIDA, exist_ok=True)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc = bpy.context.scene; sc.render.fps = 30

def P(x, f, z): return Vector((x, -f, z))

# ------------------------------------------------------------------ texturas pixeladas
def textura(nombre, base, var, manchas, semilla):
    rng = np.random.default_rng(semilla); n = 64
    r = rng.normal(0, 1, (n, n))
    g = np.fft.irfft2(np.fft.rfft2(rng.normal(0, 1, (n, n))) / (0.03 + np.hypot(np.fft.fftfreq(n)[:, None], np.fft.rfftfreq(n)[None])), s=(n, n)); g /= g.std()
    v = np.clip(base + var * r + manchas * g, 0.01, 1)
    a = np.ones((n, n, 4), np.float32); a[..., 0] = v * 1.02; a[..., 1] = v * 0.98; a[..., 2] = v * 1.02
    im = bpy.data.images.new(nombre, n, n); im.pixels.foreach_set(a.ravel().astype(np.float32))
    im.filepath_raw = os.path.join(SALIDA, nombre + ".png"); im.file_format = 'PNG'; im.save(); return im
pelo = textura("Arana_pelo", 0.105, 0.010, 0.020, 3)
pecho = textura("Arana_pecho", 0.33, 0.022, 0.045, 4)

def material(nombre, color, img=None, brillo=0):
    m = bpy.data.materials.new(nombre); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1); b.inputs["Roughness"].default_value = 0.85
    if img:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img; t.interpolation = 'Closest'
        m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    if brillo: b.inputs["Emission Color"].default_value = (*color, 1); b.inputs["Emission Strength"].default_value = brillo
    return m
MATS = [material("Pelo", (1, 1, 1), pelo), material("Cara", (1, 1, 1), pecho), material("Dientes", (0.17, 0.16, 0.17)),
        material("Negro", (0.003, 0.003, 0.003)), material("Ojo_brillo", (0.92, 0.9, 1.0), None, 4)]
PELO, CARA, DIENTE, NEGRO, OJO = range(5)

# ------------------------------------------------------------------ malla
bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UV")
pesos = {}          # vértice -> {hueso: peso}
abre = {}           # vértice -> desplazamiento de la forma "Abrir"

def registrar(vs, hueso):
    for v in vs: pesos[v] = dict(hueso) if isinstance(hueso, dict) else {hueso: 1.0}

def tubo(pts, radios, mat, huesos, lados=6, aplastar=1.0):
    """Anillos a lo largo de pts; radios = r o (rx, rz); huesos = uno por anillo."""
    anillos = []; ref = None
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if ref is None: ref = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
        a = (ref - d * ref.dot(d)).normalized(); b = d.cross(a); ref = a
        ra, rb = radios[i] if isinstance(radios[i], tuple) else (radios[i], radios[i])
        vs = [bm.verts.new(p + a * math.cos(2 * math.pi * (k + 0.5) / lados) * rb + b * math.sin(2 * math.pi * (k + 0.5) / lados) * ra) for k in range(lados)]
        registrar(vs, huesos[i]); anillos.append(vs)
    fs = []
    for r0, r1 in zip(anillos, anillos[1:]):
        for k in range(lados): fs.append(bm.faces.new((r0[k], r0[(k + 1) % lados], r1[(k + 1) % lados], r1[k])))
    fs.append(bm.faces.new(anillos[0][::-1])); fs.append(bm.faces.new(anillos[-1]))
    for f in fs: f.material_index = mat
    return anillos

def bola(c, r, mat, hueso, seg=10, ani=7, corte=None):
    """Elipsoide de pocas caras. corte=(lado, hueco): solo esa mitad, cerrada por dentro en negro."""
    b2 = bmesh.new(); bmesh.ops.create_uvsphere(b2, u_segments=seg, v_segments=ani, radius=1)
    for v in b2.verts: v.co = Vector((v.co.x * r[0], v.co.y * r[1], v.co.z * r[2])) + c
    if corte:
        s, h = corte
        g = bmesh.ops.bisect_plane(b2, geom=b2.verts[:] + b2.edges[:] + b2.faces[:], plane_co=Vector((s * h, 0, 0)), plane_no=Vector((-s, 0, 0)), clear_outer=True)
        bordes = [e for e in g['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
        tapa = bmesh.ops.contextual_create(b2, geom=bordes)['faces']
        for f in tapa: f.material_index = 1
    mapa = {v: bm.verts.new(v.co) for v in b2.verts}; registrar(mapa.values(), hueso)
    for f in b2.faces:
        nf = bm.faces.new([mapa[v] for v in f.verts]); nf.material_index = NEGRO if f.material_index == 1 else mat
    b2.free(); return list(mapa.values())

def placa(frente, fondo, mat, hueso):
    """Pieza maciza a partir de tiras de cuadros [(interior, exterior), ...], con grosor hacia atrás."""
    vs = []
    for a, b in frente:
        vs.append([bm.verts.new(q) for q in (a, b, b + Vector((0, fondo, 0)), a + Vector((0, fondo, 0)))])
    for f in vs: registrar(f, hueso)
    fs = [bm.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k])) for r0, r1 in zip(vs, vs[1:]) for k in range(4)]
    fs += [bm.faces.new(vs[0][::-1]), bm.faces.new(vs[-1])]
    for f in fs: f.material_index = mat
    return [v for f in vs for v in f]

# tronco (pecho delante) y abdomen
tubo([P(0, .235, 1.07), P(0, .13, 1.07), P(0, -.06, 1.09), P(0, -.26, 1.12)], [(.12, .17), (.21, .27), (.27, .33), (.25, .28)], PELO, ["Cuerpo"] * 4, 10)
tubo([P(0, -.20, 1.12), P(0, -.36, 1.15), P(0, -.60, 1.17), P(0, -.84, 1.13), P(0, -1.02, 1.07)],
     [(.22, .24), (.32, .33), (.345, .36), (.28, .28), (.10, .11)], PELO, ["Cuerpo", "Abdomen", "Abdomen", "Abdomen", "Abdomen"], 10)
# cuello y lomo
tubo([P(0, -.10, 1.30), P(0, .10, 1.45)], [(.20, .13), (.14, .12)], PELO, ["Cuerpo", "Cabeza"], 8)

# borde de la boca: baja de los ojos al final del pecho (x, f, z)
BOCA = [(.050, .385, 1.50), (.066, .392, 1.40), (.074, .380, 1.30), (.062, .355, 1.19), (.050, .325, 1.08), (.038, .285, .96), (.020, .230, .85), (.004, .175, .765)]
def en_boca(t):
    t = min(max(t, 0), 1) * (len(BOCA) - 1); i = min(int(t), len(BOCA) - 2); k = t - i
    return [BOCA[i][j] * (1 - k) + BOCA[i + 1][j] * k for j in range(3)]
def cuanto(z): return 0.012 + 0.065 * max(0, 1 - abs(z - 1.24) / 0.5)       # la boca se abre más por el centro

for s in (1, -1):
    cab = []
    cab += bola(P(0, .15, 1.555), (.235, .225, .255), PELO, "Cabeza", 12, 8, (s, .013))
    # cuenca y ojo
    cab += bola(P(s * .112, .322, 1.560), (.090, .046, .078), NEGRO, "Cabeza", 10, 6)
    cab += bola(P(s * .110, .350, 1.558), (.056, .036, .050), OJO, "Cabeza", 10, 6)
    # ceja: el borde de arriba, que le da cara de enfado
    cab += placa([(P(s * .040, .375, 1.612), P(s * .030, .350, 1.640)), (P(s * .115, .380, 1.638), P(s * .115, .345, 1.665)), (P(s * .190, .300, 1.600), P(s * .200, .270, 1.625))], .05, PELO, "Cabeza")
    # hocico: tira gris de los ojos al pecho
    cab += placa([(P(s * x, f, z), P(s * (x + a), f - .05, z + .01)) for (x, f, z), a in zip(BOCA[:3], (.030, .040, .050))], .10, CARA, "Cabeza")
    # mejilla que baja de la cabeza al pecho
    cab += tubo([P(s * .16, .20, 1.46), P(s * .135, .25, 1.34), P(s * .13, .22, 1.22)], [.085, .065, .05], PELO, ["Cabeza", "Cabeza", "Cuerpo"], 6)[0] and []
    for v in cab: abre[v] = Vector((s * (.010 + .040 * max(0, min(1, (1.75 - v.co.z) / .45))), 0, 0))
    # placas claras del pecho
    pla = placa([(P(s * .076, .375, 1.285), P(s * .205, .270, 1.275)), (P(s * .062, .355, 1.19), P(s * .238, .235, 1.165)), (P(s * .050, .325, 1.08), P(s * .205, .225, 1.03)),
                 (P(s * .038, .285, .96), P(s * .160, .195, .92)), (P(s * .018, .225, .845), P(s * .128, .150, .83)), (P(s * .006, .180, .770), P(s * .085, .120, .775))], .10, CARA, "Cuerpo")
    for v in pla: abre[v] = Vector((s * cuanto(v.co.z), 0, 0))
    # dientes: pirámides hacia dentro, más grandes arriba
    N = 15
    for i in range(N):
        t = .10 + .86 * i / (N - 1); x, f, z = en_boca(t); g = 1.0 - .45 * t; hueso = "Cabeza" if z > 1.29 else "Cuerpo"
        an, al, lar = .020 * g + .004, .024 * g, min(.055 * g, x + .004)
        base = [bm.verts.new(P(s * (x + .006), f + an * .5, z + al)), bm.verts.new(P(s * (x + .006), f + an * .5, z - al)),
                bm.verts.new(P(s * (x + .010), f - an * 2, z - al)), bm.verts.new(P(s * (x + .010), f - an * 2, z + al))]
        pun = bm.verts.new(P(s * (x - lar), f + .012, z - al * .55))
        registrar(base + [pun], hueso)
        for k in range(4): bm.faces.new((base[k], base[(k + 1) % 4], pun)).material_index = DIENTE
        bm.faces.new(base).material_index = DIENTE
        for v in base + [pun]: abre[v] = Vector((s * cuanto(z), 0, 0))
# el hueco negro de la boca y de la raja de la cabeza
for (x0, f0, z0), (x1, f1, z1), hu in [(BOCA[i], BOCA[i + 1], "Cabeza" if BOCA[i][2] > 1.35 else "Cuerpo") for i in range(len(BOCA) - 1)]:
    vs = [bm.verts.new(P(sx * (x + .02), f - .055, z)) for sx, x, f, z in ((1, x0, f0, z0), (1, x1, f1, z1), (-1, x1, f1, z1), (-1, x0, f0, z0))]
    registrar(vs, hu); bm.faces.new(vs).material_index = NEGRO
    for v, sx in zip(vs, (1, 1, -1, -1)): abre[v] = Vector((sx * cuanto(v.co.z), 0, 0))
vs = bola(P(0, .13, 1.55), (.05, .195, .225), NEGRO, "Cabeza", 8, 6)
for v in vs: abre[v] = Vector((math.copysign(.02, v.co.x) if abs(v.co.x) > .01 else 0, 0, 0))

# patas: cadera, rodilla, codo bajo y punta (x, f, z); cinco por lado
PATAS = [((.20, .06, 1.12), (.50, .34, 1.43), (.76, .60, .80), (.74, .82, 0), 1.18),
         ((.24, -.04, 1.10), (.72, .24, 1.33), (1.08, .46, .72), (1.10, .56, 0), .95),
         ((.27, -.22, 1.08), (.84, -.14, 1.36), (1.24, -.16, .76), (1.33, -.22, 0), 1.0),
         ((.29, -.42, 1.10), (.80, -.62, 1.40), (1.14, -.90, .78), (1.20, -1.08, 0), 1.05),
         ((.22, -.62, 1.12), (.50, -.96, 1.40), (.70, -1.30, .78), (.68, -1.52, 0), 1.0)]
HUESOS = {}
for i, (a, b, c, d, g) in enumerate(PATAS):
    for s, l in ((1, "L"), (-1, "R")):
        A, B, C, D = [P(s * q[0], q[1], q[2]) for q in (a, b, c, d)]
        n = [f"Pata{i + 1}_{k}.{l}" for k in "123"]; HUESOS[(i, s)] = (n, [A, B, C, D])
        m = lambda u, v, k: u.lerp(v, k)
        fuera = (B - (A + C) / 2).normalized() * .018
        tubo([A, m(A, B, .5), m(A, B, .88), B + fuera, m(B, C, .12), m(B, C, .55), m(B, C, .92), m(C, D, .10), m(C, D, .55), m(C, D, .86), D],
             [q * g for q in (.100, .084, .094, .100, .100, .094, .082, .078, .058, .032, .004)], PELO,
             [{"Cuerpo": .5, n[0]: .5}, n[0], n[0], {n[0]: .5, n[1]: .5}, n[1], n[1], {n[1]: .75, n[2]: .25}, {n[1]: .25, n[2]: .75}, n[2], n[2], n[2]], 6)

bm.normal_update(); bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
for f in bm.faces:           # la textura, plana según hacia dónde mira cada cara: 2 cm por punto
    n = f.normal; e = max(range(3), key=lambda k: abs(n[k])); u, v = [(1, 2), (0, 2), (0, 1)][e]
    for lp in f.loops: lp[uvl].uv = (lp.vert.co[u] / 1.28, lp.vert.co[v] / 1.28)
bm.verts.index_update(); bm.verts.ensure_lookup_table()
w = [pesos[v] for v in bm.verts]; ab = [abre.get(v, Vector()) for v in bm.verts]
me = bpy.data.meshes.new("Arana_Cuerpo"); bm.to_mesh(me); bm.free()
for m in MATS: me.materials.append(m)
obj = bpy.data.objects.new("Arana_Cuerpo", me); sc.collection.objects.link(obj)
print("ARANA vertices", len(me.vertices), "caras", len(me.polygons))

# ------------------------------------------------------------------ esqueleto
ad = bpy.data.armatures.new("Arana"); arm = bpy.data.objects.new("Arana", ad); sc.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
def hueso(n, a, b, padre=None):
    e = ad.edit_bones.new(n); e.head, e.tail = a, b
    if padre: e.parent = ad.edit_bones[padre]
hueso("Raiz", P(0, 0, 0), P(0, .3, 0)); ad.edit_bones["Raiz"].use_deform = False
hueso("Cuerpo", P(0, -.15, 1.1), P(0, .15, 1.1), "Raiz")
hueso("Cabeza", P(0, .02, 1.36), P(0, .15, 1.62), "Cuerpo"); hueso("Abdomen", P(0, -.24, 1.12), P(0, -.95, 1.12), "Cuerpo")
for (n, q) in HUESOS.values():
    for k in range(3): hueso(n[k], q[k], q[k + 1], "Cuerpo" if k == 0 else n[k - 1])
bpy.ops.object.mode_set(mode='OBJECT')
for i, d in enumerate(w):
    t = sum(d.values())
    for h, p in d.items():
        (obj.vertex_groups.get(h) or obj.vertex_groups.new(name=h)).add([i], p / t, 'REPLACE')
obj.shape_key_add(name="Basis"); k = obj.shape_key_add(name="Abrir")
for i, d in enumerate(ab): k.data[i].co = me.vertices[i].co + d
k.value = 0
obj.parent = arm; md = obj.modifiers.new("Esqueleto", 'ARMATURE'); md.object = arm
REST = {b.name: b.matrix_local.copy() for b in ad.bones}; PADRE = {b.name: b.parent.name if b.parent else None for b in ad.bones}
for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'

# ------------------------------------------------------------------ pose: cuerpo + pie de cada pata
def cadena(q0, H, F, fuera=0):
    """Los 4 puntos de la pata, con la cadera en H y la punta en F (FABRIK, partiendo de la forma de reposo)."""
    l = [(q0[i + 1] - q0[i]).length for i in range(3)]
    if (F - H).length > sum(l) * .985: F = H + (F - H).normalized() * sum(l) * .985
    p = [H + (q0[i] - q0[0]) + ((F - H) - (q0[3] - q0[0])) * (i / 3) for i in range(4)]
    for i in (1, 2): p[i].x += fuera; p[i].z -= abs(fuera) * .35      # rodillas hacia los lados: que no tapen la cara
    for _ in range(25):
        p[3] = F.copy()
        for i in (2, 1, 0): p[i] = p[i + 1] + (p[i] - p[i + 1]).normalized() * l[i]
        p[0] = H.copy()
        for i in range(3): p[i + 1] = p[i] + (p[i + 1] - p[i]).normalized() * l[i]
    return p

def posar(f, cuerpo=(0, 0, 0), giro=(0, 0, 0), cabeza=(0, 0, 0), abdomen=(0, 0, 0), pies=None, abiertas=0):
    """giro = (cabeceo hacia arriba, ladeo, guiñada) en grados. pies: (i, s) -> (dx hacia fuera, df, dz) o punto absoluto P()."""
    pose = {"Raiz": REST["Raiz"].copy()}
    def rot(g): return (Euler((-math.radians(g[0]), math.radians(g[1]), math.radians(g[2])))).to_matrix().to_4x4()
    def aplicar(n, g, mov=Vector()):
        base = pose[PADRE[n]] @ REST[PADRE[n]].inverted() @ REST[n]; c = base.translation
        pose[n] = Matrix.Translation(mov) @ Matrix.Translation(c) @ rot(g) @ Matrix.Translation(-c) @ base
    aplicar("Cuerpo", giro, P(*cuerpo)); aplicar("Cabeza", cabeza); aplicar("Abdomen", abdomen)
    for (i, s), (n, q) in HUESOS.items():
        H = pose["Cuerpo"] @ REST["Cuerpo"].inverted() @ q[0]
        d = pies(i, s) if pies else (0, 0, 0)
        F = d if isinstance(d, Vector) else q[3] + P(s * d[0], d[1], d[2])
        p = cadena(q, H, F, s * abiertas if i < 2 else 0)
        for k in range(3):
            r = (q[k + 1] - q[k]).rotation_difference(p[k + 1] - p[k]).to_matrix().to_4x4()
            pose[n[k]] = Matrix.Translation(p[k]) @ r @ Matrix.Translation(-q[k]) @ REST[n[k]]
    for n, M in pose.items():
        pb = arm.pose.bones[n]; pa = PADRE[n]
        b = (REST[n].inverted() @ M) if pa is None else (pose[pa] @ REST[pa].inverted() @ REST[n]).inverted() @ M
        loc, qu, _ = b.decompose()
        if n in ANT and ANT[n].dot(qu) < 0: qu = -qu
        ANT[n] = qu; pb.location, pb.rotation_quaternion = loc, qu
        pb.keyframe_insert("rotation_quaternion", frame=f)
        if n in ("Cuerpo",): pb.keyframe_insert("location", frame=f)
ANT = {}
sua = lambda u: (lambda t: t * t * (3 - 2 * t))(min(1, max(0, u)))
sen = lambda u: math.sin(2 * math.pi * u)
def curva(t, puntos):
    for (t0, v0), (t1, v1) in zip(puntos, puntos[1:]):
        if t <= t1: return v0 + (v1 - v0) * sua((t - t0) / (t1 - t0))
    return puntos[-1][1]

def andar(largo, alto, apoyo):
    """Paso: con el pie apoyado va hacia atrás a velocidad constante; en el aire vuelve adelante."""
    def pie(u, i, s):
        u = (u + ((i + (s > 0)) % 2) * .5 + i * .07) % 1
        if u < apoyo: return (0, largo * (.5 - u / apoyo), 0)
        v = (u - apoyo) / (1 - apoyo); return (.05 * math.sin(math.pi * v), largo * (sua(v) - .5), alto * math.sin(math.pi * v))
    return pie
CAM, COR = andar(.80, .24, .60), andar(.96, .30, .50)

def alzar(i, s, k, x, f, z):
    """Pata i levantada en el aire: mezcla k entre el suelo y el punto (x, f, z)."""
    r = HUESOS[(i, s)][1][3]; return r.lerp(P(s * x, f, z), k)

def clip(nombre, u, t):
    """u = 0..1 a lo largo de la animación, t = segundos."""
    if nombre == "Idle":
        toc = lambda i, s: (0, .05 * max(0, sen(u * 2 + i * .23)) if i == 0 and s > 0 else 0, .10 * max(0, sen(u * 2 + .1)) ** 2 if i == 0 and s > 0 and u < .5 else 0)
        return dict(cuerpo=(0, 0, .018 * sen(u) - .01), giro=(1.2 * sen(u), 0, 0), cabeza=(2 * sen(u + .2), 4 * sen(u + .5), 5 * sen(u)), abdomen=(3 * sen(u + .3), 0, 0), pies=toc)
    if nombre == "Caminar":
        return dict(cuerpo=(.018 * sen(u), 0, .014 * sen(2 * u)), giro=(1.5 * sen(2 * u + .2), 2 * sen(u), 2 * sen(u + .25)), cabeza=(2 * sen(2 * u), -3 * sen(u), -3 * sen(u)), abdomen=(3 * sen(2 * u + .3), 0, 4 * sen(u + .4)), pies=lambda i, s: CAM(u, i, s))
    if nombre == "Correr":
        return dict(cuerpo=(.02 * sen(u), .05, -.10 + .03 * sen(2 * u)), giro=(-5 + 3 * sen(2 * u + .2), 3 * sen(u), 3 * sen(u + .25)), cabeza=(8 + 3 * sen(2 * u), -4 * sen(u), -3 * sen(u)), abdomen=(5 * sen(2 * u + .3), 0, 6 * sen(u + .4)), pies=lambda i, s: COR(u, i, s))
    if nombre == "Rugir":
        k = curva(u, [(0, 0), (.18, 1), (.75, 1), (1, 0)]); tem = k * math.sin(t * 46)
        return dict(cuerpo=(.008 * tem, -.10 * k, .16 * k), giro=(20 * k + .8 * tem, 0, 0), abiertas=.5 * k, cabeza=(6 * k + 2.5 * tem, 4 * k * math.sin(t * 9), 0), abdomen=(-14 * k, 0, 0),
                    pies=lambda i, s: alzar(i, s, k, .78 if i == 0 else 1.25, (.80 if i == 0 else .55) + .05 * math.sin(t * 17 + s), 1.75 if i == 0 else 1.15) if i < 2 else (0, 0, 0))
    if nombre == "Agarrar":         # se te echa encima y te rodea con las patas de delante
        k = curva(u, [(0, .25), (.30, 1), (1, 1)]); c = curva(u, [(0, 0), (.25, 0), (.60, 1), (1, 1)]); tem = c * math.sin(t * 40)
        return dict(cuerpo=(.006 * tem, .06 * k, .05 * k), giro=(9 * k - 5 * c, 0, 0), abiertas=.9 * k, cabeza=(-4 * c + 1.5 * tem, 5 * c * math.sin(t * 11), 0), abdomen=(-10 * k, 0, 0),
                    pies=lambda i, s: alzar(i, s, k, (1.05 - .30 * c) if i == 0 else (1.15 - .35 * c), 1.10 if i == 0 else .95, (1.75 - .20 * c) if i == 0 else (1.20 - .1 * c)) if i < 2 else (0, 0, 0))
    if nombre == "Morder":          # sigue agarrándote y da bocados
        c = abs(math.sin(t * math.pi * 4)); tem = math.sin(t * 50)
        return dict(cuerpo=(.006 * tem, .06 + .14 * c, .05), giro=(4 - 8 * c, 0, 0), abiertas=.9, cabeza=(-4 + 10 * c, 7 * math.sin(t * 13), 0), abdomen=(-10 + 6 * c, 0, 0),
                    pies=lambda i, s: alzar(i, s, 1, .75 - .08 * c if i == 0 else .80, 1.10 if i == 0 else .95, 1.55 if i == 0 else 1.10) if i < 2 else (0, 0, 0))
    if nombre == "Lanzar":          # levanta las patas de delante y las descarga (golpe a los 0,45 s)
        k = curva(t, [(0, 0), (.28, 1), (.45, 0), (.9, 0)]); g = curva(t, [(0, 0), (.30, 0), (.45, 1), (.60, 1), (.9, 0)])
        def pie(i, s):
            if i > 1: return (0, 0, 0)
            r = HUESOS[(i, s)][1][3]; return r + P(-s * .25 * g, .35 * g, 0) + P(0, .10 * k, (1.75 if i == 0 else 1.1) * k)
        return dict(cuerpo=(0, .16 * g - .08 * k, .12 * k - .14 * g), giro=(16 * k - 10 * g, 0, 0), cabeza=(6 * k + 6 * g, 0, 0), abdomen=(-10 * k + 6 * g, 0, 0), pies=pie)

ad_ = arm.animation_data_create()
LISTA = [("Idle", 60), ("Caminar", 20), ("Correr", 12), ("Agarrar", 24), ("Morder", 30), ("Lanzar", 27), ("Rugir", 60)]
for nombre, n in LISTA:
    a = bpy.data.actions.new(nombre); a.use_fake_user = True; ad_.action = a; ANT.clear()
    for f in range(n + 1): posar(f + 1, **clip(nombre, f / n, f / 30))

# ------------------------------------------------------------------ hoja de muestra
def camara(pos, mira, lente=50):
    c = sc.camera or bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    if not sc.camera: sc.collection.objects.link(c); sc.camera = c
    c.data.lens = lente; c.location = pos; c.rotation_euler = (Vector(mira) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
luces = []
for pos, e in ((P(-2.5, 3, 4), 420), (P(3, 2, 2), 160), (P(0, -4, 4), 260)):
    l = bpy.data.lights.new("L", 'AREA'); l.energy = e; l.size = 2; o = bpy.data.objects.new("L", l); sc.collection.objects.link(o); luces.append(o)
    o.location = pos; o.rotation_euler = (Vector((0, 0, 1)) - pos).to_track_quat('-Z', 'Y').to_euler()
sc.world = bpy.data.worlds.new("W"); sc.world.use_nodes = True; sc.world.node_tree.nodes["Background"].inputs[0].default_value = (.03, .03, .035, 1)
motores = [i.identifier for i in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in motores else 'BLENDER_EEVEE_NEXT'
sc.view_settings.view_transform = 'Standard'; sc.render.resolution_x = sc.render.resolution_y = 480
C = P(0, -.2, .95)
VISTAS = [("Idle", 1, P(0, 4.3, 1.1), P(0, 0, .95), 0), ("Idle", 1, P(-4.6, -.3, 1.1), P(0, -.3, .95), 0), ("Idle", 1, P(0, -5, 1.6), P(0, -.3, .95), 0), ("Idle", 1, P(0, -.31, 5), P(0, -.3, .9), 0),
          ("Idle", 1, P(0, 1.35, 1.42), P(0, 0, 1.32), 0), ("Idle", 1, P(.35, 1.3, 1.42), P(0, 0, 1.32), 1), ("Caminar", 6, P(-3, 3.3, 1.7), C, .3), ("Caminar", 14, P(-3, 3.3, 1.7), C, .3),
          ("Correr", 4, P(-4.6, -.3, 1.1), C, .7), ("Correr", 9, P(-3, 3.3, 1.7), C, .7), ("Rugir", 25, P(-2.4, 3.8, 1.3), P(0, 0, 1.1), 1), ("Agarrar", 6, P(-3, 3.3, 1.7), P(0, 0, 1.1), 1),
          ("Agarrar", 22, P(0, .95, 1.48), P(0, 0, 1.44), 1), ("Morder", 5, P(-3.6, 2.4, 1.5), P(0, .2, 1.1), 1), ("Lanzar", 9, P(-4.2, 1.5, 1.3), P(0, 0, 1.1), .8), ("Lanzar", 15, P(-4.2, 1.5, 1.3), P(0, 0, 1.1), .8)]
hoja = np.zeros((4 * 480, 4 * 480, 4), np.float32)
for j, (a, f, pos, mira, boca) in enumerate(VISTAS):
    ad_.action = bpy.data.actions[a]; k.value = boca; sc.frame_set(f); camara(pos, mira, 24 if a == "Agarrar" and f == 22 else 50)
    sc.render.filepath = os.path.join(SALIDA, "_v.png"); bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(sc.render.filepath); q = np.array(im.pixels[:], np.float32).reshape(480, 480, 4); bpy.data.images.remove(im)
    r, c = 3 - j // 4, j % 4; hoja[r * 480:(r + 1) * 480, c * 480:(c + 1) * 480] = q
os.remove(os.path.join(SALIDA, "_v.png"))
im = bpy.data.images.new("hoja", 1920, 1920); im.pixels.foreach_set(hoja.ravel()); im.filepath_raw = os.path.join(SALIDA, "previa_Arana.png"); im.file_format = 'PNG'; im.save()

# ------------------------------------------------------------------ exportar
k.value = 0; ad_.action = bpy.data.actions["Idle"]; sc.frame_set(1)
for m in MATS:          # las texturas las pone Unity (MontarBunker); así el FBX no guarda rutas de este PC
    for n in [n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE']: m.node_tree.nodes.remove(n)
bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=os.path.join(SALIDA, "Arana.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                         use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode='STRIP')
print("ARANA LISTA", [a.name for a in bpy.data.actions])
