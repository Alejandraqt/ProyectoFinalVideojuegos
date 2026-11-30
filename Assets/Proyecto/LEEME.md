# Proyecto final – Juego de plataformas en tercera persona

## Controles
| Tecla | Acción |
|---|---|
| WASD / flechas | Moverse (relativo a la cámara) |
| Shift | Correr |
| Espacio | Saltar |
| Ratón | Mirar / apuntar |
| Clic izquierdo | Disparar rayo |
| Esc | Liberar el cursor (clic para volver a capturarlo) |
| F1 | Mostrar de nuevo la ayuda de controles |
| R | Jugar de nuevo (pantalla de victoria) |

## Cómo construir los niveles
1. Importa los assets gratuitos del Asset Store (Window > Package Manager > My Assets).
2. Menú **Proyecto > 1. Abrir configuración** y arrastra los prefabs a cada lista:
   - **Jugador / Enemigo**: modelo con rig *Humanoid*. Las animaciones (idle, walk, run, jump, death...) se buscan
     solas por nombre en la carpeta del modelo; también puedes asignarlas a mano.
   - **Por nivel**: plataformas, plataformas de arena (opcional), obstáculos de 1 rayo, obstáculos resistentes,
     decoración, fondo lejano, skybox y música.
   - **Interfaz**: prefab de barra de vida (`ProgressBar/UI ProgressBar.prefab`) y su pitido de vida baja.
3. Menú **Proyecto > 4. Construir ambos niveles**. Se generan `Assets/Scenes/Nivel1.unity` y `Nivel2.unity`
   (con NavMesh, iluminación, post-procesado y Build Settings).
4. Abre `Nivel1` y pulsa Play.

Los campos vacíos se rellenan con recursos generados (sonidos, música, partículas) o con figuras temporales
(plataformas, obstáculos, personajes). El diálogo final indica qué falta asignar: **las figuras temporales
deben sustituirse por assets del Asset Store antes de entregar**.

Si algún material se ve rosa: *Window > Rendering > Render Pipeline Converter > Material Upgrade*
(o *Proyecto > Utilidades > Convertir materiales...*).

## Assets usados (Asset Store, gratuitos)
| Uso | Nivel 1 – Low Poly Dungeons Lite | Nivel 2 – Sci-Fi Styled Modular Pack |
|---|---|---|
| Plataformas | Ground_01 / Ground_03 / Mud_04 + roca debajo (Rock_01) | floor_2 / 3 / 4 / 5 + projector_2 debajo |
| Obstáculos de 1 rayo | Box_02, Pot_01, Table_01 | container_small, Battery, Battery_medium, vending_machine |
| Obstáculos resistentes | Wall_27 | door_2, glass_panel_1_with_door |
| Decoración / fondo | Column_01, Jug_02, Chair_05, Light_08, Bottle_05 / Rock_01 | plantas, consolas, hydroponic, column_middle / máquinas grandes |

- Barra de vida del HUD: asset **ProgressBar** (`UI ProgressBar.prefab`). Se actualiza con la vida del jugador,
  cambia de verde a rojo y, con 20 de vida o menos, suena su pitido (`beep.wav`).

- Jugador: Survivalist (1). Enemigos: Survivalist (2), (3) y (4). Animaciones de Starter Assets
  (Idle, Walk_N, Run_N, InAir). El paquete no trae "morir" ni "atacar": el constructor las genera
  (`Generado/Animaciones/Morir_Generado.anim` y `Atacar_Generado.anim`, un puñetazo).
- En `Survivalist/StarterAssets/Editor` se desactivó el menú de Starter Assets que requiere Cinemachine 2
  (provocaba un error de compilación con Cinemachine 3).

## Contenido de cada nivel
| | Nivel 1 – Isla | Nivel 2 – Espacio |
|---|---|---|
| Plataformas | 18 (camino en zigzag, 3 arenas) | 14 (espiral curva, 2 móviles, 1 ascensor) |
| Obstáculos | 11 (6 necesitan 3–5 rayos) | 10 (5 necesitan 3–5 rayos) |
| Enemigos | 11 | 9 (más rápidos y resistentes) |
| Ambiente | Día, cielo azul | Ocaso violeta, luces de acento |

## Reglas
- Obstáculo destruido: 50 puntos. Enemigo destruido: 100 puntos (el doble).
- Vida inicial 100; los enemigos quitan vida al alcanzar al jugador.
- Caer al vacío o quedarse sin vida: "JUEGO TERMINADO" y reinicio a los 10 segundos.
- Al destruir todos los enemigos se pasa al Nivel 2; al terminar el Nivel 2, victoria.

## Estructura
- `Scripts/Runtime`: jugador, cámara, disparo, enemigos (NavMeshAgent), obstáculos, HUD, audio, GameManager.
- `Scripts/Editor`: configuración, diseño de los niveles (`LevelLayouts.cs`), constructor de escenas,
  generador de sonidos y de efectos de partículas.
