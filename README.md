# LostMonkeys

Juego de terror en VR para Meta Quest: eres un gorila en un búnker subterráneo y un monstruo te busca.
Los personajes se hacen con scripts de Python para Blender 5.3; el juego está en Unity 6.

## Contenido

| Carpeta / archivo | Qué es |
|---|---|
| `Unity/` | El proyecto de Unity completo (`Assets`, `Packages`, `ProjectSettings`). Ver `Unity/Assets/Gorila/LEEME_UNITY.md` |
| `UndergroundBunker_paquete/` | El paquete original del búnker (unitypackage, carpeta de Unity, Blender e imágenes) |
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

Estado: **prototipo**, en la rama `prototipo`. En Unity, menú **Gorila VR**:

- **Crear emulador para PC**: el juego completo en Windows, sin gafas (`Builds/PC/LostMonkeys.exe`). W A S D para moverse,
  ratón para mirar, Shift correr, Ctrl agacharse, Espacio saltar, Esc pausa.
- **Crear APK para Quest**: `Builds/LostMonkeys_prototipo.apk`.

Qué trae: un monstruo distinto por nivel, sonidos grabados (`Unity/Assets/Gorila/Resources/Sonidos`), más brillo y calidad,
y 86 objetos que el monstruo rompe si se atora (vuelven a aparecer a los 5 minutos).

Pendiente:

- En las Quest, las manos de gorila están colocadas en vertical en vez de hacia delante.
- La escalera de salida del laberinto (`LADDERZONE_MazeExit`) lleva fuera del mapa; solo está bloqueada en PC.
- Probar en las gafas la fluidez con la calidad nueva.
- Antes de publicar el juego: comprobar los derechos de los sonidos grabados.
