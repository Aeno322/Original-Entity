# Informe Técnico de Integración Gráfica, Escenas y Gameplay — Fase 4 (`dev-grafico`)

> **Proyecto:** *Original Entity* (Unity 6 `6000.7.0f1` · URP `17.7.0` Deferred)  
> **Responsable:** `dev-grafico` (Desarrollador Gráfico Unity URP e Integrador)  
> **Escenas reconstruidas y guardadas:** `Nivel0_Administracion.unity`, `Nivel-1_Laboratorios.unity`, `Gameplay_Test.unity`, `BodycamTest.unity`  
> **Fuentes integradas:** `Docs/Informe_Auditoria_Swarm.md`, `Docs/Swarm_Manifest_3D.md` (57 activos 3D), `Docs/Swarm_Manifest_Texturas.md` (97 texturas PBR), `Docs/Swarm_Report_JugadorQA.md`, `Docs/direccion_de_arte_original_entity.md`, `paleta_colores_juego.md`.

---

## 1. Resumen Ejecutivo de Resultados Verificados

| Métrica | Nivel 0 (`Nivel0_Administracion`) | Nivel -1 (`Nivel-1_Laboratorios`) | `Gameplay_Test` | `BodycamTest` |
|---|---:|---:|---:|---:|
| **Puertas interactivas auditadas** | `18` | `28` | `3` (`2 Hinge + 1 Sliding`) | `0` |
| **Incidencias de puertas (choque / bloqueo / sin suelo)** | **`0 / 18`** | **`0 / 28`** | **`0 / 3`** | **`0`** |
| **Props totales en escena** | `194` (antes `134`) | `188` (antes `65`) | Gym A.R.C.H. + 4 props ref. | Pista A.R.C.H. + 3 props ref. |
| **VolumeProfile ACES+Bloom+Grain+Vignette** | **5/5 válidos (`0` nulos)** | **5/5 válidos (`0` nulos)** | **5/5 válidos (`0` nulos)** | **5/5 válidos (`0` nulos)** |
| **ReflectionProbes (Box Projection, Cubemaps EXR)** | **`10 / 10` bakeados** | **`11 / 11` bakeados** | **`2 / 2` bakeados** | **`1 / 1` bakeado** |
| **Materiales URP/Lit con `_MetallicGlossMap` (Roughness)** | `157 / 236` (`0` default Lit) | `212 / 274` (`0` default Lit) | `16 / 24` (`0` default Lit) | `14 / 20` (`0` default Lit) |
| **Luces (Downward SpotLights / Shadow Casters)** | `25` (`23 Spot`, `8` sombras) | `31` (`29 Spot`, `7` sombras) | `12` (`11` sombras) | `1` Dir (`Soft` sombras) |
| **Niebla (`RenderSettings.fog`)** | `False` (`0.000`, + polvo interior) | `True` (`0.015`, `#101416`, + vapor/niebla fría) | `False` | `False` |
| **Suite PlayMode (`Level0AccessSetup`, `GameplayFramework`, `Watcher`)** | **1 / 1 PASS** | Integrado con Bootstrap + `HidingSpot` | **11 / 11 PASS** | **6 / 6 Watcher PASS** |

- **Compilación C#:** **0 errores** en Unity `6000.7.0f1`.
- **Tests PlayMode ejecutados en batchmode (Metal):** **18 / 18 PASS** (`Level0AccessSetupPlayModeTests` 1/1, `GameplayFrameworkPlayModeTests` 11/11, `WatcherPlayModeTests` 6/6).
- **Auto-chequeo geométrico/gráfico (`OriginalEntityBatchRebuild.RunSelfCheck`):** **`TOTAL DOOR ISSUES ACROSS ALL SCENES: 0`**, **`0` referencias `{fileID: 0}`** en los 4 `VolumeProfile`, **`24 / 24` ReflectionProbes** con cubemaps `.exr` bakeados.
- **Capturas Phase 1 intactas:** `Docs/Swarm_Capturas/antes/` no fue modificada; quedó íntegra para la comparación antes/después de Fase 5 (`jugador-qa`).

---

## 2. Entregable 1 — Unificación de Interacción (`E`), Progresión, Escondite y Persistencia

1. **Unificación `E` vs `F`:**
   - `Assets/Scripts/Interaction/InteractableDoor.cs`: todos los prompts de `GetPromptText()` y `GetActions()` unificados a tecla **`E`** (eliminando el conflicto con linterna `F`). Se añadió parámetro opcional `maxOpenAngle = 92f` en `Configure(...)` para puertas con apertura específica (`Door_Stall_* = 105°`).
   - `Assets/Scripts/Interaction/PlayerInteractor.cs`: fallback legado actualizado de `fKey` a `eKey`, y desactivado en ambas escenas principales donde `InteractionScanner` posee la interacción.
2. **Progresión y Credenciales en Nivel 0 (`Assets/Scripts/Integration/Level0GameplayBootstrap.cs`):**
   - `unlockAllDoors = false` restaurado por defecto y serializado en escena (`Level0AccessSetupPlayModeTests` pasó de FAIL a **PASS**).
   - Credenciales y lectores reposicionados fuera de colliders y sin flotar:
     - `CardUtility` (`Keycard_Reception`) → `(11.88, 1.155, 9.95)` sobre mostrador de recepción.
     - `Key_Storage` (`Key_Security`) → `(11.88, 1.155, 9.25)` sobre mostrador de recepción (fuera de `Desk_Reception`/`Chair_Reception`).
     - `CardCentralStair` → `(22.55, 0.76, 12.95)` despejada de `Printer_Bullpen`.
     - `Reader_MainElevator` → `(21.15, 1.32, 17.56)`, `rotY = 0°` (cara norte del muro, fuera del collider de `Zone_04`).
     - `CardItRoom` → `(24.22, 0.76, 12.12)` sobre `Desk_WS_1_NE`.
     - Llaves de escritorios (`Key_Exec1`, `Key_Exec2_Mercer`, `Key_Conference`, `Key_BreakRoom`) apoyadas a `Y = 0.76` alejadas de sillas y manteniendo distancia `> 1.5 m` entre pares; llaves de pasillos bajadas de `Y = 0.12` a `Y = 0.02`; escala normalizada (`1.0` llaves, `1.08` tarjetas).
3. **Bootstrap Completo de Nivel -1 (`Assets/Scripts/Integration/LevelMinus1GameplayBootstrap.cs` — Nuevo):**
   - Instancia y enlaza `InteractionScanner` (`E`), `Inventory` (24 slots), `EquipmentController` (linterna inicial), `PlayerHiding`, `GameplayHUD` y desactiva `PlayerInteractor`.
   - Cablea `Keycard_CentralLab` (`CARD_SECTOR_B_SECURITY`, Nivel 2) con `Reader_SecurityCmd` (`Door_Security_Main`) y `Reader_SecAirlock` (`Door_SecAirlock_W`), más `Reader_DeconAirlock` (`Door_Decon_South` libre), resolviendo el softlock del ala de Seguridad.
   - Cablea `HidingSpot` en `HidingCloset_Cap2` (`PArmarioSeguridad.obj` remodelado hueco con rejillas a altura de ojos) con colliders huecos en paredes laterales/trasera/techo y puntos `HidePoint`, `CameraAnchor` (`Y=1.56`) y `ExitPoint` (`Z=+0.95` en piso).
   - Añade método público `HidingSpot.Configure(...)` en `Assets/Scripts/Gameplay/Hiding/HidingSpot.cs`.
   - Cablea `ComputerTerminal` con archivos narrativos de Sector B (`ENTITY_01_WATCHER.txt`, `ENTITY_02_CRAWLER.txt`, `SECTOR_C_LOCKDOWN.txt`, `TELEMETRIA_CRIOGENICA.txt`) en todas las `PC_*` de Nivel -1.
4. **Persistencia de Inventario entre Pisos (`Assets/Scripts/Interaction/FloorTransitionManager.cs`):**
   - Captura automáticamente el inventario del jugador antes de `LoadSceneAsync` y restaura todos los ítems/credenciales en la escena destino tras la carga.
5. **Cue de Luz del Architect (`Assets/Scripts/Environment/ArchitectLightFlickerTrigger.cs` — Nuevo):**
   - Conectado a `Trigger_03_ArchitectLightGuide` en Nivel 0 para activar el parpadeo guiado sobre `L_Corridor_North`.

---

## 3. Entregable 2 — Corrección de las 30 Puertas y Parches Arquitectónicos FBX en C#

Sin alterar ningún binario `.fbx`, se implementó en `Assets/Editor/OriginalEntityGfxPipeline.cs` un **recortador exacto de triángulos por 6 planos AABB (`SubtractBoxFromPolygon`)** que guarda mallas parcheadas en `Assets/Generated/.../Meshes/*_Patched.asset` con UVs y normales interpoladas, eliminando el 100 % de los bloqueos arquitectónicos:

- **Nivel 0 (`level0_layout.json` + `Level0AdminMapBuilder.cs`):**
  - `Door_Airlock_Entry`: pivote ajustado a `[-0.10, 0, 11.86]`, `swingDir = -1`, `openAngle = 92°` abriendo hacia un nuevo **Vestíbulo Exterior techado** (`X ∈ [-3.4, 0.0], Z ∈ [10.0, 15.6]`) con suelo asfaltado mojado (`T_ESueloMojado`), muros perimetrales, lluvia y luz de marquesina (0 caída al vacío, 0 choque con `Zone_01`, mantiene `AccessMode.Free` para `Level0AccessSetupPlayModeTests`).
  - `Door_CentralStair`: `swingDir = +1` (abre `+Z` libre `92°`) + recorte exacto del murete/parapeto divisor de escalera en `Zone_04_CoreRestroomsStorage` (`Z ∈ [15.80, 17.28]` y túnel del vano `X ∈ [19.90, 20.82], Y ∈ [0.008, 2.20]`).
  - `Door_IT_ServerRoom`: `Rack_IT_1/2` desplazados a `X = 34.55` (`Rack_IT_3/4` a `X = 36.15`) -> apertura limpia `92°`.
  - `Door_Stall_Men`, `Door_Stall_Women_1/2`: `maxOpenAngle = 105°`, recorte de dintel bajo en `Zone_04` (`Y ∈ [1.75, 2.08]`), `Toilet_*` retraídos a `Z = 23.26` con collider compacto en mitad posterior del tanque -> paso cómodo y 0 atascos.
- **Nivel -1 (`level-1_layout.json` + `LevelMinus1LabMapBuilder.cs`):**
  - `Door_BSL3_Mid`: recorte exacto del muro perpendicular en `Zone_03_BSL3AndColdRoom` (`X ∈ [2.90, 3.82], Y ∈ [0.008, 2.22], Z ∈ [12.90, 15.62]`) -> barrido `92°` y paso de pie 100 % libres.
  - `Door_Synthesis_W`: recorte exacto del mesón perimetral oeste de `Zone_04_SynthesisAndHazmat` (`X ∈ [8.88, 10.10], Z ∈ [8.25, 10.20]`) + nicho para `Hood_Synthesis_Main` -> barrido `92°` y paso 100 % libres.
  - `Zone_06` y `Zone_07`: recortes exactos de mostradores para nicho de `Hood_ChemSynth`, paso `07A → 07C` y hueco de `Sink_Cent_W`.
  - `Door_CentralLab_SW/SE`: pivotes reubicados a los marcos exteriores (`SW [19.58, 0, 7.40] rotY=180 swingDir=-1`; `SE [21.62, 0, 7.40] rotY=0 swingDir=1`), abriendo hacia dentro del laboratorio (`+Z`).
  - `Door_Centrifuge_N`: `Desk_Cent_NW` y `Micro_Cent_NW` movidos a `X = 27.2`, `swingDir = -1`.
  - `Door_Locker`: `Locker_Equip_1/2/3` desplazados a `X = 37.2, 38.2, 39.2`.
  - `Door_Security_Main` y `Door_SecAirlock_W`: `locked: false` en escena base (bloqueadas en runtime por `LevelMinus1GameplayBootstrap` con lectores reales) y `swingDir = +1` hacia dentro.
  - `Door_BSL3_South`: `Bed_BSL3_South` desplazada a `X = 4.25`.
  - **9 puertas de pasillo invertidas hacia interior:** `Door_Synthesis_N (-1)`, `Door_Synthesis_S (+1)`, `Door_Hazmat_Wash (-1)`, `Door_Hazmat_Main (-1)`, `Door_CentralLab_N (-1)`, `Door_Centrifuge_S (+1)`, `Door_Centrifuge_E (-1)`, `Door_Comms (+1)`, `Door_WashCorridor (-1)`.

---

## 4. Entregable 3 — Poblado Completo de Nivel 0 y Nivel -1 (Sección C.3)

- **Nivel 0 (`134 → 194` props):**
  - Remakes integrados: `PGenerador` a escala nativa `1.0`, `PPuertaMetal`/`PPuertaMadera`/`PPuertaCubiculo`, `PLavabo`, `PInodoro`, `PUrinario`, `PDispensadorAgua`, `PMicroondas`, `PCafetera`, variantes `PEstanteriaCajas_B/C` alternadas en Storage, Utility y Records.
  - Props narrativos y ambientales: `PMarcoFotoPersonal` (ojos tachados, `06B_Mercer`), `PMuroMonitoresCCTV` + `PBalizaEmergenciaRoja` (`06C_IT_Server`), `PPodioSeguridad` (`01_Checkpoint`), `PSofaCorporativo` ×2 + `PPlantaMacetaReal` (`03A/B`, `06A/B`, `07`), `PLibreroCredenza` ×3, `PPizarraBlancaARCH` ×2, `PMaquinaExpendedora` + `PSillaComedor` ×4 (`08_BreakRoom`), `PCarroLimpieza` (`04F`), `PTableroElectrico` ×2, `PExtintorGabinete` ×4, `PPapeleraOficina` ×6, `PClutterEscritorio` ×10, `PLuzEmergenciaExit` ×4 y `PSenalWayfinding` (`A-01..A-08`) con UVs exactas por celda.
  - Correcciones de solapes: `Chair_Reception` a `X=10.48`, `Shelf_Store_3` a `Z=2.35`, `Shelf_Rec_East` a `Z=5.95`, `CoffeeSet_Store`/`CoffeeSet_Mercer` separados, silla volcada `Chair_WS_3_NE` bajada de `+0.32f` a `+0.25f`.
  - Pantallas PC diferenciadas (`TEX-07`): `PC_Mercer` → `Screen_Mercer`, `PC_IT_*` → `Screen_CCTV`.
- **Nivel -1 (`65 → 188` props):**
  - Todos los cuartos vacíos poblados respetando holgura `>= 1.15 m` en puertas: `02B_UtilityShaft` (`PBombaIndustrial` ×3, `PTableroElectrico`, `PCarroLimpieza`, `PDuctoArrancado`), `03B–E_BSL3` (`PMesaLaboratorio` ×3 con `Micro_BSL3_South` elevado a `Y=0.85`, `PIncubadoraAnalizador` ×2, `PSetCristaleriaReactivos` ×3, `PLavaboLabInox` ×2, `PMonitorSignosVitales`, `PLamparaQuirurgica`, `PCarroInstrumentos`, `PTabureteLab` ×3), `03F_ColdRoom` (`PTanqueNitrogenoLN2` ×3, `PEstanteCriogenico` ×3, `PSetCristaleriaReactivos` ×3), `04A_Synthesis` (`PSetCristaleriaReactivos` ×8, `PTabureteLab` ×4, `PLavaboLabInox`), `04C_Hazmat` (`PGabineteInflamables` ×2, `PEstanteriaCajas_C`), `05_CentralLab` (`PExpedienteYGrabadora` Entity 01, `PMarcoFotoPersonal_Intacta`, `PLamparaQuirurgica` ×2, `PMonitorSignosVitales` ×2, `PCarroInstrumentos`, `PPizarraBlancaARCH`), `06A/B` (`PSetCristaleriaReactivos` ×3, `PIncubadoraAnalizador`, `PPizarraBlancaARCH`), `07A/C` (`PCarroInstrumentos`, `PSetCristaleriaReactivos` ×2, `PLavaboLabInox`), `08A–F_Security` (`PMuroMonitoresCCTV` ×2, `PConsolaComms`, `PBancoVestuario`, `PEstanteTactico`, **`PCompuertaSectorC`** en `08F`), `09A_HidingAlcove` (`PCarroInstrumentos` volcado + `PBalizaEmergenciaRoja` + `HidingCloset_Cap2` hueco), `09B_EmergencyWash` (**`PDuctoArrancado`**, `PMesaOficina` + **`PExpedienteYGrabadora`** Entity 02/Mimic, `PTableroElectrico`), remate superior de escalera (`UpperStair_SealedDoor` + señal `B-01`), y pasillos N/S/W/E (`PSenalWayfinding` `B-01..B-09` ×12, `PExtintorGabinete` ×4, `PContenedorBiohazard` ×3, carro abandonado).
  - Pantallas PC de Sector B actualizadas (`Screen_SectorB` en labs y `Screen_CCTV` en `PC_CCTV`/`PC_SecCmd_2`); segundo monitor SCADA en `08A` dividido a `Mat_L1_SCADA_B`.

---

## 5. Entregable 4 — Pipeline Gráfico URP, Materiales PBR, Post-Procesado e Iluminación

Implementado de forma centralizada en **`Assets/Editor/OriginalEntityGfxPipeline.cs`** e integrado en los 4 builders:

1. **Importación de Texturas (`ConfigureProjectTextures`):** `NormalMap` automático para `*_Normal.png`, linear (`sRGB=false`) para `*_Roughness.png`, y `alphaIsTransparency=true` para `T_B_Watcher_Wall.png`, `T_B_BloodDry.png`, `T_B_Contam_Slime.png` y `T_PlantaHoja_Albedo.png`.
2. **Empaquetador Automático de Roughness → `_MetallicGlossMap` (`GetOrCreateMaskMap`):** empaqueta `Metallic` en RGB y `Smoothness = 1 - Roughness` en Alpha dentro de `Assets/Generated/.../Textures/Mask_*.png`, activando `_METALLICSPECGLOSSMAP` con `_Smoothness = 1.0`, `_SmoothnessTextureChannel = 0` en todos los materiales arquitectónicos y `.mtl` de props.
3. **Máscaras Emisivas (`*_Emissive.png`), Decals RGBA y Cutout Alfa:**
   - Auto-detección de las 6 máscaras `*_Emissive.png` para evitar bloom indeseado en marcos oscuros.
   - `Mat_L1_WatcherWall`, `Mat_L1_SangreSeca` y `Mat_L1_ContamSlime` configurados como URP Transparent limpio (`alpha = 1.0`, `_ZWrite = 0`, normal y roughness conectados) + 4 quads de `Mat_L1_ContamSlime` en `09B`, `04C` y `03F`.
   - `Mat_Planta_HojasCutout` configurado como Opaque + AlphaClip (`_Cutoff = 0.45`, `_Cull = 0` doble cara).
4. **Remapeos de Materiales por Cuarto:**
   - Nivel 0: `Mat_L0_TechoModular` → `T_0TechoAcustico`, `Mat_L0_TechoManchado` con normal y roughness; partición de muros de baños `04A/B` a `T_0AzulejoBano` y muros de `06C_IT_ServerRoom` a `Mat_L0_SeguridadOscura` (`#252D31`).
   - Nivel -1: `Mat_L1_GabineteLab` → `T_1GabineteLab` (cajones/puertas/tiradores), partición de `04B_Hazmat_Washroom` a `T_0AzulejoBano`, y `Mat_L1_SCADA_B` en el monitor este de `08A`.
5. **Reparación de `VolumeProfile` (`CreateOrUpdateVolumeProfile`):** añade cada `VolumeComponent` con `AssetDatabase.AddObjectToAsset(comp, profile)` eliminando sub-assets huérfanos. Los 4 perfiles (`Level0`, `LevelMinus1`, `GameplayTest`, `BodycamTest`) tienen `5/5` overrides válidos (ACES, ColorAdjustments, Bloom, FilmGrain, Vignette).
6. **ReflectionProbes Bakeados (`24 / 24`):** 10 en Nivel 0, 11 en Nivel -1, 2 en `Gameplay_Test` y 1 en `BodycamTest` con `Box Projection` activo y cubemaps `.exr` bakeados en `Assets/Generated/.../Probes/`.
7. **Exteriores, Lluvia y Partículas (`RainWindowEffects` + `AmbientAtmosphericParticles`):**
   - 7 telones curvos `Exteriores/PPlanoVentanaExterior.obj` (`Mat_L0_BosqueLluvia`) + `RainWindowEffects` detrás de todas las ventanas exteriores de Nivel 0 + 3 emisores de polvo interior (con `RenderSettings.fog = false`).
   - Nivel -1 con `fogDensity = 0.015f` (`#101416`) + niebla fría rasante en `ColdRoom` y vapor de tuberías en `UtilityShaft` y `EmergencyWashCorridor`.
8. **Rebalance de Iluminación:** todas las luminarias de techo convertidas a `SpotLight` (`132°/72°`, `rotX = 90°`) a `Y = 3.05 m` (L0) / `3.15 m` (L-1) para eliminar hotspots quemados en techo y reducir fugas entre muros, más **3 luces nuevas en Nivel 0** y **11 luces nuevas en Nivel -1** (presupuesto mantenido en `8` shadow casters L0 y `7` L-1).

---

## 6. Entregable 5 — Actualización de `Gameplay_Test.unity` y `BodycamTest.unity`

- **`Assets/Editor/GameplayFrameworkSetup.cs` (`Gameplay_Test.unity`):**
  - `LAB_CrouchGap` elevado a `Y = 1.65` (`bottomY = 1.475 m`: bloquea de pie, pasa agachado holgadamente).
  - `LAB_Ramp` desplazada a `X = 7.3` (solape `>= 1.3 m` con `LAB_Platform`) con superficie `Metal`.
  - `LAB_Checkpoint` desplazado a `X = -3.5` (despeja vista inicial del spawn).
  - Muros de Archivo elevados a `h = 4.2 m` (sellan contra techo).
  - `LAB_Door_Archive` pivote en `Z = 6.16` + `invertDirection = true` (abre `+Z` hacia archivo sin clipear muro).
  - `LAB_HidingCabinet/ExitPoint` bajado a `localPosition.y = -0.95` (salida a ras de suelo).
  - Aplicadas texturas PBR `T_DevGrid_ARCH_{Base,Interact,Hazard,Power}` a 100 % de primitivas (`0` default Lit), iluminación en paleta A.R.C.H., Volume ACES, 2 ReflectionProbes bakeados y 4 props reales de referencia.
- **`Assets/Editor/BodycamPlayerSetup.cs` (`BodycamTest.unity`):**
  - `TEST_Step1/2/3` desplazados a `X = 9.0` (eliminando intersección con `TEST_Ramp`), `TEST_Obstacle` en `X = 1.5`.
  - Añadido `TEST_FrontWall` en `(0, 1.5, -9)` `(24, 3, 0.4)` cerrando la caída al vacío sur.
  - `TEST_DirectionalLight` con `LightShadows.Soft` (`#D8DCD6`), materiales `T_DevGrid_ARCH_*` diferenciando `Concrete` vs `Metal`, Volume ACES, ReflectionProbe bakeado y 3 props reales de escala.

---

## 7. Archivos Creados y Modificados

### Nuevos archivos
- `Assets/Editor/OriginalEntityGfxPipeline.cs`
- `Assets/Editor/OriginalEntityBatchRebuild.cs`
- `Assets/Scripts/Integration/LevelMinus1GameplayBootstrap.cs`
- `Assets/Scripts/Environment/ArchitectLightFlickerTrigger.cs`
- `Assets/Scripts/Environment/AmbientAtmosphericParticles.cs`
- `Docs/Swarm_Report_DevGrafico.md`

### Archivos modificados
- `Assets/Scripts/Interaction/InteractableDoor.cs`
- `Assets/Scripts/Interaction/PlayerInteractor.cs`
- `Assets/Scripts/Interaction/FloorTransitionManager.cs`
- `Assets/Scripts/Gameplay/Hiding/HidingSpot.cs`
- `Assets/Scripts/Integration/Level0GameplayBootstrap.cs`
- `Assets/Editor/Level0AdminMapBuilder.cs`
- `Assets/Editor/LevelMinus1LabMapBuilder.cs`
- `Assets/Editor/GameplayFrameworkSetup.cs`
- `Assets/Editor/BodycamPlayerSetup.cs`
- `Assets/RESOURCES/3D models/Maps/Nivel0/level0_layout.json`
- `Assets/RESOURCES/3D models/Maps/Nivel-1/level-1_layout.json`

### Escenas y artefactos generados/reconstruidos en Unity 6000.7.0f1
- `Assets/Scenes/Nivel0_Administracion.unity`
- `Assets/Scenes/Nivel-1_Laboratorios.unity`
- `Assets/Scenes/Gameplay_Test.unity`
- `Assets/Scenes/BodycamTest.unity`
- `Assets/Generated/Level0_Admin/` (Materiales, MaskMaps Roughness, Prefabs, Meshes parcheados, 10 Probes EXR, `Level0_PostProcessProfile.asset`)
- `Assets/Generated/Level-1_Lab/` (Materiales, MaskMaps Roughness, Prefabs, Meshes parcheados, 11 Probes EXR, `LevelMinus1_PostProcessProfile.asset`)
- `Assets/Generated/TestScenes/` (Materiales DevGrid, MaskMaps, 3 Probes EXR, `GameplayTest_PostProcessProfile.asset`, `BodycamTest_PostProcessProfile.asset`)

---

## 8. Correcciones de Regresión QA (Ronda 2 — Respuesta a `#19`)

Tras la re-validación independiente de `@jugador-qa` (`#19`), se aplicaron y reconstruyeron en Unity `6000.7.0f1` todos los ajustes P0/P1/P2:

1. **[P0] `Gameplay_Test` — `LAB_HidingCabinet/ExitPoint`:** corregido `localPosition.y` de `-0.95f` a `-0.475f` (compensando `scale.y = 2.0`), verificando `worldPos = (8.000, 0.050, -6.990)` a ras de suelo.
2. **[P0/P1] Balance de Exposición, Ambient Trilight y Luces en Zonas Críticas (4 escenas):**
   - `ColorAdjustments.postExposure` calibrado (`+1.15` L0, `+1.10` L-1, `+1.25` Gameplay_Test, `+0.55` BodycamTest), contraste suavizado (`8/10/6/6`) y ambient Trilight elevado para eliminar negros aplastados sin perder el tono horror industrial.
   - `SpotLight` ampliado (`152°/86°`, `intensity × 3.8`) + luces de relleno en `Exterior_Entry_Vestibule` (L0), `Stairs_Mid` / `CentralLab_South` / `HidingAlcove_Fill` / `SecAirlock` (`08E/08F`, L-1) y `Gameplay_Test` (`LAB_EntryLight`, `LAB_ArchiveLamp`, `LAB_East/WestHallLight`).
   - Los 24 ReflectionProbes fueron re-bakeados con la nueva iluminación.
   - **Luminancia media verificada por cámara (URP ACES):** `L0_Reception=0.269`, `L0_Bullpen=0.092`, `L0_AirlockVestibule=0.196` · `L1_StairsToL0=0.213`, `L1_CentralLab_DoubleDoor=0.117`, `L1_SecAirlock_SectorC=0.105`, `L1_HidingCloset=0.122` · `GP_MainHall=0.164`, `GP_ArchiveRoom=0.153` · `BC_Start=0.233`.
3. **[P1] Pasillos de Nivel -1:** `Extinguisher_ElevCore` movido a `[23.3, 0, 18.62]` (`rotY=180`) y `BioBin_CorrE` a `[32.72, 0, 5.65]` (`rotY=0`), pegados a sus muros.
4. **[P2]:** `Door_BSL3_Mid` recorte ajustado a `max Z = 15.57` (conserva 7 cm de jamba sólida para `Door_BSL3_Inner` en `Z=15.64` manteniendo `0` incidencias de puertas), `LAB_Door_Archive` pivote en `Z = 6.23`, y `TippedCart_09A` bajado a `Y = 0.24`.

