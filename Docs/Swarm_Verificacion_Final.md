# Informe de Verificación Independiente QA — Fase 5 (Antes vs Después)

- **Proyecto:** Original Entity (`Unity 6000.7.0f1`, URP `17.7.0`)
- **Agente:** `jugador-qa` (QA de Jugabilidad, Navegación y Puertas)
- **Fecha de verificación:** 2026-12-15
- **Herramienta de auditoría:** `Assets/Editor/SwarmAuditTools.cs` (`RunPhase5Audit`, Unity batchmode con Metal)
- **Capturas "ANTES" (intactas):** `Docs/Swarm_Capturas/antes/` (37 vistas 1ra persona + 14 close-ups de problemas)
- **Capturas "DESPUÉS" (finales):** `Docs/Swarm_Capturas/despues/` (40 vistas 1ra persona + 17 comparativas de puertas en `despues/comparativa_puertas/`)
- **Veredicto Global:** **APROBADO** — **0 errores C#**, **49/49 puertas con 0 colisiones de hoja y 100% umbral transitable**, **18/18 tests PlayMode PASS en Metal**, **0 regresiones P0/P1 abiertas**.

---

## 1. Resumen Ejecutivo — Antes vs Después

| Indicador QA | Fase 1 (ANTES) | Fase 5 Ronda 1 (Detectó Regresiones) | Fase 5 Final (DESPUÉS) | Estado |
|---|---:|---:|---:|---|
| **Puertas auditadas (4 escenas)** | 49 (18 L0, 28 L-1, 3 GT) | 49 | **49** | OK |
| **Puertas con colisión de hoja al abrir (`CFG_HIT`)** | **11** (2 L0, 8 L-1, 1 GT) | 1 (`LAB_Door_Archive`) | **0 / 49** | **FIXED** |
| **Puertas con umbral bloqueado (`Threshold=False`)** | **6** (4 L0, 2 L-1) | 0 | **0 / 49** | **FIXED** |
| **Puertas con dirección de apertura ilógica / pasillo** | **13** (1 L0, 12 L-1) | 0 | **0 / 49** | **FIXED** |
| **Sistema de interacción unificado (`E`)** | Doble (`E` + `F` en conflicto) | Unificado (`E`) | **Unificado (`E`, sin `PlayerInteractor` duplicado)** | **FIXED** |
| **Nivel 0 `unlockAllDoors`** | `True` (cerraduras desactivadas) | `False` | **`False` (14 pickups + 4 lectores alcanzables)** | **FIXED** |
| **Nivel -1 Bootstrap (`Keycard` + `HidingCloset_Cap2`)** | Ausente | Presente y alcanzable | **Presente, `Keycard_CentralLab` y `HidingCloset_Cap2` OK** | **FIXED** |
| **Nivel 0 Vestíbulo exterior (`Door_Airlock_Entry`)** | Caída al vacío (`X < 0`) | Vestíbulo sólido creado | **Vestíbulo transitable (`0/7` bloqueos), sin caída al vacío** | **FIXED** |
| **Pasillos principales Nivel -1 (6 tramos)** | Sin auditar / props bloqueando | 2 pasillos bloqueados (`Extinguisher_ElevCore`, `BioBin_CorrE`) | **6 / 6 pasillos 100% despejados (`0` puntos bloqueados)** | **FIXED** |
| **`Gameplay_Test` `LAB_CrouchGap`** | `bottomY = 1.075 m` (imposible agachado) | `bottomY = 1.475 m` | **`1.475 m` (`standPass=False, crouchPass=True`)** | **FIXED** |
| **`Gameplay_Test` `LAB_Ramp -> LAB_Platform`** | Solape X = `0.30 m` (estrecho) | Solape X = `1.60 m` | **Solape X = `1.60 m` (`2.5x` diámetro jugador)** | **FIXED** |
| **`Gameplay_Test` `LAB_HidingCabinet/ExitPoint`** | `Y = 0.05 m` | **REGRESIÓN P0: `Y = -0.90 m` bajo el suelo** | **`worldPos = (8.00, 0.05, -6.99)`, `standClear=True`** | **FIXED** |
| **`BodycamTest` `TEST_Ramp` vs `TEST_Step3` + borde sur** | Solapados + caída al vacío sur | Separados + `TEST_FrontWall` | **Sin solape + `TEST_FrontWall` cierra borde sur** | **FIXED** |
| **URP `VolumeProfile` (null components)** | Nulos/incompletos en 4 escenas | 0 nulls (5/5 por escena) | **0 nulls en 4/4 escenas (5/5 overrides válidos)** | **FIXED** |
| **`ReflectionProbes` horneados** | 0 | 24 / 24 | **24 / 24 horneados** (10 L0, 11 L-1, 2 GT, 1 BC) | **FIXED** |
| **Exposición / Legibilidad visual (`avgLum`)** | `0.17 – 0.33` (plano/sin ACES) | **REGRESIÓN P0/P1: `0.002 – 0.038` (negro aplastado)** | **`0.045 – 0.449` (mood horror industrial + 100% legible)** | **FIXED** |
| **PlayMode Tests independientes (Metal)** | 17 / 18 PASS (`Level0AccessSetup` FAIL) | 18 / 18 PASS | **18 / 18 PASS (`0` fallos, `0` omitidos)** | **PASS** |
| **Errores de compilación C#** | 0 | 0 | **0 (`NO_UNITY_LOCKFILE`)** | **PASS** |

---

## 2. Regresiones Detectadas en Fase 5 (Ronda 1) y Verificadas Tras Fix (Ronda 2)

Durante la re-auditoría independiente inicial (Ronda 1), se detectaron y reportaron a `@dev-grafico` (board `#19`) 4 regresiones/ajustes reales antes de firmar el cierre:

1. **[P0 — Resuelto] `Gameplay_Test` `LAB_HidingCabinet/ExitPoint` bajo el suelo (`Y = -0.90 m`):**
   - *Causa:* `LAB_HidingCabinet` usa `pos.y = 1.0`, `scale.y = 2.0`, por lo que `localPosition.y = -0.95f` proyectaba la salida a `Y = -0.90 m`.
   - *Verificación Ronda 2:* `localPosition.y = -0.475f` -> **`worldPos = (8.00, 0.05, -6.99)`**, `standClear = True`, `hits = []`.
2. **[P0/P1 — Resuelto] Subexposición severa en las 4 escenas (`avgLum = 0.002 – 0.038`):**
   - *Causa:* Conversión de `PointLight` a `SpotLight` verticales (`rotX=90°`) combinada con ACES + `contrast` + ambient muy oscuro.
   - *Verificación Ronda 2:* Re-calibración de `postExposure`, ambient Trilight, apertura `152°/86°` y luces de apoyo. Resultados medidos:
     - `Nivel0_04_Zone03_ReceptionLobby`: `0.060` -> **`0.197`**
     - `Nivel0_17_Exterior_AirlockVestibule`: `0.009` -> **`0.169`**
     - `Nivel-1_02_Zone01_StairsToLevel0`: `0.005` -> **`0.181`**
     - `Nivel-1_11_Zone05_CentralLab_DoubleDoor`: `0.009` -> **`0.101`**
     - `Nivel-1_16_Zone08_SecAirlock_SectorC`: `0.003` -> **`0.099`**
     - `Nivel-1_17_Zone09_HidingCloset`: `0.008` -> **`0.135`**
     - `GameplayTest_01_MainHall_Spawn`: `0.025` -> **`0.158`**
     - `GameplayTest_02_ArchiveDoor_Room`: `0.003` -> **`0.069`**
3. **[P1 — Resuelto] 2 props invadiendo ejes centrales de pasillos en Nivel -1:**
   - `Extinguisher_ElevCore` movido a `[23.3, 0.0, 18.62] rotY=180` -> `L1_Corridor_North`: **`0/75` bloqueos** (antes `3/75`).
   - `BioBin_CorrE` movido a `[32.72, 0.0, 5.65] rotY=0` -> `L1_Corridor_South`: **`0/75` bloqueos** (antes `3/75`).
4. **[P2 — Resueltos] Ajustes geométricos menores:**
   - `Nivel-1` `Door_BSL3_Mid`: recorte superior ajustado a `max Z = 15.57` -> `Door_BSL3_Inner` recupera su jamba sur (**`Status = OK`**).
   - `Gameplay_Test` `LAB_Door_Archive`: pivote ajustado a `Z = 6.23` -> **0 colisiones de hoja** (antes rozaba `LAB_Archive_South_A` a `30°`).
   - `Nivel-1` `TippedCart_09A`: bajado a `Y = 0.24` -> apoyado limpiamente sobre el suelo (eliminada alerta `gap=0.118m`).
5. **[Ronda 3 — Confirmación tras pase visual `#23 -> #24`]:**
   - Re-auditoría completa de las 4 escenas y refresco de `Docs/Swarm_Capturas/despues/` tras los 5 fixes visuales/arquitectónicos de `@dev-grafico` (`Zone_07` sin perforación de muros blancos, decals alfa sin halo especular, pizarras sobre muros sólidos, 8.ª ventana `ExtWin_IT_E`, `Sign_A05_Bullpen` pegada a muro y sofás/maceta FBX tallados): **0 regresiones** (`49/49` puertas con `0` colisiones y `100%` umbral transitable, `6/6` pasillos de L-1 despejados, `24/24` ReflectionProbes, `0` errores C# y `18/18` PlayMode PASS en Metal).

---

## 3. Verificación Puerta por Puerta (49 Puertas — Antes vs Después)

Dimensiones reales del jugador verificadas en `Assets/Prefabs/Player.prefab`:
`Radius = 0.30 m`, `SkinWidth = 0.02 m`, `EffectiveDiameter = 0.64 m`, `StandHeight = 1.80 m`, `CrouchHeight = 1.15 m`, `StepOffset = 0.30 m`.

### 3.1 `Nivel0_Administracion.unity` (18 puertas)

| Puerta | Estado ANTES (Fase 1) | Estado DESPUÉS (Fase 5) | Colisión Hoja | Umbral (±0.55 m) | Ancho Libre | Raycast Ambos Lados |
|---|---|---|---:|---:|---:|---|
| `Door_Airlock_Entry` | Abría hacia adentro chocando muro a `65°`; exterior al vacío | `swingDir=-1` hacia nuevo Vestíbulo Exterior; 0 colisiones | **NONE** | **True** | `1.78 m` | OK (`0.75 m`) |
| `Door_CentralStair` | Muro divisor bloqueaba hoja a `20°` y paso (`Threshold=False`) | `swingDir=+1` + muro tallado (`MeshCarveBox`); paso libre | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_IT_ServerRoom` | Hoja golpeaba `Rack_IT_2` a `80°` | `Rack_IT_2` desplazado al este; apertura completa `92°` | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Stall_Men` | Dintel bajo `1.78 m` bloqueaba de pie (`Threshold=False`) | Dintel recortado `>2.05 m`, `openAngle=105°`, `Threshold=True`* | **NONE** | **True** | `0.68 m` | OK (`0.71 m`) |
| `Door_Stall_Women_1` | Dintel bajo `1.78 m` bloqueaba de pie (`Threshold=False`) | Dintel recortado `>2.05 m`, `openAngle=105°`, `Threshold=True`* | **NONE** | **True** | `0.68 m` | OK (`0.71 m`) |
| `Door_Stall_Women_2` | Dintel bajo `1.78 m` bloqueaba de pie (`Threshold=False`) | Dintel recortado `>2.05 m`, `openAngle=105°`, `Threshold=True`* | **NONE** | **True** | `0.68 m` | OK (`0.71 m`) |
| `Door_Lobby_DoubleN` | OK (`1.16 m`) | OK | **NONE** | **True** | `1.16 m` | OK (`0.75 m`) |
| `Door_Lobby_DoubleS` | OK (`0.94 m`) | OK | **NONE** | **True** | `0.94 m` | OK (`0.75 m`) |
| `Door_Utility_HVAC` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Restroom_W` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Restroom_E` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Storage` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Exec1` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Exec2_Mercer` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Conference` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_BreakRoom` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Records_W` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Records_E` | OK (`0.90 m`) | OK | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |

*\*Nota técnica cubículos de baño (`Door_Stall_*`):* El umbral (`±0.55 m`) es 100% transitable de pie y agachado tras elevar el dintel; el test `Full(±1.10 m)` marca tope únicamente por el fondo compacto del cubículo (`1.10 m` detrás de la puerta donde está el inodoro), y `0.68 m` de ancho libre supera el diámetro efectivo del jugador (`0.64 m`).

### 3.2 `Nivel-1_Laboratorios.unity` (28 puertas)

| Puerta | Estado ANTES (Fase 1) | Estado DESPUÉS (Fase 5) | Colisión Hoja | Umbral (±0.55 m) | Ancho Libre | Raycast Ambos Lados |
|---|---|---|---:|---:|---:|---|
| `Door_BSL3_Mid` | Muro perpendicular partía la puerta a `15°` (`Threshold=False`) | Muro bloqueante tallado (`max Z=15.57`); 0 colisiones, umbral libre* | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_BSL3_Inner` | OK | OK (jamba sur preservada tras ajuste de carve) | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Synthesis_W` | Mostrador bloqueaba hoja a `15°` y paso (`Threshold=False`) | Mostrador recortado limpiamente; apertura `92°` libre | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_CentralLab_SW` | Bisagra central errónea (`SWING_COLLIDES 20°`) | Bisagra en jamba exterior (`19.58, 7.40`), abre `+Z` hacia Central Lab | **NONE** | **True** | `0.92 m` | OK (`0.75 m`) |
| `Door_CentralLab_SE` | Bisagra central errónea (`SWING_COLLIDES 20°`) | Bisagra en jamba exterior (`21.62, 7.40`), abre `+Z` hacia Central Lab | **NONE** | **True** | `0.92 m` | OK (`0.75 m`) |
| `Door_Centrifuge_N` | Chocaba con equipo `60°` / abría a pasillo | `swingDir=-1` hacia laboratorio; equipo despejado | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Locker` | Chocaba con casillero a `55°` | `swingDir=+1` hacia sala libre; apertura `92°` limpia | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_BSL3_South` | Chocaba con prop / abría a pasillo | `swingDir=-1` hacia interior; apertura `92°` limpia | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_Security_Main` | Chocaba a `75°` / abría a pasillo | `swingDir=+1` hacia Security Command; libre | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| `Door_SecAirlock_W` | Chocaba a `85°` / abría a pasillo | `swingDir=+1` hacia Airlock; libre | **NONE** | **True** | `0.90 m` | OK (`0.75 m`) |
| 9 puertas de pasillo invertidas (`Analysis`, `BSL3_North`, `Centrifuge_E/S`, `ChemSynth`, `ColdRoom`, `Comms`, `Hazmat_Main`, `Synthesis_N/S`, `WashCorridor`) | Abrían hacia pasillos estrechos (empujaban al jugador) | Invertidas hacia el interior del cuarto correspondiente; todas `Status=OK` | **NONE** | **True** | `0.90–1.00 m` | OK (`0.75 m`) |
| Resto puertas L-1 (`CentralLab_N`, `Decon_East/South`, `Hazmat_Wash`, `HidingAlcove`, `Sec_To_CCTV`, `UtilityShaft`) | OK | Todas `Status=OK` | **NONE** | **True** | `0.90–1.00 m` | OK (`0.75 m`) |

*\*Nota `Door_BSL3_Mid`:* Umbral 100% libre (`0.90 m`, `0` colisiones de hoja); el sensor `Full(+1.10 m)` toca a `d = 0.90 m` la jamba del pasillo interior en L hacia `Door_BSL3_Inner`, que es la geometría natural del vestíbulo BSL-3.

### 3.3 `Gameplay_Test.unity` (3 puertas) y `BodycamTest.unity` (0 puertas)

| Escena / Puerta | Estado ANTES (Fase 1) | Estado DESPUÉS (Fase 5) | Colisión Hoja | Umbral | Ancho Libre |
|---|---|---|---:|---:|---:|
| `Gameplay_Test` / `LAB_Door_Archive` | Pivote `Z=6.00` chocaba muro a `25°` | Pivote `Z=6.23` -> **0 colisiones de hoja**, paso libre (`1.12 m`) | **NONE** | **True** | `1.12 m` |
| `Gameplay_Test` / `LAB_Door_Plain` | OK (`1.26 m`, marco abierto de gym) | OK (`0` colisiones de hoja, paso libre) | **NONE** | **True** | `1.26 m` |
| `Gameplay_Test` / `LAB_Door_Powered` | OK (`SlidingDoor`, `1.80 m`) | OK (`SlidingDoor`, `1.80 m`, requiere fusible) | **NONE** | **True** | `1.80 m` |
| `BodycamTest` | Sin puertas; `TEST_Ramp` chocaba `TEST_Step3`; sin muro sur | `TEST_Ramp` vs `TEST_Step3` `Intersects=False`; `TEST_FrontWall` cierra sur; `100%` arena transitable | N/A | N/A | N/A |

---

## 4. Navegación, Props, Interacción y Bootstraps

- **Nivel 0 (`194` props auditados):**
  - `InteractionScanner` (`E`, alcance `2.60 m`) activo; `PlayerInteractor` (`F`) eliminado.
  - `Level0GameplayBootstrap.unlockAllDoors = False`. Los **14 ítems** (tarjetas/llaves) y **4 lectores** (`Reader_AirlockEntry`, `Reader_UtilityDoor`, `Reader_MainElevator` reposicionado a `(21.15, 1.32, 17.56)` sin intersección de pared, `Reader_ITRoom`) son **`Reachable = True`** (`minEye = 0.46 m` en lectores, `< 1.25 m`).
  - `L0_Corridor_South` (`0/50`) y `L0_Exterior_AirlockVestibule` (`0/7`) 100% despejados.
  - Transición `Trigger_Stairs_To_LevelMinus1` y spawn `Spawn_FromLevelMinus1_Stairs` ambos con `StandClear = True`.
  - 32 avisos `[PROP_ELEVATION]`/`[COLLIDER_MISMATCH]` corresponden exclusivamente a señalética mural/techo (`Sign_*`, `ExitSign_*`, `Whiteboard_*`, `BreakerPanel_*`, `CCTVWall_*`), follaje decorativo de plantas (`Plant_*`) y collider trasero intencional en inodoros (`Toilet_*`) — ninguno bloquea el paso del jugador.
- **Nivel -1 (`188` props auditados):**
  - `InteractionScanner` (`E`, alcance `2.60 m`) activo + `LevelMinus1GameplayBootstrap` presente.
  - `Keycard_CentralLab` `(19.40, 0.86, 15.65)` alcanzable (`minEye = 1.11 m`).
  - `HidingCloset_Cap2` `(18.30, 0.00, 2.55)` con 5 colliders huecos y `exitWorld = (18.30, 0.05, 3.55)` (`exitClear = True`, `hits = []`).
  - **6 / 6 pasillos principales despejados (`0` puntos bloqueados):** `L1_Corridor_North (0/75)`, `L1_Corridor_South (0/75)`, `L1_Corridor_West (0/34)`, `L1_Corridor_East (0/34)`, `L1_EmergencyWash_Corridor (0/31)`, `L1_Centrifuge_07A_to_07C (0/7)`.
  - Los 3 lectores (`Reader_DeconAirlock`, `Reader_SecurityCmd`, `Reader_SecAirlock`) son alcanzables a `minEye = 0.46 m` (`< 1.25 m`).
  - `TippedCart_09A` asentado en suelo (`Y = 0.24`); los 34 avisos restantes de elevación son únicamente lámparas quirúrgicas de techo, señalética/pizarras/tableros murales y ducto superior `TornDuct_*`.
- **`Gameplay_Test` y `BodycamTest`:**
  - Walkability BFS: **`100.0%`** en ambas escenas (`35669/35669` celdas de pie en `Gameplay_Test`, `26962/26962` en `BodycamTest`).
  - `LAB_CrouchGap`: `bottomY = 1.475 m` (`standPass = False`, `crouchPass = True`).
  - `LAB_HidingCabinet/ExitPoint`: `(8.00, 0.05, -6.99)`, `standClear = True`.
  - `TEST_LowCeiling` (`BodycamTest`): `bottomY = 1.580 m` (`standPass = False`, `crouchPass = True`).

---

## 5. Ejecución Independiente de PlayMode Tests (Metal)

Comando ejecutado en Unity `6000.7.0f1` con backend gráfico Metal (sin `-nographics`):

- **Resultado global:** **`18 / 18 PASS`** (`0` fallos, `0` omitidos, exit code `0`).
  - `Bodycam.Gameplay.Tests.GameplayFrameworkPlayModeTests`: **11 / 11 PASS** (incluyendo `Z_GameplayTestScene_InitializesEverySystem`, `CardDoor_RejectsWrongCard_AcceptsValidCard`, `FuseBox_RestoresCircuitPower`, `Generator_RestoresPowerAfterRepair`, `HiddenPlayer_IsInvisible_ButAiStillHearsNoise`, `KeyLock_OnlyAcceptsItsOwnKey`, `Pickup_DisablesPhysicsAndCollider`, `PoweredDoor_BlocksUntilPowerRestored`, `Reader_RequiresProximityAimAndExactCard`, `ReaderOnlyLock_RejectsDirectUnlock`, `SaveManager_RoundTripsRegisteredState`).
  - `Bodycam.Gameplay.Tests.Level0AccessSetupPlayModeTests`: **1 / 1 PASS** (`Level0_ConfiguresUniqueKeysCardsAndReaders` — fallaba en Fase 1 por `unlockAllDoors=true`, ahora verde).
  - `Bodycam.Player.Tests.WatcherPlayModeTests`: **6 / 6 PASS**.
- *Nota conocida de Unity 6 batchmode:* `PlayerControllerPlayModeTests` permanece excluido por el bug conocido de `InputTestFixture` (`ArgumentNullException: statePtr`) en batchmode macOS ya documentado en Fase 1 (no relacionado con cambios del proyecto).
