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
| `crear_arana.py` | Genera el monstruo araña de las minas (modelo, rig, texturas y animaciones): `blender -b --python crear_arana.py -- <carpeta>` |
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

- Dos monstruos por nivel: uno en el laberinto y, en las minas, una araña gigante de diez patas que camina, corre, te agarra y te muerde.
- Un laberinto gigante (75 x 75 m) con 40 trampas, pilas y botiquines, y minas grandes con lava.
- 60 monedas escondidas por todo el mapa: 10 en el búnker, 30 en el laberinto y 20 en las minas.
- Láseres y pinchos que quitan vida. Al quedarte sin vida vuelves al principio del laberinto; los botiquines curan.
- 267 objetos que el monstruo rompe si se atora (vuelven a aparecer a los 5 minutos).
- En las gafas andas apoyando las manos en el suelo y empujando. El suelo del juego queda a la altura de tu cadera (se mide solo al empezar), así no tienes que agacharte. Solo se ven las manos de gorila: sin el modelo del mando ni el rayo rojo.
- Gravedad más ligera: saltos más largos y caídas más suaves.
- Movimiento con las manos rehecho: no bota, frena al apoyar las manos quietas y se puede empujar de las paredes. Se comprueba sin gafas con `LostMonkeys.exe -batchmode -prueba <carpeta> -vr`, que simula la cabeza y las manos.
- Texturas de terror en paredes, suelos y minas, con suciedad grande para que no se note que se repiten.
- Sin el logo de Unity al arrancar.
- En PC el gorila anda a cuatro patas, con hombros y brazos que apoyan las manos en el suelo.
- Las paredes ya no se atraviesan: el cuerpo choca y resbala por ellas, y si te metes en una andando por tu habitación te saca.
- Calidad BAJA, MEDIA o ALTA al empezar (en las gafas, tres botones que tocas con la mano; en PC, abajo en la pantalla de inicio o teclas 1, 2, 3). Si no va fluido, elige una más baja. Se guarda para la próxima vez.

Pendiente:

- Las monedas y las pilas solo se cuentan: todavía no hacen nada.
- Probar el APK en las gafas (andar con las manos, suelo a la altura de la cadera, trampas, barra de vida, monedas y fluidez con el laberinto grande).
- Antes de publicar el juego: comprobar los derechos de los sonidos grabados.
