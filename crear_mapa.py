# Mapa "Underground Bunker" + gorila monstruo.
#   Nivel 0  : bunker (control room con escotilla, pasillo, almacen + "coming soon", tienda, spawn)
#   Nivel -1 : laberinto 15x15 (celdas de 3 m) con 5 zonas: CORE, LAB, RED ZONE, RUINS, SEWERS,
#              salida (EXIT) y recompensa (REWARD). Se baja por la escotilla con una escalera.
#   Video    : vuelo sobre el bunker -> vuelo sobre el laberinto -> el gorila persigue al jugador.
# Uso: blender --background --python crear_mapa.py -- <carpeta> [prueba]
import bpy, sys, os, math, random
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.getcwd()
PRUEBA = "prueba" in argv[1:]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
FPS = 30
scene.render.fps = FPS
rnd = random.Random(11)

# ------------------------------------------------------------------ materiales
def nodos(m):
    m.use_nodes = True
    return m.node_tree, m.node_tree.nodes["Principled BSDF"]

def mat(nombre, rgb, rough=0.6, emis=0.0, metal=0.0, spec=0.4):
    m = bpy.data.materials.new(nombre); nt, b = nodos(m)
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Specular IOR Level"].default_value = spec
    if emis:
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = emis
    m.diffuse_color = (*rgb, 1)
    return m

def mat_ladrillo(nombre, c1, c2, mortero, ancho, alto, junta=0.015, rough=0.7, desfase=0.5, relieve=0.25):
    """Paneles / ladrillos / azulejos con textura de ladrillo sobre UV en metros."""
    m = mat(nombre, c1, rough); nt, b = nodos(m)
    uv = nt.nodes.new("ShaderNodeUVMap")
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.offset = desfase
    br.inputs["Color1"].default_value = (*c1, 1); br.inputs["Color2"].default_value = (*c2, 1)
    br.inputs["Mortar"].default_value = (*mortero, 1)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = junta
    br.inputs["Brick Width"].default_value = ancho
    br.inputs["Row Height"].default_value = alto
    nt.links.new(uv.outputs["UV"], br.inputs["Vector"])
    nt.links.new(br.outputs["Color"], b.inputs["Base Color"])
    bump = nt.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = relieve
    bump.invert = True
    nt.links.new(br.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return m

def mat_rayas(nombre, c1=(0.9, 0.62, 0.02), c2=(0.02, 0.02, 0.02), escala=3.0):
    m = mat(nombre, c1, 0.5); nt, b = nodos(m)
    uv = nt.nodes.new("ShaderNodeUVMap")
    w = nt.nodes.new("ShaderNodeTexWave"); w.bands_direction = 'DIAGONAL'
    w.inputs["Scale"].default_value = escala; w.inputs["Distortion"].default_value = 0.0
    r = nt.nodes.new("ShaderNodeValToRGB"); r.color_ramp.interpolation = 'CONSTANT'
    r.color_ramp.elements[0].color = (*c2, 1); r.color_ramp.elements[1].position = 0.5
    r.color_ramp.elements[1].color = (*c1, 1)
    nt.links.new(uv.outputs["UV"], w.inputs["Vector"]); nt.links.new(w.outputs["Fac"], r.inputs["Fac"])
    nt.links.new(r.outputs["Color"], b.inputs["Base Color"])
    return m

M = dict(
    panel=mat_ladrillo("Panel_gris", (0.30, 0.30, 0.29), (0.28, 0.28, 0.27), (0.10, 0.10, 0.10), 1.5, 1.5, 0.01),
    panel_rojo=mat_ladrillo("Panel_rojo", (0.42, 0.03, 0.025), (0.38, 0.025, 0.02), (0.12, 0.01, 0.01), 1.5, 1.5, 0.01),
    azulejo=mat_ladrillo("Azulejo_lab", (0.78, 0.80, 0.82), (0.76, 0.78, 0.80), (0.45, 0.47, 0.48), 0.75, 0.75, 0.008, 0.2, 0.0, 0.1),
    ladrillo=mat_ladrillo("Ladrillo_ruinas", (0.55, 0.21, 0.07), (0.48, 0.18, 0.06), (0.18, 0.08, 0.04), 0.6, 0.25),
    ladrillo_verde=mat_ladrillo("Ladrillo_cloaca", (0.12, 0.19, 0.16), (0.10, 0.16, 0.14), (0.04, 0.07, 0.06), 0.75, 0.3),
    suelo=mat_ladrillo("Suelo_gris", (0.22, 0.22, 0.22), (0.20, 0.20, 0.20), (0.12, 0.12, 0.12), 1.5, 1.5, 0.006, 0.5, 0.0, 0.08),
    suelo_blanco=mat_ladrillo("Suelo_lab", (0.70, 0.72, 0.73), (0.68, 0.70, 0.71), (0.5, 0.5, 0.5), 1.0, 1.0, 0.006, 0.12, 0.0, 0.05),
    suelo_marron=mat_ladrillo("Suelo_ruinas", (0.30, 0.18, 0.10), (0.26, 0.15, 0.08), (0.12, 0.07, 0.04), 0.75, 0.75, 0.01, 0.6, 0.3),
    suelo_rojo=mat_ladrillo("Suelo_rojo", (0.20, 0.025, 0.02), (0.17, 0.02, 0.015), (0.06, 0.005, 0.005), 0.3, 0.3, 0.008, 0.4, 0.0),
    agua=mat("Agua", (0.01, 0.06, 0.06), 0.04, spec=0.8),
    techo=mat_ladrillo("Techo", (0.10, 0.10, 0.10), (0.09, 0.09, 0.09), (0.05, 0.05, 0.05), 1.5, 1.5, 0.01),
    oscuro=mat("Pilar", (0.035, 0.035, 0.04), 0.5),
    borde=mat("Borde", (0.02, 0.02, 0.02), 0.7),
    amarillo=mat("Amarillo", (0.9, 0.62, 0.02), 0.4),
    madera=mat_ladrillo("Madera", (0.62, 0.44, 0.26), (0.58, 0.40, 0.23), (0.30, 0.18, 0.08), 3.0, 0.5, 0.01, 0.6, 0.3),
    carton=mat("Carton", (0.55, 0.36, 0.18), 0.8),
    rayas=mat_rayas("Rayas_peligro"),
    zocalo=mat("Zocalo_lab", (0.0, 0.33, 0.36), 0.3),
    metal=mat("Metal", (0.25, 0.25, 0.27), 0.35, metal=0.8),
    pantalla=mat("Pantalla", (0.25, 1.0, 0.55), 0.3, emis=2.0),
    blanco=mat("Blanco_mate", (0.85, 0.85, 0.85), 0.5),
    naranja=mat("Cono", (0.95, 0.35, 0.05), 0.5),
    luz_blanca=mat("Luz_blanca", (1.0, 1.0, 0.95), 0.5, emis=8.0),
    luz_roja=mat("Luz_roja", (1.0, 0.12, 0.08), 0.5, emis=8.0),
    luz_calida=mat("Luz_calida", (1.0, 0.72, 0.42), 0.5, emis=7.0),
    luz_verde=mat("Luz_verde", (0.55, 1.0, 0.6), 0.5, emis=6.0),
    antorcha=mat("Antorcha", (1.0, 0.45, 0.1), 0.5, emis=2.2),
    tubo=mat("Tubo_lab", (0.6, 1.0, 0.85), 0.2, emis=3.0),
    charco=mat("Charco", (0.35, 0.9, 0.25), 0.2, emis=0.9),
    roca=mat("Escombro", (0.22, 0.15, 0.10), 0.9),
    oro=mat("Oro", (1.0, 0.7, 0.1), 0.25, emis=1.5, metal=1.0),
    salida=mat("Salida", (0.3, 1.0, 0.5), 0.4, emis=5.0),
    letrero=mat("Letrero", (1.0, 0.85, 0.55), 0.3, emis=4.0),
    texto_blanco=mat("Texto_blanco", (0.95, 0.95, 0.95), 0.4, emis=0.5),
)

# ------------------------------------------------------------------ constructor de mallas (cajas con UV en metros)
class Malla:
    def __init__(self, nombre):
        self.nombre = nombre; self.v = []; self.f = []; self.uv = []; self.mi = []; self.mats = []

    def _m(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)

    def caja(self, x0, y0, z0, x1, y1, z1, m):
        x0, x1 = min(x0, x1), max(x0, x1); y0, y1 = min(y0, y1), max(y0, y1); z0, z1 = min(z0, z1), max(z0, z1)
        i = len(self.v)
        self.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                   (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        caras = [((0, 3, 2, 1), 'z'), ((4, 5, 6, 7), 'z'), ((0, 1, 5, 4), 'y'),
                 ((2, 3, 7, 6), 'y'), ((1, 2, 6, 5), 'x'), ((3, 0, 4, 7), 'x')]
        k = self._m(m)
        for idx, eje in caras:
            self.f.append(tuple(i + j for j in idx)); self.mi.append(k)
            for j in idx:
                x, y, z = self.v[i + j]
                self.uv.append((x, y) if eje == 'z' else (x, z) if eje == 'y' else (y, z))

    def objeto(self, coleccion=None):
        me = bpy.data.meshes.new(self.nombre)
        me.from_pydata(self.v, [], self.f)
        for m in self.mats: me.materials.append(m)
        for p, k in zip(me.polygons, self.mi): p.material_index = k
        uvl = me.uv_layers.new(name="UVMap")
        for li, uv in enumerate(self.uv): uvl.data[li].uv = uv
        o = bpy.data.objects.new(self.nombre, me)
        (coleccion or scene.collection).objects.link(o)
        return o

def coleccion(nombre):
    c = bpy.data.collections.new(nombre); scene.collection.children.link(c); return c

C_BUNKER, C_TECHO0, C_LAB, C_TECHO1, C_LUCES = (coleccion(n) for n in
    ("Nivel0_Bunker", "Nivel0_Techo", "Nivel-1_Laberinto", "Nivel-1_Techo", "Luces"))

def luz(nombre, loc, color, energia, radio=0.2, col=None):
    d = bpy.data.lights.new(nombre, 'POINT'); d.energy = energia; d.color = color; d.shadow_soft_size = min(radio, 0.05)
    d.use_shadow = False                 # cientos de lamparas: sin sombras para que EEVEE no se sature
    if hasattr(d, "specular_factor"): d.specular_factor = 0.0    # sin manchas redondas reflejadas en el agua
    o = bpy.data.objects.new(nombre, d); (col or C_LUCES).objects.link(o); o.location = loc
    return o

def texto(cadena, tam, m, loc, rot, col, extr=0.03):
    cu = bpy.data.curves.new("T_" + cadena, 'FONT'); cu.body = cadena; cu.size = tam
    cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.extrude = extr
    o = bpy.data.objects.new("Texto_" + cadena, cu); col.objects.link(o)
    o.data.materials.append(m); o.location = loc; o.rotation_euler = [math.radians(a) for a in rot]
    return o

# ================================================================== NIVEL 0: BUNKER (plano: 1 px = 0.06 m)
Z0, H0, ESP = 4.0, 3.5, 0.25
B = Malla("Bunker")
CTRL = (-7.38, 13.8, 7.38, 26.7); HALL = (-2.28, -13.68, 2.28, 13.8); WARE = (2.28, -6.48, 20.28, 13.8)
SHOP = (-17.52, -11.88, -2.28, 2.82); SPAWN = (-6.48, -26.7, 6.48, -13.68)
HATCH = (0.0, 23.4); HS = 1.1    # escotilla 2.2 x 2.2 m

for (x0, y0, x1, y1) in (HALL, WARE, SHOP, SPAWN):
    B.caja(x0, y0, Z0 - 0.3, x1, y1, Z0, M["suelo"])
# piso del control room con el hueco de la escotilla
hx, hy = HATCH
x0, y0, x1, y1 = CTRL
B.caja(x0, y0, Z0 - 0.3, x1, hy - HS, Z0, M["suelo"]); B.caja(x0, hy + HS, Z0 - 0.3, x1, y1, Z0, M["suelo"])
B.caja(x0, hy - HS, Z0 - 0.3, hx - HS, hy + HS, Z0, M["suelo"]); B.caja(hx + HS, hy - HS, Z0 - 0.3, x1, hy + HS, Z0, M["suelo"])
for (a0, b0, a1, b1) in ((hx - HS - 0.12, hy - HS - 0.12, hx + HS + 0.12, hy - HS),
                         (hx - HS - 0.12, hy + HS, hx + HS + 0.12, hy + HS + 0.12),
                         (hx - HS - 0.12, hy - HS, hx - HS, hy + HS), (hx + HS, hy - HS, hx + HS + 0.12, hy + HS)):
    B.caja(a0, b0, Z0, a1, b1, Z0 + 0.04, M["amarillo"])        # marco amarillo de la escotilla

def pared(xa, ya, xb, yb, huecos=(), m=None, h=H0):
    """Pared recta con huecos (desde, hasta) medidos desde el inicio; postes amarillos en cada hueco."""
    m = m or M["panel"]
    L = math.hypot(xb - xa, yb - ya); ux, uy = (xb - xa) / L, (yb - ya) / L
    cortes, t = [], 0.0
    for a, b in sorted(huecos):
        cortes.append((t, a)); t = b
    cortes.append((t, L))
    P = lambda s: (xa + ux * s, ya + uy * s)
    for a, b in cortes:
        if b - a < 0.01: continue
        (pa, pb) = P(a), P(b)
        if abs(uy) < 1e-6: B.caja(pa[0], pa[1] - ESP / 2, Z0, pb[0], pb[1] + ESP / 2, Z0 + h, m)
        else:              B.caja(pa[0] - ESP / 2, pa[1], Z0, pb[0] + ESP / 2, pb[1], Z0 + h, m)
    for a, b in huecos:
        for s in (a, b):
            px, py = P(s)
            B.caja(px - 0.18, py - 0.18, Z0, px + 0.18, py + 0.18, Z0 + h, M["amarillo"])
        (pa, pb) = P(a), P(b)                                       # dintel
        if abs(uy) < 1e-6: B.caja(pa[0], pa[1] - ESP / 2, Z0 + 2.8, pb[0], pb[1] + ESP / 2, Z0 + h, M["panel"])
        else:              B.caja(pa[0] - ESP / 2, pa[1], Z0 + 2.8, pb[0] + ESP / 2, pb[1], Z0 + h, M["panel"])

# control room
pared(-7.38, 26.7, 7.38, 26.7); pared(-7.38, 13.8, -7.38, 26.7); pared(7.38, 13.8, 7.38, 26.7)
pared(-7.38, 13.8, 7.38, 13.8, [(5.1, 9.66)])
# pasillo (solo donde no comparte pared con otra sala)
pared(-2.28, 2.82, -2.28, 13.8); pared(-2.28, -13.68, -2.28, -11.88); pared(2.28, -13.68, 2.28, -6.48)
# almacen
pared(7.38, 13.8, 20.28, 13.8); pared(20.28, -6.48, 20.28, 13.8); pared(2.28, -6.48, 20.28, -6.48)
pared(2.28, -6.48, 2.28, 13.8, [(13.5, 16.5)])
# tienda
pared(-17.52, 2.82, -2.28, 2.82); pared(-17.52, -11.88, -17.52, 2.82); pared(-17.52, -11.88, -2.28, -11.88)
pared(-2.28, -11.88, -2.28, 2.82, [(5.9, 8.9)])
# spawn
pared(-6.48, -13.68, 6.48, -13.68, [(4.2, 8.76)]); pared(-6.48, -26.7, -6.48, -13.68)
pared(6.48, -26.7, 6.48, -13.68); pared(-6.48, -26.7, 6.48, -26.7)

# --- control room: escritorios con monitores, racks de servidores
for x in (-5.0, -2.4, 2.4, 5.0):
    B.caja(x - 0.8, 25.4, Z0 + 0.72, x + 0.8, 26.2, Z0 + 0.78, M["metal"])
    for dx in (-0.7, 0.7):
        B.caja(x + dx - 0.04, 25.45, Z0, x + dx + 0.04, 26.15, Z0 + 0.72, M["oscuro"])
    B.caja(x - 0.4, 25.9, Z0 + 0.78, x + 0.4, 25.98, Z0 + 1.3, M["oscuro"])
    B.caja(x - 0.36, 25.88, Z0 + 0.82, x + 0.36, 25.9, Z0 + 1.26, M["pantalla"])
    B.caja(x - 0.3, 24.6, Z0, x + 0.3, 25.1, Z0 + 0.5, M["oscuro"])            # silla
for y in (15.2, 16.4, 17.6, 18.8, 20.0):
    B.caja(-7.2, y - 0.5, Z0, -6.5, y + 0.5, Z0 + 2.2, M["oscuro"])
    for zz in (0.5, 1.0, 1.5, 2.0):
        B.caja(-6.5, y - 0.3, Z0 + zz, -6.48, y - 0.22, Z0 + zz + 0.05, M["pantalla"])
# --- pasillo: cajas y franja amarilla en el piso
B.caja(-1.9, -1.0, Z0, -1.2, -0.3, Z0 + 0.6, M["carton"]); B.caja(1.3, 5.0, Z0, 2.0, 5.7, Z0 + 0.7, M["carton"])
for x in (-2.0, 1.95):
    B.caja(x, -13.5, Z0, x + 0.05, 13.6, Z0 + 0.01, M["amarillo"])
# --- almacen: dos estanterias largas con cajas
for xs in (6.5, 9.5):
    for y in (-3.5, 0.5, 4.5, 8.5, 11.5):
        for dx in (-0.55, 0.55):
            B.caja(xs + dx - 0.05, y - 0.05, Z0, xs + dx + 0.05, y + 0.05, Z0 + 2.4, M["metal"])
    for zz in (0.3, 1.1, 1.9):
        B.caja(xs - 0.6, -3.55, Z0 + zz, xs + 0.6, 11.55, Z0 + zz + 0.05, M["metal"])
        y = -3.3
        while y < 11.2:
            w = rnd.uniform(0.6, 1.0); h = rnd.uniform(0.4, 0.7)
            if rnd.random() < 0.8:
                B.caja(xs - 0.45, y, Z0 + zz + 0.05, xs + 0.45, y + w, Z0 + zz + 0.05 + h, M["carton"])
            y += w + 0.08
for (bx, by) in ((12.0, -5.2), (12.4, 11.8), (4.0, -5.0)):
    B.caja(bx, by, Z0, bx + 0.9, by + 0.9, Z0 + 0.8, M["carton"]); B.caja(bx + 0.1, by + 0.1, Z0 + 0.8, bx + 0.8, by + 0.8, Z0 + 1.4, M["carton"])
# "coming soon": muro de obra de madera con letrero, cinta, conos y foco
B.caja(13.3, -6.2, Z0, 13.55, 13.5, Z0 + 3.0, M["madera"])
B.caja(13.15, 0.0, Z0 + 0.9, 13.3, 10.0, Z0 + 2.6, M["oscuro"])                 # tablero oscuro del letrero
B.caja(13.12, -6.2, Z0 + 2.75, 13.3, 13.5, Z0 + 3.0, M["rayas"])                # franja de peligro arriba
texto("COMING SOON", 1.0, M["letrero"], (13.08, 5.0, Z0 + 1.95), (90, 0, -90), C_BUNKER, 0.06)
texto("UNDER CONSTRUCTION", 0.36, M["texto_blanco"], (13.08, 5.0, Z0 + 1.2), (90, 0, -90), C_BUNKER, 0.03)
for y in (-4.5, -1.0, 2.5, 6.0, 9.5, 12.5):                                     # postes con cinta
    B.caja(11.2, y - 0.06, Z0, 11.32, y + 0.06, Z0 + 1.0, M["amarillo"])
B.caja(11.24, -4.5, Z0 + 0.82, 11.28, 12.5, Z0 + 0.92, M["rayas"])
for y in (-2.8, 4.2, 11.0):                                                      # conos
    bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=0.25, radius2=0.03, depth=0.7, location=(12.3, y, Z0 + 0.35))
    c = bpy.context.object; c.data.materials.append(M["naranja"]); C_BUNKER.objects.link(c); scene.collection.objects.unlink(c)
# --- tienda: mostrador y 8 pedestales con bustos
B.caja(-17.2, -9.5, Z0, -16.2, 1.5, Z0 + 1.0, M["madera"]); B.caja(-17.3, -9.6, Z0 + 1.0, -16.1, 1.6, Z0 + 1.08, M["amarillo"])
for x in (-14.2, -11.0, -7.8, -5.0):
    for y in (-0.48, -8.7):
        bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=0.45, depth=1.0, location=(x, y, Z0 + 0.5))
        p = bpy.context.object; p.data.materials.append(M["amarillo"])
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.32, location=(x, y, Z0 + 1.35))
        s = bpy.context.object; s.data.materials.append(M["blanco"])
        for o in (p, s): C_BUNKER.objects.link(o); scene.collection.objects.unlink(o)
# --- spawn: plataforma octogonal, bancos y ventana verde
bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=1.9, depth=0.06, location=(0, -20.2, Z0 + 0.03))
o1 = bpy.context.object; o1.data.materials.append(M["amarillo"])
bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=1.4, depth=0.08, location=(0, -20.2, Z0 + 0.04))
o2 = bpy.context.object; o2.data.materials.append(M["suelo"])
for o in (o1, o2): C_BUNKER.objects.link(o); scene.collection.objects.unlink(o)
for (x, y) in ((-4.2, -17.0), (4.2, -17.0), (-4.2, -23.4), (4.2, -23.4)):
    B.caja(x - 0.25, y - 1.0, Z0, x + 0.25, y + 1.0, Z0 + 0.45, M["metal"])
B.caja(-6.36, -22.5, Z0 + 1.2, -6.3, -18.0, Z0 + 2.2, M["salida"])
# --- EXPOSICION DE ROLES en la pared este del spawn: tablero con las 4 etiquetas
XW = 6.48 - ESP / 2                                   # cara interior de la pared
B.caja(XW - 0.10, -25.4, Z0 + 0.5, XW, -15.0, Z0 + 3.3, M["borde"])                       # tablero
for (a0, a1, b0, b1) in ((-25.4, -15.0, 3.22, 3.3), (-25.4, -15.0, 0.5, 0.58),
                         (-25.4, -25.32, 0.5, 3.3), (-15.08, -15.0, 0.5, 3.3)):
    B.caja(XW - 0.13, a0, Z0 + b0, XW - 0.10, a1, Z0 + b1, M["amarillo"])                 # marco dorado
texto("ROLES", 0.42, M["letrero"], (XW - 0.13, -20.2, Z0 + 2.88), (90, 0, -90), C_BUNKER, 0.04)
ROLES = [("OWNER", (0.55, 0.30, 0.0), (1.0, 0.75, 0.15), -17.75, 2.15),
         ("MODERATOR", (0.0, 0.10, 0.55), (0.55, 0.75, 1.0), -22.65, 2.15),
         ("CONTENT CREATOR", (0.45, 0.0, 0.20), (1.0, 0.1, 0.1), -17.75, 1.15),
         ("JUNIOR MODERATOR", (0.04, 0.25, 0.08), (0.6, 1.0, 0.55), -22.65, 1.15)]
for nombre, placa, icono, yc, zc in ROLES:
    m_p = mat("Placa_" + nombre, placa, 0.4, emis=0.7)
    m_i = mat("Icono_" + nombre, icono, 0.3, emis=2.0)
    B.caja(XW - 0.16, yc - 2.3, Z0 + zc - 0.42, XW - 0.10, yc + 2.3, Z0 + zc + 0.42, M["borde"])   # borde negro
    B.caja(XW - 0.20, yc - 2.2, Z0 + zc - 0.34, XW - 0.16, yc + 2.2, Z0 + zc + 0.34, m_p)          # placa de color
    B.caja(XW - 0.23, yc + 1.62, Z0 + zc - 0.2, XW - 0.20, yc + 2.02, Z0 + zc + 0.2, m_i)          # icono
    if nombre == "OWNER":                                                                          # corona encima
        for dy in (-0.45, 0.0, 0.45):
            B.caja(XW - 0.2, yc + dy - 0.12, Z0 + zc + 0.42, XW - 0.14, yc + dy + 0.12, Z0 + zc + 0.7 + (0.08 if dy == 0 else 0), M["oro"])
        B.caja(XW - 0.2, yc - 0.6, Z0 + zc + 0.42, XW - 0.14, yc + 0.6, Z0 + zc + 0.52, M["oro"])
    texto(nombre, 0.3 if len(nombre) < 12 else 0.24, M["texto_blanco"], (XW - 0.235, yc - 0.25, Z0 + zc),
          (90, 0, -90), C_BUNKER, 0.02)
    luz("Luz_bunker_roles", (XW - 1.2, yc, Z0 + zc + 1.1), (1.0, 0.95, 0.85), 60, 0.2)
# luces de techo del bunker
PANEL_LUZ = Malla("Luces_techo")
for (x0, y0, x1, y1) in (CTRL, HALL, WARE, SHOP, SPAWN):
    nx, ny = max(1, int((x1 - x0) / 5)), max(1, int((y1 - y0) / 5))
    for i in range(nx):
        for j in range(ny):
            cx = x0 + (i + 0.5) * (x1 - x0) / nx; cy = y0 + (j + 0.5) * (y1 - y0) / ny
            PANEL_LUZ.caja(cx - 0.45, cy - 0.45, Z0 + H0 - 0.03, cx + 0.45, cy + 0.45, Z0 + H0, M["luz_blanca"])
            luz("Luz_bunker", (cx, cy, Z0 + H0 - 0.4), (1, 0.97, 0.9), 220, 0.4)
O_BUNKER = B.objeto(C_BUNKER)
O_LUCES0 = PANEL_LUZ.objeto(C_BUNKER)
T0 = Malla("Techo_bunker")
for (x0, y0, x1, y1) in (CTRL, HALL, WARE, SHOP, SPAWN):
    T0.caja(x0, y0, Z0 + H0, x1, y1, Z0 + H0 + 0.2, M["techo"])
O_TECHO0 = T0.objeto(C_TECHO0)

# ================================================================== NIVEL -1: LABERINTO 15x15 (celda 3 m)
N, CEL, HM = 15, 3.0, 3.0
X0M, Y0M = HATCH[0] - 7.5 * CEL, HATCH[1] + 7.5 * CEL       # celda (7,7) = START, justo bajo la escotilla
def centro(c, r): return (X0M + (c + 0.5) * CEL, Y0M - (r + 0.5) * CEL)

def zona(c, r):
    if c <= 3: return "RED"
    if r <= 3: return "LAB"
    if c >= 10: return "RUINS"
    if r >= 10: return "SEWERS"
    return "CORE"

ESTILO = {   # pared, suelo, luz de techo, color de la lampara
    "CORE":   ("panel", "suelo", "luz_blanca", (1.0, 0.97, 0.9)),
    "LAB":    ("azulejo", "suelo_blanco", "luz_blanca", (0.85, 1.0, 1.0)),
    "RED":    ("panel_rojo", "suelo_rojo", "luz_roja", (1.0, 0.12, 0.08)),
    "RUINS":  ("ladrillo", "suelo_marron", "luz_calida", (1.0, 0.7, 0.4)),
    "SEWERS": ("ladrillo_verde", "agua", "luz_verde", (0.5, 1.0, 0.6)),
}

# laberinto perfecto (backtracker) + un pasillo largo y recto en las cloacas (fila 12) para la persecucion
abierto = set()            # pares de celdas conectadas
visit = {(7, 7)}; pila = [(7, 7)]
while pila:
    c, r = pila[-1]
    vec = [(c + dc, r + dr) for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1))
           if 0 <= c + dc < N and 0 <= r + dr < N and (c + dc, r + dr) not in visit]
    if not vec: pila.pop(); continue
    n = rnd.choice(vec); abierto.add(frozenset(((c, r), n))); visit.add(n); pila.append(n)
FILA_CHASE, COL_A, COL_B = 12, 3, 11
for c in range(COL_A, COL_B):
    abierto.add(frozenset(((c, FILA_CHASE), (c + 1, FILA_CHASE))))
EXIT_FILA, REWARD = 9, (13, 0)

L = Malla("Laberinto")
GR = 0.1                                           # media pared (cada cara con el estilo de su zona)
for c in range(N):
    for r in range(N):
        cx, cy = centro(c, r); z = zona(c, r); est = ESTILO[z]
        L.caja(cx - CEL / 2, cy - CEL / 2, -0.3, cx + CEL / 2, cy + CEL / 2, 0.0 if z != "SEWERS" else -0.05, M[est[1]])
        for dc, dr, eje in ((1, 0, 'x'), (-1, 0, 'x'), (0, 1, 'y'), (0, -1, 'y')):
            vecina = (c + dc, r + dr)
            dentro = 0 <= vecina[0] < N and 0 <= vecina[1] < N
            if dentro and frozenset(((c, r), vecina)) in abierto: continue
            if not dentro and dc == -1 and r == EXIT_FILA: continue          # puerta de salida
            if eje == 'x':
                xw = cx + dc * CEL / 2
                L.caja(xw - dc * GR, cy - CEL / 2, 0, xw, cy + CEL / 2, HM, M[est[0]])
                if z == "LAB": L.caja(xw - dc * (GR + 0.03), cy - CEL / 2, 0, xw - dc * GR, cy + CEL / 2, 0.25, M["zocalo"])
            else:
                yw = cy - dr * CEL / 2
                L.caja(cx - CEL / 2, yw + dr * GR, 0, cx + CEL / 2, yw, HM, M[est[0]])
                if z == "LAB": L.caja(cx - CEL / 2, yw + dr * (GR + 0.03), 0, cx + CEL / 2, yw + dr * GR, 0.25, M["zocalo"])
            if not dentro:                                                     # cara exterior oscura
                if eje == 'x': L.caja(xw, cy - CEL / 2, 0, xw + dc * 0.25, cy + CEL / 2, HM, M["oscuro"])
                else:          L.caja(cx - CEL / 2, yw, 0, cx + CEL / 2, yw - dr * 0.25, HM, M["oscuro"])
# pilares oscuros en las esquinas de las celdas (como en tus capturas)
for i in range(N + 1):
    for j in range(N + 1):
        px, py = X0M + i * CEL, Y0M - j * CEL
        L.caja(px - 0.17, py - 0.17, 0, px + 0.17, py + 0.17, HM, M["oscuro"])
# sala de salida (verde) al oeste de la fila 9
ex, ey = centro(0, EXIT_FILA)
L.caja(X0M - 6.0, ey - 1.5, -0.3, X0M, ey + 1.5, 0.0, M["suelo"])
for yy in (ey - 1.5, ey + 1.5):
    L.caja(X0M - 6.0, yy - 0.12, 0, X0M, yy + 0.12, HM, M["ladrillo_verde"])
L.caja(X0M - 6.2, ey - 1.5, 0, X0M - 6.0, ey + 1.5, HM, M["ladrillo_verde"])
L.caja(X0M - 6.0, ey - 0.8, 0.0, X0M - 5.95, ey + 0.8, 2.3, M["salida"])
for k in range(3):
    L.caja(X0M - 1.0 - k * 0.8, ey - 1.0, 0.0, X0M - 0.8 - k * 0.8, ey + 1.0, 0.01, M["salida"])
texto("EXIT", 0.7, M["salida"], (X0M - 5.9, ey, 2.6), (90, 0, -90), C_LAB, 0.05)
luz("Luz_salida", (X0M - 3, ey, 2.4), (0.4, 1.0, 0.5), 300, 0.5)

# decoracion por zona + lampara de techo en cada celda
LUCES1 = Malla("Luces_laberinto")
DECO = Malla("Decoracion_laberinto")
T1 = Malla("Techo_laberinto")
for c in range(N):
    for r in range(N):
        cx, cy = centro(c, r); z = zona(c, r); est = ESTILO[z]
        if (c, r) != (7, 7):
            T1.caja(cx - CEL / 2, cy - CEL / 2, HM, cx + CEL / 2, cy + CEL / 2, HM + 0.25, M["techo"])
        LUCES1.caja(cx - 0.4, cy - 0.4, HM - 0.03, cx + 0.4, cy + 0.4, HM - 0.005, M[est[2]])
        luz(f"Luz_{z}", (cx, cy, HM - 0.35), est[3], 90 if z != "RED" else 110, 0.3)
        q = rnd.random()
        if z == "LAB" and q < 0.35:                                  # tubos brillantes y mesas con frascos
            bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=0.32, depth=1.7, location=(cx + 0.9, cy + 0.9, 0.95))
            t = bpy.context.object; t.data.materials.append(M["tubo"]); C_LAB.objects.link(t); scene.collection.objects.unlink(t)
            DECO.caja(cx + 0.55, cy + 0.55, 0, cx + 1.25, cy + 1.25, 0.12, M["oscuro"]); DECO.caja(cx + 0.55, cy + 0.55, 1.78, cx + 1.25, cy + 1.25, 1.9, M["oscuro"])
        elif z == "LAB" and q < 0.6:
            DECO.caja(cx - 1.1, cy - 0.4, 0.8, cx + 0.3, cy + 0.3, 0.86, M["blanco"])
            for dx in (-1.0, 0.2):
                for dy in (-0.3, 0.2): DECO.caja(cx + dx, cy + dy, 0, cx + dx + 0.06, cy + dy + 0.06, 0.8, M["oscuro"])
            for k in range(3): DECO.caja(cx - 0.8 + k * 0.25, cy - 0.15, 0.86, cx - 0.65 + k * 0.25, cy, 1.05, M["tubo"])
        elif z == "RED" and q < 0.4:                                 # cajas con franjas de peligro
            DECO.caja(cx - 1.2, cy - 1.2, 0, cx - 0.4, cy - 0.5, 0.9, M["oscuro"]); DECO.caja(cx - 1.2, cy - 1.2, 0.9, cx - 0.4, cy - 0.5, 1.0, M["rayas"])
        elif z == "RED" and q < 0.7:
            DECO.caja(cx + 1.2, cy - 1.0, 0, cx + 1.4, cy + 1.0, 1.0, M["rayas"])
        elif z == "RUINS" and q < 0.55:                              # escombros y antorchas
            for k in range(rnd.randint(2, 4)):
                bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=rnd.uniform(0.15, 0.3),
                                                      location=(cx + rnd.uniform(-1, 1), cy + rnd.uniform(-1, 1), 0.1))
                ro = bpy.context.object; ro.scale.z = 0.55; ro.data.materials.append(M["roca"])
                C_LAB.objects.link(ro); scene.collection.objects.unlink(ro)
            DECO.caja(cx - 1.38, cy - 0.08, 1.7, cx - 1.3, cy + 0.08, 2.0, M["antorcha"])
        elif z == "RUINS" and q < 0.7:
            bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.25, depth=1.0, location=(cx + 0.9, cy - 0.9, 0.5))
            co = bpy.context.object; co.data.materials.append(M["ladrillo"]); C_LAB.objects.link(co); scene.collection.objects.unlink(co)
        elif z == "SEWERS":                                          # charcos que brillan y tuberias
            if q < 0.5:
                bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=rnd.uniform(0.3, 0.6), depth=0.02,
                                                    location=(cx + rnd.uniform(-0.8, 0.8), cy + rnd.uniform(-0.8, 0.8), 0.0))
                ch = bpy.context.object; ch.scale.y = 0.7; ch.data.materials.append(M["charco"])
                C_LAB.objects.link(ch); scene.collection.objects.unlink(ch)
            if q > 0.6:
                DECO.caja(cx - 1.4, cy + 1.25, 2.2, cx + 1.4, cy + 1.4, 2.35, M["metal"])
        elif z == "CORE" and q < 0.25:
            DECO.caja(cx - 1.2, cy - 1.2, 0, cx - 0.5, cy - 0.5, 0.7, M["carton"])
# escalera amarilla de la START (sube hasta la escotilla del control room)
sx, sy = centro(7, 7)
for dx in (-0.35, 0.35):
    DECO.caja(sx + dx - 0.05, sy + 1.2, 0, sx + dx + 0.05, sy + 1.3, Z0 + 1.0, M["amarillo"])
k = 0.3
while k < Z0 + 0.9:
    DECO.caja(sx - 0.35, sy + 1.22, k, sx + 0.35, sy + 1.28, k + 0.05, M["oscuro"]); k += 0.35
texto("START", 0.4, M["texto_blanco"], (sx, sy, 0.02), (0, 0, 0), C_LAB, 0.01)
# recompensa dorada
rx, ry = centro(*REWARD)
bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.35, depth=0.8, location=(rx, ry, 0.4))
pe = bpy.context.object; pe.data.materials.append(M["oscuro"])
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=0.3, location=(rx, ry, 1.15))
tr = bpy.context.object; tr.data.materials.append(M["oro"])
for o in (pe, tr): C_LAB.objects.link(o); scene.collection.objects.unlink(o)
luz("Luz_recompensa", (rx, ry, 1.8), (1, 0.75, 0.3), 120, 0.2)

O_LAB = L.objeto(C_LAB); O_DECO = DECO.objeto(C_LAB); O_LUCES1 = LUCES1.objeto(C_LAB)
O_TECHO1 = T1.objeto(C_TECHO1)

# ------------------------------------------------------------------ mundo y render
w = bpy.data.worlds.new("Mundo"); scene.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.02, 0.025, 1)
scene.render.engine = 'BLENDER_EEVEE'
scene.eevee.taa_render_samples = 16
for attr, val in (("use_shadows", True), ("use_raytracing", True)):
    if hasattr(scene.eevee, attr): setattr(scene.eevee, attr, val)
scene.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in scene.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Standard'
scene.render.resolution_x, scene.render.resolution_y = 1280, 720

# ================================================================== EXPORTAR A UNITY (solo el mapa)
if "unity" in argv[1:]:
    exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else OUT,
                           "exportar_mapa_unity.py"), encoding="utf-8").read())
    raise SystemExit

# ================================================================== GORILA MONSTRUO
RUTA_G = os.path.join(OUT, "gorila_monstruo.blend")
with bpy.data.libraries.load(RUTA_G, link=False) as (src, dst):
    dst.objects = [n for n in src.objects if n not in ("Objetivo", "Referencia", "Suelo", "Camera", "Camara")]
C_GOR = coleccion("Gorila")
GOR = [o for o in dst.objects if o is not None and o.type not in ('CAMERA', 'LIGHT')]
for o in GOR: C_GOR.objects.link(o)
ARM = next(o for o in GOR if o.type == 'ARMATURE')
for o in GOR:
    for c in list(o.constraints): o.constraints.remove(c)
ESC = 0.55                                         # el gorila mide ~2.1 m en el mapa

# pivote de la persecucion: en el pasillo recto de la fila 12, mirando hacia +X (el jugador huye hacia el este)
ax, ay = centro(COL_A, FILA_CHASE)
PIV = bpy.data.objects.new("Persecucion", None); C_GOR.objects.link(PIV)
PIV.location = (ax, ay, 0.0); PIV.rotation_euler = (0, 0, math.radians(90)); PIV.scale = (ESC, ESC, ESC)
ARM.parent = PIV; ARM.location = (0, 0, 0)

# ================================================================== ANIMACION
F_BUNKER, F_LAB, F_CHASE, F_FIN = 1, 151, 271, 390
scene.frame_start, scene.frame_end = 1, F_FIN

def ocultar(objs, claves):
    for o in objs:
        for f, oculto in claves:
            o.hide_render = oculto; o.keyframe_insert("hide_render", frame=f)
            o.hide_viewport = oculto; o.keyframe_insert("hide_viewport", frame=f)
bunker_objs = list(C_BUNKER.objects) + [o for o in C_LUCES.objects if o.name.startswith("Luz_bunker")]
ocultar(bunker_objs, [(1, False), (F_LAB, True)])
ocultar([O_TECHO0], [(1, True)])
ocultar([O_TECHO1], [(1, True), (F_CHASE, False)])

# --- camara de vuelo (vista de arriba, como tus capturas)
tgt = bpy.data.objects.new("Mira", None); scene.collection.objects.link(tgt)
cam_d = bpy.data.cameras.new("Cam_vuelo"); cam_d.lens = 32
CAM = bpy.data.objects.new("Cam_vuelo", cam_d); scene.collection.objects.link(CAM)
tc = CAM.constraints.new('TRACK_TO'); tc.target = tgt; tc.track_axis = 'TRACK_NEGATIVE_Z'; tc.up_axis = 'UP_Y'
def orbita(f0, f1, centro_, radio, alto, a0, a1):
    for f in range(f0, f1 + 1, 5):
        u = (f - f0) / (f1 - f0); a = math.radians(a0 + (a1 - a0) * u)
        CAM.location = (centro_[0] + radio * math.cos(a), centro_[1] + radio * math.sin(a), centro_[2] + alto)
        CAM.keyframe_insert("location", frame=f)
        tgt.location = centro_; tgt.keyframe_insert("location", frame=f)
orbita(F_BUNKER, F_LAB - 1, (2.0, 0.0, Z0), 48, 38, -60, -10)
orbita(F_LAB, F_CHASE - 1, (HATCH[0], HATCH[1], 0.0), 44, 36, -100, -40)

# --- camara del jugador: huye por el pasillo de las cloacas mirando hacia atras al gorila
cam_j = bpy.data.cameras.new("Cam_jugador"); cam_j.lens = 17; cam_j.clip_start = 0.05
CAMJ = bpy.data.objects.new("Cam_jugador", cam_j); scene.collection.objects.link(CAMJ)
mira_j = bpy.data.objects.new("Mira_jugador", None); scene.collection.objects.link(mira_j)
tj = CAMJ.constraints.new('TRACK_TO'); tj.target = mira_j; tj.track_axis = 'TRACK_NEGATIVE_Z'; tj.up_axis = 'UP_Y'
m1 = scene.timeline_markers.new("vuelo", frame=1); m1.camera = CAM
m2 = scene.timeline_markers.new("persecucion", frame=F_CHASE); m2.camera = CAMJ
scene.camera = CAM

# --- carrera del gorila (en el espacio local del pivote: avanza hacia -Y local = +X del mapa)
pb = ARM.pose.bones
for b in pb: b.rotation_mode = 'XYZ'; b.rotation_euler = (0, 0, 0)
T_, APOYO, ZANCADA, ALTO_PIE = 14, 0.32, 1.9, 0.6
VEL = ZANCADA / (APOYO * T_)
objetivos = {}
for hueso in ("Espinilla.L", "Espinilla.R", "Antebrazo.L", "Antebrazo.R"):
    e = bpy.data.objects.new(f"IK_{hueso}", None); C_GOR.objects.link(e); e.parent = PIV
    c = pb[hueso].constraints.new('IK'); c.target = e; c.chain_count = 2
    objetivos[hueso] = (e, ARM.data.bones[hueso].tail_local.copy())
def paso(u):
    if u < APOYO: return ZANCADA / 2 - ZANCADA * (u / APOYO), 0.0
    v = (u - APOYO) / (1 - APOYO); s = v * v * (3 - 2 * v)
    return -ZANCADA / 2 + ZANCADA * s, math.sin(math.pi * v) ** 0.7
F_ATAQUE = 354
for fr in range(1, F_FIN + 1):
    t = max(0, fr - F_CHASE)
    corre = F_CHASE <= fr < F_ATAQUE
    cuerpo_y = -VEL * min(t, F_ATAQUE - F_CHASE)
    ciclo = t / T_
    if corre:
        bob = 0.26 * abs(math.sin(2 * math.pi * ciclo)) - 0.05; pitch = 15 + 3 * math.sin(4 * math.pi * ciclo)
        roll = 3.5 * math.sin(2 * math.pi * ciclo)
    elif fr >= F_ATAQUE:                                  # se lanza encima del jugador
        k = min(1.0, (fr - F_ATAQUE) / 8); bob = 0.5 * k; pitch = 15 + 10 * k; roll = 0
        cuerpo_y -= 1.0 * k
    else:
        bob, pitch, roll = 0.0, 0.0, 0.0
    ARM.location = (0, cuerpo_y, 0.06 + bob); ARM.keyframe_insert("location", frame=fr)
    ARM.rotation_euler = (math.radians(pitch), math.radians(roll), math.radians(roll * 0.5))
    ARM.keyframe_insert("rotation_euler", frame=fr)
    for hueso in ("Espinilla.L", "Espinilla.R"):
        e, rp = objetivos[hueso]
        if corre:
            rel, alto = paso((ciclo + (0 if hueso.endswith("L") else 0.5)) % 1.0)
        else:
            rel, alto = 0.0, 0.0
        e.location = (rp.x, rp.y + cuerpo_y - rel, rp.z + ALTO_PIE * alto); e.keyframe_insert("location", frame=fr)
    for hueso, s in (("Antebrazo.L", 1), ("Antebrazo.R", -1)):    # brazos estirados al frente, queriendo agarrar
        e, rp = objetivos[hueso]
        vaiven = math.sin(2 * math.pi * ciclo + (0 if s > 0 else math.pi)) if corre else 0.0
        if fr < F_CHASE:
            e.location = rp
        else:
            e.location = (0.75 * s + 0.08 * vaiven, cuerpo_y - 1.7 - 0.25 * vaiven, 2.3 + 0.15 * vaiven)
        e.keyframe_insert("location", frame=fr)
# boca del gorila: que se abra mas al atacar (si trae la shape key)
for o in GOR:
    sk = o.data.shape_keys if o.type == 'MESH' and o.data.shape_keys else None
    if sk and "Abrir" in sk.key_blocks and o.name.startswith(("Boca", "Lengua", "Encia", "Labio", "Diente_")):
        kb = sk.key_blocks["Abrir"]
        kb.value = 0.3; kb.keyframe_insert("value", frame=F_CHASE)
        kb.value = 0.6; kb.keyframe_insert("value", frame=F_ATAQUE - 10)
        kb.value = 2.0; kb.keyframe_insert("value", frame=F_ATAQUE + 6)

# ================================================================== EL JUGADOR: gorila normal (sin piernas)
# corre con los brazos (como en Gorilla Tag) por el pasillo, huyendo del monstruo
with bpy.data.libraries.load(os.path.join(OUT, "gorila_jugador.blend"), link=False) as (src, dst):
    dst.objects = [n for n in src.objects if n not in ("Objetivo", "Referencia", "Suelo", "Camera", "Camara")]
C_JUG = coleccion("Jugador")
JUG = [o for o in dst.objects if o is not None and o.type not in ('CAMERA', 'LIGHT')]
for o in JUG: C_JUG.objects.link(o)
ARMJ = next(o for o in JUG if o.type == 'ARMATURE')
for o in JUG:
    for c in list(o.constraints): o.constraints.remove(c)
ESCJ = 0.5
X_INI = ax + 12.0                                   # el jugador arranca 12 m por delante del monstruo
PJ = bpy.data.objects.new("Jugador_pivote", None); C_JUG.objects.link(PJ)
PJ.location = (X_INI, ay, 0.0); PJ.rotation_euler = (0, 0, math.radians(90)); PJ.scale = (ESCJ, ESCJ, ESCJ)
ARMJ.parent = PJ; ARMJ.location = (0, 0, 0)
pbj = ARMJ.pose.bones
for b in pbj: b.rotation_mode = 'XYZ'; b.rotation_euler = (0, 0, 0)
# MOVIMIENTO TIPO REALIDAD VIRTUAL: no hay cuerpo que camine; el jugador apoya las manos en el suelo
# y se empuja (como con los mandos de VR). Cada mano se clava en el suelo y se queda quieta en el mundo
# mientras el cuerpo se desliza hacia delante; luego se levanta y se lanza otra vez al frente.
# El cuerpo avanza a impulsos (acelera en cada empujon y planea entre uno y otro).
TJ, ZJ = 14, 1.52                                   # ciclo de los dos brazos (fotogramas) y empujon (unidades)
VJ = 2 * ZJ / TJ                                    # velocidad media (unidades del gorila por fotograma)
SURGE, ALCANCE, SUELO_M, ALTO_M = 0.45, 2.3, 0.25, 1.4
W_EMP = 4 * math.pi / TJ                            # dos empujones por ciclo
def cuerpo_y(t):                                    # posicion del cuerpo (local: -Y = adelante)
    t = max(0.0, t)
    return -VJ * (t - SURGE * math.sin(W_EMP * t) / W_EMP)
ikj = {}
for lado in ("L", "R"):
    e = bpy.data.objects.new(f"IKj_{lado}", None); C_JUG.objects.link(e); e.parent = PJ
    c = pbj[f"Antebrazo.{lado}"].constraints.new('IK'); c.target = e; c.chain_count = 2
    ikj[lado] = (e, ARMJ.data.bones[f"Antebrazo.{lado}"].tail_local.copy())
def mano_vr(t, fase, rp):
    u_tot = t / TJ + fase; c = math.floor(u_tot); u = u_tot - c
    apoyo = lambda cc: cuerpo_y((cc - fase) * TJ) - ALCANCE        # donde se clava la mano en el ciclo cc
    if u < 0.5:                                                     # apoyada: quieta en el mundo
        return Vector((rp.x * 0.8, apoyo(c), SUELO_M))
    v = (u - 0.5) / 0.5; s = v * v * (3 - 2 * v)                    # en el aire: vuelve al frente
    return Vector((rp.x * (0.8 - 0.15 * math.sin(math.pi * v)), apoyo(c) + (apoyo(c + 1) - apoyo(c)) * s,
                   SUELO_M + ALTO_M * math.sin(math.pi * v)))
T_FIN_J = F_ATAQUE - F_CHASE
for fr in range(1, F_FIN + 1):
    t = max(0, fr - F_CHASE)
    huye = F_CHASE <= fr < F_ATAQUE
    cy = cuerpo_y(min(t, T_FIN_J))
    if fr >= F_ATAQUE:                                       # el monstruo lo atrapa: cae hacia atras
        k = min(1.0, (fr - F_ATAQUE) / 10); bob = -0.9 * k; pitch = -60 * k; roll = 10 * k
    else:
        bob = pitch = roll = 0.0
    ARMJ.location = (0, cy, 0.08 + bob); ARMJ.keyframe_insert("location", frame=fr)
    ARMJ.rotation_euler = (math.radians(pitch), math.radians(roll), 0); ARMJ.keyframe_insert("rotation_euler", frame=fr)
    for lado, fase in (("L", 0.0), ("R", 0.5)):
        e, rp = ikj[lado]
        if huye:
            e.location = mano_vr(t, fase, rp)
        elif fr >= F_ATAQUE:                                   # se cubre la cara con los brazos
            k = min(1.0, (fr - F_ATAQUE) / 5)
            e.location = mano_vr(T_FIN_J, fase, rp).lerp(Vector((rp.x * 0.45, cy - 1.6, 3.3)), k)
        else:
            e.location = (rp.x, rp.y + cy, rp.z)
        e.keyframe_insert("location", frame=fr)

# en VR no ves tu cuerpo: solo los brazos. Se hace una malla con solo los brazos y manos del jugador.
CUERPO_J = next(o for o in JUG if o.type == 'MESH' and o.name.startswith("Gorila"))
BRAZOS_J = CUERPO_J.copy(); BRAZOS_J.data = CUERPO_J.data.copy(); BRAZOS_J.name = "Jugador_brazos_VR"
C_JUG.objects.link(BRAZOS_J)
import bmesh
nombres_vg = {g.index: g.name for g in BRAZOS_J.vertex_groups}
bm = bmesh.new(); bm.from_mesh(BRAZOS_J.data); dl = bm.verts.layers.deform.verify()
fuera = []
for v in bm.verts:
    pesos = v[dl]
    principal = nombres_vg.get(max(pesos.items(), key=lambda kv: kv[1])[0], "") if pesos else ""
    if not principal.startswith(("Antebrazo", "Mano", "Dedo")): fuera.append(v)
bmesh.ops.delete(bm, geom=fuera, context='VERTS'); bm.to_mesh(BRAZOS_J.data); bm.free()

# camara en PRIMERA PERSONA (los ojos del jugador):
#   primero mira hacia delante y ve sus propios brazos corriendo; luego gira la cabeza hacia atras
#   y ve al monstruo acercarse; el monstruo se le echa encima.
F_GIRO0, F_GIRO1 = F_CHASE + 36, F_CHASE + 50
OJOS = 3.35 * ESCJ                                     # altura de los ojos del gorila jugador (m)
for fr in range(F_CHASE, F_FIN + 1):
    t = fr - F_CHASE
    tt = min(t, F_ATAQUE - F_CHASE)
    xp = X_INI - cuerpo_y(tt) * ESCJ                                  # jugador (m)
    # cabeza de VR: casi no rebota, solo un pequeno balanceo con cada empujon
    bob = 0.03 * math.sin(W_EMP * t) if fr < F_ATAQUE else 0.0
    lado_cab = 0.04 * math.sin(W_EMP * t / 2) if fr < F_ATAQUE else 0.0
    u = min(1.0, max(0.0, (fr - F_GIRO0) / (F_GIRO1 - F_GIRO0))); u = u * u * (3 - 2 * u)
    ang = math.pi * u                                                 # 0 = adelante (+X), pi = atras (-X)
    CAMJ.location = (xp + 0.1, ay + lado_cab, OJOS + 0.08 + bob)
    if fr >= F_ATAQUE:                                                # cae de espaldas
        k = min(1.0, (fr - F_ATAQUE) / 10)
        CAMJ.location = (CAMJ.location.x - 0.3 * k + rnd.uniform(-0.04, 0.04), ay + rnd.uniform(-0.04, 0.04),
                         CAMJ.location.z - 0.6 * k + rnd.uniform(-0.04, 0.04))
    CAMJ.keyframe_insert("location", frame=fr)
    mira_j.location = (CAMJ.location.x + 5 * math.cos(ang), ay + 5 * math.sin(ang) * 0.6 + 4 * lado_cab,
                       OJOS - 3.8 * (1 - u) - 0.2 * u)
    mira_j.keyframe_insert("location", frame=fr)
# en VR solo se ven los brazos: el cuerpo se oculta durante la persecucion
ocultar([CUERPO_J], [(1, False), (F_CHASE, True)])
ocultar([BRAZOS_J], [(1, True), (F_CHASE, False)])
# fundido a negro al final (velo delante de la camara)
bpy.ops.mesh.primitive_plane_add(size=1.0)
velo = bpy.context.object; velo.name = "Velo"; velo.parent = CAMJ; velo.location = (0, 0, -0.15); velo.scale = (0.4, 0.25, 1)
mv = mat("Velo", (0, 0, 0), 1.0); mv.surface_render_method = 'BLENDED'
bv = mv.node_tree.nodes["Principled BSDF"]
for f, a, col, e in ((1, 0.0, (0.8, 0, 0), 0.0), (F_ATAQUE + 6, 0.0, (0.8, 0, 0), 0.0), (F_ATAQUE + 9, 0.5, (0.9, 0, 0), 0.8),
                     (F_ATAQUE + 16, 0.9, (0.2, 0, 0), 0.3), (F_FIN - 6, 1.0, (0, 0, 0), 0.0)):
    bv.inputs["Alpha"].default_value = a; bv.inputs["Alpha"].keyframe_insert("default_value", frame=f)
    bv.inputs["Emission Color"].default_value = (*col, 1); bv.inputs["Emission Color"].keyframe_insert("default_value", frame=f)
    bv.inputs["Emission Strength"].default_value = e; bv.inputs["Emission Strength"].keyframe_insert("default_value", frame=f)
velo.data.materials.append(mv)

# ------------------------------------------------------------------ salida
def render_video(nombre):
    ims = scene.render.image_settings
    if hasattr(ims, "media_type"): ims.media_type = 'VIDEO'
    ims.file_format = 'FFMPEG'
    scene.render.ffmpeg.format = 'MPEG4'; scene.render.ffmpeg.codec = 'H264'
    scene.render.ffmpeg.constant_rate_factor = 'HIGH'
    scene.render.filepath = os.path.join(OUT, nombre)
    bpy.ops.render.render(animation=True)

if "exhibicion" in argv[1:]:     # foto de la exposicion de roles desde dentro del spawn y desde arriba
    scene.frame_set(75)
    cd = bpy.data.cameras.new("Cam_roles"); cd.lens = 26
    cr = bpy.data.objects.new("Cam_roles", cd); scene.collection.objects.link(cr)
    mr = bpy.data.objects.new("Mira_roles", None); scene.collection.objects.link(mr)
    t_ = cr.constraints.new('TRACK_TO'); t_.target = mr; t_.track_axis = 'TRACK_NEGATIVE_Z'; t_.up_axis = 'UP_Y'
    for nombre, cl, ml in (("exhibicion_roles.png", (-3.5, -20.2, Z0 + 1.8), (6.3, -20.2, Z0 + 1.9)),
                           ("exhibicion_roles_arriba.png", (-8.0, -32.0, Z0 + 14.0), (2.0, -20.2, Z0 + 0.5))):
        cr.location = cl; mr.location = ml; scene.camera = cr
        for m in list(scene.timeline_markers): scene.timeline_markers.remove(m)
        scene.render.filepath = os.path.join(OUT, nombre)
        bpy.ops.render.render(write_still=True)
    print("LISTO exhibicion"); raise SystemExit

if PRUEBA:
    for fr in [int(a) for a in argv[1:] if a.isdigit()] or (282, 290, 298):
        scene.frame_set(fr)
        scene.render.filepath = os.path.join(OUT, f"prueba_mapa_{fr:03d}.png")
        bpy.ops.render.render(write_still=True)
    print("LISTO prueba"); raise SystemExit
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "mapa_bunker.blend"))
if "guardar" in argv[1:]:        # solo el .blend, sin video
    print("LISTO guardado"); raise SystemExit
render_video("mapa_bunker.mp4")
print("LISTO mapa")
