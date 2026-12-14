# Rehace el aspecto del monstruo segun la referencia: cuerpo negro pixelado, pecho gris,
# ojos blancos que brillan con un aro gris, y una boca en raja vertical con dientes
# que baja desde entre los ojos hasta el pecho.
# YA APLICADO: gorila_monstruo.blend ya es el monstruo nuevo (no lo vuelvas a correr sobre el, duplicaria los dientes).
# El original sin dientes esta en el historial: git show 41fed08^:gorila_monstruo.blend > original.blend
# Uso: blender -b original.blend --python monstruo_referencia.py -- <salida.blend>
import bpy, bmesh, sys, os, random
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SALIDA = os.path.abspath(argv[0] if argv else "gorila_monstruo.blend")
CARPETA_TEX = os.path.join(os.path.dirname(SALIDA), "texturas_monstruo"); os.makedirs(CARPETA_TEX, exist_ok=True)
random.seed(7)

G = bpy.data.objects["Gorila"]
ARM = next(o for o in bpy.data.objects if o.type == 'ARMATURE')

# ------------------------------------------------------------------ centros de los ojos viejos
def centro(o):
    vs = [o.matrix_world @ v.co for v in o.data.vertices]
    return sum(vs, Vector()) / len(vs)
ojos_viejos = sorted([centro(o) for o in bpy.data.objects if o.name.startswith("Ojo_Blanco")], key=lambda p: p.x)

# ------------------------------------------------------------------ fuera boca, dientes, ojos, venas...
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o.name.split("_")[0].split(".")[0] in ("Boca", "Diente", "Encia", "Labio", "Lengua", "Ojo", "Parpado", "Vena"):
        bpy.data.objects.remove(o)

# ------------------------------------------------------------------ texturas pixeladas
def textura(nombre, lo, hi, bloques=32, tam=256):
    tam = bloques * max(1, tam // bloques)
    img = bpy.data.images.new(nombre, tam, tam)
    px = [0.0] * (tam * tam * 4); b = tam // bloques
    val = [[random.uniform(lo, hi) for _ in range(bloques)] for _ in range(bloques)]
    for y in range(tam):
        for x in range(tam):
            v = val[y // b][x // b]; i = (y * tam + x) * 4
            px[i:i + 4] = (v, v, v * 1.02, 1.0)
    img.pixels = px
    img.filepath_raw = os.path.join(CARPETA_TEX, nombre + ".png"); img.file_format = 'PNG'; img.save()
    return img

def mat_imagen(m, img, rough=0.9):
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial"); bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img; t.interpolation = 'Closest'
    nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"]); nt.links.new(bsdf.outputs[0], out.inputs[0])
    bsdf.inputs["Roughness"].default_value = rough
    nt.nodes.active = t

def mat_plano(nombre, rgb, emision=0.0, rough=0.6):
    m = bpy.data.materials.new(nombre); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough
    if emision:
        b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emision
    return m

T_NEGRO = textura("Monstruo_pelo", 0.015, 0.075, 48)
T_GRIS = textura("Monstruo_pecho", 0.17, 0.34, 64)
nombres = [m.name if m else None for m in G.data.materials]       # Cuerpo, Pelo, Cara, Muneca, Contorno
for i in (0, 1, 3): mat_imagen(G.data.materials[i], T_NEGRO)
mat_imagen(G.data.materials[2], T_GRIS, 0.8)                        # la ranura "Cara" pasa a ser el pecho gris

# ------------------------------------------------------------------ pecho gris (trapecio), todo lo demas negro
me = G.data
for p in me.polygons:
    c = p.center; n = p.normal
    ancho = 0.30 + 0.22 * max(0.0, min(1.0, (c.z - 1.8) / 0.85))
    pecho = n.y < -0.35 and 1.8 < c.z < 2.68 and abs(c.x) < ancho
    if p.material_index in (0, 1, 2, 3):
        p.material_index = 2 if pecho else 0
me.update()

# ------------------------------------------------------------------ superficie del cuerpo (pose de reposo)
bm = bmesh.new(); bm.from_mesh(me); bm.transform(G.matrix_world)
bvh = BVHTree.FromBMesh(bm)
kd = KDTree(len(bm.verts))
for v in bm.verts: kd.insert(v.co, v.index)
kd.balance()
dl = bm.verts.layers.deform.verify(); bm.verts.ensure_lookup_table()
grupos = {g.index: g.name for g in G.vertex_groups}

def frente(x, z):
    hit, nrm, _, _ = bvh.ray_cast(Vector((x, -5.0, z)), Vector((0, 1, 0)))
    return (hit, nrm) if hit else (None, None)

piezas = []   # (bmesh, material)
def nueva():
    b = bmesh.new(); return b

# raja de la boca: del alto de la cabeza hasta abajo del pecho
Z_OJOS = sum(p.z for p in ojos_viejos) / len(ojos_viejos) if ojos_viejos else 3.35
Z_TOPE, Z_DIENTES, Z_FIN = 3.78, Z_OJOS - 0.12, 1.86
raja = nueva(); dientes = nueva()
abre_raja, abre_dientes = [], []          # cuanto se mueve cada vertice al abrir la boca (shape key "Abrir")
paso = 0.065
filas = []
def suave(u): u = max(0.0, min(1.0, u)); return u * u * (3 - 2 * u)
z = Z_TOPE
while z > Z_FIN:
    p, n = frente(0.0, z)
    if p is not None and n.y < -0.45:
        if z > Z_OJOS: w = 0.06                                      # cabeza: raja con dientes hasta arriba
        else:
            u = (Z_OJOS - z) / (Z_OJOS - Z_FIN)
            w = 0.16 * (1 - 0.55 * u)                                 # pecho: ancha arriba, mas fina abajo
        w *= 0.35 + 0.65 * suave(abs(z - Z_OJOS) / 0.22)             # entre los ojos se estrecha
        x = Vector((1, 0, 0)); x = (x - n * x.dot(n)).normalized()
        filas.append((z, p + n * 0.012, n, x, w))
    z -= paso
# la misma raja con dientes por la espalda, de la nuca a la cintura
espalda = []
z = Z_TOPE
while z > 1.95:
    hit, n, _, _ = bvh.ray_cast(Vector((0.0, 5.0, z)), Vector((0, -1, 0)))
    if hit is not None and n.y > 0.45:
        u = (Z_TOPE - z) / (Z_TOPE - 1.95)
        w = 0.06 + 0.1 * suave(u / 0.35) - 0.06 * u                   # fina en la cabeza, ancha en la espalda
        x = Vector((1, 0, 0)); x = (x - n * x.dot(n)).normalized()
        espalda.append((z, hit + n * 0.012, n, x, w))
    z -= paso
# por encima de la cabeza: une la raja de delante con la de la espalda
import math
arriba = []
cc = Vector((0.0, -0.07, 3.3))
for i in range(0, 181, 4):
    t = math.radians(i); d = Vector((0.0, -math.cos(t), math.sin(t)))
    hit, n, _, _ = bvh.ray_cast(cc + d * 3.0, -d)
    if hit is not None and abs(n.y) <= 0.45 and n.z > 0:
        x = Vector((1, 0, 0)); x = (x - n * x.dot(n)).normalized()
        arriba.append((hit.z, hit + n * 0.012, n, x, 0.06))
def abrir(w): return 0.55 * w + 0.03
for tira in (filas, arriba, espalda):
    vs = []
    for z, p, n, x, w in tira:
        vs.append((raja.verts.new(p - x * w / 2), raja.verts.new(p + x * w / 2)))
        abre_raja += [-x * abrir(w), x * abrir(w)]
    for a, b in zip(vs, vs[1:]):
        raja.faces.new((a[0], a[1], b[1], b[0]))

# dientes: piramides en los dos bordes, de arriba de la cabeza a abajo del pecho, apuntando hacia dentro
def diente(b, base, punta, lado_v, ancho, mover):
    up = lado_v * ancho / 2
    n1 = b.verts.new(base + up); n2 = b.verts.new(base - up)
    fuera = (punta - base).cross(lado_v).normalized() * ancho * 0.35
    n3 = b.verts.new(base + fuera); t = b.verts.new(punta)
    abre_dientes.extend([mover] * 4)
    for f in ((n1, n2, t), (n2, n3, t), (n3, n1, t), (n1, n3, n2)): b.faces.new(f)
for z, p, n, x, w in filas + arriba + espalda:
    vert = (Vector((0, 0, 1)) - n * n.z).normalized()
    for lado in (1, -1):                                              # un diente a cada lado, intercalados
        dz = 0.0 if lado == 1 else paso * 0.5
        largo = 0.45 * w + 0.05; ancho = 0.3 * w + 0.045
        base = p + n * 0.004 + x * lado * w / 2 - vert * dz
        punta = base - x * lado * largo - vert * largo * 0.4 + n * 0.012
        diente(dientes, base, punta, vert, ancho, x * lado * abrir(w))
piezas += [(raja, mat_plano("Raja_boca", (0.0, 0.0, 0.0), rough=1.0), abre_raja),
           (dientes, mat_plano("Dientes_monstruo", (0.3, 0.3, 0.32), rough=0.4), abre_dientes)]

# ojos: aro gris aplanado + bola blanca que brilla
aros = nueva(); bolas = nueva()
for c in ojos_viejos:
    p, n = frente(c.x, c.z)
    if p is None: continue
    bmesh.ops.create_circle(aros, cap_ends=True, segments=20, radius=0.15,
                            matrix=__import__("mathutils").Matrix.Translation(p + n * 0.006) @ n.to_track_quat('Z', 'Y').to_matrix().to_4x4())
    r = bmesh.ops.create_uvsphere(bolas, u_segments=14, v_segments=10, radius=0.095)
    for v in r["verts"]: v.co = Vector((v.co.x, v.co.y, v.co.z * 0.8)); v.co = n.to_track_quat('Z', 'Y') @ v.co + p + n * 0.02
piezas += [(aros, mat_plano("Aro_ojo", (0.2, 0.2, 0.21), rough=0.8), None),
           (bolas, mat_plano("Ojo_brillo", (1.0, 1.0, 1.0), emision=6.0, rough=0.2), None)]

# ------------------------------------------------------------------ a objetos con pesos copiados del cuerpo
for i, (b, mat, abre) in enumerate(piezas):
    nombre = mat.name
    m = bpy.data.meshes.new(nombre); b.to_mesh(m); b.free()
    o = bpy.data.objects.new(nombre, m); bpy.context.scene.collection.objects.link(o)
    m.materials.append(mat)
    for p in m.polygons: p.use_smooth = False
    o.parent = ARM
    for v in m.vertices:
        _, idx, _ = kd.find(v.co)
        for g, w in bm.verts[idx][dl].items():
            nom = grupos[g]
            vg = o.vertex_groups.get(nom) or o.vertex_groups.new(name=nom)
            vg.add([v.index], w, 'REPLACE')
    md = o.modifiers.new("Esqueleto", 'ARMATURE'); md.object = ARM
    if abre:                                   # la boca del pecho se abre y se cierra (shape key para Unity)
        o.shape_key_add(name="Basis"); k = o.shape_key_add(name="Abrir", from_mix=False)
        for v, d in zip(k.data, abre): v.co = v.co + d
bm.free()

bpy.ops.wm.save_as_mainfile(filepath=SALIDA)
print("LISTO monstruo", SALIDA, "ojos", [tuple(round(a, 2) for a in p) for p in ojos_viejos], "filas", len(filas))
