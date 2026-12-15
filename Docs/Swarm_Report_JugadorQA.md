# Informe QA — Jugabilidad, Navegación y Puertas (Fase 1)

**Agente:** `jugador-qa` (Agente 1 — "El Jugador Real")  
**Proyecto:** Original Entity (Unity 6000.7.0f1 URP) — `/Users/arielcortes/Original-Entity`  
**Herramienta de auditoría:** `Assets/Editor/SwarmAuditTools.cs` (solo lectura; escenas, prefabs, JSONs y scripts de gameplay intactos)  
**Capturas generadas:** `Docs/Swarm_Capturas/antes/` (37 vistas primera persona + 14 close-ups en `antes/problemas/`)

---

## 1. Resumen Ejecutivo

Se auditaron física, geométrica y funcionalmente las **4 escenas** del proyecto (`Nivel0_Administracion.unity`, `Nivel-1_Laboratorios.unity`, `Gameplay_Test.unity` y `BodycamTest.unity`), **49 puertas en total** (`18` en Nivel 0, `28` en Nivel -1, `3` en Gameplay_Test, `0` en BodycamTest), lectores de tarjetas, pickups de credenciales, escaleras, transiciones entre pisos y la suite de pruebas PlayMode.

### Dimensiones reales del jugador (`Assets/Prefabs/Player.prefab`)
| Parámetro | Valor | Impacto en paso |
|---|---|---|
| `CharacterController.radius` + `skinWidth` | `0.30 m` + `0.02 m` = **`0.32 m`** | Diámetro efectivo mínimo requerido: **`0.64 m`** (recomendado cómodo `>= 0.85 m`) |
| Altura de pie (`PlayerCrouch.standHeight`) | **`1.80 m`** (ojos `1.62 m`) | Requiere dintel libre `>= 1.85 m` |
| Altura agachado (`PlayerCrouch.crouchHeight`) | **`1.15 m`** (ojos `0.96 m`) | Requiere altura libre bajo vigas `>= 1.20 m` |
| `stepOffset` / `slopeLimit` | **`0.30 m`** / **`45°`** | Escalones deben tener contrahuella `<= 0.30 m` |
| Alcance raycast interacción | `InteractionScanner`: **`2.60 m`** (`2.80 m` en Gameplay_Test) / `PlayerInteractor`: **`2.65 m`** | `AccessReaderController`: **`1.25 m`** desde ojos, `aimRadius = 0.40 m` |

### Hallazgos Críticos (Bloqueantes — P0)
1. **Inconsistencia grave de tecla de interacción (`E` vs `F`) y prompts engañosos:**
   - `PlayerControls.inputactions` asigna `Interact = E` y `Use (linterna) = F`.
   - `InteractableDoor.cs` (modificado recientemente) muestra el prompt **`[F] Abrir / Cerrar`** incluso en `IInteractable.GetActions`.
   - En **`Nivel0_Administracion.unity`**, `Level0GameplayBootstrap` desactiva `PlayerInteractor` y usa `InteractionScanner` (tecla **`E`**), por lo que el HUD le miente al jugador diciendo `[F]` (pulsar `F` enciende la linterna, no abre la puerta).
   - En **`Nivel-1_Laboratorios.unity`**, solo existe `PlayerInteractor` (tecla **`F`** hardcodeada), sin `InteractionScanner`, sin inventario, sin lectores funcionales, sin terminales ni HUD.
2. **Desincronización Escena `.unity` vs `layout.json` + Puertas permanentemente bloqueadas en Nivel -1:**
   - Los JSON de Nivel 0 y Nivel -1 fueron editados (`00:42`) después del último build de las escenas (`00:38`).
   - En `Nivel-1_Laboratorios.unity`, **`Door_Security_Main`** y **`Door_SecAirlock_W`** siguen serializadas con `isLocked = true`, pero Nivel -1 no tiene lectores/llaves cableados -> **son imposibles de abrir en PlayMode**.
   - En `Nivel0_Administracion.unity`, `Level0GameplayBootstrap.unlockAllDoors = true` fuerza todas las puertas abiertas, rompiendo la progresión de llaves/tarjetas y haciendo **fallar `Level0AccessSetupPlayModeTests`**.
3. **3 puertas completamente bloqueadas/intransitables por arquitectura o muebles:**
   - **`Nivel-1` — `Door_BSL3_Mid`**: una pared perpendicular de `Zone_03_BSL3AndColdRoom` corta el vano por la mitad (`OpenClearW = 0.34 m < 0.64 m`); la puerta choca a los `15°` en ambos sentidos y es imposible pasar de pie o agachado.
   - **`Nivel-1` — `Door_Synthesis_W`**: un mesón fijo de laboratorio de `Zone_04_SynthesisAndHazmat` atraviesa todo el umbral a altura de cintura; la puerta choca a los `15°` y bloquea el paso al 100%.
   - **`Nivel 0` — `Door_CentralStair`**: el vano (`X=19.86..20.86`) está desalineado `+0.56 m` respecto al tramo descendente (`X=19.15..20.45`) y cae frente al muro divisor de la escalera; la hoja choca a los `40°` y bloquea el paso al umbral (`Threshold=False`).
4. **3 puertas con muebles bloqueando el paso inmediato en Nivel -1:**
   - **`Door_Centrifuge_N`**: `Desk_Cent_NW` + `Micro_Cent_NW` están pegados a `0.60 m` del umbral ocupando todo el ancho (`Threshold=False`, `Full=False`).
   - **`Door_Locker`**: `Locker_Equip_1` (`pos=[36.2, 0, 10.15]`) tapa la mitad este del vano a `0.16 m` del umbral (`Threshold=False`, `Full=False`).
   - **`Door_BSL3_South`**: `Bed_BSL3_South` bloquea el paso recto a `1.10 m` dentro de la sala (`Full=False`, obliga a esquivar pegado a la pared).
5. **Puerta doble con bisagras invertidas al centro (`Nivel-1` — `Door_CentralLab_SW` y `Door_CentralLab_SE`):**
   - Ambas hojas tienen sus pivotes en el **centro** del vano (`X=20.56` y `X=20.64`, separados 8 cm) y las manijas en los marcos exteriores, además de abrir hacia el pasillo sur en lugar de hacia el laboratorio.
6. **Caída al vacío infinito por puerta de entrada (`Nivel 0` — `Door_Airlock_Entry`):**
   - `Door_Airlock_Entry` (hoja única estirada a `1.90 m` de ancho, choca con `Zone_01` a `55°`) está configurada como `AccessMode.Free` en `Level0GameplayBootstrap` y no tiene suelo fuera de `X = 0` (`FloorY = NaN`). Si el jugador la abre y sale, cae al vacío.
7. **Credenciales enterradas dentro de colliders en `Level0GameplayBootstrap`:**
   - **`Card_CentralStair`** `(22.55, 0.85, 13.50)` está incrustada dentro del `BoxCollider` de `Printer_Bullpen` (inalcanzable por raycast).
   - **`Key_Storage`** `(11.05, 0.85, 9.40)` está encerrada dentro de `Chair_Reception` y el `BoxCollider` sólido de `Desk_Reception` (inalcanzable).
   - **`Reader_MainElevator`** reposicionado a `(21.20, 1.32, 17.26)` queda incrustado dentro del collider de muro `Zone_04_CoreRestroomsStorage`.
8. **Obstáculo de agachado intransitable en `Gameplay_Test.unity`:**
   - **`LAB_CrouchGap`** tiene su cara inferior a **`0.975 m`** mientras `crouchHeight = 1.15 m` -> es imposible pasar incluso agachado.

---

## 2. Resultados de Pruebas PlayMode (Unity 6000.7.0f1 Batchmode)

Se ejecutó la suite completa de 30 tests PlayMode en batchmode con `-nographics` y con dispositivo gráfico real (Metal).

| Assembly / Suite | Con Gráficos (Metal) | Con `-nographics` | Detalle |
|---|---:|---:|---|
| `GameplayFrameworkPlayModeTests` | **11 / 11 PASS** | 10 PASS, 1 SKIP | Todos los sistemas core (puertas, energía, lectores, fusibles, IA, guardado y smoke test de `Gameplay_Test`) pasan. |
| `WatcherPlayModeTests` | **6 / 6 PASS** | **6 / 6 PASS** | Percepción, atención, ruido de pasos y captura pasan. |
| `Level0AccessSetupPlayModeTests` | **0 / 1 FAIL** | **0 / 1 FAIL** | **Regresión real:** `Door_Utility_HVAC must start locked (Expected: True, But was: False)` causado por `Level0GameplayBootstrap.unlockAllDoors = true`. |
| `PlayerControllerPlayModeTests` | **0 / 12 FAIL** | 2 PASS, 10 FAIL | **Limitación de harness batchmode:** `InputTestFixture` no entrega eventos sin ventana con foco (`-nographics`) y lanza `ArgumentNullException: statePtr` al reutilizar el estado de InputSystem tras `Z_GameplayTestScene` en batchmode con Metal. No indica rotura del prefab (`Prefab_HasCompletePlayerHierarchy` pasó en `-nographics`), pero conviene aislar `InputSystem` en `TearDown`. |

---

## 3. Auditoría Puerta por Puerta (49 Puertas en las 4 Escenas)

> **Convención verificada en prefabs (`PF_PPuertaMetal`, `PF_PPuertaMadera`, `PF_PPuertaCubiculo`):** Por inversión del eje X al importar `.obj` en Unity, la hoja cerrada apunta en `-X` local (`X = [-1.04, +0.018]`). Con `InteractableDoor`, el ángulo objetivo al abrir es `openAngle (92°) * swingDirection`.
> **Abreviaturas:** `Vano` = ancho libre entre marcos sin puerta; `Paso Libre` = ancho libre real con la hoja abierta a `92°` (jugador requiere `>= 0.64 m`); `Umbral` = paso de cápsula `±0.55 m`; `Paso Full` = paso `±1.10 m`.

### 3.1 Escena 1: `Assets/Scenes/Nivel0_Administracion.unity` (18 puertas — `InteractableDoor`)

> **Nota global Nivel 0:** Todas las puertas en Nivel 0 tienen `Raycast` OK desde ambos lados (`2.60 m`) tanto cerradas como abiertas. Sin embargo, `Level0GameplayBootstrap.unlockAllDoors = true` desactiva todos los bloqueos y `InteractableDoor` muestra `[F]` aunque `InteractionScanner` usa `E`.

| # | ID Puerta | Pos / RotY / Escala | `swingDir` -> Hacia / Init | `Locked` (Escena / JSON / Boot) | Barrido `cfg` / `opp` | Vano / Paso Libre / Dintel | Paso Pie / Agach. (Umbral / Full) | Severidad | Problema Encontrado y Fix Concreto |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `Door_Airlock_Entry` | `(0.00, 0, 11.86)` / `90°` / `(1.8, 1.04, 1)` | `+1` -> `+X` (Este, interior) / `0°` | `T / F / Free` | **Choca `55°`** (`Zone_01`) / Choca `55°` | `1.89m` / `1.76m` / `2.30m` | OK / OK (sin suelo en `-X`) | **CRÍTICO (P0)** | 1) **Sin suelo exterior (`FloorY=NaN` en `-X`)**: abrirla permite caer al vacío. 2) Hoja única estirada a `1.90m` colisiona con `Zone_01` a `55°` y barre sobre el spawn `(1.8, 0.05, 12.8)`. **Fix:** Mantenerla permanentemente bloqueada/sellada (o añadir vestíbulo exterior con suelo y cambiarla a puerta doble `2x0.95m` o limitar `openAngle=48°`). |
| 2 | `Door_Utility_HVAC` | `(8.31, 0, 15.60)` / `0°` / `(0.96, 1, 1)` | `+1` -> `+Z` (Norte, sala) / `0°` | `F / F / Card*` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.21m` | OK / OK | **OK** *(ver Boot)* | Geometría, barrido y lector (`Reader_UtilityDoor` a `0.85m`) correctos. Solo requiere `unlockAllDoors = false` en Bootstrap para respetar su tarjeta. |
| 3 | `Door_Lobby_DoubleS` | `(10.00, 0, 11.76)` / `90°` / `(1, 1.02, 1)` | `+1` -> `+X` (Este, lobby) / `32°` | `F / F / Free` | Libre `92°` / Libre `92°` | `1.05m` / `0.94m` / `2.27m` | OK / OK | **OK** | Abre hacia el lobby sin obstrucciones. Paso amplio y cómodo. |
| 4 | `Door_Lobby_DoubleN` | `(10.00, 0, 13.84)` / `270°` / `(1, 1.02, 1)` | `-1` -> `+X` (Este, lobby) / `0°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `1.93m` / `1.16m` / `2.27m` | OK / OK | **BAJO (P3)** | Geometría OK, pero **contradicción lógica en Bootstrap**: es la hoja hermana de `Door_Lobby_DoubleS` (que está entreabierta `32°` y libre), así que pedir llave para esta hoja no aporta progresión. **Fix:** Poner `AccessMode.Free` en `Level0GameplayBootstrap` (o cerrar y bloquear ambas hojas con la misma llave). |
| 5 | `Door_Restroom_W` | `(17.71, 0, 19.40)` / `0°` / `(0.96, 1, 1)` | `+1` -> `+Z` (Norte, baño) / `18°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.21m` | OK / OK | **OK** | Abre hacia dentro del baño sin choques ni bloqueo de pasillo. |
| 6 | `Door_Restroom_E` | `(21.31, 0, 19.40)` / `0°` / `(0.96, 1, 1)` | `+1` -> `+Z` (Norte, baño) / `0°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.21m` | OK / OK | **OK** | Abre hacia dentro del baño sin choques. |
| 7 | `Door_CentralStair` | `(20.86, 0, 17.40)` / `0°` / `(0.96, 1, 1)` | `-1` -> `-Z` (Sur, escalera) / `0°` | `T / F / Card*` | **Choca `40°`** (`Zone_04`) / **Libre `92°`** | `0.99m` / `0.86m` / `2.21m` | **BLOQ / BLOQ** (`d=0.15m`) | **CRÍTICO (P0)** | **Bloqueo arquitectónico + choque:** El vano cae justo frente al muro divisor de la escalera (`X≈20.45`). Al abrir hacia `-Z` (`swingDir=-1`) la hoja golpea el murete a `40°` y bloquea el paso al tramo descendente (`X=19.15..20.45`). Además desincronizada con JSON (`T` vs `F`) y su lector reposicionado `(21.2, 1.32, 17.26)` queda dentro del muro. **Fix:** 1) Cambiar `swingDir: 1` (abre `+Z` al pasillo norte, libre `92°`). 2) En `Level0_Architecture.fbx`, desplazar el vano `-0.50 m` en X (`pos=[20.36, 0, 17.4]`) o recortar el muro divisor de escalera a `Z <= 16.2` para dar descanso frontal completo. 3) Mover `Reader_MainElevator` a `(21.15, 1.32, 17.56)` (cara norte del muro, fuera del collider). |
| 8 | `Door_Storage` | `(19.36, 0, 7.60)` / `0°` / `(0.96, 1, 1)` | `-1` -> `-Z` (Sur, almacén) / `-15°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.21m` | OK / OK | **OK** | Abre hacia dentro del almacén sin choques. (Nota: su llave `Key_Storage` en Bootstrap está atrapada dentro de `Desk_Reception`/`Chair_Reception`, ver §4). |
| 9 | `Door_Exec1` | `(23.86, 0, 19.40)` / `0°` / `(0.96, 1, 1)` | `+1` -> `+Z` (Norte, oficina) / `25°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.21m` | OK / OK | **OK** | Abre hacia la oficina sin choques. |
| 10 | `Door_Exec2_Mercer` | `(28.86, 0, 19.40)` / `0°` / `(0.96, 1, 1)` | `+1` -> `+Z` (Norte, Mercer) / `12°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.21m` | OK / OK | **OK** | Abre hacia la oficina de Mercer sin choques. |
| 11 | `Door_IT_ServerRoom` | `(33.86, 0, 19.40)` / `0°` / `(0.96, 1, 1)` | `+1` -> `+Z` (Norte, IT) / `0°` | `F / F / Card*` | **Choca `75°`** (`Rack_IT_2`) / **Libre `92°`** | `0.99m` / `0.86m` / `2.21m` | OK (`+6cm`) / OK | **ALTO (P1)** | Al abrir hacia dentro (`+Z`), la hoja impacta y atraviesa **`Rack_IT_2`** `(34.1, 0, 20.65)` a los `75°`. **Fix recomendado:** Mover `Rack_IT_2` (y fila `Rack_IT_1/2`) `+0.45 m` al este (`X = 34.55`) o desplazar `Rack_IT_2` al norte (`Z = 20.95` si cabe) para mantener apertura hacia dentro limpia hasta `92°`; alternativa rápida sin mover racks: `swingDir: -1` (abre al bullpen, libre `92°`) o `openAngle = 70°`. |
| 12 | `Door_Conference` | `(34.00, 0, 15.44)` / `90°` / `(0.96, 1, 1)` | `+1` -> `+X` (Este, sala) / `38°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.21m` | OK / OK | **OK** | Abre hacia dentro de la sala de conferencias sin obstáculos. |
| 13 | `Door_BreakRoom` | `(33.60, 0, 8.19)` / `90°` / `(0.96, 1, 1)` | `+1` -> `+X` (Este, cocina) / `22°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.21m` | OK / OK | **OK** | Abre hacia dentro de la sala de descanso sin obstáculos. |
| 14 | `Door_Records_W` | `(24.06, 0, 7.60)` / `0°` / `(0.96, 1, 1)` | `-1` -> `-Z` (Sur, archivo) / `-28°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.21m` | OK / OK | **OK** | Abre hacia dentro de archivos sin choques. |
| 15 | `Door_Records_E` | `(32.26, 0, 7.60)` / `0°` / `(0.96, 1, 1)` | `-1` -> `-Z` (Sur, archivo) / `0°` | `F / F / Key*` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.21m` | OK / OK | **OK** | Abre hacia dentro de archivos sin choques. |
| 16 | `Door_Stall_Men` | `(17.61, 0.22, 22.05)` / `0°` / `(1, 1, 1)` | `-1` -> `-Z` (Sur, baño) / `-22°` | `F / F / Free` | Libre `92°` / Choca `75°` | `0.80m` / **`0.66m`** / **`1.82m`** | **APRETADO** (`Toilet_Men@0.55m`) | **MEDIO (P2)** | **Vano y dintel al límite físico:** `OpenClearW = 0.66m` vs diámetro jugador `0.64m` (solo **1 cm** de holgura por lado -> el jugador se atasca al menor ángulo) y dintel a `1.82m` vs altura `1.80m`; además `Toilet_Men` está a `0.55m` tras el umbral. **Fix:** Ensanchar marco del cubículo a `0.90m` (y `PPuertaCubiculo` a `0.88m`, elevando dintel a `2.05m` en FBX) o permitir `openAngle = 105°` para ganar paso libre y reducir collider del inodoro. |
| 17 | `Door_Stall_Women_1` | `(20.43, 0.22, 22.05)` / `0°` / `(1, 1, 1)` | `-1` -> `-Z` (Sur, baño) / `-18°` | `F / F / Free` | Libre `92°` / Choca `85°` | `0.78m` / **`0.66m`** / **`1.82m`** | **APRETADO** (`Toilet_W1@0.55m`) | **MEDIO (P2)** | Mismo problema que `Door_Stall_Men`: `0.66m` de paso útil (`+2 cm` total) y dintel `1.82m`. **Fix:** Igual que `Door_Stall_Men`. |
| 18 | `Door_Stall_Women_2` | `(21.35, 0.22, 22.05)` / `0°` / `(1, 1, 1)` | `-1` -> `-Z` (Sur, baño) / `0°` | `F / F / Free` | Libre `92°` / Choca `80°` | `0.79m` / **`0.66m`** / **`1.82m`** | **APRETADO** (`Toilet_W2@0.55m`) | **MEDIO (P2)** | Mismo problema que `Door_Stall_Men`: `0.66m` de paso útil (`+2 cm` total) y dintel `1.82m`. **Fix:** Igual que `Door_Stall_Men`. |

---

### 3.2 Escena 2: `Assets/Scenes/Nivel-1_Laboratorios.unity` (28 puertas — `InteractableDoor`)

> **Nota global Nivel -1:**
> 1. Todas usan `PlayerInteractor` (`F` hardcodeada) en lugar de `InteractionScanner` (`E`), sin sistema de tarjetas/lectores/inventario.
> 2. **Patrón ergonómico masivo:** **11 puertas** en Nivel -1 están configuradas abriendo **hacia los pasillos estrechos (`2.0 m` de ancho)** en lugar de hacia el interior de sus laboratorios/salas (donde la dirección opuesta está 100% libre). Cuando el jugador camina por un pasillo y abre la puerta, la hoja le golpea o le bloquea la circulación del corredor.

| # | ID Puerta | Pos / RotY / Escala | `swingDir` -> Hacia / Init | `Locked` (Escena / JSON) | Barrido `cfg` / `opp` | Vano / Paso Libre / Dintel | Paso Pie / Agach. (Umbral / Full) | Severidad | Problema Encontrado y Fix Concreto |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `Door_Decon_East` | `(17.60, 0, 19.44)` / `90°` / `(1.08, 1, 1.02)` | `-1` -> `-X` (Oeste, decon) / `-20°` | `F / F` | Libre `92°` / Libre `92°` | `1.09m` / `0.96m` / `2.23m` | OK / OK | **OK** | Abre hacia la esclusa de descontaminación; amplio (`0.96m`) y libre. |
| 2 | `Door_Decon_South` | `(16.56, 0, 18.80)` / `0°` / `(1.08, 1, 1.02)` | `+1` -> `+Z` (Norte, decon) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `1.09m` / `0.96m` / `2.23m` | OK / OK | **OK** *(lector sin cablear)* | Abre hacia dentro de Decon Airlock cleanly. Falta cablear `Reader_DeconAirlock (15.1, 1.32, 18.7)` en runtime. |
| 3 | `Door_UtilityShaft` | `(9.66, 0, 18.80)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (Norte, shaft) / `15°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **OK** | Abre hacia dentro del ducto técnico sin choques. |
| 4 | `Door_BSL3_North` | `(6.80, 0, 15.44)` / `90°` / `(0.96, 1, 1.02)` | `-1` -> `-X` (Oeste, BSL-3) / `-25°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **OK** | Abre hacia dentro de BSL-3 Norte, sin bloquear el pasillo oeste. |
| 5 | `Door_BSL3_Inner` | `(3.30, 0, 15.64)` / `90°` / `(0.96, 1, 1.02)` | `+1` -> `+X` (Este, BSL-3) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **OK** | Conecta subcámaras de BSL-3 Norte limpiamente. |
| 6 | `Door_BSL3_South` | `(6.80, 0, 11.44)` / `90°` / `(0.96, 1, 1.02)` | `-1` -> `-X` (Oeste, BSL-3) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / **BLOQ** (`Bed_BSL3_South@1.1m`) | **ALTO (P1)** | Abre hacia dentro limpiamente, pero **`Bed_BSL3_South`** `(5.05, 0, 12.6, rotY=90)` bloquea el avance recto a `1.1m` del umbral. **Fix:** Mover `Bed_BSL3_South` a `pos=[4.25, 0.0, 12.6]` (`-0.80 m` hacia el oeste) o rotarla `rotY=0` pegada al muro sur/norte para despejar la entrada. |
| 7 | `Door_BSL3_Mid` | `(3.86, 0, 14.40)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (Norte) / `22°` | `F / F` | **Choca `15°`** (`Zone_03`) / **Choca `15°`** | `0.99m` / **`0.34m`** / `2.23m` | **BLOQ / BLOQ** (`Zone_03`) | **CRÍTICO (P0)** | **Vano partido en dos por pared perpendicular:** El muro vertical interior de `Zone_03_BSL3AndColdRoom` (`X≈3.3`) atraviesa el centro del vano (`X=2.86..3.86`), dejando solo `0.34 m` útiles. La hoja choca a `15°` hacia ambos lados y es **100% intransitable**. **Fix:** Desplazar la puerta y su vano en `Level-1_Architecture.fbx` + JSON al este de la partición (`pos=[4.86, 0.0, 14.4]`) o recortar la partición perpendicular antes de `Z=14.4`. |
| 8 | `Door_ColdRoom` | `(6.80, 0, 6.24)` / `90°` / `(0.96, 1, 1.02)` | `-1` -> `-X` (Oeste, frío) / `-18°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **OK** | Abre hacia dentro de la cámara criogénica limpiamente. |
| 9 | `Door_Synthesis_N` | `(14.26, 0, 16.80)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (**Pasillo N**) / `30°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **MEDIO (P2)** | Abre **hacia fuera al pasillo norte** (`2m` de ancho) golpeando al jugador que se acerca. **Fix:** Cambiar `swingDir: -1` (abre `-Z` hacia Synthesis Lab, verificado libre `92°`). |
| 10 | `Door_Synthesis_W` | `(8.80, 0, 8.64)` / `90°` / `(0.96, 1, 1.02)` | `+1` -> `+X` (Este, lab) / `0°` | `F / F` | **Choca `15°`** (`Zone_04`) / **Libre `92°`** | `0.99m` / `0.86m` / `2.23m` | **BLOQ / BLOQ** (`d=-0.05m`) | **CRÍTICO (P0)** | **Mesón fijo bloquea el 100% del umbral:** La encimera integrada de `Zone_04_SynthesisAndHazmat` corre a lo largo del muro oeste cruzando por delante de toda la puerta. La hoja choca a `15°` y el jugador no puede pasar ni de pie ni agachado. **Fix:** Recortar el mesón perimetral en `Level-1_Architecture.fbx` entre `Z=8.4..10.0` (dejar hueco libre ante la puerta) y mantener `swingDir: 1` (o mover la puerta al norte donde termina el mesón). |
| 11 | `Door_Synthesis_S` | `(16.46, 0, 7.40)` / `0°` / `(0.96, 1, 1.02)` | `-1` -> `-Z` (**Pasillo S**) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **MEDIO (P2)** | Abre **hacia fuera al pasillo sur** (`2m`). **Fix:** Cambiar `swingDir: 1` (abre `+Z` hacia Synthesis Lab, verificado libre `92°`). |
| 12 | `Door_Hazmat_Wash` | `(8.66, 0, 5.40)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (**Pasillo S**) / `14°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.23m` | OK / OK | **BAJO (P3)** | Abre hacia el pasillo sur; cambiar a `swingDir: -1` (si no toca `Sink_Hazmat`/`Toilet_Hazmat` — verificado libre `92°`) evita invadir el pasillo. |
| 13 | `Door_Hazmat_Main` | `(12.06, 0, 5.40)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (**Pasillo S**) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **MEDIO (P2)** | Abre **hacia fuera al pasillo sur** (`2m`). **Fix:** Cambiar `swingDir: -1` (abre `-Z` hacia Hazmat Storage, verificado libre `92°`). |
| 14 | `Door_CentralLab_N` | `(21.06, 0, 16.80)` / `0°` / `(1.06, 1, 1.02)` | `+1` -> `+Z` (Vestíbulo N) / `28°` | `F / F` | Libre `92°` / Libre `92°` | `1.09m` / `0.96m` / `2.23m` | OK / OK | **BAJO (P3)** | Paso amplio (`0.96m`), pero abre hacia el vestíbulo de llegada (`+Z`) empujando al jugador que baja de las escaleras. **Fix sugerido:** `swingDir: -1` (abre `-Z` al Central Lab, libre `92°`). |
| 15 | `Door_CentralLab_SW` | `(20.56, 0, 7.40)` / `0°` / `(0.98, 1, 1.02)` | `-1` -> `-Z` (**Pasillo S**) / `-25°` | `F / F` | Libre `92°` / Libre `92°` | `1.07m` / `0.86m` / `2.23m` | OK / OK | **CRÍTICO (P0)** | **Bisagra en el CENTRO del vano doble** (`X=20.56`, a 8 cm de `SE`), manija pegada al marco exterior y abre al pasillo sur creando un tabique central al abrir ambas hojas. **Fix:** Colocar bisagra en marco oeste `pos=[19.58, 0.0, 7.40]`, `rotY=180`, `swingDir=-1` (abre `+Z` hacia dentro del Central Lab). |
| 16 | `Door_CentralLab_SE` | `(20.64, 0, 7.40)` / `180°` / `(0.98, 1, 1.02)` | `+1` -> `-Z` (**Pasillo S**) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `1.07m` / `0.86m` / `2.23m` | OK / OK | **CRÍTICO (P0)** | Hermana de `Door_CentralLab_SW`: **bisagra en el CENTRO del vano doble** (`X=20.64`) y abre al pasillo sur. **Fix:** Colocar bisagra en marco este `pos=[21.62, 0.0, 7.40]`, `rotY=0`, `swingDir=1` (abre `+Z` hacia dentro del Central Lab). |
| 17 | `Door_ChemSynth` | `(25.66, 0, 18.80)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (Norte, sala) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **OK** | Abre hacia dentro de Chem Synthesis limpiamente. |
| 18 | `Door_Analysis` | `(31.66, 0, 18.80)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (Norte, sala) / `22°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.23m` | OK / OK | **OK** | Abre hacia dentro de Analysis Station limpiamente. |
| 19 | `Door_Centrifuge_N` | `(25.66, 0, 16.80)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (**Pasillo N**) / `0°` | `F / F` | Libre `92°` / **Choca `35°`** (`Desk_Cent_NW`) | `0.99m` / `0.86m` / `2.23m` | **BLOQ / BLOQ** (`Desk/Micro`) | **CRÍTICO (P0)** | **`Desk_Cent_NW` + `Micro_Cent_NW`** `(25.6, 0, 15.8)` bloquean de lleno la entrada a solo `0.60 m` detrás de la puerta (impide entrar por el norte y forzó `swingDir=+1` al pasillo). **Fix:** Mover `Desk_Cent_NW` a `pos=[27.2, 0.0, 15.8]` y `Micro_Cent_NW` a `pos=[27.2, 0.85, 15.8]`, y luego cambiar `Door_Centrifuge_N` a `swingDir: -1` (abre dentro de la sala). |
| 20 | `Door_Centrifuge_S` | `(26.26, 0, 7.40)` / `0°` / `(0.96, 1, 1.02)` | `-1` -> `-Z` (**Pasillo S**) / `-18°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **MEDIO (P2)** | Abre **hacia fuera al pasillo sur** (`2m`). **Fix:** Cambiar `swingDir: 1` (abre `+Z` hacia Centrifuge Pod, libre `92°`). |
| 21 | `Door_Centrifuge_E` | `(32.40, 0, 8.64)` / `90°` / `(0.96, 1, 1.02)` | `+1` -> `+X` (**Pasillo E**) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **MEDIO (P2)** | Abre **hacia fuera al pasillo este** (`2m`). **Fix:** Cambiar `swingDir: -1` (abre `-X` hacia Centrifuge Pod, libre `92°`). |
| 22 | `Door_Security_Main` | `(34.40, 0, 17.24)` / `90°` / `(0.96, 1, 1.02)` | `-1` -> `-X` (**Pasillo E**) / `0°` | **`T / F`** | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **CRÍTICO (P0)** | 1) **Permanentemente bloqueada en la escena `.unity` actual** (`isLocked=true` sin lector/bootstrap activo -> softlock de toda el ala de Seguridad). 2) Abre hacia `-X` directamente contra el jugador parado frente a `Reader_SecurityCmd (34.25, 1.32, 18.6)`. **Fix:** Reconstruir escena con `locked: false` (o cablear lector + bootstrap en Nivel -1) y cambiar `swingDir: 1` (abre `+X` hacia dentro de Security Command, libre `92°`). |
| 23 | `Door_Sec_To_CCTV` | `(36.26, 0, 16.80)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (Norte, SecCmd) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **OK** | Abre hacia Security Command sin obstáculos. |
| 24 | `Door_Comms` | `(34.40, 0, 11.44)` / `90°` / `(0.96, 1, 1.02)` | `-1` -> `-X` (**Pasillo E**) / `-20°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.90m` / `2.23m` | OK / OK | **MEDIO (P2)** | Abre **hacia fuera al pasillo este** (`2m`). **Fix:** Cambiar `swingDir: 1` (abre `+X` hacia Comms, libre `92°`). |
| 25 | `Door_Locker` | `(36.26, 0, 10.60)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (Norte, Comms) / `0°` | `F / F` | Libre `92°` / **Choca `15°`** (`Locker_Equip_1`) | `0.99m` / `0.86m` / `2.23m` | **BLOQ / BLOQ** (`Locker_Equip_1`) | **CRÍTICO (P0)** | **`Locker_Equip_1`** `(36.2, 0, 10.15)` invade la mitad este del vano a `0.16 m` del umbral, impidiendo pasar al cuarto de taquillas. **Fix:** Desplazar `Locker_Equip_1/2/3` `+1.0 m` al este (`X = 37.2, 38.2, 39.2`) o mover `Locker_Equip_1` al muro sur/este del vestuario; luego `Door_Locker` puede abrir incluso hacia dentro (`swingDir: -1`) si se prefiere. |
| 26 | `Door_SecAirlock_W` | `(34.40, 0, 2.84)` / `90°` / `(0.96, 1, 1.02)` | `-1` -> `-X` (**Pasillo Lavado**) / `0°` | **`T / F`** | **Choca `85°`** (`Zone_09`) / **Libre `92°`** | `0.99m` / `0.86m` / `2.23m` | OK / OK | **CRÍTICO (P0)** | 1) **Permanentemente bloqueada en la escena `.unity` actual** (`isLocked=true` sin lector activo). 2) Al abrir hacia `-X` **colisiona con los gabinetes empotrados del muro sur (`Zone_09`) a `85°`** y golpea al jugador en `Reader_SecAirlock`. **Fix:** Cambiar `swingDir: 1` (abre `+X` hacia dentro del airlock, libre `92°`) y sincronizar/cablear bloqueo. |
| 27 | `Door_HidingAlcove` | `(20.06, 0, 5.40)` / `0°` / `(0.96, 1, 1.02)` | `+1` -> `+Z` (Pasillo S) / `28°` | `F / F` | Libre `92°` / Libre `92°` | `0.99m` / `0.86m` / `2.23m` | OK / OK | **OK** | Abre hacia fuera del armario/alcoba de escondite (`Trigger_L1_ClosetFlashback03`), razonable para no encerrar al jugador dentro al esconderse. |
| 28 | `Door_WashCorridor` | `(23.56, 0, 5.40)` / `0°` / `(1.08, 1, 1.02)` | `+1` -> `+Z` (**Pasillo S**) / `0°` | `F / F` | Libre `92°` / Libre `92°` | `1.09m` / `0.96m` / `2.23m` | OK / OK | **MEDIO (P2)** | Abre **hacia fuera al pasillo sur** (`2m`). **Fix:** Cambiar `swingDir: -1` (abre `-Z` hacia el corredor de lavado de emergencia, libre `92°`). |

---

### 3.3 Escena 3: `Assets/Scenes/Gameplay_Test.unity` (3 puertas — `HingeDoor` / `SlidingDoor`)

| # | ID Puerta | Tipo | Pos / RotY / Escala | `swingDir` -> Hacia | `Locked` / Power | Barrido `cfg` / `opp` | Vano / Paso Libre / Dintel | Paso Pie / Agach. | Severidad | Problema Encontrado y Fix Concreto |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | `LAB_Door_Archive` | `HingeDoor` | `(-10.0, 0, 6.0)` / `0°` / `(1.2, 2.1, 0.12)` | `+1` (`92°`) -> `-Z` (Sur, hall) | `True` (card) / No | **Choca `25°`** (`LAB_Archive_South_A`) / Choca `25°` | `1.20m` / `1.12m` / `4.05m` | OK / OK | **MEDIO (P2)** | El muro `LAB_Archive_South_A` mide `0.40 m` de espesor y la bisagra está en el eje central (`Z=6.0`), por lo que el canto trasero de la hoja atraviesa el muro a partir de `25°`; además abre hacia el jugador en el hall. **Fix:** Desplazar pivote a la cara interior del muro (`Z=6.16`) y poner `invertDirection = true` (abre `+Z` hacia dentro del archivo sin clipping). |
| 2 | `LAB_Door_Plain` | `HingeDoor` | `(-2.0, 0, 12.0)` / `0°` / `(1.1, 2.1, 0.12)` | `+1` (`88°`) -> `-Z` | `False` / No | Libre `88°` / Libre `88°` | Sin marco (`5.0m`) / `1.26m` / `4.05m` | OK / OK | **BAJO (P3)** | Puerta flotando en mitad del salón sin marco ni muro (solo escena técnica; funcional para test de bisagra). |
| 3 | `LAB_Door_Powered` | `SlidingDoor` | `(13.0, 0, 2.0)` / `0°` / `(1.5, 2.2, 0.14)` | Slide `+X` (`1.5m`) | `False` / `main` | Libre `100%` | Sin marco (`5.0m`) / `1.80m` / `4.05m` | OK / OK | **OK** | Desliza limpio, responde al circuito `main` y raycast OK desde ambos lados. |

### 3.4 Escena 4: `Assets/Scenes/BodycamTest.unity` (0 puertas)
- No contiene puertas (`0` componentes de puerta).

---

## 4. Auditoría de Interacción, Lectores (`AccessReaderController`) y Credenciales

### 4.1 Conflicto crítico de controles (`E` vs `F`)
- **`Assets/Input/PlayerControls.inputactions`**: `Interact = <Keyboard>/e`, `Use = <Keyboard>/f`.
- **`Assets/Scripts/Interaction/InteractableDoor.cs` (L55, L69, L71, L125, L132, L137)**: Muestra **`"F"`** en todos los prompts (`GetPromptText` y `GetActions`), contradiciendo `InteractionScanner` que escucha `Interact` (**`E`**).
- **`Assets/Scripts/Interaction/PlayerInteractor.cs` (L57)**: Lee directamente `Keyboard.current.fKey.wasPressedThisFrame` (**`F`**) y solo detecta `InteractableDoor` (ignora lectores, llaves, tarjetas, PCs y demás `IInteractable`).
- **Estado por escena:**
  - `Nivel0_Administracion`: usa `InteractionScanner` (**`E`**) pero muestra **`[F]`** en puertas -> confusión directa al jugador.
  - `Nivel-1_Laboratorios`: usa `PlayerInteractor` (**`F`**) -> tecla distinta a Nivel 0 y Gameplay_Test, y deja inoperativos lectores (`Reader_*`) y pickups (`Keycard_CentralLab`).
  - `Gameplay_Test`: usa `InteractionScanner` (**`E`**) y `DoorController` muestra `[E]` (coherente).
- **Fix concreto:** Unificar todo el juego en `InteractionScanner` (`E`) y corregir `InteractableDoor.cs` para que reporte hint `"E"` (o leer dinámicamente el binding de `Interact`), y agregar un bootstrap equivalente o `InteractionScanner` en `Nivel-1_Laboratorios`.

### 4.2 Lectores y Credenciales Hardcodeadas en `Level0GameplayBootstrap.cs`
| Objeto | Posición actual | Problema físico detectado | Fix concreto |
|---|---|---|---|
| `Reader_MainElevator` (escena vs Bootstrap) | Escena: `(15.82, 1.32, 12.55)` (`5.82m` de la puerta) -> Bootstrap mueve a `(21.20, 1.32, 17.26)` | La posición del JSON está a `5.82 m` en el ascensor; la posición reposicionada por Bootstrap `(21.20, 1.32, 17.26)` queda **incrustada dentro del muro** `Zone_04_CoreRestroomsStorage` (y solo existe en un lado de la puerta). | Mover en `level0_layout.json` y Bootstrap a `(21.15, 1.32, 17.56)` (cara norte del muro, `rotY=180`), despejado `minEye <= 0.50m`. |
| `Card_CentralStair` | `(22.55, 0.85, 13.50)` | **Incrustada dentro del collider de `Printer_Bullpen`** (`Reachable@2.60m = False`). Imposible de recoger si `unlockAllDoors = false`. | Mover encima de una zona libre de `Desk_BullpenPrint` o mesa adyacente, p.ej. `(22.55, 0.85, 13.05)` y verificar que no intersecte `Printer_Bullpen`. |
| `Key_Storage` | `(11.05, 0.85, 9.40)` | **Atrapada dentro de `Chair_Reception` y el `BoxCollider` sólido de `Desk_Reception`** (`Reachable@2.60m = False`). | Mover a la encimera superior de recepción `(11.88, 1.16, 9.25)` y ajustar el collider de `PF_PRecepcion` a colliders compuestos (o bajar altura del box en la zona trasera). |
| `Card_Utility_HVAC` (`Keycard_Reception`) | `(11.88, 1.12, 9.95)` | Intersecta `-1.6 cm` la cara superior del `BoxCollider` de `Desk_Reception` (`maxY=1.136`). | Elevar `Y = 1.155` para quedar limpiamente sobre el mostrador y asegurar raycast desde el frente. |
| `Key_Exec1`, `Key_Exec2_Mercer`, `Key_Conference` | `(24.54, 0.85, 16.09)`, `(30.94, 0.85, 16.09)`, `(29.46, 0.85, 10.91)` | Intersectan los `BoxCollider` de `Chair_WS_2_NE`, `Chair_WS_6_NE`, `Chair_WS_5_SW` (están al borde del escritorio donde sobresale el respaldo de la silla; aunque `Reachable=True` desde un ángulo, pueden quedar bloqueadas al mirar de frente). | Desplazar `0.25 m` hacia el centro del escritorio (alejadas de las sillas) y bajar `Y` de `0.85` a `0.77` para que no floten `9.6 cm` sobre la mesa (`y=0.754`). |
| `Key_Lobby_DoubleN`, `Key_Restroom_W/E`, `Key_Records_W/E` | `Y = 0.12` en el suelo | Flotan **`12 cm`** sobre el suelo (`GapAboveSup = 0.120 m`). | Bajar a `Y = 0.02` o colocar sobre superficies/escritorios coherentes. |
| `PC_Reception` | `(11.45, 0.75, 9.65)` | Raycast frontal OK (`0.98m`), pero desde detrás del mostrador `(10.2, 1.62, 9.65)` queda bloqueado por `Chair_Reception` (`0.89m`). | Desplazar `Chair_Reception` `-0.25 m` hacia el oeste (`X=10.50`) para dejar espacio de paso y uso. |
| `AccessReaderController.maxUseDistance` | `1.25 m` (ojos a lector) | Alcanzable (`minEye = 0.46 m`) en los lectores bien colocados (`Reader_UtilityDoor`, `Reader_ITRoom`, y los 3 de Nivel -1), pero **estricto** si el jugador se queda frente a la puerta en vez de pegarse al lector. Además solo hay lector en el lado exterior: si el jugador entra y cierra la puerta, comprobar que `Unlock()` es permanente (sí lo es en `InteractableDoor.Unlock()`, OK). | Mantener `1.25 m` (o subir a `1.45 m` para mejor tacto) y asegurar que el collider del lector nunca quede hundido en la pared. |

---

## 5. Fluidez de Navegación, Escaleras, Transiciones y Obstáculos

### 5.1 `Nivel0_Administracion.unity`
- **Torniquetes de Checkpoint (`Zone_01_SecurityCheckpoint`):** Solo el carril central (`Z = 12.70..12.95`, ~`0.90 m` libre) permite paso; los dos carriles laterales tienen barreras de vidrio sólidas. El flujo inicial desde spawn `(1.8, 0.05, 12.8)` mirando al este es claro y directo.
- **Acceso a Waiting Lounge (`Z = 7.6`):** Vano abierto y despejado entre `X = 14.35..14.70` (libre de pie y agachado).
- **Escalera Central hacia Nivel -1 (`Trigger_Stairs_To_LevelMinus1`):**
  - El tramo descendente está en `X ≈ 19.15..20.45` (eje `X = 19.80`), con contrahuella **`0.16 m`** (`<= 0.30 m` `stepOffset`) y altura libre **`3.08 m..4.80 m`**. El descanso inferior (`Y = -1.60`) y `Trigger_Stairs_To_LevelMinus1 (19.80, -0.75, 10.95)` están despejados (`StandClear=True`).
  - **Bloqueo en la entrada:** El problema está arriba en `Door_CentralStair` (vano desalineado contra el murete divisor, ver tabla §3.1 #7).
  - **Retorno desde Nivel -1 (`Spawn_FromLevelMinus1_Stairs`):** Posición `(19.80, 0.05, 16.30)` despejada (`StandClear=True`), `unlockDoor='Door_CentralStair'` correcto. **Cuidado:** Al volver de Nivel -1 mediante `SceneManager.LoadSceneAsync("Nivel0_Administracion")`, se destruye la escena anterior y se reinicia el `Player` de Nivel 0 (**se pierde el inventario** y los estados de puertas/llaves si no hay `SaveManager`/persistencia entre pisos).
- **Anomalía de prop:** `Chair_WS_3_NE` (silla volcada con `rotX`) flota `6.9 cm` (`visMinY=0.069` por el offset `+0.32f` en `Level0AdminMapBuilder.cs` L75). Ajustar offset a `+0.25f`.

### 5.2 `Nivel-1_Laboratorios.unity`
- **Escalera Central hacia Nivel 0 (`Trigger_Stairs_To_Level0`):**
  - Eje `X = 22.10`, `Z = 19.35 -> 23.60`, contrahuella **`0.206 m`** (`<= 0.30 m` `stepOffset`), pendiente transitable.
  - Altura libre: baja de `3.30 m` a **`2.06 m`** en `Z = 20.85` (válido para `standHeight = 1.80 m`) y a partir de `Z = 21.10` el techo tiene recorte abierto hacia el hueco superior (`headroom > 5.0 m`). El descanso superior (`Z = 23.60`, `Y = 3.30`) es `StandClear=True`.
  - **Observación visual/fluidez:** El hueco superior carece de iluminación (se ve como un techo negro sólido en `Nivel-1_02_Zone01_StairsToLevel0.png`) y `Trigger_Stairs_To_Level0 (22.10, 3.05, 23.35)` debería centrarse en el descanso plano superior (`Z = 23.65, Y = 3.90`) para no dispararse un escalón antes del descanso.
- **Cuellos de botella críticos de paso:**
  1. `Door_BSL3_Mid`: completamente intransitable (muro en medio del vano).
  2. `Door_Synthesis_W`: completamente intransitable (mesón fijo bloqueando el vano).
  3. `Door_Centrifuge_N`: bloqueada por `Desk_Cent_NW` + `Micro_Cent_NW`.
  4. `Door_Locker`: bloqueada por `Locker_Equip_1`.
  5. `Door_Security_Main` y `Door_SecAirlock_W`: bloqueadas con `isLocked=true` en la escena `.unity` sin método de desbloqueo.
- **Spawn del jugador:** `Spawn (19.20, 0.05, 19.20)` y `Spawn_FromLevel0_Stairs (22.10, 0.05, 18.60)` están despejados y con suelo sólido (`FloorY=0.00`).

### 5.3 `Gameplay_Test.unity`
- **Mapa abierto y conectado al 100%**, con 3 defectos concretos de geometría de prueba:
  1. **`LAB_CrouchGap` (CRÍTICO P0):** Cara inferior a **`0.975 m`** (`pos.y=1.15, scale.y=0.35`) frente a `crouchHeight = 1.15 m`. **Imposible pasar agachado.** **Fix:** Subir `LAB_CrouchGap` a `pos.y = 1.65` (cara inferior `1.475 m`: bloquea de pie `1.80 m` y permite pasar agachado `1.15 m` holgadamente).
  2. **`LAB_Ramp` -> `LAB_Platform` (MEDIO P2):** La rampa (`X=[4.70, 7.30]`, tope `Y=2.44 m`) solo solapa **`0.30 m`** en X con la plataforma (`X=[7.00, 13.00]`, tope `Y=2.38 m`), menos de la mitad del diámetro del jugador (`0.64 m`), obligando a girar bruscamente al borde con riesgo de caída. **Fix:** Mover `LAB_Ramp` a `X = 7.3` (o extender `LAB_Platform` hasta `X = 5.5`) e igualar la altura superior a `2.375 m`.
  3. **`LAB_HidingCabinet/ExitPoint` (BAJO P3):** Queda a `Y = 0.80 m` (el jugador cae `80 cm` al salir del escondite). **Fix:** Ajustar `ExitPoint.localPosition.y` a `-0.95f` (mundo `Y = 0.05 m`).

### 5.4 `BodycamTest.unity`
- **`TEST_LowCeiling`:** Cara inferior a `1.58 m` -> bloquea de pie (`1.80 m`) y pasa limpio agachado (`1.15 m`). **OK.**
- **`TEST_Ramp` vs `TEST_Step3` (MEDIO P2):** `TEST_Step3` (`X=[6.0, 8.0], Z=[2.75, 3.25]`) **intersecta geométricamente** la esquina derecha de `TEST_Ramp` (`X=[3.5, 7.5], Z=[3.07, 10.93]`), y `TEST_Obstacle` queda pegado a la esquina izquierda de la rampa. **Fix:** Desplazar `TEST_Step1/2/3` a `X = 9.0` (fuera de la rampa).
- **Borde sur sin muro (MEDIO P2):** `TEST_Floor` termina en `Z = -9.0` sin pared sur; caminar hacia atrás desde el spawn `(0, 0.05, 0)` precipita al jugador al vacío. **Fix:** Añadir `TEST_FrontWall` en `(0, 1.5, -9)` con escala `(24, 3, 0.4)`.

---

## 6. Backlog Priorizado de Fixes (para Fases 3 y 4)

### P0 — Bloqueantes de Jugabilidad (Arreglar primero)
1. **Unificar tecla de interacción (`E`) y prompts:** Corregir `InteractableDoor.cs` (`"F"` -> `"E"`), y dotar a `Nivel-1_Laboratorios` de `InteractionScanner` + bootstrap de acceso/HUD (o desactivar `PlayerInteractor` donde haya `InteractionScanner`).
2. **Re-habilitar progresión en Nivel 0 (`unlockAllDoors = false`) y reparar pickups enterrados:**
   - Reposicionar `Card_CentralStair` (fuera de `Printer_Bullpen`), `Key_Storage` (fuera de `Desk_Reception`/`Chair_Reception`), `Reader_MainElevator` (fuera del muro en `(21.15, 1.32, 17.56)`), y bajar llaves flotantes.
3. **Reparar 3 puertas intransitables por arquitectura:**
   - `Nivel0` `Door_CentralStair`: `swingDir: 1` + alinear vano/recortar murete divisor de escalera en `Level0_Architecture.fbx`.
   - `Nivel-1` `Door_BSL3_Mid`: desplazar vano fuera de la partición perpendicular (`X=4.86`) o recortar muro en `Level-1_Architecture.fbx`.
   - `Nivel-1` `Door_Synthesis_W`: recortar mesón fijo en `Level-1_Architecture.fbx` en `Z=8.4..10.0`.
4. **Reparar puertas bloqueadas por props y bisagras invertidas en Nivel -1:**
   - `Door_CentralLab_SW` -> `pos=[19.58, 0, 7.4], rotY=180, swingDir=-1`; `Door_CentralLab_SE` -> `pos=[21.62, 0, 7.4], rotY=0, swingDir=1`.
   - Mover `Desk_Cent_NW` + `Micro_Cent_NW` a `X=27.2` y cambiar `Door_Centrifuge_N` a `swingDir=-1`.
   - Mover `Locker_Equip_1/2/3` a `X=37.2, 38.2, 39.2`.
   - Reconstruir `Nivel-1_Laboratorios.unity` y `Nivel0_Administracion.unity` desde sus JSON actualizados (desbloqueando `Door_Security_Main` y `Door_SecAirlock_W` o cableando sus lectores).
5. **Cerrar caída al vacío en `Door_Airlock_Entry` (Nivel 0):** Bloquearla permanentemente como puerta exterior sellada o añadir suelo/vestíbulo exterior y corregir choque a `55°`.
6. **Subir `LAB_CrouchGap` en `Gameplay_Test.unity`:** Cambiar `pos.y` de `1.15` a `1.65` (`bottomY = 1.475 m`).

### P1 — Colisiones y Ergonomía Alta
7. **`Nivel0` `Door_IT_ServerRoom`:** Mover `Rack_IT_1/2` a `X=34.55` (o `swingDir: -1` / `openAngle: 70°`) para eliminar choque a `75°`.
8. **`Nivel-1` `Door_SecAirlock_W` y `Door_Security_Main`:** Cambiar ambas a `swingDir: 1` (evita choque a `85°` con muebles en `Zone_09` y evita golpear al jugador al usar los lectores).
9. **`Nivel-1` `Door_BSL3_South`:** Mover `Bed_BSL3_South` a `X=4.25` para despejar la entrada.

### P2 — Fluidez de Pasillos, Cubículos y Escenas de Prueba
10. **Flip de 7 puertas de Nivel -1 que abren hacia pasillos estrechos (`2 m`):** `Door_Synthesis_N` (`-1`), `Door_Synthesis_S` (`+1`), `Door_Hazmat_Main` (`-1`), `Door_Centrifuge_S` (`+1`), `Door_Centrifuge_E` (`-1`), `Door_Comms` (`+1`), `Door_WashCorridor` (`-1`).
11. **`Nivel0` cubículos de baño (`Door_Stall_Men`, `Door_Stall_Women_1/2`):** Ampliar vano de `0.79 m` a `0.90 m` y altura de dintel de `1.82 m` a `2.05 m` para eliminar atascos (`0.66 m` vs `0.64 m`).
12. **`Gameplay_Test` rampa y puerta archivo:** Alinear `LAB_Ramp` con `LAB_Platform` y ajustar pivote `LAB_Door_Archive` a `Z=6.16` con `invertDirection=true`.
13. **`BodycamTest`:** Separar `TEST_Step1/2/3` de `TEST_Ramp` (`X=9.0`) y agregar pared sur en `Z=-9.0`.

### P3 — Pulido y Consistencia
14. Persistir inventario/estado del jugador en `FloorTransitionManager` al cambiar entre `Nivel0_Administracion` y `Nivel-1_Laboratorios`.
15. Alinear `Door_Lobby_DoubleN` como `AccessMode.Free` (igual que su hoja gemela `Door_Lobby_DoubleS`), corregir flotación de `Chair_WS_3_NE` (`+0.25f`), mover `LAB_HidingCabinet/ExitPoint` al suelo y estabilizar `PlayerControllerPlayModeTests` en batchmode.
