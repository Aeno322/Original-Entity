# Dirección de Arte Definitiva — *Original Entity*

> **Estándar visual oficial para Unity (URP)** — Primera persona · Terror psicológico · Instalación subterránea A.R.C.H.

---

## 1. Concepto Visual y Estilo Artístico

### Línea Estética: **Realismo Industrial Cinematográfico (Degradación Vertical)**
*Original Entity* adopta un **fotorrealismo táctil, frío y desaturado** que representa a A.R.C.H. como una **instalación científica moderna, creíble y parcialmente operativa** —no como una ruina genérica.

- **Principio fundamental:** **La oscuridad no debe ser el único recurso para generar terror.** El juego debe resultar inquietante tanto con luces encendidas (oficinas institucionales vacías, laboratorios clínicos fríos) como apagadas (penumbra cortada por la linterna).
- **Arco visual:** Conforme Daniel Mercer baja desde Administración (Nivel 0) hasta el Sector E (Nivel -4), el espacio se degrada progresivamente bajo humedad, filtraciones, marcas de arañazos y sangre profunda (`#591F20`), hasta romperse en el vacío geométrico monumental de The Architect.
- **Saturación:** Baja. | **Contraste:** Medio-alto. | **Jugabilidad visual:** Supervivencia pura con **linterna** (sin HUD flotante ni dispositivos futuristas de muñeca).

### Referentes Visuales Concretos
1. ***Resident Evil 2 Remake* (Laboratorio NEST):** Arquitectura científica moderna y modular donde el caos, los rasguños y la sangre contrastan brutalmente contra superficies limpias.
2. ***SOMA*:** Frialdad industrial subterránea, humedad en niveles profundos, terminales informáticas reales (no sci-fi) y horror existencial.
3. ***Severance* + *Batman: Arkham Asylum* (Espantapájaros):** De *Severance*, la tensión de oficinas y pasillos institucionales bien iluminados (Sector A); de *Arkham Asylum*, la ruptura monumental de escala y haces volumétricos exclusivamente en el clímax del Sector E.

---

## 2. Reglas de Uso de la Paleta de Colores

### Distribución proporcional en pantalla
`45% Grises industriales` · `20% Negros y oscuros` · `15% Grises claros/blancos` · `12% Azules y verdes desaturados` · `5% Advertencia` · `3% Peligro y sangre`

### 2.1. Paleta Principal Global

| Color | HEX | Rol Visual Exacto |
| :--- | :--- | :--- |
| Negro carbón | `#101315` | Sombras profundas, oclusión, silueta del Watcher, abismo del Sector E *(nunca usar `#000000` puro en albedo)* |
| Gris industrial | `#292F32` | Estructuras metálicas, marcos de puertas, vigas y columnas |
| Gris cemento | `#62696B` | Paredes de hormigón principales de laboratorios |
| Gris claro | `#A3A7A5` | Superficies iluminadas, vinilos y piel pálida base del Crawler |
| Gris azulado | `#46545A` | Instalaciones técnicas, tuberías, uniforme de Elias |
| Azul petróleo | `#263E46` | Ambientes profundos de laboratorio y paneles de contención |
| Verde grisáceo | `#53665C` | Áreas de investigación biológica |
| Blanco frío | `#D5D9D7` | Luminarias principales, señalética limpia y pantallas |

### 2.2. Paletas por Sector (Degradación Vertical)

- **Nivel 0 — Sector A (Administración):**
  - Pared corporativa `#777D7D` · Yeso gris `#8B8F8E` · Deterioro leve `#555B5A` · Panel acústico `#41494B` · Vinilo claro `#A4A6A2` / oscuro `#686D6C` · Escritorios `#414748` · Mobiliario `#535B5D`.
  - *Sensación:* Oficinas institucionales cotidianas, impersonales y abandonadas hace días. Casi sin sangre.
- **Nivel -1 — Sector B (Laboratorios e Investigación):**
  - Pared principal `#62696B` · Deteriorada `#494F50` · Técnica `#37464B` · Suelo `#555B5D` · Metal `#343B3E` · Luz principal `#D4E0DF` · Emergencia `#B43D32`.
  - *Sensación:* Precisión científica fría y deshumanizada; aparecen los primeros arañazos altos del Watcher y cristales astillados.
- **Salas de Seguridad y Vigilancia:**
  - Paredes `#252D31` · Suelo `#343B3D` · Escritorios `#202729` · Monitores `#11191C` · Luz de monitores `#6D9295` · Indicadores `#A33D35`.
  - *Sensación:* Espacio tecnológico aislado dominado por pantallas.
- **Niveles -2 y -3 — Pasillos, Alojamientos, Sector C y Sector D (Observación):**
  - Paredes `#555D5F` · Deterioradas `#3F4648` · Suelo `#414749` · Techo `#303638` · Puertas `#394347` · Señalización `#A5A9A4` · Emergencia `#A63B32`.
  - *Sensación:* Claustrofobia, humedad alta, pisos inundados, ductos arrancados, contaminación `#626D48` y sangre profunda `#591F20`.
- **Nivel -4 — Sector E (The Architect):**
  - Abismo y monolitos `#101315` · Pasarelas `#292F32` · Venas de energía `#526F7A` · Haz volumétrico `#DCE5E3` · Fragmentos de recuerdo `#D6B58A`.
  - *Sensación:* Desaparecen la basura y la sangre; geometría monumental limpia e inhumana que se fractura en pesadilla psicológica.

### 2.3. Acentos Especiales de Terror (Máximo 3–5% en pantalla)

| Situación | Color | HEX | Regla de Uso |
| :--- | :--- | :--- | :--- |
| Peligro | Rojo oscuro | `#8F2929` | Alertas críticas y cierres de contención |
| Advertencia | Amarillo envejecido | `#B69A54` | Señalética de riesgo y avisos de seguridad |
| Presencia anómala | Verde desaturado | `#657E70` | Indicios sutiles de anomalía biológica |
| Fenómeno desconocido | Azul grisáceo | `#526F7A` | Ecos del Sector E y The Architect |
| Sangre | Rojo profundo | `#591F20` | Seca/mate arriba; fresca/brillante abajo |
| Zonas contaminadas | Verde enfermizo | `#626D48` | Rastro húmedo del Crawler en techos y ductos |

---

## 3. Iluminación, Atmósfera y Posprocesado (Unity URP)

### 3.1. Paleta de Iluminación Físicamente Coherente

| Tipo de Luz | Temperatura | HEX | Aplicación |
| :--- | ---: | :--- | :--- |
| Fluorescente fría | 5000 K | `#DCE5E3` | Laboratorios y pasillos clínicos |
| Blanca industrial | 4500 K | `#D8DCD6` | Luz base neutra del complejo |
| Cálida antigua | 3200 K | `#D6B58A` | **Exclusiva para Flashbacks** (casa, hospital) y amanecer final |
| Ambiental azulada | 7000 K | `#9BAFB7` | Rebote ambiental sutil en zonas sin luminarias |
| Emergencia roja | — | `#B43D32` | Solo balizas y puertas bloqueadas (nunca bañar salas completas) |
| Verde de equipos | — | `#77A58B` | LEDs de estado y paneles interactivos |

- **La Linterna (herramienta única):** Haz cónico estrecho (~4200 K) con perfil IES realista y sombras duras. Es el recurso central de lectura espacial y riesgo (debe apagarse al esconderse del Watcher o el Crawler).
- **Guía silenciosa de The Architect:** Sin marcadores de HUD, el entorno guía al jugador encendiendo tubos `#DCE5E3` al fondo de un pasillo o haciendo parpadear un indicador `#77A58B` sobre la puerta objetivo.

### 3.2. Posprocesado y Acabado en Unity URP
- **Tonemapping:** **ACES** para negros profundos `#101315` con lectura en sombras sin quemar reflejos.
- **Roughness controlado:** Evitar que todo brille como plástico mojado. Nivel 0 mate (`Roughness 0.55–0.85`); Niveles -2/-3 con *Smoothness* alto (`0.85–0.95`) reservado solo a charcos, condensación y sangre fresca `#591F20`.
- **Niebla Volumétrica:** Inexistente en Nivel 0 (solo partículas finas de polvo); densa y baja en Niveles -2 y -3 (vapor y humedad); nítida en Nivel -4 para cortar los haces teatrales del Architect.
- **Efectos reactivos por entidad:**
  - *Base:* Film Grain fino (`0.12–0.18`), Vignette mínima.
  - *Watcher:* Aberración cromática en bordes + cierre de viñeta hacia `#101315` al mantener contacto visual.
  - *Crawler:* Reducción sutil de FOV (3–5°) sincronizada con la respiración al esconderse.
  - *Flashbacks:* Transición fluida hacia balance cálido `#D6B58A` sin pantalla de carga.

---

## 4. Diseño de Personajes y Entidades

- **Dr. Elias Thorne (Sector D):** Realismo crudo y humano —uniforme `#46545A` sucio y rasgado, rostro demacrado bajo luz cenital dura en su celda— para que su muerte contraste con lo sintético de las entidades.
- **01 — The Watcher:** 2.6–2.8 m, extremidades desproporcionadas, superficie **ultra-mate** (`#101315`, *Roughness* `0.95`) que absorbe la luz frente a paredes húmedas. Ojos sin brillo especular. Deja arañazos a 2.5 m y mensajes (*I CAN SEE YOU*).
- **02 — The Crawler:** Encorvado, articulaciones alargadas, piel pálida grisácea (`#A3A7A5` + `#626D48`) **siempre húmeda** (*Roughness* `0.15`) que brilla repulsivamente bajo la linterna en techos y ductos.
- **03 — The Mimic:** Proporciones humanas "demasiado normales" en reposo (parpadeo nulo, rigidez sutil). Al revelarse, la piel facial se desliza con brillo viscoso hacia `#591F20`.
- **04 — The Architect:** 8 m+, placas geométricas carbón (`#101315` / `#292F32`) con tejido bio-sintético y conductos internos de luz fría (`#D5D9D7` / `#526F7A`). En el clímax proyecta un haz volumétrico `#DCE5E3` sobre pasarelas donde flotan recuerdos en `#D6B58A`.

---

## 5. Interfaz (UI/HUD) y Tipografía

### 5.1. Criterios de Interfaz Industrial
- **Exploración limpia:** Cero barras de vida, cero minimapa, cero HUD flotante. Punto central mínimo en `#D5DCDA` (40% opacidad) únicamente al apuntar a un objeto interactuable.
- **Terminales, Cámaras y Pantalla del Coche:** Estética de software industrial real (estilo SCADA / Linux embebido), nunca hologramas sci-fi:

| Elemento HUD / Terminal | HEX |
| :--- | :--- |
| Fondo principal | `#111719` |
| Paneles / Secundarios | `#20292C` / `#2D373A` |
| Bordes (1 px) | `#465255` |
| Texto principal / Secundario / Inactivo | `#D5DCDA` / `#8D9997` / `#596463` |
| Verde operativo | `#75A68C` |
| Amarillo advertencia | `#C6A45B` |
| Rojo peligro | `#B64A42` |
| Azul informativo | `#7399A8` |

### 5.2. Sistema Tipográfico (Licencia abierta, listo para Unity TextMeshPro)

| Rol | Fuente | Uso |
| :--- | :--- | :--- |
| **Títulos y Señalética de Sectores** | **Rajdhani** *(SemiBold/Bold, Mayúsculas, Tracking +10%)* | Carteles en pared (`SECTOR D — OBSERVATION`), títulos y menús |
| **Terminales, Cámaras y Coche** | **IBM Plex Mono** *(o JetBrains Mono)* | Logs de A.R.C.H., códigos de entidad, fechas y grabación final |
| **Subtítulos y Documentos** | **Inter** *(Regular/Medium)* | Subtítulos de radio/flashbacks e informes legibles sin fatiga |
| **Notas a Mano y Paredes** | **Reenie Beanie** *(o textura manuscrita)* | Mensajes desesperados y marcas en pared (`I CAN SEE YOU`) |

---

## 6. Límites Visuales (Los 5 "NO" de Dirección de Arte)

1. **No teñir habitaciones enteras de azul o rojo:** La base siempre es luz blanca neutra/fría (`4500–5000 K`); el rojo `#B43D32` solo existe en balizas y estados de alerta concretos.
2. **No usar la oscuridad total como única muleta:** Siempre mantener lectura mínima de siluetas y arquitectura; el miedo debe funcionar también con luces encendidas.
3. **Cero HUD flotante y cero estética sci-fi holográfica:** Sin computadora de muñeca ni pantallas traslúcidas futuristas; solo linterna, radio y terminales industriales reales.
4. **No saturar de sangre ni humedad el Sector A:** Respetar la curva psicológica del descenso; arriba manda el abandono institucional, abajo la degradación visceral.
5. **No diseñar criaturas con estética de demonio o fantasía oscura:** Sin cuernos, ojos rojos brillantes ni humo mágico; todas las entidades deben verse como errores fríos de bio-ingeniería derivados del patrón humano de Daniel Mercer.
