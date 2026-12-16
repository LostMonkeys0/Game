# LostMonkeys en Unity

El proyecto de Unity completo está en la carpeta `Unity/` del repositorio (`Assets`, `Packages`, `ProjectSettings`).
Ábrelo con **Unity 6** (6000.7) desde Unity Hub: *Add → Add project from disk → carpeta `Unity`*.

## El juego

Todo pasa en el **búnker subterráneo** (`Assets/UndergroundBunker`): búnker, laberinto de alcantarillas y minas.

- Eres un gorila en VR: te mueves apoyando las manos en el suelo y empujándote.
- Hay **dos monstruos**, uno en el laberinto y otro en las minas, de tipos distintos. El monstruo es: negro, con ojos blancos que brillan y una boca con dientes que le cruza la cara,
  la cabeza y la espalda. La boca del pecho respira y se abre cuando ruge o te persigue.
- A veces se **asoma desde una esquina** a mirarte; si te acercas, va a por ti.
- Las luces fallan, hay apagones y música que sube cuando te persigue.
- La **SALIDA** verde está al fondo de las minas. Al cruzarla vuelves al búnker un nivel más abajo:
  más oscuro, más luces rotas y el monstruo más rápido.

## Montar y probar

1. **Gorila VR → Configurar todo para Meta Quest** (la primera vez): XR, Android y la escena.
2. **Gorila VR → Montar nivel búnker**: rehace `Assets/Gorila/EscenaBunker.unity` (materiales, colisiones,
   NavMesh, jugador VR, luces y monstruo) y la deja como única escena del juego.
3. **Probar**:
   - Con **Quest Link**: conecta las gafas y pulsa **Play**.
   - En las gafas: **Gorila VR → Crear APK para Quest** e instálalo (modo desarrollador activado).

## Archivos

| Archivo | Qué es |
|---|---|
| `EscenaBunker.unity` | La escena del juego |
| `Monstruo.fbx`, `Monstruo.prefab`, `Monstruo.controller` | El monstruo, sus 7 animaciones y su IA |
| `Manos_VR.fbx`, `Jugador.fbx` | Manos de gorila para los mandos y el cuerpo del jugador |
| `Scripts/` | IA del monstruo, movimiento con los brazos, luces, sonidos, nivel búnker |
| `Editor/`, `EditorXR/` | Botones del menú *Gorila VR* |
| `Shaders/VHS.shader` | Filtro de cinta VHS |

El monstruo se rehace en Blender con `monstruo_referencia.py` y `exportar_personajes_unity.py` (ver el README del repositorio).
