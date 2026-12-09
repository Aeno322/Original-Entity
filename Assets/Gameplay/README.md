# Framework de gameplay FPS — Bodycam.Gameplay

Marco de trabajo modular y genérico para un FPS en primera persona. No contiene
narrativa, arte ni niveles finales: todo el contenido del laboratorio se genera
con primitivas para poder probar cada sistema de forma aislada.

- **Unity:** 6000.6.11f1
- **Paquetes:** Input System 1.20.1, URP 17.6.0, uGUI, módulo AI (`UnityEngine.AI`)
- **Controlador:** CharacterController + Rigidbody (objetos físicos)
- **Escena de pruebas:** `Assets/Scenes/Gameplay_Test.unity`

---

## 1. Cómo abrir y regenerar el laboratorio

- Abrir la escena `Assets/Scenes/Gameplay_Test.unity` y pulsar **Play**.
- Menú del editor: **Tools > Bodycam > 4. Create Gameplay Test Lab**.
  Regenera la escena completa, los assets de prueba y vuelve a añadir la escena a
  *Build Settings*.
- Por lotes:

```bash
Unity -batchmode -nographics -quit -projectPath . \
  -executeMethod Bodycam.EditorTools.GameplayFrameworkSetup.BuildGameplayLab
```

El laboratorio contiene: suelo, muros y techo; rampa; plataforma; escalera con
volumen de escalada; hueco bajo para agacharse; puerta con tarjeta; puerta
automática alimentada; puerta simple; caja de fusibles; generador; batería/UPS;
circuitos de alumbrado, CCTV, seguridad y principal; luces conmutadas; linterna;
pilas; tarjeta; fusible; documentos; grabadora; terminal con sistema de archivos
virtual; rack de servidores; cámara CCTV y monitor; sensor de movimiento; alarma
con panel y baliza; armario para esconderse; cajón y caja contenedores; cajas
agarrables/empujables y bola física; guardia con NavMesh, patrulla y percepción;
puzle de secuencia; teclado de código; palanca de circuito; checkpoint; gestor de
objetivos con trigger de salida; HUD funcional; guardado rápido.

---

## 2. Controles

| Acción | Teclado / ratón | Mando |
|---|---|---|
| Mover | WASD / flechas | Stick izquierdo |
| Mirar | Ratón | Stick derecho |
| Saltar | Espacio | Botón Sur |
| Correr | Shift izquierdo | Click stick izquierdo |
| Agacharse | Ctrl izquierdo/derecho | Botón Este |
| Interactuar | E | Botón Sur |
| Interacción secundaria | X | Botón Oeste |
| Soltar objeto | G | Botón Norte |
| Inventario | Tab | Select |
| Usar objeto | F | Botón Oeste |
| Recargar | R | Botón Este |
| Pausa | Esc | Start |
| Equipar siguiente | Q | RB |
| Ranuras 1–4 | 1, 2, 3, 4 | Cruz |
| Zoom | Rueda del ratón | Stick derecho Y |
| Guardar / cargar | F5 / F9 | — |

El HUD se construye en tiempo de ejecución con uGUI. La navegación de UI usa
`InputSystemUIInputModule.AssignDefaultActions()` porque el asset de entrada del
proyecto no incluye un mapa de UI.

---

## 3. Recorrido de prueba sugerido

1. Recoge la **tarjeta** (izquierda, junto al spawn) y el **fusible** (zona de la
   rampa). La tarjeta se guarda en el inventario (Tab).
2. Abre el **cajón** de herramientas: contiene pilas y otro fusible.
3. Entra en la **caja de fusibles** y coloca el fusible: se restaura el circuito
   `lighting` y las luces del techo se encienden (objetivo `obj_light`).
4. Usa la **tarjeta** en la puerta del archivo: se desbloquea y se abre
   (objetivo `obj_card` y `obj_archive`).
5. En el archivo, lee el **documento** y la **grabadora**; usa el **terminal**:
   `login 4321` y consulta los archivos. El archivo `seguridad.txt` revela el
   código del teclado: **1971**.
6. Pulsa los botones **A → B → C** para resolver la secuencia
   (objetivo `obj_system`).
7. Introduce **1971** en el teclado del laboratorio (objetivo `obj_code`).
8. Prueba el **monitor de CCTV** (feed de la cámara, PTZ), la **palanca** que
   corta el circuito CCTV, el **sensor de movimiento** y el **panel de alarma**.
9. Escóndete en el **armario**: el guardia deja de verte, pero sigue oyendo
   ruidos. También puedes romper la línea de visión agachándote tras el hueco.
10. Coge la **linterna**, enciéndela/apágala con **F** y observa el consumo de
    batería; recarga con las pilas del inventario.
11. Empuja la caja pesada, arrastra la caja ligera y lanza la bola física.
12. Cruza el **trigger de salida** al fondo del laboratorio para completar el
    objetivo opcional `obj_escape`.
13. Guarda con **F5**, provoca cambios, y carga con **F9** para comprobar la
    persistencia (puertas, corriente, inventario, salud, posición, etc.).

---

## 4. Arquitectura

```
Assets/Scripts/Gameplay/
  Core/         GameplayEvents, GameplayInterfaces, PlayerContext, UniqueId, InputRebinder
  Player/       PlayerHealth (extiende el controlador Bodycam.Player existente)
  Interaction/  InteractionScanner (raycast, prompts, acciones primaria/secundaria)
  Inventory/    ItemDefinition, Inventory, ItemPickup, EquipmentController,
                ExaminationController, ItemCombiner, RecipeDefinition
  Physics/      PhysicalObject, PlayerPush, GrabController, GrabbableInteractable
  Door/         DoorController, HingeDoor, SlidingDoor, AnimatedDoor
  Access/       AccessLock (tarjeta, PIN, llave, permisos)
  Power/        PowerManager, PowerCircuit, PowerSource, MainsPower, Generator,
                BatteryBackup, PoweredDevice, PoweredLight, FuseBox, PowerSwitch,
                LightProfile
  Devices/      PortableDevice, Flashlight, PortableRadio, VirtualFileSystem,
                ComputerTerminal, ServerRack, SecurityCamera, CameraMonitor
  Containers/   StorageContainer, Drawer, Cabinet, ContainerInteractable
  Security/     SensorBase, MotionSensor, ProximitySensor, DoorSensor,
                AlarmSystem, AlarmPanel
  AI/           AIProfile, AIPerception, AIController, AIStates, RuntimeNavMeshBuilder
  Objectives/   ObjectiveDefinition, ObjectiveManager, ObjectiveTrigger
  Puzzles/      SequencePuzzle, PuzzleButton, CodePuzzle, MechanismLever
  Documents/    ReadableDocument, AudioLogPlayer
  Hiding/       HidingSpot, PlayerHiding
  Survival/     FearSystem
  Save/         SaveManager, PlayerStateSaver, Checkpoint, SaveHotkeys
  Audio/        AudioManager, AudioEventRelay
  UI/           GameplayHUD
Assets/Editor/  GameplayFrameworkSetup (generador del laboratorio)
Assets/Gameplay/Items, Objectives, AI, Audio (assets de prueba)
```

### Principios

- **Bajo acoplamiento:** los sistemas publican/escuchan eventos en
  `GameplayEvents` (puerta abierta, circuito encendido, ruido, sensor, alarma,
  objetivo, mensaje de HUD…). No hay referencias directas entre, por ejemplo,
  alarma y HUD.
- **Persistencia por ID estable:** todo lo guardable implementa `ISaveable` y
  expone `SaveId`. `SaveManager` serializa un JSON versionado por ranura; nunca
  guarda referencias a GameObjects.
- **Datos en ScriptableObjects:** objetos (`ItemDefinition`), recetas
  (`RecipeDefinition`), objetivos (`ObjectiveDefinition`), perfiles de IA
  (`AIProfile`) y perfiles de luz (`LightProfile`).
- **Bases abstractas:** `DoorController`, `PowerSource`, `PoweredDevice`,
  `PortableDevice` y `SensorBase` permiten añadir variantes sin duplicar lógica.
- **Un MonoBehaviour por archivo:** todos los componentes serializables tienen un
  archivo con su mismo nombre, de modo que se pueden añadir y guardar desde el
  Inspector sin scripts perdidos.
- **Entrada centralizada:** `PlayerInputHandler` (Bodycam.Player) expone las
  acciones nuevas y bloqueos de control; el resto del framework solo consulta
  `PlayerContext`/`Input`.

---

## 5. Referencia rápida de componentes

### Jugador
- `PlayerContext`: fachada con cámara, input, inventario, equipamiento, salud,
  resistencia, escondite y controlador de cámara. Se resuelve solo en `Awake`.
- `PlayerHealth`: vida, daño, invulnerabilidad breve, daño por caída, muerte,
  guardado.
- `PlayerStamina`: sprint, agotamiento y recuperación; `PlayerMovement` la usa.
- `PlayerLadder` + `LadderVolume`: subida/bajada, salida superior suave.
- `PlayerHiding`: entrar/salir de `HidingSpot`, bloqueo de movimiento/cámara.

### Interacción
- `InteractionScanner`: raycast desde cámara, prompt, acción primaria (E) y
  secundaria (X). Ignora interacción mientras hay un panel modal abierto.
- `IInteractable` / `InteractionContext`: cualquier objeto puede ofrecer acciones
  y condiciones. `InteractionAction` incluye etiqueta, tecla y motivo de bloqueo.

### Inventario y objetos
- `ItemDefinition.Configure(id, nombre)` + campos: descripción, categoría,
  apilable, `maxStack`, `canUse`, `equippedPrefab`.
- `ItemPickup.Configure(item, cantidad)`: al recogerse desactiva collider y hace
  cinemático el Rigidbody; permanece oculto para conservar el estado guardado.
- `Inventory`: ranuras, peso, apilado, depósito/retirada, eventos de cambio.
- `EquipmentController`: equipa objetos usables, instancia el prefab en la mano,
  alterna linterna/radio y usa `IUsableItem`.
- `ExaminationController` + `ReadableDocument`: examen cercano y lectura.
- `ItemCombiner` + `RecipeDefinition`: combinar objetos según receta.

### Física
- `PhysicalObject`: masa, fricción, rebote, resistencia, velocidad máxima,
  `isPushable`, `isGrabbable`, `maxGrabMass`; aplica material físico.
- `GrabController`: agarre con muelle, rotación bloqueada, lanzamiento/soltar.
- `GrabbableInteractable`: adapta cualquier `PhysicalObject` a la interacción.
- `PlayerPush`: empuje basado en velocidad y dirección de la vista.

### Puertas y acceso
- `DoorController`: estado, bloqueo, potencia, obstrucción, ruido, guardado.
- `HingeDoor` / `SlidingDoor` / `AnimatedDoor`: movimiento por transform o
  Animator.
- `AccessLock.Configure(id, tipo, pin, itemRequerido)`: tarjeta, PIN, llave,
  permiso de servidor. Emite mensajes al HUD si falta el requisito.

### Energía
- `PowerManager`: agrega fuentes, reparte vatios por prioridad de circuito,
  actualiza baterías y publica `CircuitPowerChanged`.
- `PowerCircuit.Configure(id, vatios, prioridad, activo)`: consumo y estado.
- Fuentes: `MainsPower` (red), `Generator` (arranque/reparación),
  `BatteryBackup` (UPS con carga).
- Consumidores: `PoweredDevice` (base), `PoweredLight` (parpadeo, sensor),
  `FuseBox` (fusible), `PowerSwitch` (conmutar circuito).
- `LightProfile` centraliza intensidad/color de las luces conmutadas.

### Dispositivos, informática y CCTV
- `VirtualFileSystem.Configure(archivos, permiso)`: navegación, lectura,
  archivos bloqueados, carpetas.
- `ComputerTerminal.Configure(fs, id, requiereEnergía, pin)`: login por PIN,
  comandos (`ls`, `cat`, `cd`, `login`, `exit`), eventos de objetivo.
- `ServerRack`: servicios (`cctv`, `files`, `access`) y permisos.
- `SecurityCamera`: cámara RenderTexture, pan/tilt, grabación de clips/eventos.
- `CameraMonitor`: selección de cámara y reproducción del feed.

### Sensores y alarmas
- `SensorBase` + `MotionSensor`, `ProximitySensor`, `DoorSensor`: rango, capa,
  jugador agachado, línea de visión, circuito, guardado.
- `AlarmSystem`: sensores enlazados, sirena, balizas, tiempo de apagado.
- `AlarmPanel`: armar/desarmar y silenciar desde la interacción.

### IA
- `AIProfile`: velocidades, visión (rango/FOV), oído, memoria, investigación,
  búsqueda, ataque, apertura de puertas, registro de escondites.
- `AIPerception`: visión con cono/raycast, oído por eventos de ruido, ocultación
  por `PlayerHiding`/`HidingSpot`.
- `AIController` + estados (`Patrol`, `Investigate`, `Chase`, `Search`, `Attack`).
- `RuntimeNavMeshBuilder`: construye el NavMesh en tiempo de ejecución a partir
  de colliders (no requiere `com.unity.ai.navigation`). Solo para el laboratorio;
  en niveles finales se debe hornear un NavMesh estático.

### Objetivos y puzles
- `ObjectiveDefinition`: id, título, descripción, señal de finalización
  (`pickup:`, `door:`, `power:`, `puzzle:`), prerrequisitos, opcional.
- `ObjectiveManager`: activa, completa, guarda y emite eventos al HUD.
- `ObjectiveTrigger`: completa un objetivo al entrar en el trigger.
- `SequencePuzzle` + `PuzzleButton`: secuencia de etiquetas, reinicio por error.
- `CodePuzzle`: PIN con validación y guardado.
- `MechanismLever`: acciona circuitos u otros mecanismos.

### Documentos, audio, escondite, miedo
- `ReadableDocument`: título, páginas y objeto opcional que entrega.
- `AudioLogPlayer`: clip, transcripción y reproducción espacial.
- `HidingSpot` + `PlayerHiding`: punto de ocultación, salida, factor de
  visibilidad, bloqueo de sonido.
- `FearSystem`: miedo por oscuridad, alarmas y entidades cercanas; envía
  intensidad al HUD/cámara.
- `AudioManager`: pool de fuentes, ambiente y efectos; `AudioEventRelay` conecta
  eventos del bus con clips.

### Guardado
- `SaveManager.Save/Load(slot)`: JSON versionado, copia `.bak`, registro de
  `ISaveable` por `SaveId`.
- `PlayerStateSaver`: posición/rotación, vida, resistencia, inventario,
  equipamiento, miedo.
- `Checkpoint`: guarda al entrar y restaura en el punto.
- `SaveHotkeys`: F5/F9 (configurable).

---

## 6. Pruebas

### Compilación

```bash
Unity -batchmode -nographics -quit -projectPath . -logFile compile.log
```

Resultado esperado: **0 errores `error CS`**.

### PlayMode

```bash
# Suite completa (sin dispositivos gráficos; el smoke test de escena se omite)
Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode \
  -testResults results.xml -logFile tests.log

# Smoke test de la escena completa (requiere dispositivo gráfico)
Unity -batchmode -projectPath . -runTests -testPlatform PlayMode \
  -testFilter "Z_GameplayTestScene" -testResults scene.xml -logFile scene.log
```

Cobertura actual (20 tests):

- Controlador existente: movimiento, sprint, salto, agacharse, techo bajo,
  cámara, gamepad, ratón, jerarquía del prefab.
- Puerta alimentada bloqueada sin corriente y operable al restituirla.
- Puerta con tarjeta: rechaza credencial incorrecta, acepta la válida.
- Fusible: restaura el circuito y consume el objeto.
- Generador: no arranca roto; reparado alimenta el circuito.
- Recogida: desactiva física/collider, entra al inventario.
- Ocultación: invisible para la IA, pero el ruido sigue siendo percibido.
- Guardado: ida y vuelta de estado registrado.
- Escena `Gameplay_Test`: inicializa jugador, UI, energía, terminal, CCTV,
  alarma, puzles, escondite, objetivos, fusible, props físicos, puertas, pickups,
  NavMesh y guardia.

> Nota: en modo batch con dispositivo gráfico, el *Input System Test Framework*
> puede registrar `ArgumentNullException: statePtr` al ejecutar los tests de
> entrada. No es un fallo del framework: la suite de entrada se ejecuta con
> `-nographics` y el smoke test de escena con gráficos, por separado.

### Comprobaciones manuales recomendadas

1. Play en `Gameplay_Test`, comprobar que el HUD aparece y el prompt de
   interacción cambia al apuntar a objetos.
2. Restaurar luces con el fusible y verificar el evento del objetivo.
3. Abrir la puerta con tarjeta; probar con una tarjeta incorrecta.
4. Introducir `1971` y completar A-B-C.
5. Encender/apagar linterna y consumir batería.
6. Esconderse y comprobar que el guardia investiga ruidos.
7. Guardar con F5, mover objetos/abrir puertas, cargar con F9.

---

## 7. Cómo añadir contenido

### Objeto
1. `Create > Bodycam > Item Definition` (o crear un `ItemDefinition`).
2. Rellenar `id` (estable, sin espacios), nombre, descripción, categoría,
   apilado y, si es usable, `canUse` + `equippedPrefab`.
3. En escena, añadir `ItemPickup` y asignar el asset.

### Puerta
1. Crear un GameObject raíz con `HingeDoor`/`SlidingDoor`/`AnimatedDoor`.
2. Asignar la parte móvil (hijo) y un `DoorId` único.
3. Opcional: añadir `AccessLock` y asignarlo a `accessLock`; configurar
   `requiresPower`/`circuitId` si es automática.

### Circuito y luces
1. Añadir un `PowerCircuit` con id único y prioridad.
2. Añadir fuentes (`MainsPower`, `Generator`, `BatteryBackup`).
3. Añadir `PoweredLight` (o `PoweredDevice`) y asignar el `circuitId`.

### IA
1. Crear `AIProfile` y ajustar percepción/velocidades.
2. Añadir `NavMeshAgent`, `AIPerception`, `AIController`; asignar `eye`,
   `profile` y waypoints de patrulla.
3. Hornear NavMesh (en el laboratorio lo hace `RuntimeNavMeshBuilder`).

### Objetivo
1. Crear `ObjectiveDefinition` con id único.
2. Elegir `completionSignal` (`pickup:item_id`, `door:door_id:open`,
   `power:circuit:on`, `puzzle:puzzle_id`) o completarlo por código/trigger.
3. Añadirlo a la lista del `ObjectiveManager`.

---

## 8. Límites conocidos

- El laboratorio usa primitivas y tonos generados; no hay arte, animaciones ni
  audio final.
- El NavMesh se genera en runtime solo para `Gameplay_Test`; los niveles finales
  deben usar NavMesh horneado.
- El HUD es funcional pero básico (uGUI en runtime), pensado para validación.
- El guardado usa la ranura 0 por defecto (F5/F9) y un JSON local; no hay
  gestión de múltiples perfiles en UI.
- La escena `SampleScene` existente se conserva; `Gameplay_Test` es la escena de
  validación del framework.
