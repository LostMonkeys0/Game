# Gorila: búnker y laberinto

Un gorila low-poly, su versión monstruo y un mapa (búnker y laberinto) con una persecución en primera persona estilo VR. Todo se genera con scripts de Python para Blender 5.3 y está preparado para pasarlo a Unity.

## Contenido

| Carpeta / archivo | Qué es |
|---|---|
| `crear_gorila.py` | Genera el gorila (modelo, rig, colores, versión sin piernas para el jugador) |
| `animar_hablar.py` | Cara, habla, monstruo, mordida, caminar/correr |
| `crear_mapa.py` | Mapa búnker + laberinto, monstruo, jugador VR y video |
| `animar_etiquetas*.py`, `juntar_etiquetas.py` | Etiquetas de roles animadas |
| `exportar_mapa_unity.py`, `exportar_personajes_unity.py` | Exportación a Unity |
| `Unity/` | Todo listo para Unity (FBX, texturas, script VR). Ver `Unity/LEEME_UNITY.md` |
| `*.blend`, `*.glb`, `*.fbx`, `*.mp4`, `*.png` | Resultados generados |

## Regenerar

```
blender --background --python crear_mapa.py -- .
blender --background --python crear_mapa.py -- . unity
blender --background gorila_monstruo.blend --python exportar_personajes_unity.py -- . monstruo
blender --background gorila_jugador.blend  --python exportar_personajes_unity.py -- . jugador
```
