# Cómo pasar todo a Unity

Arrastra la carpeta **Unity** entera dentro de `Assets/` de tu proyecto.

## Jugar con Meta Quest (camino rápido)

1. **Unity Hub:** instala **Unity 6 (LTS)** con **Android Build Support** (con OpenJDK y Android SDK & NDK).
2. **Proyecto nuevo:** elige la plantilla **Universal 3D** y arrastra la carpeta **Unity** a `Assets`.
3. **Paquetes:** en *Window → Package Manager → Unity Registry* instala:
   - **XR Interaction Toolkit**. En su pestaña *Samples* importa **Starter Assets**.
   - **AI Navigation**, para que el monstruo encuentre el camino.
   - **XR Plugin Management**, si no se instaló solo.
4. **Configurar VR:** en *Edit → Project Settings → XR Plug-in Management*:
   - En la pestaña **Android** marca **OpenXR** y el grupo **Meta Quest Support**.
   - En la pestaña **PC** marca **OpenXR**, para probar con Quest Link.
   - En **OpenXR → Enabled Interaction Profiles** añade **Oculus Touch Controller Profile** en las dos pestañas.
   - Si aparece un triángulo amarillo, pulsa **Fix All**.
5. **Montar la escena:** en la barra de menús pulsa **Gorila VR → Montar escena VR**. Crea `EscenaVR` con:
   - el mapa con colisiones,
   - el jugador VR con manos de gorila y movimiento con los brazos,
   - el monstruo con su IA, que ruge, te persigue y te atrapa.
6. **Probar:** elige una de estas formas.
   - **Con Quest Link (rápido):**
     1. Instala la app **Meta Quest Link** en el PC.
     2. Conecta las Quest por cable USB‑C o con Air Link y acepta Link en las gafas.
     3. Pulsa **Play** en Unity.
   - **Instalado en las gafas:**
     1. Activa el **modo desarrollador**: app Meta Horizon del móvil → Dispositivos → Modo desarrollador.
     2. Conecta las gafas por USB y acepta la depuración.
     3. En *File → Build Profiles → Android* pulsa **Switch Platform** y luego **Build and Run**.

Si en las gafas el monstruo o las manos salen girados, ajústalos en el Inspector:
- **Monstruo:** rota el hijo del modelo 180° en Y.
- **Manos:** cambia la rotación de `Mano_L` y `Mano_R`.

Los scripts no se pudieron probar dentro de Unity al prepararlos. Si la consola de Unity muestra algún error, cópialo y lo corrijo.

## Archivos

| Archivo | Qué es |
|---|---|
| `Mapa_Bunker.fbx` | El mapa completo: búnker (nivel 0), laberinto (nivel -1), techos, decoración y exposición de roles. Escala real: 1 unidad = 1 metro |
| `Mapa_Bunker.glb` | El mismo mapa en glTF (por si usas un importador glTF) |
| `Mapa_Luces.fbx` | Solo las luces del mapa (opcional) |
| `Texturas/*.png` | Texturas horneadas (ladrillo, azulejos, suelos…). Cada imagen cubre 3 x 3 m y se repite sin cortes |
| `Monstruo.fbx` | Gorila monstruo (~2,2 m) con esqueleto y 7 animaciones |
| `Jugador.fbx` | Gorila jugador sin piernas (~1,5 m) con esqueleto y 3 animaciones |
| `Manos_VR.fbx` | Mano_L y Mano_R (antebrazo + mano de gorila) para poner en los mandos de VR |
| `Scripts/MovimientoBrazosVR.cs` | Script de movimiento con los brazos (VR) |
| `previa_*.png` | Hojas con poses de cada animación (para ver qué es cada una) |
| `*.blend` | Versiones de Blender ya limpias (por si quieres retocar algo) |

## Animaciones

**Monstruo:** `Idle`, `Caminar` (brazos arrastrando), `Correr` (una mano abajo, otra queriendo agarrar), `Agarrar`, `Morder`, `Lanzar`, `Rugir`.
**Jugador:** `Idle`, `Correr` (corre con los brazos), `Caer`.

Todas son **en el sitio** (no avanzan solas): el movimiento lo hace tu script (CharacterController / NavMeshAgent).

## Ajustes de importación

**Personajes (Monstruo.fbx y Jugador.fbx)**
1. Pestaña **Rig**: Animation Type = **Generic**, Avatar Definition = *Create From This Model*, Root node = el esqueleto.
2. Pestaña **Animation**: marca **Loop Time** en `Idle`, `Caminar` y `Correr`. Las demás se quedan sin loop.
3. Pestaña **Materials**: *Extract Textures…* y *Extract Materials…* para poder editarlos.
4. Crea un **Animator Controller** y arrastra los clips. Ejemplo para el monstruo:
   Idle → Caminar → Correr (según la velocidad) → Agarrar → Morder → Lanzar / Rugir.

**Mapa (Mapa_Bunker.fbx)**
1. Pestaña **Model**: marca **Generate Colliders** (las paredes y los suelos ya chocan) y **Generate Lightmap UVs**.
2. Marca el objeto del mapa como **Static** y hornea la luz (*Window > Rendering > Lighting > Generate Lighting*).
3. Si las texturas se ven estiradas: selecciona la textura PNG → Wrap Mode = **Repeat**.

## Jugador en realidad virtual (moverse con los brazos)

El jugador no camina: apoya las manos en el suelo o en las paredes y se empuja, como en el video.

1. Instala **XR Interaction Toolkit** (o usa tu rig VR) y pon un **XR Origin** en la escena.
2. Arrastra `Manos_VR.fbx` a la escena. Pon **Mano_L** como hija de *LeftHand Controller* y **Mano_R** como hija de *RightHand Controller* (posición 0,0,0; gíralas hasta que te queden cómodas).
3. En el objeto raíz del XR Origin:
   - Añade un **Rigidbody** y un **SphereCollider** (radio ~0.3) a la altura de la cabeza. Ponlo en una capa propia, por ejemplo "Jugador".
   - Añade el script `Scripts/MovimientoBrazosVR.cs` y rellena *cabeza*, *mandoIzquierdo* y *mandoDerecho*.
   - En **capasSuelo** marca las capas del mapa, pero NO la capa "Jugador".
4. El mapa necesita colliders (**Generate Colliders**, ver arriba).
5. Ajustes del script:
   - *fuerzaEmpujon* cambia lo fuerte que te lanzas.
   - *velocidadMaxima* limita la velocidad.
   - *radioMano* es el tamaño del contacto de la mano.
6. En la cámara, pon el **Near Clip Plane** en **0.05** para que las manos no se corten.

`Jugador.fbx` sigue sirviendo como cuerpo para que los demás jugadores te vean (multijugador) o para un modo sin VR. Trae un punto **PuntoCamara** en la cabeza. El monstruo trae **PuntoBoca** para colocar al jugador cuando lo muerde.

## Detalles

- El contorno negro de los gorilas es una malla invertida con el material `Contorno`; funciona tal cual con los shaders normales de Unity (que no dibujan caras traseras). Si ves el contorno por delante, pon ese material en *Render Face = Back*.
- Si algún personaje sale mirando hacia atrás, gíralo 180° en Y dentro de un objeto padre.
- La boca del monstruo va fija abierta.

## Volver a generar

Desde la carpeta del proyecto:

```
blender --background --python crear_mapa.py -- . unity
blender --background gorila_monstruo.blend --python exportar_personajes_unity.py -- . monstruo
blender --background gorila_jugador.blend  --python exportar_personajes_unity.py -- . jugador
```
