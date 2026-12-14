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
