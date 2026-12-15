# Informe Maestro de Auditoría — *Original Entity* (Consolidación QA + Nivel + Arte)

> **Fase 2 — Documento Rector para Fases 3 y 4 (`disenador-3d` y `dev-grafico`)**  
> **Fuentes consolidadas:** `Docs/Swarm_Report_JugadorQA.md` (auditoría física, geométrica, interacción y PlayMode) + `Docs/Swarm_Report_DisenadorNivel.md` (diseño de niveles, arquitectura, materiales, capturas en `Docs/Swarm_Capturas/antes/` y Dirección de Arte).  
> **Escenas cubiertas:** `Nivel0_Administracion.unity` · `Nivel-1_Laboratorios.unity` (Unity 6000.7.0f1 · URP 17.7.0 Deferred). *(Excluidas explícitamente por el usuario: `Gameplay_Test.unity` y `BodycamTest.unity` — no modificar ni reconstruir).*

---

## 1. Resumen Ejecutivo y Reglas de Prioridad

La auditoría cruzada de las 4 escenas (**49 puertas**, **199 props JSON**, **236 materiales URP**, **30 tests PlayMode** y **51 capturas 1.ª persona**) confirma una buena base estructural y gráfica 2D, pero expone bloqueos críticos tanto de **jugabilidad/física** como de **inmersión/pipeline gráfico**:

- **Jugabilidad rota (P0):** Conflicto de tecla `E` vs `F` (`InteractableDoor` dice `[F]`, `InteractionScanner` usa `E`, Nivel -1 usa `PlayerInteractor` con `F` sin inventario ni lectores); `unlockAllDoors = true` rompe `Level0AccessSetupPlayModeTests`; 2 puertas permanentemente bloqueadas en Nivel -1 (`Door_Security_Main`, `Door_SecAirlock_W`); 5 puertas físicamente intransitables/bloqueadas (`Door_CentralStair`, `Door_BSL3_Mid`, `Door_Synthesis_W`, `Door_Centrifuge_N`, `Door_Locker`); puerta doble con bisagras al centro (`Door_CentralLab_SW/SE`); caída al vacío en `Door_Airlock_Entry`; y 3 credenciales/lectores incrustados en colliders (`Card_CentralStair`, `Key_Storage`, `Reader_MainElevator`).
- **Gráficos e inmersión rotos (P0):** Ambos `VolumeProfile` tienen `components[] = {fileID: 0}` (sin ACES, Bloom, FilmGrain ni ColorGrading); **0 `ReflectionProbes`** con `skybox = null` (espejos y metales reflejan negro); **0 % de mapas de Roughness conectados** (`0/236` materiales); **14/28 props de `Elementos/`** sin texturas (`tex = 0`, incluyendo todo el equipo científico de Nivel -1); ventanas de Nivel 0 abiertas al vacío (`Mat_L0_BosqueLluvia` y `RainWindowEffects` desconectados); decals de terror en Nivel -1 (`T_B_Watcher_Wall`, `T_B_BloodDry`) con estética MS-Paint y **rectángulos grises opacos visibles**; y déficit extremo de amueblado en Nivel -1 (**65 props para ~920 m²**).

### Reglas Obligatorias de Holgura Física (aplican a TODA colocación de props y puertas)
| Restricción (`Player.prefab`) | Métrica Real | Regla de Colocación Obligatoria |
|---|---:|---|
| Radio efectivo (`radius + skinWidth`) | `0.30 + 0.02 = 0.32 m` | Diámetro mínimo `0.64 m`; mantener **pasillos y accesos `>= 0.90 m` libres**. |
| Altura de pie / ojos | `1.80 m` / `1.62 m` | Dinteles y techos transitables **`>= 1.88 m`** (recomendado `>= 2.05 m`). |
| Altura agachado / ojos | `1.15 m` / `0.96 m` | Huecos de agachado entre **`1.35 m` y `1.58 m`** (bloquea pie, pasa agachado). |
| Contrahuella (`stepOffset`) / pendiente | `<= 0.30 m` / `<= 45°` | Escalones `<= 0.25 m`; transiciones rampa→plataforma con solape **`>= 0.90 m`**. |
| Arco libre de puerta (`92°`) | Hoja `~1.00 m` | Zona de exclusión de **`>= 1.15 m`** desde el pivote de toda puerta; **nunca abrir puertas hacia pasillos de `2.0 m`** si el interior está libre. |
| Alcance interacción / lector | `2.60 m` / `1.25–1.45 m` | Pickups sobre superficies reales (`Y = altura_mesa + 0.005 m`), nunca dentro de `BoxCollider` ni flotando en el piso. |

### Criterios de Prioridad
- **P0 (Bloqueante):** Softlocks, puertas intransitables, caídas al vacío, conflicto `E`/`F`, post-procesado nulo, `ReflectionProbes`, decals grises rotos, exteriores vacíos, props narrativos obligatorios (Cap. 1–3), puerta metálica moderna y texturizado PBR de equipos científicos.
- **P1 (Alto impacto):** Colisiones parciales de puertas, llenado de cuartos vacíos/pobres, señalética wayfinding L0/L-1, pantallas variadas, luces faltantes y corrección de hotspots/fugas de luz.
- **P2 (Pulido):** Flips ergonómicos de puertas hacia pasillos, cubículos de baño más cómodos, detalles secundarios y persistencia de inventario entre pisos.

---

## 2. Sección A — Tabla Unificada de Puertas, Colisiones, Accesos y Escenas

### A.1. Puertas con Problemas (29 puertas a corregir en Nivel 0 y Nivel -1)

> **Convención verificada de `InteractableDoor` y prefabs `.obj`:** La hoja cerrada apunta en `-X` local (`X = [-1.04, +0.018]`). El ángulo de apertura es `openAngle (92°) * swingDir`.

| Prio | Escena | ID Puerta | Problema Físico / Visual | Fix Exacto (`JSON` / `FBX` / Código) |
|---|---|---|---|---|
| **P0** | Nivel 0 | `Door_Airlock_Entry` | Sin suelo exterior (`FloorY=NaN` en `-X`); hoja `1.8×` choca con `Zone_01` a `55°`; `Free` en Bootstrap permite caer al vacío. | En `Level0GameplayBootstrap`: bloquear permanentemente como puerta exterior sellada (o añadir vestíbulo exterior con suelo + limitar `openAngle=48°`). |
| **P0** | Nivel 0 | `Door_CentralStair` | Vano cae frente al murete divisor de escalera; hoja choca a `40°` bloqueando acceso (`Threshold=False`); `Reader_MainElevator` incrustado en muro `Zone_04`. | 1) `swingDir: 1` (abre `+Z` al pasillo norte, libre `92°`). 2) En `Level0_Architecture.fbx`: recortar murete divisor a `Z <= 16.2` o desplazar vano `-0.50 m` en X (`pos=[20.36, 0, 17.4]`). 3) Mover `Reader_MainElevator` a `(21.15, 1.32, 17.56)` rotY `180°`. |
| **P1** | Nivel 0 | `Door_IT_ServerRoom` | Al abrir `+Z` choca con `Rack_IT_2` a `75°`. | Mover `Rack_IT_1` a `(34.55, 0, 21.55)` y `Rack_IT_2` a `(34.55, 0, 20.80)` (`+0.45 m` en X) para apertura limpia `92°` hacia dentro. |
| **P2** | Nivel 0 | `Door_Stall_Men`, `Door_Stall_Women_1`, `Door_Stall_Women_2` | Paso útil `0.66 m` vs diámetro jugador `0.64 m` (atasco) y dintel `1.82 m`. | En `Level0_Architecture.fbx` ampliar vanos a `0.90 m` y dintel a `2.05 m` (`PPuertaCubiculo` a `0.88×1.95 m`) o subir `openAngle: 105°` y ajustar collider de `PInodoro`. |
| **P2** | Nivel 0 | `Door_Lobby_DoubleN` | Pide llave en Bootstrap mientras su hoja gemela `Door_Lobby_DoubleS` está abierta y libre. | Cambiar a `AccessMode.Free` en `Level0GameplayBootstrap.cs` (eliminar `Key_Door_Lobby_DoubleN` del suelo). |
| **P0** | Nivel -1 | `Door_BSL3_Mid` | Muro perpendicular (`X≈3.3`) divide el vano por la mitad (`0.34 m` libre); hoja choca a `15°` en ambos sentidos (intransitable). | En `Level-1_Architecture.fbx` + `level-1_layout.json`: desplazar vano y puerta a `pos=[4.86, 0.0, 14.4]` (este de la partición) o recortar partición antes de `Z=14.4`. |
| **P0** | Nivel -1 | `Door_Synthesis_W` | Mesón fijo de `Zone_04` bloquea 100 % el umbral; hoja choca a `15°` (intransitable). | En `Level-1_Architecture.fbx`: recortar el mesón perimetral oeste entre `Z=8.4..10.0` (dejar hueco limpio); mantener `swingDir: 1`. |
| **P0** | Nivel -1 | `Door_CentralLab_SW` y `Door_CentralLab_SE` | Ambas bisagras en el **centro** (`X=20.56/20.64`) y abren al pasillo sur creando tabique central. | Invertir pivotes a los marcos exteriores y abrir hacia dentro (`+Z`): `SW` → `pos=[19.58, 0, 7.40], rotY=180, swingDir=-1`; `SE` → `pos=[21.62, 0, 7.40], rotY=0, swingDir=1`. |
| **P0** | Nivel -1 | `Door_Centrifuge_N` | `Desk_Cent_NW` + `Micro_Cent_NW` a `0.60 m` bloquean entrada y barrido interior (`35°`). | Mover `Desk_Cent_NW` a `[27.2, 0, 15.8]` y `Micro_Cent_NW` a `[27.2, 0.85, 15.8]`; cambiar puerta a `swingDir: -1` (abre `-Z` hacia dentro). |
| **P0** | Nivel -1 | `Door_Locker` | `Locker_Equip_1` `(36.2, 0, 10.15)` tapa medio vano a `0.16 m` (intransitable). | Mover `Locker_Equip_1/2/3` a `X = 37.2, 38.2, 39.2` (`Z = 10.15`), dejando el vano `X=35.3..36.3` 100 % despejado. |
| **P0** | Nivel -1 | `Door_Security_Main` | `isLocked=true` en escena `.unity` sin lector cableado (softlock del ala de Seguridad); abre `-X` golpeando al jugador en el lector. | Reconstruir escena con `locked: false` (o cablear `Reader_SecurityCmd` con `Keycard_CentralLab` en Bootstrap de Nivel -1) y cambiar `swingDir: 1` (abre `+X` hacia dentro). |
| **P0** | Nivel -1 | `Door_SecAirlock_W` | `isLocked=true` sin lector cableado; abre `-X` chocando con ductos/muebles de `Zone_09` a `85°`. | Cambiar `swingDir: 1` (abre `+X` hacia el airlock, libre `92°`) y sincronizar/cablear `Reader_SecAirlock`. |
| **P1** | Nivel -1 | `Door_BSL3_South` | `Bed_BSL3_South` `(5.05, 0, 12.6)` obstruye paso recto a `1.10 m`. | Mover `Bed_BSL3_South` a `pos=[4.25, 0.0, 12.6]` (`-0.80 m` oeste). |
| **P2** | Nivel -1 | **9 puertas que abren hacia pasillos estrechos (`2.0 m`)** | `Door_Synthesis_N`, `Door_Synthesis_S`, `Door_Hazmat_Wash`, `Door_Hazmat_Main`, `Door_CentralLab_N`, `Door_Centrifuge_S`, `Door_Centrifuge_E`, `Door_Comms`, `Door_WashCorridor` golpean al jugador en pasillos. | Invertir `swingDir` hacia el interior (todos verificados libres `92°` por QA): `Synthesis_N (-1)`, `Synthesis_S (+1)`, `Hazmat_Wash (-1)`, `Hazmat_Main (-1)`, `CentralLab_N (-1)`, `Centrifuge_S (+1)`, `Centrifuge_E (-1)`, `Comms (+1)`, `WashCorridor (-1)`. |
*(Las puertas restantes de Nivel 0 y Nivel -1 pasaron verificación geométrica y de paso libre; `Gameplay_Test.unity` y `BodycamTest.unity` quedan fuera de alcance).*

### A.2. Interacción (`E` vs `F`), Credenciales, Colisiones de Props y Escenas de Prueba

| Prio | Área / Objeto | Problema Consolidado | Fix Exacto |
|---|---|---|---|
| **P0** | **Sistema de Interacción (`E` vs `F`)** | `InteractableDoor.cs` muestra `[F]` aunque `InteractionScanner` usa `E` (`F` es linterna). Nivel -1 solo tiene `PlayerInteractor` (`F`) sin inventario, lectores ni HUD. | 1) En `InteractableDoor.cs` cambiar prompts `"F"` → `"E"`. 2) En `LevelMinus1LabMapBuilder.cs` reemplazar/desactivar `PlayerInteractor` y añadir un `LevelMinus1GameplayBootstrap` (equivalente ligero al de Nivel 0) con `InteractionScanner` (`E`), `Inventory`, `GameplayHUD`, linterna inicial, lectores (`Reader_DeconAirlock`, `Reader_SecurityCmd`, `Reader_SecAirlock`), `Keycard_CentralLab` y `HidingSpot` en `HidingCloset_Cap2`. |
| **P0** | **`Level0GameplayBootstrap.cs`** | `unlockAllDoors = true` rompe progresión y falla `Level0AccessSetupPlayModeTests`. `Card_CentralStair` incrustada en `Printer_Bullpen`; `Key_Storage` dentro de `Desk_Reception`/`Chair_Reception`; 3 llaves intersectan sillas y flotan `10 cm`; 5 llaves flotan `12 cm` sobre suelo de pasillos. | 1) Cambiar default `unlockAllDoors = false`. 2) Reposicionar credenciales: `Card_Utility` → `(11.88, 1.155, 9.95)`; `Key_Storage` → `(11.88, 1.155, 9.25)`; `Card_CentralStair` → `(22.55, 0.76, 12.95)` (despejado de `Printer_Bullpen`); `Card_ItRoom` → `(24.54, 0.76, 12.19)`; `Key_Exec1/Mercer/Conf/Break` → desplazar `0.25 m` hacia el centro del escritorio a `Y = 0.76`; mover `Chair_Reception` a `X = 10.50`; colocar llaves de baños/archivos sobre mesas/mostradores o `Y = 0.02`. |
| **P0** | **Props clippeando / en suelo en Nivel -1** | `Micro_BSL3_South` tirado en el suelo (`y=0.0`); `Hood_Synthesis_Main`, `Sink_Synth_West`, `Sink_Cent_W` y `Hood_ChemSynth` atraviesan mostradores del FBX; mostrador de `Zone_07` tapa el paso `07A→07C`. | 1) Poner `PMesaLaboratorio` bajo `Micro_BSL3_South` `(1.5, 0, 12.6)` y subir el microscopio a `y=0.85`. 2) En `Level-1_Architecture.fbx`, recortar mostradores bajo `Hood_Synthesis_Main`, `Hood_ChemSynth` y en paso `07A→07C`; sustituir `Sink_Synth_West`/`Sink_Cent_W` por `PLavaboLabInox` montado limpiamente en `Y=0.88` sobre encimera o en tramo libre. |
| **P1** | **Props solapados en Nivel 0** | `Shelf_Store_3` y `Shelf_Rec_East` clipean cajas FBX; `PC_Store`/`CoffeeSet_Store` y `PC_Mercer`/`CoffeeSet_Mercer` se solapan; `Chair_WS_3_NE` volcada flota `6.9 cm`. | Separar `CoffeeSet_Store`/`CoffeeSet_Mercer` `0.30 m`, desplazar `Shelf_Store_3` a `Z=2.35` y `Shelf_Rec_East` a `Z=5.95`, bajar offset de silla volcada en `Level0AdminMapBuilder.cs` L75 de `+0.32f` a `+0.25f`. |
| **P2** | **Persistencia entre pisos** | Al cambiar de piso en `FloorTransitionManager` se reinicia el inventario. | En `FloorTransitionManager`: persistir `Inventory` / `SaveManager` entre Nivel 0 y Nivel -1. |

---

## 3. Sección B — Orden de Producción para `disenador-3d`

> **Estándar técnico obligatorio para todo `.obj` + `.mtl`:**
> - **Escala:** 1 unidad = 1 metro real. **Pivote:** en la base (`Y_min = 0.00`), centrado en `X/Z` (excepto puertas: bisagra en `X = 0`, hoja extendida hacia **`-X`** local para compatibilidad 1:1 con `InteractableDoor`).
> - **UVs y PBR:** UVs no solapadas en `[0,1]`; declarar `map_Kd`, `map_Bump` y `map_Pr` (o naming `*_Albedo.png`, `*_Normal.png`, `*_Roughness.png` 1024×1024) respetando la paleta oficial de `Docs/direccion_de_arte_original_entity.md` (baja saturación, nunca `#000000` puro; negros en `#101315`; acentos de terror `<= 3–5%`).

### B.1. Texturas PBR a Crear o Reemplazar (**17 paquetes de textura**)

| ID | Prio | Ruta Exacta de Salida (relativa a `Assets/RESOURCES/3D models/`) | Mapas | Paleta HEX Oficial y Especificación | Dónde se Aplica |
|---|---|---|---|---|---|
| **TEX-01** | **P0** | `Maps/Nivel-1/Texturas/T_B_Watcher_Wall.png` (+ `_Normal.png`, `_Roughness.png`) | RGBA + Nrm + Rgh | `#101315` surco, `#494F50` hormigón astillado, `#591F20` escritura seca. **Alfa 100 % limpio (0 en fondo, RGB oscuro premultiplicado)**; sustituir trazos MS-Paint por 4 zarpazos profundos a 2.5 m + caligrafía *Reenie Beanie* (*I CAN SEE YOU*). | Nivel -1: `05_CentralTestingLab`, `09A_HidingAlcove` |
| **TEX-02** | **P0** | `Maps/Nivel-1/Texturas/T_B_BloodDry.png` (+ `_Normal.png`, `_Roughness.png`) | RGBA + Nrm + Rgh (`0.82`) | `#591F20` núcleo coagulado, `#2B1112` borde oxidado. **Alfa limpio sin caja gris**, salpicaduras y arrastre orgánico real (no óvalos de pincel). | Nivel -1: `05_CentralTestingLab`, `09B_EmergencyWash` |
| **TEX-03** | **P0** | `Maps/Nivel-1/Texturas/T_B_Contam_Slime.png` (+ `_Normal.png`, `_Roughness.png`) | RGBA + Nrm + Rgh (`0.12`) | `#626D48` verde enfermizo húmedo/brillante + `#292F32` hollín. Rastro viscoso del Crawler trepando muro hacia ducto. | Nivel -1: `09B_EmergencyWash`, `04C_Hazmat`, `03F_ColdRoom` |
| **TEX-04** | **P0** | `Maps/Nivel-1/Texturas/T_B_Hazard_Stripe.png` y `T_B_Sign_Hazard.png` | Alb + Nrm + Rgh | `#B69A54`, `#101315`, `#B43D32`, `#75A68C`. Eliminar puntos confeti negros de la franja (usar desgaste real) y dibujar trébol **Biohazard real** en la placa. | Nivel -1: `02A_Decon`, `04C_Hazmat`, puertas BSL-3 y Seguridad |
| **TEX-05** | **P0** | `Maps/Nivel-1/Texturas/T_Sign_Wayfinding_L1_Atlas.png` | Alb + Rgh (`0.35`) | Grid 3×3 (1024×1024) estilo exacto de `T_Sign_Wayfinding_Atlas.png` (Rajdhani/IBM Plex Mono, fondo `#111719`, texto `#D5DCDA`): `B-01 ELEVATOR CORE`, `B-02 DECON & UTILITY`, `B-03 BSL-3 SUITES`, `B-04 COLD ROOM`, `B-05 SYNTHESIS BAY`, `B-06 CENTRAL LAB`, `B-07 CENTRIFUGE ARRAY`, `B-08 SECURITY COMMAND`, `B-09 EMERGENCY WASH`. | Nivel -1: todos los pasillos y accesos principales |
| **TEX-06** | **P0** | `Maps/Nivel0/Texturas/T_Sign_Restrooms.png` | Alb | Reemplazar texto español `HOMBRES/MUJERES` por **`MEN` / `WOMEN`** (Rajdhani) para consistencia total con el edificio. | Nivel 0: `04D_Corridor_North` |
| **TEX-07** | **P0** | `Assets/Texturas/Props/T_PComputadora_Screen_Mercer.png`, `..._CCTV.png`, `..._SectorB.png` | Alb + Emis | SCADA `#111719` / `#D5DCDA` / `#6D9295` / `#75A68C` / `#B64A42`: (1) Terminal bloqueada `DR. D. MERCER — PROJECT ORIGIN`, (2) 4 feeds CCTV con silueta sutil del Watcher + `CONTAINMENT PROTOCOL`, (3) `SECTOR B BIO-LAB TELEMETRY` (sustituye `SECTOR A` en Nivel -1). | Nivel 0 (`06B`, `06C`) y todas las PCs de Nivel -1 |
| **TEX-08** | **P0** | `Maps/Nivel-1/Texturas/T_B_Monitor_SCADA_B.png` | Alb + Emis | `#111719`, `#6D9295`, `#C6A45B`, `#B64A42`. Segunda pantalla con plano esquemático Sector B y estado de esclusas (evita clonar `T_B_Monitor_SCADA` 2 veces juntas). | Nivel -1: `08A_SecurityCommand`, `08B_CCTV` |
| **TEX-09** | **P0** | `Assets/Texturas/Props/T_PuertaModernaARCH_{Albedo,Normal,Roughness}.png` | Alb + Nrm + Rgh (`0.48`) | Acero pintado `#394347`, bisel `#292F32`, junta goma `#101315`, acero cepillado en barra antipánico. Sustituye textura medieval de `PPuertaMetal`. | Nivel 0 y Nivel -1: todas las `PPuertaMetal.obj` |
| **TEX-10** | **P0** | `Assets/Texturas/Props/T_LabEquip_PBR_{Albedo,Normal,Roughness}.png` | Alb + Nrm + Rgh (`0.38–0.58`) | Atlas/trim sheet PBR clínico (`#B4BAB8` pintura lab, `#62696B` acero inox, `#292F32` paneles, `#B69A54`/`#75A68C` etiquetas y pantallas). | Nivel -1: los **8 props científicos `tex=0`** |
| **TEX-11** | **P0** | `Assets/Texturas/Props/T_SanitariosCafeteria_PBR_{Albedo,Normal,Roughness}.png` | Alb + Nrm + Rgh (`0.18–0.65`) | Porcelana fría `#D5D9D7` con desgaste sutil, inox `#A3A7A5`, plástico `#292F32`, garrafón desaturado `#8BA0A8`. | Nivel 0 y Nivel -1: **6 props sanitarios/cafetería `tex=0`** |
| **TEX-12** | **P0** | `Maps/Nivel0/Texturas/T_FotoPersonal_Mercer.png` y `T_FotoPersonal_Mercer_Intacta.png` | Alb + Rgh (`0.22`) | Retrato grupal científico desaturado (Dr. Mercer + Elias + Director): versión Nivel 0 con **ojos tachados** `#101315` (Flashback #1); versión Nivel -1 intacta con rótulo `DR. DANIEL MERCER` (Flashback #2). | Nivel 0 (`06B`), Nivel -1 (`05_CentralTestingLab`) |
| **TEX-13** | **P1** | `Maps/Nivel0/Texturas/T_Documento_ARCH.png` | Alb + Rgh (`0.86`) | Atlas 2×2 sobre papel `#D5D9D7`/`#A4A6A2` sin círculos bokeh: (1) Log interno A.R.C.H., (2) `ENTITY 01 — WATCHER`, (3) `ENTITY 02 — CRAWLER`, (4) Mapa de evacuación. | Nivel 0 y Nivel -1 (documentos, expedientes y pasillos) |
| **TEX-14** | **P1** | `Assets/Texturas/Materiales/T_0AzulejoBano_{Albedo,Normal,Roughness}.png` | Alb + Nrm + Rgh (`0.32/0.85`) | Azulejo institucional frío `#A3A7A5` con juntas `#555B5A` y leve humedad inferior. | Nivel 0 (`04A`, `04B`) y Nivel -1 (`04B_Hazmat_Washroom`) |
| **TEX-15** | **P1** | `Assets/Texturas/Materiales/T_0TechoAcustico_{Albedo,Normal,Roughness}.png` + `Maps/Nivel0/Texturas/T_TechoManchado_Normal.png` | Alb + Nrm + Rgh (`0.84`) | Loseta acústica perforada `#8B8F8E` con rejilla T `#535B5D` (reemplaza `T_1PanelLabBlanco` con tornillos en techos Nivel 0) + normal de rejilla para techos manchados. | Techos de Nivel 0 y Nivel -1 |
| **TEX-16** | **P1** | `Assets/Texturas/Materiales/T_1GabineteLab_{Albedo,Normal,Roughness}.png` + retoque de `T_0YesoDeteriorado_Albedo.png` y `T_DuctoGalv_Normal.png` | Alb + Nrm + Rgh | Frentes con puertas, cajones y tiradores `#B4BAB8`/`#292F32` para mostradores FBX Nivel -1; suavizar 3 manchas gigantes de `YesoDeteriorado` en Nivel 0; bajar ruido arrugado de `DuctoGalv_Normal`. | Mostradores Nivel -1; muros Nivel 0 (`04A`, `06B`, `08`); ductos |
| **TEX-17** | **P2** | `Assets/Texturas/Materiales/T_DevGrid_ARCH_{Base,Interact,Hazard,Power}.png` | Alb + Rgh (`0.70`) | Grilla métrica `1×1 m` en `#555B5D` (base), `#75A68C` (interact), `#B43D32` (peligro/puertas), `#C6A45B` (energía/física). | `Gameplay_Test.unity` y `BodycamTest.unity` |

### B.2. Nuevos Modelos 3D a Producir (**26 modelos `.obj` + `.mtl`**)

| ID | Prio | Ruta (`Assets/RESOURCES/3D models/Assets/...`) | Dim. (W×H×D m) | Estilo / Detalle | Cuartos Destino (Escena) |
|---|---|---|---|---|---|
| **OBJ-01** | **P0** | `Elementos/PSenalWayfinding.obj` | `0.70×0.35×0.04` | Placa metálica `#292F32` con cara UV seleccionable del atlas L0/L-1. | Pasillos y accesos L0 (10 u.) y L-1 (12 u.) |
| **OBJ-02** | **P0** | `Elementos/PLuzEmergenciaExit.obj` | `0.38×0.20×0.08` | Caja EXIT emisiva `#77A58B` + sub-variante baliza roja `#B43D32`. | L0 (`01`, `03A`, `04C`, `06C`) · L-1 (`01`, `02A`, `08A/E`, `09A/B`) |
| **OBJ-03** | **P0** | `Elementos/PMarcoFotoPersonal.obj` | `0.28×0.34×0.05` | Marco sobremesa + placa nominal (`DR. DANIEL MERCER`) usando `TEX-12`. | L0 `06B_Mercer` (Flashback #1) · L-1 `05_CentralLab` (Flashback #2) |
| **OBJ-04** | **P0** | `Elementos/PMuroMonitoresCCTV.obj` | `2.20×1.05×0.18` | Banco mural de 4 pantallas SCADA/CCTV `#11191C` con soporte de acero. | L0 `06C_IT` (Clímax Cap. 1) · L-1 `08A_SecCmd`, `08B_CCTV` |
| **OBJ-05** | **P0** | `Elementos/PExpedienteYGrabadora.obj` | `0.36×0.08×0.28` | Carpeta rígida `ENTITY 01/02` (`TEX-13`) + grabadora casete `MIMIC_OBSERVATION_01`. | L-1 `05_CentralLab`, `09B_EmergencyWash` |
| **OBJ-06** | **P0** | `Elementos/PDuctoArrancado.obj` | `1.40×0.55×0.60` | Ducto techo desgarrado con rejilla colgando y abolladuras (setpiece Crawler). | L-1 `09B_EmergencyWash`, `02B_UtilityShaft` |
| **OBJ-07** | **P0** | `Elementos/PSetCristaleriaReactivos.obj` | `0.75×0.42×0.40` | Gradillas de probetas, frascos ámbar, matraces con fluido `#657E70` y mechero. | L-1 `03B–F`, `04A` (×8), `05`, `06A`, `07A/C` |
| **OBJ-08** | **P0** | `Elementos/PMonitorSignosVitales.obj` | `0.55×1.45×0.50` | Monitor ECG/EEG sobre carro rodante + barra porta-suero acoplada. | L-1 `05_CentralLab` (×2), `03E_BSL3` |
| **OBJ-09** | **P0** | `Elementos/PLamparaQuirurgica.obj` | `1.10×1.05×0.60` | Brazo articulado de techo con cabezal circular clínico y aro emisivo `#D4E0DF`. | L-1 `05_CentralLab` (×2), `03E_BSL3` |
| **OBJ-10** | **P0** | `Elementos/PLavaboLabInox.obj` | `0.70×0.92×0.55` | Fregadero clínico de acero inox con grifo cuello de ganso y lavaojos (reemplaza `PLavabo` doméstico en labs). | L-1 `03C`, `03E`, `04A`, `07C` |
| **OBJ-11** | **P1** | `Elementos/PPlantaMacetaReal.obj` | `0.55×1.35×0.55` | Planta interior de hojas en cruz alfa-cutout `#3A4D41` en maceta de hormigón. | L0 `03A`, `03B`, `06A`, `06B`, `07` |
| **OBJ-12** | **P1** | `Muebles/PSofaCorporativo.obj` | `2.05×0.82×0.86` | Sofá modular de cuero gris `#414748` con cojines y patas metálicas. | L0 `03A_Reception`, `03B_WaitingLounge` |
| **OBJ-13** | **P1** | `Elementos/PPodioSeguridad.obj` | `0.75×1.15×0.55` | Podio de control de acceso con atril, lector, monitor pequeño y base de acero. | L0 `01_SecurityCheckpoint` |
| **OBJ-14** | **P1** | `Elementos/PExtintorGabinete.obj` | `0.32×0.72×0.22` | Extintor `#8F2929` con manguera en soporte mural + pulsador de alarma. | L0 (`01`, `02`, `04D`, `05B`, `08`) · L-1 (`01`, `02B`, `04A/C`, pasillos) |
| **OBJ-15** | **P1** | `Elementos/PContenedorBiohazard.obj` | `0.42×0.75×0.42` | Contenedor rígido con pedal en amarillo envejecido `#B69A54` + variante papelera gris `#292F32`. | L0 (`03A`, `04A/B`, `05A`, `08`) · L-1 (`02A`, `03B–E`, `04A`, `05`, `07C`, pasillos) |
| **OBJ-16** | **P1** | `Elementos/PTableroElectrico.obj` | `0.65×0.95×0.22` | Caja de fusibles/breakers industrial con palanca, etiquetas y LEDs. | L0 (`02`, `06C`) · L-1 (`02B`, `08E`, `09B`) |
| **OBJ-17** | **P1** | `Elementos/PClutterEscritorio.obj` | `0.45×0.35×0.35` | Lámpara de escritorio, teléfono corporativo, portaplumas y archivador vertical. | L0 (`03A`, `05A` ×12, `06A/B`, `07`) · L-1 (`06B`, `07B`, `08A/B/C`) |
| **OBJ-18** | **P1** | `Elementos/PPizarraBlancaARCH.obj` | `1.80×1.15×0.08` | Pizarra de vidrio/aluminio con bandeja y notas/diagramas de *Project Origin*. | L0 (`06B_Mercer`, `07_Conference`) · L-1 (`05_CentralLab`, `06B`, `08A`) |
| **OBJ-19** | **P1** | `Muebles/PLibreroCredenza.obj` | `1.60×1.95×0.40` | Librero/credenza ejecutiva con lomos de expedientes y manuales técnicos. | L0 `06A_Exec1`, `06B_Mercer`, `07_Conference` |
| **OBJ-20** | **P1** | `Elementos/PMaquinaExpendedora.obj` | `1.00×1.95×0.82` | Expendedora gris industrial con cristal frontal y luz interior tenue `#D8DCD6` (+ variante `PSillaComedor` / `PRefrigeradorComedor` si se limpia FBX). | L0 `08_BreakRoom` |
| **OBJ-21** | **P1** | `Elementos/PCarroLimpieza.obj` | `1.10×0.95×0.55` | Carro de mantenimiento con cubeta, trapeador, cajas de tubos y cono `#B69A54`. | L0 `04F_Storage` · L-1 `02B_UtilityShaft` |
| **OBJ-22** | **P1** | `Elementos/PTabureteLab.obj` y `Elementos/PCarroInstrumentos.obj` | `0.42×0.65×0.42` / `0.78×0.88×0.48` | Taburete clínico con ruedas y carro inox de 2 niveles con bandejas quirúrgicas (1 volcado en `09A`). | L-1 `03B–E`, `04A`, `05`, `06A`, `07A/C`, `09A`, pasillos |
| **OBJ-23** | **P1** | `Elementos/PTanqueNitrogenoLN2.obj` y `Elementos/PEstanteCriogenico.obj` | `0.52×1.35×0.52` / `1.40×1.95×0.50` | Cilindro de nitrógeno líquido con válvulas/escarcha + rack metálico con cajas de muestras `-80°C`. | L-1 `03F_ColdRoom` (×3 tanques, ×3 racks) |
| **OBJ-24** | **P1** | `Elementos/PGabineteInflamables.obj` y `Elementos/PBombaIndustrial.obj` | `1.10×1.65×0.46` / `1.20×1.35×0.75` | Armario amarillo `#B69A54` (*FLAMMABLE*) + unidad de bombeo/válvulas con manómetros. | L-1 `04C_Hazmat` (gabinetes), `02B_UtilityShaft` (bombas ×3) |
| **OBJ-25** | **P1** | `Elementos/PIncubadoraAnalizador.obj` y `Elementos/PConsolaComms.obj` | `0.72×0.85×0.65` / `1.60×1.15×0.75` | Equipo analizador/incubadora BSL-3 con pantalla + consola de radio/PA y rack patch-bay. | L-1 `03B/D_BSL3`, `06B_Analysis`, `08C_Comms`, `08D_Locker` (banco + estante táctico) |
| **OBJ-26** | **P1** | `Elementos/PCompuertaSectorC.obj` | `2.20×2.50×0.35` | Compuerta blindada sellada con franja `#B69A54` y rótulo `SUB-LEVEL -02 // SECTOR C — LOCKDOWN`. | L-1 `08F_SecAirlock_East` (da propósito al cuarto muerto) |

*(Nota: los 4 pares agrupados en OBJ-22..25 pueden entregarse como 2 `.obj` independientes cada uno = **26–30 meshes finales**, todos modulares y ligeros `< 3.5k` tris).*

### B.3. Modelos Existentes a Remodelar o Mejorar (**10 remakes**)

1. **`Puertas/PPuertaMetal.obj` (P0):** Sustituir estética medieval/remachada por puerta industrial moderna A.R.C.H. (hoja lisa con bisel, mirilla vertical angosta, barra antipánico, PBR `TEX-09`). **Conservar pivote exacto en `X = 0` y hoja en `-X` (`[-1.04, +0.02]`).**
2. **`Elementos/PGenerador.obj` (P0):** Remodelar a escala industrial nativa (`1.85×1.35×0.95 m`, carcasa `#46545A` con panel de control y escape superior), eliminando el marco amarillo de camping y la escala forzada `2.05×` en Nivel 0.
3. **`Elementos/PLavabo.obj` (P0):** Centrar pivote en `X`, aplicar PBR (`TEX-11`) solo para baños de Nivel 0 y reemplazar sus instancias de laboratorio en Nivel -1 por `PLavaboLabInox.obj`.
4. **`Elementos/PArmarioSeguridad.obj` (P0):** Añadir UVs/PBR (`TEX-10`), interior hueco y puerta con rejillas de ventilación para el escondite de `HidingCloset_Cap2` (Flashback #3).
5. **7 props científicos con `tex=0` (P0):** Añadir UVs limpias y `.mtl` con `TEX-10` a `PCamillaBio`, `PCampanaExtraccion`, `PCentrifuga`, `PCriogenicoMuestras`, `PDuchaEmergencia`, `PMicroscopioCristaleria` y `PCajaHazmatBidon`.
6. **5 props sanitarios/cafetería con `tex=0` (P1):** Añadir UVs y `.mtl` con `TEX-11` a `PInodoro`, `PUrinario`, `PDispensadorAgua` (desaturar garrafón a `#8BA0A8`), `PMicroondas` y `PCafetera`.
7. **`Elementos/PEstanteriaCajas.obj` (P1):** Crear variante `PEstanteriaCajas_B.obj` con cajas abiertas, archivadores y huecos para eliminar la clonación de 15 estanterías idénticas en Storage/Records.
8. **`Puertas/PPuertaMadera.obj` y `PPuertaCubiculo.obj` (P1–P2):** Limpiar líneas punteadas negras de `PPuertaMadera`; preparar `PPuertaCubiculo` en `0.88×1.95 m` para acompañar el ensanche de cubículos.
9. **`Maps/Nivel0/Level0_Architecture.fbx` (P0):** (a) Recortar murete divisor de escalera a `Z <= 16.2` frente a `Door_CentralStair` y cerrar tramo ascendente ciego; (b) ampliar vanos de cubículos de baño a `0.90×2.05 m`; (c) opcionalmente retirar los prismas cactus `Mat_L0_Planta` y taburetes T de `Zone_03`/`Zone_08` para sustituirlos por `OBJ-11`/`OBJ-12`/`OBJ-20`.
10. **`Maps/Nivel-1/Level-1_Architecture.fbx` (P0):** (a) Desplazar vano `Door_BSL3_Mid` a `X=4.86` (o recortar muro `X=3.3` antes de `Z=14.4`); (b) recortar mesón oeste de `Zone_04` en `Z=8.4..10.0` (despejar `Door_Synthesis_W`), en el paso `07A→07C` y en los nichos de `Hood_Synthesis_Main`/`Hood_ChemSynth`; (c) mapear `TEX-16` (`T_1GabineteLab`) a los mostradores; (d) cerrar descansillo superior de la escalera `Zone_01` con marco/puerta hacia Nivel 0.

---

## 4. Sección C — Orden de Integración para `dev-grafico`

### C.1. Pipeline Gráfico URP, Post-Procesado, Materiales e Iluminación (P0–P1)

1. **Reparar `VolumeProfile` en ambos builders (`Level0AdminMapBuilder.cs` y `LevelMinus1LabMapBuilder.cs`):**
   - Después de cada `var comp = profile.Add<T>(true);`, invocar **`AssetDatabase.AddObjectToAsset(comp, profile);`** (y limpiar sub-assets antiguos antes de recrear) para que `components[]` jamás serialice `{fileID: 0}`.
   - Configuración Nivel 0: `Tonemapping (ACES)`, `ColorAdjustments (Sat -14, Contrast +12)`, `Bloom (Threshold 1.05, Intensity 0.28)`, `FilmGrain (Thin1, 0.14)`, `Vignette (#101315, 0.22, Smooth 0.45)`, `ScreenSpaceAmbientOcclusion (Intensity 0.4, Radius 0.3)`.
   - Configuración Nivel -1: igual + `Sat -18`, `Contrast +14`, `FilmGrain 0.16`, `Vignette 0.26`, **añadiendo `Bloom` (actualmente ausente en Nivel -1)**.
2. **Empaquetador automático de Roughness → `_MetallicGlossMap`:**
   - En `CreateOrUpdateUrpMaterial()` de ambos builders, buscar el archivo `*_Roughness.png` hermano de `albPath`; si existe, generar/cachear un `*_MaskMap.png` (R=`metallic`, A=`1 - roughness`) en `Assets/Generated/.../Textures/`, asignarlo a `_MetallicGlossMap` y fijar `_Smoothness = 1.0f`, `_SmoothnessTextureChannel = 0`.
3. **Instanciar `ReflectionProbes` (Box Projection ON, Baked) en ambos builders:**
   - **Nivel 0 (10 probes, `y=1.6`):** Checkpoint `(5,1.6,12.8)`, Utility `(7.7,1.6,19.6)`, Reception `(13,1.6,14.5)`, Lounge `(13,1.6,5.1)`, Baño H `(17.5,1.6,21.5)`, Baño M `(20.5,1.6,21.5)`, Bullpen `(28,1.6,13.5)`, Execs `(27,1.6,21.5)`, IT `(35.6,1.6,21.5)`, Conference/Break `(36.5,1.6,10.0)`.
   - **Nivel -1 (11 probes, `y=1.65`):** Core `(20.5,1.65,19.5)`, Decon/Utility `(12,1.65,20.4)`, BSL-3 `(3.4,1.65,14.5)`, ColdRoom `(3.4,1.65,6.2)`, Synthesis `(13.2,1.65,12.0)`, CentralLab `(20.6,1.65,12.2)`, Chem/Analysis `(28.5,1.65,20.5)`, Centrifuge `(28,1.65,11.5)`, SecurityCmd/CCTV `(38.2,1.65,18.0)`, Locker/Airlock `(38.2,1.65,7.0)`, WashCorridor `(26.5,1.65,3.7)`.
4. **Corregir decals `Mat_L1_WatcherWall` y `Mat_L1_SangreSeca` (y añadir `Mat_L1_ContamSlime`):**
   - Configurar `TextureImporter.alphaIsTransparency = true` para `T_B_Watcher_Wall.png`, `T_B_BloodDry.png`, `T_B_Contam_Slime.png`.
   - En `LevelMinus1LabMapBuilder.cs`: pasar `alpha = 1.0f` con superficie Transparent (usando el alfa de la textura, `_ZWrite = 0`, `_Smoothness = 0.08` para sangre/muro y `0.88` para slime), o proyectar con **URP `DecalProjector`**.
5. **Reconectar Bosque Lluvioso y Partículas (`Level0AdminMapBuilder.cs` y `LevelMinus1LabMapBuilder.cs`):**
   - **Nivel 0:** Poner `RenderSettings.fog = false` (Dirección de Arte §3.2). Detrás de las **7 ventanas exteriores** (Reception N `Z=22.4`, Lounge S `Z=1.6`, Exec1/Exec2/IT N `Z=24.6`, Conference/Break E `X=40.2`), instanciar planos con `Mat_L0_BosqueLluvia` + `RainWindowEffects` configurado al ancho/alto de cada ventana + 3 emisores suaves de polvo flotante interior (`Reception`, `Bullpen`, `Mercer`).
   - **Nivel -1:** `RenderSettings.fogDensity = 0.015f` (`#101416`); añadir emisores ligeros de niebla rasante fría en `ColdRoom (3.4, 0.2, 6.2)` y vapor escapando de tuberías en `UtilityShaft (10.5, 2.1, 21.0)` y `EmergencyWashCorridor (28.5, 2.3, 2.6)`.
6. **Rebalance de Iluminación (sin hotspots ni fugas por muros):**
   - Convertir luminarias de techo en `SpotLight` (`spotAngle = 130°`, `innerSpotAngle = 70°`, rotación `90° X` mirando hacia abajo) en `y = 3.05 m` (L0) / `y = 3.15 m` (L-1) alineados bajo cada panel `Mat_L*_LuzFluorescente`, con `range` ajustado al tamaño del cuarto (evita círculos quemados en el techo y reduce sangrado entre cuartos).
   - **Añadir luces faltantes:**
     - **Nivel 0:** `L_CentralStairwell (19.8, 2.9, 14.5, #D8DCD6, int=2.0, rng=7.5)`, `L_Corridor_SouthEast (28.0, 3.05, 8.7, #DCE5E3, int=2.0, rng=8.0)`, `L_Records_East (31.4, 3.05, 5.1, #D8DCD6, int=2.0, rng=7.5)`.
     - **Nivel -1:** `L_Stairs_Top (22.1, 5.2, 23.4, #D8DCD6, int=2.2, rng=7.0)`, `L_BSL3_NW (1.7, 3.15, 16.5, #D4E0DF, int=2.0, rng=5.5)`, `L_BSL3_SW (1.7, 3.15, 12.4, #D4E0DF, int=2.0, rng=5.5)`, `L_Hazmat_Wash (8.2, 3.15, 3.7, #D8DCD6, int=1.6, rng=4.5)`, `L_Cent_NW (25.6, 3.15, 14.5, #DCE5E3, int=2.2, rng=6.0)`, `L_Cent_NE (30.0, 3.15, 14.5, #D8DCD6, int=2.0, rng=6.0)`, `L_Comms (38.2, 3.15, 12.0, #6D9295, int=1.8, rng=6.0)`, `L_SecAirlock (36.3, 3.15, 4.0, #D8DCD6, int=1.8, rng=5.5)`, `L_HidingAlcove (19.7, 3.15, 3.7, #B43D32, int=0.7, rng=4.5)`, `L_Corr_NE (29.0, 3.15, 17.8, #DCE5E3, int=2.0, rng=8.0)`, `L_Corr_East (33.4, 3.15, 12.0, #DCE5E3, int=2.0, rng=8.0)`.
   - **Remapear materiales en `Level0AdminMapBuilder.cs`:** asignar `TEX-14` (`T_0AzulejoBano`) a baños, `TEX-15` (`T_0TechoAcustico`) a techos, paleta oscura `#252D31` a muros de `06C_IT_ServerRoom`, y conectar script de parpadeo del Architect a `Trigger_03_ArchitectLightGuide`.

### C.2. Scripts de Gameplay e Interacción (P0–P2)

- **`InteractableDoor.cs`:** Reemplazar todas las cadenas de prompt `"F"` por `"E"` (o leer binding de `Interact`).
- **`Level0GameplayBootstrap.cs`:** Poner `unlockAllDoors = false`, `Door_Airlock_Entry` sellada (bloqueada permanente), `Door_Lobby_DoubleN` = `AccessMode.Free`, y aplicar las posiciones exactas de `A.2` para `Reader_MainElevator`, `Card_CentralStair`, `Key_Storage`, `Card_Utility` y llaves sobre escritorios (`Y=0.76`).
- **Nuevo `LevelMinus1GameplayBootstrap.cs` (o extensión de `LevelMinus1LabMapBuilder.cs`):** Instanciar `InteractionScanner` (`E`), `Inventory`, `EquipmentController` (con linterna), `GameplayHUD`, cablear `Keycard_CentralLab` con los lectores `Reader_DeconAirlock`, `Reader_SecurityCmd`, `Reader_SecAirlock`, cablear `HidingSpot` en `HidingCloset_Cap2` y terminales en las PCs de Sector B.
- **Escenas excluidas (NO modificar):** `Gameplay_Test.unity` (`GameplayFrameworkSetup.cs`) y `BodycamTest.unity` (`BodycamPlayerSetup.cs`) quedan descartadas por decisión del usuario; no tocar ni reconstruir.

### C.3. Mapa Exacto de Colocación de Nuevos Props (Verificado `>= 1.15 m` Libre de Puertas)

#### Nivel 0 (`level0_layout.json`)
| Cuarto | Prop (`asset`) | Posición `[X, Y, Z]` | `rotY` | Nota / Propósito |
|---|---|---|---:|---|
| `01_Checkpoint` | `PPodioSeguridad.obj` + `PExtintorGabinete.obj` + `PSenalWayfinding` (`A-01`) | `[3.6, 0, 14.8]` · `[6.2, 0, 10.2]` · `[9.85, 2.45, 12.8]` | `180` / `0` / `270` | Identidad de control de acceso |
| `02_UtilityHVAC` | `PTableroElectrico.obj` + `PExtintorGabinete.obj` + `PGenerador` (scale `1.0`) | `[5.65, 1.35, 19.2]` · `[9.65, 0, 16.6]` · `[7.25, 0, 19.35]` | `90` / `270` / `180` | Retirar `Cab_Utility` o moverlo a Storage |
| `03A_Reception` | `PPlantaMacetaReal.obj` + `PContenedorBiohazard` (papelera) + `PSenalWayfinding` (`A-02`, `A-04`) | `[15.35, 0, 20.6]` · `[10.45, 0, 15.2]` · `[15.85, 2.45, 13.7]` | `0` / `90` / `270` | Limpiar `Chair_Reception` a `X=10.50` |
| `03B_Lounge` | `PSofaCorporativo.obj` (×2) + `PPlantaMacetaReal.obj` | `[12.8, 0, 3.35]`, `[10.75, 0, 5.2]` · `[15.35, 0, 3.2]` | `0` / `90` / `0` | Si se limpian sofás/planta del FBX |
| `04C_Stairwell` | `PLuzEmergenciaExit.obj` + `PSenalWayfinding` (`LVL 00 / ↓ -1`) | `[19.8, 2.55, 17.25]` · `[19.1, 1.65, 15.8]` | `180` / `90` | Señalizar descenso a Sector B |
| `04F_Storage` | `PCarroLimpieza.obj` + `PEstanteriaCajas_B.obj` (reemplazar `Shelf_Store_2`) | `[17.6, 0, 6.2]` · `[21.35, 0, 4.6]` | `45` / `270` | Mover `Shelf_Store_3` a `Z=2.35` |
| `05A_Bullpen` | `PClutterEscritorio.obj` (×6 en puestos alternos) + `PSenalWayfinding` (`A-05..08` en `05B`/`05C`) | Sobre escritorios `WS_1..6` en `Y=0.75` | según mesa | Variar pantallas (`TEX-07`) y romper clonación |
| `06A_Exec1` | `PLibreroCredenza.obj` + `PClutterEscritorio.obj` + `PPlantaMacetaReal.obj` | `[22.5, 0, 21.8]` · `[24.15, 0.75, 21.65]` · `[26.4, 0, 23.0]` | `90` / `0` / `0` | Despacho ejecutivo creíble |
| `06B_Mercer` | **`PMarcoFotoPersonal.obj`** (ojos tachados) + `PLibreroCredenza.obj` + `PPizarraBlancaARCH.obj` + `PClutterEscritorio.obj` | `[29.95, 0.755, 21.40]` · `[27.5, 0, 21.8]` · `[31.85, 1.55, 21.5]` · `[29.15, 0.75, 21.85]` | `15` / `90` / `270` / `0` | **Hero Flashback #1** + pantalla `Screen_Mercer`; bajar escala `Key_Security` a `1.0` |
| `06C_IT_Server` | **`PMuroMonitoresCCTV.obj`** + `PLuzEmergenciaExit` (baliza roja) + `PTableroElectrico.obj` | `[35.2, 1.65, 23.45]` · `[33.9, 2.55, 19.55]` · `[32.3, 1.35, 21.5]` | `180` / `0` / `90` | **Hero Clímax Cap. 1** + `Rack_IT_1/2` en `X=34.55` |
| `07_Conference` | `PPizarraBlancaARCH.obj` + `PLibreroCredenza.obj` (baja) + `PPlantaMacetaReal.obj` | `[38.95, 1.55, 13.7]` · `[34.45, 0, 13.4]` · `[34.55, 0, 10.55]` | `270` / `90` / `0` | Rompe muros vacíos |
| `08_BreakRoom` | `PMaquinaExpendedora.obj` + `PExtintorGabinete.obj` + `PContenedorBiohazard` (papelera) | `[34.2, 0, 3.2]` · `[33.8, 0, 9.6]` · `[36.2, 0, 9.5]` | `90` / `90` / `180` | Más sillas reales al limpiar taburetes FBX |
| `09_Records` | Alternar 5 de las 10 `PEstanteriaCajas` con `PEstanteriaCajas_B.obj` + `PSenalWayfinding` (`A-08`) | Mismas coords (excepto `Shelf_Rec_East` → `Z=5.95`) | igual | Elimina repetición idéntica |

#### Nivel -1 (`level-1_layout.json`)
| Cuarto | Prop (`asset`) | Posición `[X, Y, Z]` | `rotY` | Nota / Propósito |
|---|---|---|---:|---|
| `01_ElevCore` | `PSenalWayfinding` (`B-01`) + `PLuzEmergenciaExit.obj` + `PExtintorGabinete.obj` | `[19.1, 2.55, 20.95]` · `[22.1, 2.8, 19.3]` · `[23.3, 0, 18.0]` | `180` / `180` / `270` | Bienvenida clara a Sector B |
| `02A_Decon` | `PContenedorBiohazard.obj` + `PLuzEmergenciaExit.obj` | `[15.1, 0, 21.6]` · `[16.1, 2.55, 18.95]` | `0` / `0` | Complementa ducha y drenaje |
| `02B_UtilityShaft` | `PBombaIndustrial.obj` (×3) + `PTableroElectrico.obj` + `PCarroLimpieza.obj` | `[8.2, 0, 21.2]`, `[11.4, 0, 21.2]`, `[13.4, 0, 21.2]` · `[7.2, 1.35, 21.8]` · `[12.5, 0, 19.5]` | `180` / `90` / `20` | Llena el cuarto hoy 100 % vacío (26.5 m²) |
| `03B–E_BSL3` | `PMesaLaboratorio.obj` (×3 en NW/NE/SW) + `PIncubadoraAnalizador.obj` (×2) + `PSetCristaleriaReactivos.obj` (×3) + `PLavaboLabInox.obj` (reemplazar `PLavabo` ×2) + `PCarroInstrumentos.obj` + `PTabureteLab.obj` (×3) + `PLamparaQuirurgica.obj` (`03E`) | NW: `[1.6, 0, 15.2]` · NE: `[5.2, 0, 15.2]` · SW: `[1.5, 0, 12.6]` (**subir `Micro_BSL3_South` a `Y=0.85`**) · SE: `Bed` → `[4.25, 0, 12.6]`, Carro `[4.6, 0, 11.2]` | `0` / `180` / `90` | Transforma 4 cajas vacías en suites BSL-3 reales |
| `03F_ColdRoom` | `PTanqueNitrogenoLN2.obj` (×3) + `PEstanteCriogenico.obj` (×3) + `PSetCristaleriaReactivos.obj` (×3 sobre los mostradores vacíos `Y=0.86`) | Tanques `[1.2/2.0/2.8, 0, 2.6]` · Racks `[2.6/4.4, 0, 9.9]`, `[4.6, 0, 2.5]` · Muestras `[2.5, 0.86, 5.2]`, `[4.3, 0.86, 5.2]`, `[4.3, 0.86, 7.6]` | `0` / `180` / `0` | Llena los 57 m² y 3 mostradores vacíos |
| `04A_Synthesis` | `PSetCristaleriaReactivos.obj` (×8 sobre mostradores `Y=0.88`) + `PTabureteLab.obj` (×4) + `PContenedorBiohazard.obj` + `PLavaboLabInox.obj` (reemplazar `Sink_Synth_West` sin clip) | Mostradores `X=9.45` (`Z=11.5..15.0`), `Z=8.4` (`X=10.5..13.8`), isla `X=12.8..14.0` (`Z=11.0..13.2`); Taburetes fuera de puertas | varios | Viste los >18 m de encimera desiertos |
| `04C_Hazmat` | `PGabineteInflamables.obj` (×2) + `PContenedorBiohazard.obj` + `PExtintorGabinete.obj` + `PEstanteriaCajas_B.obj` | `[10.4, 0, 2.5]`, `[13.6, 0, 2.5]` · `[16.6, 0, 2.6]` · `[10.0, 0, 5.15]` | `0` / `0` / `180` | Identidad química/hazmat real |
| `05_CentralLab` | **`PExpedienteYGrabadora` (Entity 01)** + **`PMarcoFotoPersonal` (intacta)** + `PLamparaQuirurgica.obj` (×2) + `PMonitorSignosVitales.obj` (×2) + `PCarroInstrumentos.obj` + `PPizarraBlancaARCH.obj` + `PContenedorBiohazard.obj` | Mesa `[19.1/19.5, 0.855, 15.45]` · Lámparas `[18.9, 3.28, 12.85]`, `[22.1, 3.28, 11.8]` · Monitores `[18.8, 0, 11.2]`, `[22.2, 0, 13.5]` · Carro `[20.5, 0, 14.8]` · Pizarra `[23.45, 1.55, 11.0]` | varios | **Hero Room Cap. 2 + Flashback #2** + decals `TEX-01`/`TEX-02` limpios |
| `06A/B_Chem & Analysis` | `06A`: `PSetCristaleriaReactivos.obj` (×3 en `Y=0.88`) + `PTabureteLab` (×2). `06B`: `PIncubadoraAnalizador.obj` + `PPizarraBlancaARCH.obj` + `PClutterEscritorio.obj` | `06A`: `[24.6/25.8/28.6, 0.88, 21.7]` · `06B`: `[33.4, 0, 21.4]`, `[34.25, 1.55, 20.5]` | `180` / `270` | Diferencia Analysis de una oficina genérica |
| `07A/B/C_Centrifuge` | `07A`: mover `Desk_Cent_NW` a `[27.2, 0, 15.8]` + `PTabureteLab`. `07C`: `PCarroInstrumentos.obj` + `PSetCristaleriaReactivos.obj` (×2 en `Y=0.88`) + `PLavaboLabInox.obj` (sin clip) | Carro `[29.8, 0, 10.6]` · Muestras `[25.0/26.2, 0.88, 11.75]` | `0` / `180` | Despeja `Door_Centrifuge_N` y paso `07A→07C` |
| `08A–F_Security` | `08A`: `PMuroMonitoresCCTV` `[41.7, 1.65, 19.6]` + `PClutterEscritorio` (×2) + `PLuzEmergenciaExit`. `08B`: `PMuroMonitoresCCTV` `[37.8, 1.65, 16.5]`. `08C`: `PConsolaComms` `[38.2, 0, 12.6]`. `08D`: mover `Locker_Equip_1/2/3` a `X=37.2/38.2/39.2` + `PBanco` `[38.2, 0, 8.5]` + `PEstante` `[41.2, 0, 8.5]`. `08E/F`: `PTableroElectrico` `[35.8, 1.35, 2.3]` + **`PCompuertaSectorC`** `[41.7, 0, 4.0]` | Ver columna izquierda (todo `>= 1.2 m` de puertas) | orientado a cuarto | Da identidad única a cada sala de Seguridad y cierra el cuarto muerto `08F` como acceso sellado a Nivel -2 |
| `09A_HidingAlcove` | `PCarroInstrumentos.obj` (volcado `rotX=82`, `y=0.35`) + `PLuzEmergenciaExit` (baliza tenue `#B43D32`) | `[20.6, 0.35, 2.8]` · `[18.3, 2.45, 2.15]` | `35` / `0` | **Clímax Cap. 2 (Flashback #3)** + `HidingSpot` en `HidingCloset_Cap2` |
| `09B_EmergencyWash` | **`PDuctoArrancado.obj`** + **`PExpedienteYGrabadora.obj`** (`Entity 02` + `Mimic` sobre `PMesaOficina` baja `[28.5, 0, 4.8]`) + `PTableroElectrico.obj` + decal `TEX-03` (`ContamSlime`) | Ducto `[28.5, 2.65, 2.45]` · Clues `[28.5, 0.755, 4.8]` · Tablero `[25.5, 1.35, 5.2]` | `0` / `180` | **Setpiece Cap. 3 (The Crawler)** |
| `Corridors N/S/W/E` | `PSenalWayfinding` (`B-01..09`, ×12 en muros/intersecciones) + `PExtintorGabinete` (×4) + `PContenedorBiohazard` (×3) + 1 `PCarroInstrumentos` abandonado pegado a pared sur `[14.5, 0, 5.75]` (pasillo `2.0 m` conserva `1.45 m` libres) | Distribuido en cruces de pasillo | paralelo a muro | Rompe 144 m² de túneles vacíos respetando paso `>= 1.2 m` |

---

## 5. Conteo Consolidado de Entregables (Fases 3 y 4)

| Categoría | Total | Desglose |
|---|---:|---|
| **Puertas a corregir** | **29** | 7 en Nivel 0 (`2` P0, `1` P1, `4` P2) · 22 en Nivel -1 (`9` P0, `1` P1, `12` P2 incl. 9 flips de pasillo) |
| **Fixes de sistemas / escenas** | **10** | Unificación `E` vs `F`, Bootstrap L0 (`unlockAllDoors=false` + 9 pickups/lectores), Bootstrap L-1 + `HidingSpot`, 6 fixes URP (PostProcess, 21 ReflectionProbes, Roughness packer, Decals, Bosque+Lluvia, 14 luces nuevas + SpotLights), persistencia en `FloorTransitionManager` |
| **Paquetes de texturas PBR (`disenador-3d`)** | **17** | 12 P0 (decals, wayfinding L1, restrooms EN, 3 pantallas PC, SCADA B, puerta moderna, PBR de los 14 props `tex=0`, fotos Mercer) · 4 P1 (documentos, azulejo baño, techo acústico, frentes gabinete + retoques yeso/ducto) · 1 P2 (DevGrid A.R.C.H.) |
| **Nuevos modelos 3D (`disenador-3d`)** | **26** | 10 P0 (wayfinding, EXIT, foto Mercer, muro CCTV, expediente+grabadora, ducto arrancado, cristalería, monitor vital, lámpara quirúrgica, lavabo lab inox) · 16 P1 (planta, sofá, podio, extintor, biohazard, tablero, clutter escritorio, pizarra, credenza, expendedora, carro limpieza, taburete+carro lab, LN2+estante cryo, gabinete inflamables+bomba, incubadora+consola comms, compuerta Sector C) |
| **Remakes de modelos / FBX existentes (`disenador-3d`)** | **10** | `PPuertaMetal`, `PGenerador`, `PLavabo`, `PArmarioSeguridad`, 7 props lab `tex=0`, 5 props baño/cocina `tex=0`, `PEstanteriaCajas_B`, `PPuertaMadera`/`Cubiculo`, `Level0_Architecture.fbx`, `Level-1_Architecture.fbx` |
