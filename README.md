# LostMonkeys

Juego de terror en VR para Meta Quest: eres un gorila en un búnker subterráneo y un monstruo te busca.
Los personajes se hacen con scripts de Python para Blender 5.3; el juego está en Unity 6.

## Contenido

| Carpeta / archivo | Qué es |
|---|---|
| `Unity/` | El proyecto de Unity completo (`Assets`, `Packages`, `ProjectSettings`). Ver `Unity/Assets/Gorila/LEEME_UNITY.md` |
| `UndergroundBunker_paquete/` | El paquete del mapa tal como llegó (la última versión) |
| `crear_gorila.py` | Genera el gorila (modelo, rig, colores, versión sin piernas para el jugador) |
| `monstruo_referencia.py` | Da al monstruo su aspecto: negro, ojos que brillan y raja con dientes de la cara a la espalda |
| `exportar_personajes_unity.py` | Exporta el monstruo y el jugador a Unity (FBX con animaciones) |
| `animar_hablar.py` | Cara, habla, mordida, caminar/correr |
| `animar_etiquetas*.py`, `juntar_etiquetas.py` | Etiquetas de roles animadas |
| `*.blend`, `*.fbx`, `*.glb` | Modelos |

Los videos y las fotos de prueba no se suben al repositorio.

## Rehacer el monstruo

`gorila_monstruo.blend` ya es el monstruo nuevo (negro, ojos que brillan, raja con dientes).
Para exportarlo otra vez a Unity con sus animaciones:

```
blender -b gorila_monstruo.blend --python exportar_personajes_unity.py -- . monstruo
```

Después copia `Unity/Monstruo.fbx` a `Unity/Assets/Gorila/` y en Unity pulsa **Gorila VR → Montar nivel búnker**.

## Prototipo 0.1

Estado: **prototipo**, en la rama `prototipo`. Para probarlo en Windows sin gafas, descarga `LostMonkeys_PC_prueba.zip` en
**Releases**, descomprímelo y abre `LostMonkeys.exe`. W A S D para moverse, ratón para mirar, Shift correr, Ctrl agacharse,
Espacio saltar, Esc pausa.

En Unity, menú **Gorila VR**:

- **Jugar**: abre la escena y le da a Play (con teclado y ratón si no hay gafas conectadas).
- **Crear emulador para PC**: `Builds/PC/LostMonkeys.exe`.
- **Crear APK para Quest**: `Builds/LostMonkeys_prototipo.apk`.

Qué trae:

- Dos monstruos de tipos distintos por nivel: uno en el laberinto y otro en las minas.
- Minas grandes con lava, y un laberinto con llaves, monedas, pilas y botiquines.
- Láseres y pinchos que quitan vida. Al quedarte sin vida vuelves al principio del laberinto; los botiquines curan.
- 140 objetos que el monstruo rompe si se atora (vuelven a aparecer a los 5 minutos).

Pendiente:

- El monstruo del laberinto se atasca y no llega a la zona de las llaves.
- Las llaves, monedas y pilas solo se cuentan: todavía no abren ni hacen nada.
- Crear el APK con este mapa y probarlo en las gafas (manos, trampas, barra de vida y fluidez).
- Antes de publicar el juego: comprobar los derechos de los sonidos grabados.
