# Manifiesto Maestro de Texturas PBR — Fase 3A (`artista-texturas`)

> **Proyecto:** *Original Entity* (Unity 6000.7.0f1 · URP 17.7.0 Deferred)  
> **Dirección de Arte:** Realismo Industrial Cinematográfico A.R.C.H. (`Docs/direccion_de_arte_original_entity.md` + `paleta_colores_juego.md` + `Docs/Informe_Auditoria_Swarm.md` §B.1)  
> **Tipografías oficiales usadas:** `Rajdhani` (señalética/títulos), `IBM Plex Mono` (SCADA/terminales/códigos), `Inter` (documentos/informes), `Reenie Beanie` (notas manuscritas y muros del Watcher).  
> **Convenciones técnicas verificadas:**
> - **Normal Maps (`*_Normal.png`):** Tangent-space OpenGL (`+X` derecha, **`+Y` arriba**, `+Z` afuera `#8080FF`, verificado 1:1 contra `T_1PanelLabBlanco_Normal.png` y detectado automáticamente por `ConfigureNormalMaps()`).
> - **Roughness Maps (`*_Roughness.png`):** Escala de grises calibrada lista para el empaquetador automático de `dev-grafico` (`_MetallicGlossMap` con `Alpha = 1 - Roughness`): Nivel 0 mate (`0.55–0.85`), porcelana (`0.20–0.45`), acero pintado/lab (`0.38–0.58`), slime húmedo (`0.09–0.16`), sangre seca (`0.67–0.89`).
> - **Decals y Foliaje RGBA (`alphaIsTransparency = true`):** Canal alfa 100 % limpio (`alpha = 0` en bordes y fondo) con dilatación/sangrado cromático oscuro en píxeles transparentes para eliminar cualquier halo rectangular gris bajo filtrado bilineal/mipmaps.
> - **Cruce con `@disenador-3d`:** **844/844** referencias `map_Kd`/`map_Bump`/`map_Pr` en todos los `.mtl` del catálogo verificadas existentes en disco (**0 faltantes**).

---

## Resumen Cuantitativo

| Categoría | Cantidad | Desglose |
|---|---:|---|
| **Total archivos `.png` generados / actualizados** | **97** | **83 nuevos** · **14 reemplazados/mejorados** |
| **Paquetes de la Sección B.1 completados** | **17 / 17** | 12 P0 (`TEX-01..12`) · 4 P1 (`TEX-13..16`) · 1 P2 (`TEX-17`) |
| **Texturas dedicadas para nuevos props 3D** | **16 packs** | Señal EXIT, pizarra, hojas alfa, expendedora, compuerta Sector C, signos vitales, gabinete inflamables, tablero eléctrico, consola comms, biohazard bin, incubadora, microondas, extintor, grabadora, librero, panel generador |
| **Distribución por tipo de mapa** | **97** | **40** Albedo · **4** DecalRGBA/Cutout · **17** Normal · **30** Roughness · **6** Emissive Mask |

---

## Tabla Completa de Archivos `.png` (97 archivos)

> Todas las rutas son relativas a `Assets/`.

### 1. Decals RGBA, Hazards, Wayfinding y Pantallas — Nivel -1 (`Maps/Nivel-1/Texturas/`)

| ID | Ruta relativa desde `Assets/` | Res. | Tipo | Estado | Material / Prop / Nivel destino |
|---|---|---:|---|---|---|
| TEX-01 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Watcher_Wall.png` | 1024×1024 | DecalRGBA | Reemplazado | `Mat_L1_WatcherWall` — Nivel -1 (`05_CentralTestingLab`, `09A_HidingAlcove`); 4 zarpazos profundos + *Reenie Beanie* (`I CAN SEE YOU / DO NOT RUN`), `border_a=0`, `83.5%` transparente |
| TEX-01 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Watcher_Wall_Normal.png` | 1024×1024 | Normal | Nuevo | `Mat_L1_WatcherWall` — Relieve excavado de garras y hormigón astillado |
| TEX-01 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Watcher_Wall_Roughness.png` | 1024×1024 | Roughness | Nuevo | `Mat_L1_WatcherWall` — Calibrado mate (`0.79–0.96`, media `0.83`) |
| TEX-02 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_BloodDry.png` | 1024×1024 | DecalRGBA | Reemplazado | `Mat_L1_SangreSeca` — Nivel -1 (`05_CentralTestingLab`, `09B_EmergencyWash`); charco coagulado `#591F20`/`#2B1112`, arrastre diagonal orgánico y salpicaduras, `border_a=0`, `86.6%` transparente |
| TEX-02 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_BloodDry_Normal.png` | 1024×1024 | Normal | Nuevo | `Mat_L1_SangreSeca` — Menisco y costra seca sutil |
| TEX-02 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_BloodDry_Roughness.png` | 1024×1024 | Roughness | Nuevo | `Mat_L1_SangreSeca` — Sangre coagulada seca mate (`0.67–0.89`, media `0.85`) |
| TEX-03 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Contam_Slime.png` | 1024×1024 | DecalRGBA | Nuevo | `Mat_L1_ContamSlime` — Nivel -1 (`09B_EmergencyWash`, `04C_Hazmat`, `03F_ColdRoom`); rastro viscoso Crawler `#626D48` + hollín `#292F32`, `border_a=0`, `76.1%` transparente |
| TEX-03 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Contam_Slime_Normal.png` | 1024×1024 | Normal | Nuevo | `Mat_L1_ContamSlime` — Relieve viscoso y goterones orgánicos |
| TEX-03 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Contam_Slime_Roughness.png` | 1024×1024 | Roughness | Nuevo | `Mat_L1_ContamSlime` — Brillo húmedo repulsivo (`0.09–0.16` en mucosa, `0.78` en hollín) |
| TEX-04 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Hazard_Stripe.png` | 1024×1024 | Albedo | Reemplazado | `Mat_L1_FranjaHazard` — Nivel -1 (`02A_Decon`, `04C_Hazmat`, puertas); franjas `#B69A54`/`#101315` seamless sin confeti, con desconches reales de hormigón `#494F50` |
| TEX-04 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Hazard_Stripe_Normal.png` | 1024×1024 | Normal | Nuevo | `Mat_L1_FranjaHazard` — Relieve de bordes de pintura levantada y hormigón |
| TEX-04 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Hazard_Stripe_Roughness.png` | 1024×1024 | Roughness | Nuevo | `Mat_L1_FranjaHazard` — Pintura epoxi (`0.45–0.56`) vs desconches hormigón (`0.86–0.90`) |
| TEX-04 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Sign_Hazard.png` | 1024×256 | Albedo | Reemplazado | `Mat_L1_SignHazard` — Atlas 4×1 (UV 1:1 con FBX): `BIOHAZARD`, `BSL-3` (trébol ISO 7010 real), `DECONTAMINATION`, `RESTRICTED / LOCKED` |
| TEX-04 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Sign_Hazard_Normal.png` | 1024×256 | Normal | Nuevo | `Mat_L1_SignHazard` — Biseles de placa, remaches de esquina y grano cepillado |
| TEX-04 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Sign_Hazard_Roughness.png` | 1024×256 | Roughness | Nuevo | `Mat_L1_SignHazard` — Metal esmaltado semi-mate (`0.34–0.52`, media `0.44`) |
| TEX-05 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_Sign_Wayfinding_L1_Atlas.png` | 2048×1024 | Albedo | Nuevo | `PSenalWayfinding.obj` (Sector B) — Grid **3×3** con celdas exactas 2:1 (`B-01..B-09`), estilo hermano de `T_Sign_Wayfinding_Atlas.png` |
| TEX-05 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_Sign_Wayfinding_L1_Atlas_Roughness.png` | 2048×1024 | Roughness | Nuevo | `PSenalWayfinding.obj` (Sector B) — Aluminio anodizado satinado (`0.33–0.43`, media `0.38`) |
| TEX-08 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Monitor_SCADA_B.png` | 1024×576 | Albedo | Nuevo | `Mat_L1_SCADA_B` / `PMuroMonitoresCCTV` — Nivel -1 (`08A_SecurityCommand`, `08B_CCTV`); plano CAD real de Sector B + telemetría de esclusas |
| TEX-08 | `RESOURCES/3D models/Maps/Nivel-1/Texturas/T_B_Monitor_SCADA_B_Emissive.png` | 1024×576 | Emissive | Nuevo | Máscara emisiva limpia (fondo `#000000`, solo UI iluminada) para `T_B_Monitor_SCADA_B` |

### 2. Señalética, Retratos Narrativos, Documentos y Retoques — Nivel 0 (`Maps/Nivel0/Texturas/`)

| ID | Ruta relativa desde `Assets/` | Res. | Tipo | Estado | Material / Prop / Nivel destino |
|---|---|---:|---|---|---|
| TEX-06 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_Sign_Restrooms.png` | 1024×512 | Albedo | Reemplazado | `Mat_L0_SignRestrooms` — Nivel 0 (`04D_Corridor_North`); unificado al inglés **`MEN` / `WOMEN`** (Rajdhani Bold), conserva UV 2:1 exacta |
| TEX-12 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_FotoPersonal_Mercer.png` | 512×640 | Albedo | Nuevo | `PMarcoFotoPersonal.obj` — Nivel 0 (`06B_Mercer`, Flashback #1); retrato grupal documental desaturado con **ojos tachados violentamente** `#101315` |
| TEX-12 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_FotoPersonal_Mercer_Roughness.png` | 512×640 | Roughness | Nuevo | `PMarcoFotoPersonal.obj` — Vidrio de marco con leve polvo/huellas (`0.20–0.29`, media `0.23`) |
| TEX-12 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_FotoPersonal_Mercer_Intacta.png` | 512×640 | Albedo | Nuevo | `PMarcoFotoPersonal_Intacta.obj` — Nivel -1 (`05_CentralTestingLab`, Flashback #2); foto intacta con rótulo `DR. DANIEL MERCER` |
| TEX-12 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_FotoPersonal_Mercer_Intacta_Roughness.png` | 512×640 | Roughness | Nuevo | `PMarcoFotoPersonal_Intacta.obj` — Vidrio de marco (`0.20–0.29`, media `0.23`) |
| TEX-13 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_Documento_ARCH.png` | 1024×1024 | Albedo | Reemplazado | `Mat_L0_Papel`, `Mat_L1_Papel`, `PExpedienteYGrabadora` — Atlas **2×2** sin círculos bokeh: (TL) Internal Log, (TR) Entity 01 Watcher, (BL) Entity 02 Crawler, (BR) Mapa Evacuación |
| TEX-13 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_Documento_ARCH_Roughness.png` | 1024×1024 | Roughness | Nuevo | Papel mate de archivo (`0.83–0.91`, media `0.87`) |
| TEX-15 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_TechoManchado.png` | 1024×1024 | Albedo | Reemplazado | `Mat_L0_TechoManchado`, `Mat_L1_TechoLab` — Plafón acústico 2×2 perforado con aureolas orgánicas de humedad por loseta (sin manchas circulares borrosas) |
| TEX-15 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_TechoManchado_Normal.png` | 1024×1024 | Normal | Nuevo | `Mat_L0_TechoManchado`, `Mat_L1_TechoLab` — Relieve de rejilla T y micro-perforaciones acústicas |
| TEX-15 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_TechoManchado_Roughness.png` | 1024×1024 | Roughness | Nuevo | Loseta porosa (`0.82–0.91`) vs perfil metálico T (`0.36–0.44`) |
| TEX-16 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_DuctoGalv_Albedo.png` | 1024×1024 | Albedo | Reemplazado | `Mat_L0_DuctoGalv`, `Mat_L1_TuberiaGalv`, `PDuctoArrancado` — Chapa galvanizada industrial con brida, remaches y pliegue X-break |
| TEX-16 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_DuctoGalv_Normal.png` | 1024×1024 | Normal | Reemplazado | Relieve metálico limpio de baja amplitud (elimina aspecto de papel aluminio arrugado) |
| TEX-16 | `RESOURCES/3D models/Maps/Nivel0/Texturas/T_DuctoGalv_Roughness.png` | 1024×1024 | Roughness | Reemplazado | Acero galvanizado satinado (`0.45–0.64`, media `0.50`) |

### 3. Materiales Arquitectónicos y DevGrid (`Assets/Texturas/Materiales/`)

| ID | Ruta relativa desde `Assets/` | Res. | Tipo | Estado | Material / Prop / Nivel destino |
|---|---|---:|---|---|---|
| TEX-14 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0AzulejoBano_Albedo.png` | 1024×1024 | Albedo | Nuevo | Baños Nivel 0 (`04A`, `04B`) y Nivel -1 (`04B_Hazmat_Washroom`); azulejo institucional frío `#A3A7A5` con juntas `#555B5A` y sutil humedad |
| TEX-14 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0AzulejoBano_Normal.png` | 1024×1024 | Normal | Nuevo | Bisel cerámico y junta hundida seamless |
| TEX-14 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0AzulejoBano_Roughness.png` | 1024×1024 | Roughness | Nuevo | Esmalte cerámico (`0.29–0.38`) vs junta mate (`0.84–0.90`) |
| TEX-15 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0TechoAcustico_Albedo.png` | 1024×1024 | Albedo | Nuevo | `Mat_L0_TechoModular` (reemplaza `T_1PanelLabBlanco` en techos Nivel 0); loseta acústica `#8B8F8E` perforada con rejilla T `#535B5D` |
| TEX-15 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0TechoAcustico_Normal.png` | 1024×1024 | Normal | Nuevo | Relieve de perfil metálico T y micro-poros acústicos |
| TEX-15 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0TechoAcustico_Roughness.png` | 1024×1024 | Roughness | Nuevo | Mineral mate (`0.82–0.90`) vs perfil aluminio (`0.36–0.44`) |
| TEX-16 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0YesoDeteriorado_Albedo.png` | 1024×1024 | Albedo | Reemplazado | `Mat_L0_YesoDeteriorado` — Nivel 0 (`04A`, `06B`, `08`); yeso gris `#777D7D` con desgaste sutil y micro-grietas orgánicas (elimina 3 manchas gigantes repetitivas) |
| TEX-16 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0YesoDeteriorado_Normal.png` | 1024×1024 | Normal | Reemplazado | Grano de rodillo y fisuras finas seamless |
| TEX-16 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_0YesoDeteriorado_Roughness.png` | 1024×1024 | Roughness | Reemplazado | Yeso mate Nivel 0 (`0.75–0.92`, media `0.78`) |
| TEX-16 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_1GabineteLab_Albedo.png` | 1024×1024 | Albedo | Nuevo | `Mat_L1_GabineteLab` — Mostradores FBX Nivel -1 (`03F`, `04A`, `06A`, `07C`); 2 módulos con cajones, doble puerta `#B4BAB8`, tiradores inox y zócalo oscuro |
| TEX-16 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_1GabineteLab_Normal.png` | 1024×1024 | Normal | Nuevo | Juntas, biseles de puertas/cajones y tiradores en relieve |
| TEX-16 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_1GabineteLab_Roughness.png` | 1024×1024 | Roughness | Nuevo | Acero pintado lab (`0.42–0.54`), tiradores inox (`0.22–0.28`), zócalo (`0.68`) |
| TEX-17 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_DevGrid_ARCH_Base.png` | 1024×1024 | Albedo | Nuevo | `Gameplay_Test` y `BodycamTest` — Grilla métrica `1×1 m` base `#555B5D` |
| TEX-17 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_DevGrid_ARCH_Base_Roughness.png` | 1024×1024 | Roughness | Nuevo | Prototipado mate calibrado (`0.65–0.71`, media `0.68`) |
| TEX-17 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_DevGrid_ARCH_Interact.png` | 1024×1024 | Albedo | Nuevo | `Gameplay_Test` — Grilla métrica interactivos `#75A68C` |
| TEX-17 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_DevGrid_ARCH_Interact_Roughness.png` | 1024×1024 | Roughness | Nuevo | Prototipado mate (`0.65–0.71`, media `0.68`) |
| TEX-17 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_DevGrid_ARCH_Hazard.png` | 1024×1024 | Albedo | Nuevo | `Gameplay_Test` — Grilla métrica peligro/puertas `#B43D32` |
| TEX-17 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_DevGrid_ARCH_Hazard_Roughness.png` | 1024×1024 | Roughness | Nuevo | Prototipado mate (`0.65–0.71`, media `0.68`) |
| TEX-17 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_DevGrid_ARCH_Power.png` | 1024×1024 | Albedo | Nuevo | `Gameplay_Test` y `BodycamTest` — Grilla métrica energía/física `#C6A45B` |
| TEX-17 | `RESOURCES/3D models/Assets/Texturas/Materiales/T_DevGrid_ARCH_Power_Roughness.png` | 1024×1024 | Roughness | Nuevo | Prototipado mate (`0.65–0.71`, media `0.68`) |

### 4. Texturas PBR Base de Props, Pantallas PC y Caras Dedicadas (`Assets/Texturas/Props/`)

| ID | Ruta relativa desde `Assets/` | Res. | Tipo | Estado | Material / Prop / Nivel destino |
|---|---|---:|---|---|---|
| TEX-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_PComputadora_Screen_Mercer.png` | 1024×640 | Albedo | Nuevo | `PComputadora` (`06B_Mercer`, Nivel 0) — Terminal bloqueada `DR. D. MERCER — PROJECT ORIGIN [LOCKED]` |
| TEX-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_PComputadora_Screen_Mercer_Emissive.png` | 1024×640 | Emissive | Nuevo | Máscara emisiva limpia para `T_PComputadora_Screen_Mercer` |
| TEX-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_PComputadora_Screen_CCTV.png` | 1024×640 | Albedo | Nuevo | `PComputadora` / `PMuroMonitoresCCTV` (`06C_IT`, `08A`, `08B`) — Grid 4-CAM + silueta ultra-mate `#101315` del Watcher (`ANOMALY_01`) |
| TEX-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_PComputadora_Screen_CCTV_Emissive.png` | 1024×640 | Emissive | Nuevo | Máscara emisiva limpia para `T_PComputadora_Screen_CCTV` |
| TEX-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_PComputadora_Screen_SectorB.png` | 1024×640 | Albedo | Nuevo | Todas las `PComputadora` de Nivel -1 — `SECTOR B — BIO-LAB TELEMETRY` (corrige error de "SECTOR A") |
| TEX-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_PComputadora_Screen_SectorB_Emissive.png` | 1024×640 | Emissive | Nuevo | Máscara emisiva limpia para `T_PComputadora_Screen_SectorB` |
| TEX-09 | `RESOURCES/3D models/Assets/Texturas/Props/T_PuertaModernaARCH_Albedo.png` | 1024×1024 | Albedo | Nuevo | `Puertas/PPuertaMetal.obj` (Nivel 0 y Nivel -1) — Acero pintado industrial moderno `#394347` sin remaches medievales |
| TEX-09 | `RESOURCES/3D models/Assets/Texturas/Props/T_PuertaModernaARCH_Normal.png` | 1024×1024 | Normal | Nuevo | Grano cepillado vertical y micro-rayones de uso |
| TEX-09 | `RESOURCES/3D models/Assets/Texturas/Props/T_PuertaModernaARCH_Roughness.png` | 1024×1024 | Roughness | Nuevo | Acero satinado calibrado (`0.40–0.53`, media `0.47`) |
| TEX-10 | `RESOURCES/3D models/Assets/Texturas/Props/T_LabEquip_PBR_Albedo.png` | 1024×1024 | Albedo | Nuevo | Los **8 props científicos `tex=0`** + nuevos equipos lab — Base PBR neutra clara (`~#DCE0DE`) seamless lista para tinte `Kd` en `.mtl` |
| TEX-10 | `RESOURCES/3D models/Assets/Texturas/Props/T_LabEquip_PBR_Normal.png` | 1024×1024 | Normal | Nuevo | Micro-grano metálico cepillado y micro-desgaste clínico |
| TEX-10 | `RESOURCES/3D models/Assets/Texturas/Props/T_LabEquip_PBR_Roughness.png` | 1024×1024 | Roughness | Nuevo | Acero/esmalte clínico (`0.39–0.53`, media `0.46`) |
| TEX-11 | `RESOURCES/3D models/Assets/Texturas/Props/T_SanitariosCafeteria_PBR_Albedo.png` | 1024×1024 | Albedo | Nuevo | Los **6 props baño/cafetería `tex=0`** (`PLavabo`, `PInodoro`, `PUrinario`, `PDispensadorAgua`, `PMicroondas`, `PCafetera`) — Porcelana/esmalte neutro claro (`~#E2E6E4`) |
| TEX-11 | `RESOURCES/3D models/Assets/Texturas/Props/T_SanitariosCafeteria_PBR_Normal.png` | 1024×1024 | Normal | Nuevo | Ondulación sutil de esmalte cerámico y micro-desgaste mineral |
| TEX-11 | `RESOURCES/3D models/Assets/Texturas/Props/T_SanitariosCafeteria_PBR_Roughness.png` | 1024×1024 | Roughness | Nuevo | Porcelana fría satinada (`0.21–0.45`, media `0.25`) |
| PROP-01 | `RESOURCES/3D models/Assets/Texturas/Props/T_LuzEmergenciaExit_Face.png` | 512×256 | Albedo | Nuevo | `PLuzEmergenciaExit.obj` — Rótulo industrial `EXIT ->` en verde `#77A58B` (Nivel 0 y Nivel -1) |
| PROP-01 | `RESOURCES/3D models/Assets/Texturas/Props/T_LuzEmergenciaExit_Face_Emissive.png` | 512×256 | Emissive | Nuevo | Máscara emisiva limpia para `PLuzEmergenciaExit` |
| PROP-02 | `RESOURCES/3D models/Assets/Texturas/Props/T_PizarraBlancaARCH.png` | 1024×640 | Albedo | Nuevo | `PPizarraBlancaARCH.obj` (`06B`, `07`, `05`, `06B_L1`, `08A`) — Esquemas *Project Origin* + notas *Reenie Beanie* |
| PROP-02 | `RESOURCES/3D models/Assets/Texturas/Props/T_PizarraBlancaARCH_Roughness.png` | 1024×640 | Roughness | Nuevo | Superficie esmaltada de pizarra con manchas de borrador (`0.20–0.35`, media `0.27`) |
| PROP-03 | `RESOURCES/3D models/Assets/Texturas/Props/T_PlantaHoja_Albedo.png` | 512×512 | DecalRGBA | Nuevo | `PPlantaMacetaReal.obj` (Nivel 0) — Hojas Sansevieria `#3A4D41` con alfa-cutout real (`70.7%` trans, `border_a=0`, sangrado verde oscuro) |
| PROP-03 | `RESOURCES/3D models/Assets/Texturas/Props/T_PlantaHoja_Normal.png` | 512×512 | Normal | Nuevo | Nervadura longitudinal y curvatura cóncava de hojas |
| PROP-03 | `RESOURCES/3D models/Assets/Texturas/Props/T_PlantaHoja_Roughness.png` | 512×512 | Roughness | Nuevo | Foliaje ceroso natural (`0.44–0.58`, media `0.53`) |
| PROP-04 | `RESOURCES/3D models/Assets/Texturas/Props/T_MaquinaExpendedora_Front.png` | 1024×1024 | Albedo | Nuevo | `PMaquinaExpendedora.obj` (`08_BreakRoom`, Nivel 0) — Vitrina desaturada con estantes semi-vacíos y display `OUT OF SERVICE` |
| PROP-04 | `RESOURCES/3D models/Assets/Texturas/Props/T_MaquinaExpendedora_Front_Roughness.png` | 1024×1024 | Roughness | Nuevo | Cristal vitrina (`0.17–0.26`) vs chasis metálico (`0.48–0.60`) |
| PROP-05 | `RESOURCES/3D models/Assets/Texturas/Props/T_CompuertaSectorC_Albedo.png` | 1024×1024 | Albedo | Nuevo | `PCompuertaSectorC.obj` (`08F_SecAirlock_East`, Nivel -1) — Compuerta blindada `SUB-LEVEL -02 // SECTOR C — LOCKDOWN` |
| PROP-05 | `RESOURCES/3D models/Assets/Texturas/Props/T_CompuertaSectorC_Normal.png` | 1024×1024 | Normal | Nuevo | Costillas estructurales, pernos hexagonales y costura central |
| PROP-05 | `RESOURCES/3D models/Assets/Texturas/Props/T_CompuertaSectorC_Roughness.png` | 1024×1024 | Roughness | Nuevo | Acero blindado envejecido (`0.50–0.68`, media `0.55`) |
| PROP-06 | `RESOURCES/3D models/Assets/Texturas/Props/T_MonitorSignosVitales_Screen.png` | 512×384 | Albedo | Nuevo | `PMonitorSignosVitales.obj` (`05_CentralLab`, `03E_BSL3`) — Pantalla clínica ECG/EEG (`SUBJECT: ENTITY-01`, `HR 000`) |
| PROP-06 | `RESOURCES/3D models/Assets/Texturas/Props/T_MonitorSignosVitales_Screen_Emissive.png` | 512×384 | Emissive | Nuevo | Máscara emisiva limpia para `PMonitorSignosVitales` |
| PROP-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_GabineteInflamables_Albedo.png` | 1024×1024 | Albedo | Nuevo | `PGabineteInflamables.obj` (`04C_Hazmat`) — Doble puerta `#B69A54` `FLAMMABLE — KEEP FIRE AWAY` + rombo NFPA 704 |
| PROP-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_GabineteInflamables_Normal.png` | 1024×1024 | Normal | Nuevo | Separación de puertas, rejillas inferiores y cerradura empotrada |
| PROP-07 | `RESOURCES/3D models/Assets/Texturas/Props/T_GabineteInflamables_Roughness.png` | 1024×1024 | Roughness | Nuevo | Pintura industrial y suciedad inferior (`0.42–0.64`, media `0.48`) |
| PROP-08 | `RESOURCES/3D models/Assets/Texturas/Props/T_TableroElectrico_Albedo.png` | 512×768 | Albedo | Nuevo | `PTableroElectrico.obj` (`02`, `06C`, `02B`, `08E`, `09B`, `Gameplay_Test`) — Caja `#46545A` `HIGH VOLTAGE 480V` + tabla de circuitos |
| PROP-08 | `RESOURCES/3D models/Assets/Texturas/Props/T_TableroElectrico_Normal.png` | 512×768 | Normal | Nuevo | Marco empotrado, manija rotativa y rejillas de ventilación |
| PROP-08 | `RESOURCES/3D models/Assets/Texturas/Props/T_TableroElectrico_Roughness.png` | 512×768 | Roughness | Nuevo | Acero pintado (`0.46–0.55`) y pestillo cromado (`0.28`) |
| PROP-09 | `RESOURCES/3D models/Assets/Texturas/Props/T_ConsolaComms_Panel.png` | 1024×512 | Albedo | Nuevo | `PConsolaComms.obj` (`08C_Comms`, Nivel -1) — Panel radio/PA `#202729`, vúmetros, frecuencia `148.425 MHz` y patch-bay |
| PROP-09 | `RESOURCES/3D models/Assets/Texturas/Props/T_ConsolaComms_Panel_Roughness.png` | 1024×512 | Roughness | Nuevo | Chasis mate-satinado (`0.42–0.56`, media `0.49`) |
| PROP-10 | `RESOURCES/3D models/Assets/Texturas/Props/T_BiohazardBin_Front.png` | 512×512 | Albedo | Nuevo | `PContenedorBiohazard.obj` (Nivel -1) — Frente `#B69A54` con trébol ISO 7010 `BIOHAZARD WASTE` |
| PROP-10 | `RESOURCES/3D models/Assets/Texturas/Props/T_BiohazardBin_Front_Roughness.png` | 512×512 | Roughness | Nuevo | Polímero rígido industrial con desgaste inferior (`0.42–0.62`, media `0.48`) |
| PROP-11 | `RESOURCES/3D models/Assets/Texturas/Props/T_Incubadora_Display.png` | 512×256 | Albedo | Nuevo | `PIncubadoraAnalizador`, `PCentrifuga`, `PCriogenicoMuestras` — Display digital `37.0 C / CO2 5.0%` + botonera de membrana |
| PROP-12 | `RESOURCES/3D models/Assets/Texturas/Props/T_Microondas_Front.png` | 512×256 | Albedo | Nuevo | `PMicroondas.obj` (`08_BreakRoom`) — Ventana ahumada con malla RF + reloj LED `02:14` y teclado |
| PROP-13 | `RESOURCES/3D models/Assets/Texturas/Props/T_Extintor_Label.png` | 512×512 | Albedo | Nuevo | `PExtintorGabinete.obj` (Nivel 0 y Nivel -1) — Etiqueta `CO2 EXTINGUISHER // CLASS B-C` sobre rojo `#8F2929` |
| PROP-14 | `RESOURCES/3D models/Assets/Texturas/Props/T_Grabadora_Face.png` | 512×256 | Albedo | Nuevo | `PExpedienteYGrabadora.obj` (`09B_EmergencyWash`, Cap. 3) — Grabadora de casete `MIMIC_OBSERVATION_01` (*Reenie Beanie*) |
| PROP-15 | `RESOURCES/3D models/Assets/Texturas/Props/T_LibreroLomos_Atlas.png` | 1024×512 | Albedo | Nuevo | `PLibreroCredenza.obj` (`06A`, `06B`, `07`) — 2 filas de archivadores (`ARCH-101..219`) y manuales técnicos desaturados |
| PROP-16 | `RESOURCES/3D models/Assets/Texturas/Props/T_PGenerador_Panel.png` | 1024×384 | Albedo | Reemplazado | `PGenerador.obj` (`02_UtilityHVAC`, Nivel 0) — Panel diésel industrial con 3 manómetros analógicos, breakers `L1-L3` y botón `STOP` |

---

## Notas de Integración para `dev-grafico` (Fase 4)

1. **Decals RGBA sin borde gris:** Configurar `TextureImporter.alphaIsTransparency = true` para `T_B_Watcher_Wall.png`, `T_B_BloodDry.png`, `T_B_Contam_Slime.png` y `T_PlantaHoja_Albedo.png`. En `Mat_L1_WatcherWall`, `Mat_L1_SangreSeca` y `Mat_L1_ContamSlime`, usar URP Transparent (`_AlphaClip = 0`, `_ZWrite = 0`, `_BaseColor.a = 1.0f`) o `DecalProjector` + asignar sus respectivos `_Normal.png` y `_Roughness.png` hermanos. Para `T_PlantaHoja_Albedo.png`, habilitar **Alpha Clipping (`_AlphaClip = 1`, `_Cutoff = 0.45`, Cull Off / Double-Sided)**.
2. **Empaquetador de Roughness (`*_Roughness.png` → `_MetallicGlossMap`):** Todos los mapas siguen exactamente la convención hermana (`Foo_Albedo.png` → `Foo_Roughness.png`, o `Foo.png` → `Foo_Roughness.png`).
3. **Máscaras Emisivas (`*_Emissive.png`):** Disponibles para las 6 pantallas/rótulos luminosos (`T_PComputadora_Screen_{Mercer,CCTV,SectorB}_Emissive.png`, `T_B_Monitor_SCADA_B_Emissive.png`, `T_LuzEmergenciaExit_Face_Emissive.png`, `T_MonitorSignosVitales_Screen_Emissive.png`) para evitar que los marcos oscuros emitan brillo bajo Bloom ACES.
4. **Convención UV de Atlases:**
   - `T_Sign_Wayfinding_L1_Atlas.png` (`2048×1024`): Grid `3×3` (celdas 2:1 exactas): fila superior `B-01..03`, central `B-04..06`, inferior `B-07..09`.
   - `T_Documento_ARCH.png` (`1024×1024`): Grid `2×2`: TL `Internal Log`, TR `Entity 01 Watcher`, BL `Entity 02 Crawler`, BR `Evacuation Map`.
   - `T_B_Sign_Hazard.png` (`1024×256`): 4×1 horizontal (100 % compatible con UVs actuales del FBX).
   - `T_Sign_Restrooms.png` (`1024×512`): 2×1 horizontal (`MEN` / `WOMEN`, 100 % compatible con UVs actuales del FBX).
