# ENTITY 01 — THE WATCHER: Technical & Narrative Specification Contract

> **Authoritative Contract** for the 4-agent Watcher redesign pipeline (*Original Entity* — Unity 6 URP 17.7.0, Chapter 2 / `Nivel-1_Laboratorios.unity`).
> **Sources Verified:** `Docs/historia_original_entity.md`, `Docs/direccion_de_arte_original_entity.md`, `Assets/Scripts/Gameplay/AI/Watcher/*`, `Assets/Gameplay/AI/WatcherProfile.asset`, `Assets/Scripts/Gameplay/Devices/Flashlight.cs`, `Assets/Scripts/Gameplay/Hiding/PlayerHiding.cs`, `HidingSpot.cs`, `Assets/Scripts/Gameplay/Survival/FearSystem.cs`, `Assets/Scripts/Integration/LevelMinus1GameplayBootstrap.cs`, `Assets/Scripts/Interaction/InteractableDoor.cs`, `FloorTransitionTrigger.cs`, `Assets/Scripts/Gameplay/AI/RuntimeNavMeshBuilder.cs`, `Assets/Generated/Level-1_Lab/LevelMinus1_PostProcessProfile.asset`, `Assets/Scenes/Nivel-1_Laboratorios.unity`, `Assets/RESOURCES/3D models/Maps/Nivel-1/level-1_layout.json`.

---

## 1. Narrative & Psychological Rules (Chapter 2 — Nivel -1)

### 1.1. Narrative Identity & Visual Pillar
- **Entity:** `ENTITY 01 — THE WATCHER` (`entityId = "watcher_01"`, scene object `Watcher_Entity01`).
- **Biological Reality (A.R.C.H.):** Surveillance organism with elongated limbs (`2.65 m` tall), ultra-matte carbon-black surface (`#101315`, Roughness `0.95`) that absorbs light against damp laboratory walls, and matte eyes with zero specular glint. Leaves wall scratches at `2.5 m` height and messages (*I CAN SEE YOU*).
- **Psychological Mirror (Daniel Mercer):** Fear of being discovered — the accusing gaze over his forbidden human experiments in *Project Origin*.
- **Core Gameplay Dilemma:**
  - **Staring directly at the Watcher** corrupts Daniel's perception and exposes him (escalates `AttentionLevel` + `Aggression` → `Exposed` → `Aggressive` → `Chasing`).
  - **Turning your back to the Watcher** emboldens it to close distance rapidly (`1.5×` speed multiplier in `Stalking`/`Approaching`).
  - **Survival Skill:** Navigate using **peripheral vision**, physical cover, closed security doors, and **turning off the flashlight** when hiding.

### 1.2. Three-Zone Gaze Model (`WatcherGazeZone`)
Add enum `WatcherGazeZone { NotLooking, Peripheral, DirectStare }` in `Bodycam.Gameplay` and expose `public WatcherGazeZone CurrentGazeZone { get; }` on `WatcherPerception`.

Evaluation runs every `AttentionScanInterval` (`0.05 s`) from `player.Camera.transform` toward the Watcher's `Eye` transform (`localPosition = (0, 2.38, 0.12)`), with a chest fallback point (`transform.position + Vector3.up * 1.65f`) if `Eye` is occluded by a `2.22 m` doorway lintel:

| Gaze Zone | Angle `θ` from `Camera.forward` | Distance `d` | LOS Requirement (`ObstacleMask`) | Gameplay Meaning |
| :--- | :--- | :--- | :--- | :--- |
| **`DirectStare`** | `θ <= 18°` (`cos θ >= 0.9511`) | `1.25 m <= d <= 24.0 m` | Unobstructed ray to `Eye` or chest fallback | Player is locking eyes with the Watcher. Corrupts vision, freezes Watcher into `Exposed`, escalates rapidly to `Aggressive` → `Chasing`. |
| **`Peripheral`** | `18° < θ <= 55°` (`0.5736 <= cos θ < 0.9511`) | `1.25 m <= d <= 24.0 m` | Unobstructed ray to `Eye` or chest fallback | Intended survival posture. Keeps the Watcher suppressed from back-turned lunges without triggering full exposure. |
| **`NotLooking`** | `θ > 55°` OR out of `[1.25, 24.0]` m | Any | Occluded OR `player.Camera == null` | Player's back is turned or sightline is broken. Attention decays; Watcher stalks/approaches at **`1.5×` speed**. |

> **Backward-Compatibility Seam (CRITICAL for existing PlayMode Test #2):**
> `WatcherPlayModeTests.AttentionAccumulatesAndDecaysWithoutResettingOnShortGap` sets the private field `WatcherPerception._playerLooking` via reflection without running `Update()`.
> - Keep `private bool _playerLooking;` on `WatcherPerception`.
> - In `UpdateObservation()`, set both `_gazeZone` and `_playerLooking = (_gazeZone == WatcherGazeZone.DirectStare)`.
> - Expose `public WatcherGazeZone EffectiveGazeZone => _playerLooking && _gazeZone == WatcherGazeZone.NotLooking ? WatcherGazeZone.DirectStare : _gazeZone;` and have `WatcherAttentionSystem.Tick()` read `perception.EffectiveGazeZone`!
> - Keep `public bool PlayerLookingAtWatcher => _playerLooking || _gazeZone == WatcherGazeZone.DirectStare;`.

### 1.3. Attention Accumulation, Decay & Movement Modifiers per Gaze Zone

| Parameter (`WatcherProfile`) | Default Value | Behavior |
| :--- | :--- | :--- |
| `directStareHalfAngle` | `18f` deg | Half-angle cone for `DirectStare`. |
| `peripheralHalfAngle` | `55f` deg | Outer half-angle cone for `Peripheral`. |
| `attentionIncreaseRate` *(DirectStare)* | `0.22f / s` *(profile tunable; existing fallback `0.12f` when `profile == null`)* | Scaled by `proximity` (`Lerp(1.0, 1.65, 1 - InverseLerp(1.25, 24, d))`) × `persistence` (`1 + Clamp01(continuous / 8) * 0.35`) × `threat` (`1 + Clamp01(aggression) * 0.20`) × `flashlightBeamBonus` (`1.25` if flashlight beam illuminates Watcher). Reaches `High (0.70)` in ~2.5–3.2 s and `Critical (0.90)` in ~3.5–4.2 s. |
| `peripheralAttentionRate` | `0.035f / s` | Slow tension bleed while in `Peripheral`, **capped at `0.38`** (`AttentionMediumThreshold - 0.02`). If `AttentionLevel > 0.38` when entering `Peripheral`, attention gently decays at `-0.02f / s` down toward `0.38`. `_continuousObservation` advances at `0.25 × dt` (no instant escalation). |
| `attentionDecreaseRate` *(NotLooking)* | `0.055f / s` | Continuous decay (preserves brief-gap tolerance). `_continuousObservation` decays at `0.5 × dt`. |
| `backTurnedSpeedMultiplier` | **`1.5f`** | Applied to `StalkingSpeed` (`1.2 → 1.8 m/s`) and `ApproachingSpeed` (`1.0 → 1.5 m/s`) whenever `EffectiveGazeZone == WatcherGazeZone.NotLooking`. |
| `peripheralSpeedMultiplier` | `0.65f` | Applied in `Stalking` (`1.2 → 0.78 m/s`) and `Approaching` (`1.0 → 0.65 m/s`) while `EffectiveGazeZone == WatcherGazeZone.Peripheral` — Watcher creeps cautiously instead of lunging or freezing into `Exposed`. |

**Aggression & State Escalation Rules:**
- `DirectStare`: Watcher halts in `Stalking`/`Approaching`/`Repositioning`; `Aggression` rises at `aggressionGainPerSecond * closeBonus` (`4%/s`, `5%/s` under `4.5 m`). At `AttentionLevel >= 0.70` (`High`) → `Exposed`. At `AttentionLevel >= 0.90` (`Critical`) → `Aggressive` → `Chasing` (if `PlayerVisible`).
- `Peripheral`: Does **not** trigger `Exposed` on its own; `Aggression` holds steady (`0` net gain unless `AttentionLevel > 0.40`).
- `NotLooking`: `Aggression` decays at `aggressionDecayPerSecond` (`2%/s`), while Watcher advances at `1.5×` speed in `Stalking`/`Approaching`.

---

## 2. Flashlight & Hiding Closet Climax (`HidingCloset_Cap2`)

### 2.1. Flashlight Query & Darkness Stealth Rules
Query the active flashlight through `PlayerContext.Equipment?.SpawnedObject?.GetComponentInChildren<Flashlight>()` (same pattern as `FearSystem.IsInDarkness()`), plus cache updates via `GameplayEvents.DevicePowerChanged`.

| Scenario | `Flashlight.IsOn` | `PlayerHiding.IsHidden` | `WatcherPerception` Visibility & Detection Result |
| :--- | :---: | :---: | :--- |
| **Open Floor (Lit)** | `true` | `false` | `VisibilityFactor = 1.30f` (effective detection up to `DetectionRange = 18 m`). If Watcher is inside flashlight cone (`angle <= 27.5°`, `dist <= 14 m`), `DirectStare` attention gain gets `1.25×` bonus and `+2.5%/s` aggression. |
| **Open Floor (Dark)** | `false` | `false` | When `RenderSettings.ambientIntensity < 0.35f` and no nearby scene light illuminates player: `VisibilityFactor = 0.60f` (effective vision reduced from `14 m` to `8.4 m`). |
| **Hidden — Dark** | `false` | `true` | `EffectiveVisibility = CurrentSpot.VisibilityFactor` (`0.0f` on `HidingCloset_Cap2`). `CanSeePlayer` returns `false`. Player is undetectable by vision. |
| **Hidden — Light Leak** | **`true`** | `true` | **Light leaks through closet vents!** Override `EffectiveVisibility = 0.85f` whenever Watcher is within `closetFlashlightDetectRange = 8.0 m` and has LOS to the closet's exterior collider/ExitPoint (bypassing the `VisibilityFactor <= 0.001f` early-out). Triggers immediate exposure if Watcher is in `InspectingCloset`, or draws Watcher into `InspectingCloset` from `Chasing`/`LostTarget`/`Searching`. |

### 2.2. Chapter 2 Closet Climax State Flow (`HidingCloset_Cap2`)
- **Scene Anchor (`HidingCloset_Cap2`):**
  - World position: `(18.30, 0.00, 2.55)`, `rotY = 0°`, `scale = (1.05, 1.02, 1.05)` (scaled bounds: `0.92 m W × 2.05 m H × 0.64 m D`).
  - `HidePoint`: world `(18.30, 0.05, 2.55)`.
  - `CameraAnchor`: world `(18.30, 1.59, 2.63)`.
  - `ExitPoint`: world `(18.30, 0.05, 3.55)`.
  - `InspectStandPoint` (derived dynamically from any `HidingSpot`): `spot.ExitPoint.position + (spot.ExitPoint.position - spot.HidePosition).normalized * 0.25f` → for `HidingCloset_Cap2`, `(18.30, 0.00, 3.80)` sampled on NavMesh, facing `spot.HidePosition` (`(18.30, 0.00, 2.55)`).
  - Adjacent narrative trigger: `Trigger_L1_ClosetFlashback03` at `(18.90, 1.30, 3.40)`, `size = (2.60, 2.50, 2.60)`.

**Add `WatcherState.InspectingCloset` to `WatcherState` enum** and add event:
`public event Action<WatcherController, HidingSpot> OnWatcherClosetInspectionStarted;`
`public event Action<WatcherController, HidingSpot> OnWatcherClosetInspectionSurvived;`

**Step-by-Step Climax Flow:**
1. **Chase / Pursuit Entry:** Watcher is in `Chasing`, `LostTarget`, or `Searching` (within `10.0 m` of an occupied `HidingSpot` where `CanBeSearched == true`).
2. **Player Enters Closet:** Player interacts with `HidingCloset_Cap2` (`PlayerHiding.Enter`). `GameplayEvents.PlayerHiddenChanged(true)` and `GameplayEvents.NoiseEmitted(pos, 0.25f, player)` fire.
3. **Transition to `InspectingCloset`:**
   - Condition: `player.Hiding.IsHidden && player.Hiding.CurrentSpot != null && player.Hiding.CurrentSpot.CanBeSearched` AND (`Vector3.Distance(LastKnownPosition, spot.HidePosition) <= 4.5f` OR `perception.TimeSinceSeen <= 3.0f` OR `flashlight.IsOn`).
   - Watcher transitions to `WatcherState.InspectingCloset`, stores `_inspectedSpot = spot`, and navigates to `InspectStandPoint` at `ApproachingSpeed * 1.2f` (`1.2 m/s`).
4. **Inspection Phase (`inspectClosetDuration = 5.5 s`, starts once `AgentArrived()` at `InspectStandPoint`):**
   - Watcher stops, rotates to face `_inspectedSpot.HidePosition`, sets Animator `IsInspectingCloset = true`, and fires `OnWatcherClosetInspectionStarted`.
   - Animation plays `Watcher_InspectCloset`, triggering `OnWatcherClosetScrape` events (metal claw scrape + `0.35` camera shake trauma).
5. **Resolution Branch A — Exposed (Failure):**
   - Triggered immediately during `InspectingCloset` (travel or inspection) if ANY of:
     - `Flashlight.IsOn == true` (light leaks through vents), OR
     - Player exits the closet (`!player.Hiding.IsHidden`), OR
     - Player emits a non-zero noise `>= 0.30` while hidden.
   - **Action:** Watcher fires `AttackTrigger`, plays `Ataque watcher.mp3`, forces `player.Hiding.Exit()` if still hidden, raises `OnWatcherPlayerCaught`, and calls `player.Health.Kill()`.
6. **Resolution Branch B — Survived (Climax Payoff):**
   - Player keeps `Flashlight.IsOn == false` and remains hidden for the full `5.5 s` inspection timer.
   - **Action:** Watcher raises `OnWatcherClosetInspectionSurvived(this, _inspectedSpot)`, plays a low exhale/rasp, displays subtle diegetic/subtitle cue via `GameplayEvents.Message("...")` (optional narrative hook for Flashback #3 / Crawler breathing), sets `IsInspectingCloset = false`, clears `_inspectedSpot`, and transitions to `WatcherState.Retreating` (retreating north/east out of the Hiding Alcove, `Z > 6.5`) → `Cooldown`.

---

## 3. URP Visual Corruption & Fear/Audio Integration

### 3.1. Existing Level -1 Post-Processing Baseline (`LevelMinus1_PostProcessProfile.asset`)
Inspected from `GlobalVolume_LevelMinus1_ArtDirection`:
- `Tonemapping`: ACES (`mode = 2`) — **must NOT be overridden**.
- `Vignette`: color `#101315` (`r=0.0627, g=0.0745, b=0.0824`), `intensity = 0.20`, `smoothness = 0.45`, `rounded = false`.
- `FilmGrain`: `type = Thin1 (0)`, `intensity = 0.16`, `response = 0.80`.
- `ColorAdjustments`: `postExposure = 1.1`, `contrast = 10`, `saturation = -18`.
- `ChromaticAberration`: **not present** in the base profile.

### 3.2. `WatcherVisualCorruption` Component Contract
Create `WatcherVisualCorruption : MonoBehaviour` (attached to `Watcher_Entity01` or a scene manager):
- **Non-Destructive URP Override:** Creates a runtime-only global `Volume` child (`isGlobal = true`, `priority = 10f`, `weight = 1f`, runtime `ScriptableObject.CreateInstance<VolumeProfile>()`) containing `ChromaticAberration`, `Vignette`, and `FilmGrain` overrides. **Never mutates `LevelMinus1_PostProcessProfile.asset` on disk.**
- **Smoothing:** `Mathf.MoveTowards` / `Exp` damping (`lerpSpeed = 6.0f` rising, `3.0f` recovering) so transitions feel psychological, never jarring snaps (except capture impact spike).

| `AttentionLevel` / `WatcherState` | `ChromaticAberration.intensity` | `Vignette.intensity` (`#101315`) | `Vignette.smoothness` | `FilmGrain.intensity` | Camera Shake Trauma (`GameplayEvents.RequestShake`) | Audio Drone Volume (`Estatica.mp3`) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **`Dormant` / `0.00`** | `0.00` | `0.20` *(base)* | `0.45` | `0.16` *(base)* | `0.00` | `0.00` |
| **`Low` (`0.15`)** | `0.06` | `0.24` | `0.44` | `0.20` | `0.00` | `0.08` |
| **`Medium` (`0.40`)** | `0.18` | `0.32` | `0.42` | `0.28` | `0.05` (every `2.5 s`) | `0.20` |
| **`High` (`0.70`) / `Exposed`** | `0.45` | `0.46` | `0.38` | `0.44` | `0.12` (every `1.2 s`) | `0.38` |
| **`Critical` (`0.90`) / `Aggressive`** | `0.72` | `0.56` | `0.35` | `0.56` | `0.22` (every `0.8 s`) | `0.50` |
| **`Chasing`** | `0.85` (floor `>= 0.55`) | `0.58` | `0.34` | `0.60` | `0.25` (pulse on footstep/proximity) | `0.55` |
| **`InspectingCloset`** | `0.35` + `0.15` pulse on scrape | `0.65` (claustrophobic choke) | `0.32` | `0.48` | `0.35` on `OnWatcherClosetScrape` | `0.42` |
| **Capture / `OnWatcherAttackHit`** | `1.00` (`0.35 s` spike) | `0.78` | `0.25` | `0.80` | `0.75` immediate | `0.65` |

### 3.3. `FearSystem` Integration
> **Codebase Gap Found:** `FearSystem.ScanEntities()` (`Assets/Scripts/Gameplay/Survival/FearSystem.cs:102`) currently only scans `FindObjectsByType<AIController>()`. Because `WatcherController` does not inherit from `AIController`, `FearSystem` currently ignores the Watcher completely!

**Required Update to `FearSystem.cs`:**
- In `ScanEntities()`, also scan `FindObjectsByType<WatcherController>(FindObjectsSortMode.None)` (ignoring `Dormant` and `Cooldown`).
- Distance & state mapping:
  - `Observing`, `Stalking`, `Repositioning`, `Approaching`, `Searching`, `LostTarget` within `entityFearDistance` (`10 m`): mark `_entityNear = true` (`+8.0/s` base fear; `+4.0/s` extra if `watcher.PlayerLookingAtWatcher`).
  - `Exposed`, `Aggressive`, `Chasing`, `InspectingCloset` within `14 m`: mark `_entityNear = true` with `1.5×` multiplier (`+12.0/s`), ensuring heavy breathing (`breathingSource`) and micro-shake escalate during pursuit and closet inspection.

### 3.4. `WatcherAudioController` Cues & Asset Bindings
Create `WatcherAudioController : MonoBehaviour` on `Watcher_Entity01` subscribing to `WatcherController` events and receiving Animation Events:

| Cue | Trigger Source | Existing Project Asset Path | Spatial / Pitch / Volume |
| :--- | :--- | :--- | :--- |
| **Attack / Capture Stinger** | `OnWatcherAttackHit` & `OnWatcherPlayerCaught` | `Assets/RESOURCES/Audios/Ataques/Ataque watcher.mp3` | 2D (`spatialBlend = 0`), pitch `1.0`, volume `0.95` |
| **Heavy Footstep** | Animation Event `OnWatcherFootstep` | `Assets/RESOURCES/Audios/sonidos de ambiente/Caminar concreto.mp3` (fallback `Metal caminar.mp3`) | 3D (`spatialBlend = 1`, min `2 m`, max `18 m`), pitch `0.68–0.78` (deep 2.65 m stride), volume `0.45` (stalk) / `0.85` (chase) |
| **Closet Scrape / Impact** | Animation Event `OnWatcherClosetScrape` | `Assets/RESOURCES/Audios/sonidos de ambiente/Golpear puerta.mp3` | 3D (`spatialBlend = 1`, min `1 m`, max `12 m`), pitch `0.72`, volume `0.80` |
| **Gaze Corruption Drone** | Continuous (`AttentionLevel` + proximity) | `Assets/RESOURCES/Audios/sonidos de ambiente/Estatica.mp3` | 2D loop (`spatialBlend = 0`), pitch `Lerp(0.75, 1.15, attention)`, volume `0.0 → 0.55` |
| **Stalk / Closet Rasp** | `OnWatcherBecameAggressive`, `OnWatcherClosetInspectionStarted` | `Assets/RESOURCES/Audios/sonidos de ambiente/Agitado.mp3` / `Suspiro.mp3` | 3D (`spatialBlend = 1`, max `14 m`), pitch `0.62`, volume `0.55` |

---

## 4. Strict Level -1 Confinement (`Nivel-1_Laboratorios.unity`)

### 4.1. Exact Level -1 World Bounds & Exclusion Zones
Derived directly from `Nivel-1_Laboratorios.unity` and `level-1_layout.json` (`dimensions_m: [42.0, 3.3, 24.2]`, `ceiling_height_m: 3.3`):

Create `WatcherTerritoryBounds : MonoBehaviour` (attached to `Watcher_Entity01` or referenced by `WatcherController`):
- **Allowed Main Floor AABB (`allowedBounds`):**
  - `min = (0.35, -0.50, 2.00)`
  - `max = (41.30, 1.20, 22.15)`
  - `center = (20.825, 0.35, 12.075)`, `size = (40.95, 1.70, 20.15)`
- **Mandatory Exclusion Volumes (`exclusionBounds`):**
  1. **Dynamic `FloorTransitionTrigger` Auto-Discovery:** On `Awake()`, find all `FloorTransitionTrigger` components in the scene and add their `BoxCollider.bounds` expanded by `(2.0, 1.0, 2.0)` (`+1.0 m` XZ, `+0.5 m` Y on each side).
     - Specifically excludes `Trigger_Stairs_To_Level0` at `(22.10, 3.90, 23.65)` (`size = (2.40, 2.20, 1.20)`, target `Nivel0_Administracion`).
     - Automatically excludes any future Level -2 `FloorTransitionTrigger` added near `Bulkhead_SectorC_08F` (`(41.68, 0.0, 4.0)`).
  2. **Staircase Ascent Box:** `min = (20.50, 0.45, 20.20)`, `max = (23.70, 5.50, 24.50)` — prevents the Watcher from ever walking up the central stairs (`Y > 0.45`) even though `RuntimeNavMeshBuilder` has `agentSlope = 45°`.
- **Runtime Enforcement:**
  - `WatcherController.IsValidNavPoint()` and `SetDestination()` MUST reject any candidate where `!territory.IsPointAllowed(hit.position)`.
  - Hard fail-safe in `WatcherController.LateUpdate()`: if `territory != null && !territory.IsPointAllowed(transform.position)`, clamp to `territory.ClampToAllowedPoint(transform.position)` and `NavMesh.SamplePosition` + `agent.Warp(...)`.

### 4.2. Closed `InteractableDoor` Confinement (`NavMeshObstacle` Carving)
> **Scene Gotcha Found:** `RuntimeNavMeshBuilder` runs at `DefaultExecutionOrder(-500)` and collects all `PhysicsColliders` in `boundsSize = (120, 40, 120)`. Currently, the 28 `InteractableDoor`s have **no `NavMeshObstacle`**, meaning doors that start closed are permanently baked into the static NavMesh as solid walls (blocking the Watcher even after opened), while doors that start open never block the Watcher when closed!

**Required Fix:**
1. **`RuntimeNavMeshBuilder.cs`:** Before `NavMeshBuilder.CollectSources(...)`, temporarily collect `NavMeshBuildMarkup` entries with `ignoreFromBuild = true` for every `InteractableDoor` root transform (so door leaves are never baked into the static floor NavMesh).
2. **`InteractableDoor.cs`:** Ensure a `NavMeshObstacle` component on the door leaf (or pivot, matching the leaf `BoxCollider` center & size) with:
   - `shape = NavMeshObstacleShape.Box`
   - `carving = true`, `carveOnlyStationary = true`, `carvingMoveThreshold = 0.1f`, `carvingTimeToStationary = 0.15f`
   - Enabled when `!isOpen` (`Mathf.Abs(_currentAngle) < 35f`), disabled when `isOpen` (`TryOpen` disables carving; `Close` re-enables carving once door swings shut).
   - *Note:* The 13 ajar doors in Level -1 (`openAngle = 14°–28°`, including `Door_HidingAlcove` at `28°`) have `isOpen == false` at start; they block the Watcher until fully opened by the player, allowing the player to slam a door behind them during the Chapter 2 chase.

### 4.3. 2.65 m Watcher Dimensions & Level -1 Doorway Clearance Audit
> **CRITICAL DOORWAY CLEARANCE GOTCHA:**
> All 28 doors in `Nivel-1_Laboratorios.unity` use `PPuertaMetal.obj` with `scale.y = 1.0`. Measured OBJ bounds:
> - **Doorway Height:** **`2.220 m`** (`Y ∈ [0.000, 2.220]`; also confirmed by `LevelMinus1LabMapBuilder.cs` line 210 carving `Door_BSL3_Mid` to `maxY = 2.22f`).
> - **Doorway Width:** **`1.01 m – 1.14 m`** (`1.054 m × scale.x`, where `scale.x ∈ [0.96, 1.08]`).
> - **Room Ceiling Height:** **`3.30 m`**.
> - **Redesigned Watcher Height:** **`2.65 m`** (`0.43 m` taller than the doorway lintels!).

**Required Component Dimensions (to prevent broken NavMesh doorways while preserving the 2.65 m silhouette):**

| Component | Property | Exact Value | Reason |
| :--- | :--- | :--- | :--- |
| **`RuntimeNavMeshBuilder`** | `agentHeight` | **`1.85 m`** *(strictly `<= 2.10 m`)* | **DO NOT set to `2.65 m`** — any value `>= 2.22 m` disconnects every doorway in Level -1! |
| **`RuntimeNavMeshBuilder`** | `agentRadius` | **`0.35 m`** | `diameter = 0.70 m < 1.01 m` narrowest doorway (`0.155 m` clearance per side). |
| **`NavMeshAgent`** (`Watcher_Entity01`) | `height` / `radius` / `baseOffset` | **`2.10 m`** / **`0.35 m`** / **`0.00 m`** | Strictly `< 2.22 m` lintel height so agent traversal and avoidance never stall at doors. |
| **`NavMeshAgent`** (`Watcher_Entity01`) | `angularSpeed` / `acceleration` / `stoppingDistance` | `180°/s` / `8.0` / `0.50 m` | Responsive turning in narrow lab corridors (`2.0 m` wide). |
| **`CapsuleCollider`** (`Watcher_Entity01`) | `height` / `radius` / `center` | **`2.55 m`** / **`0.32 m`** / **`(0, 1.275, 0)`** | Matches full 2.65 m silhouette for `IsBeingObserved` gaze raycasts. Kinematic `Rigidbody` ensures `NavMeshAgent` is never physically snag-blocked by door lintels. |
| **`Eye` Transform** (`Watcher_Entity01/Eye`) | `localPosition` | **`(0, 2.38, 0.12)`** | Anatomically accurate head eye-level on the 2.65 m rig (up from legacy `1.05 m`). `WatcherPerception` falls back to chest (`Y = 1.65 m`) if `Eye` is blocked by a `2.22 m` doorway lintel. |
| **Visual Rig (`watcher-animator`)** | Head clearance in locomotion | Stoop/lean head to `~2.15 m` in `StalkWalk`, `ApproachCreep`, `ChaseSprint` | Visually clears `2.22 m` doorframes naturally while towering to full `2.65 m` in `Idle`, `Observe`, and `AggressiveThreat`. |

### 4.4. Scene Gotchas Discovered in `Nivel-1_Laboratorios.unity`
1. **Immediate-Spawn Activation Mismatch:** In `Nivel-1_Laboratorios.unity`, `Trigger_L1_WatcherChase` is currently at `(22.10, 1.30, 18.60)` — directly on top of `Spawn_FromLevel0_Stairs` `(22.10, 0.05, 18.60)` — whereas `level-1_layout.json` authored it in the North Corridor at `(11.50, 1.30, 17.80)`. Meanwhile `Watcher_Entity01` is at `(21.00, 0.00, 21.00)` (inside the stairwell vestibule footprint). `watcher-integrator` should verify whether to keep the vestibule spawn or relocate `Watcher_Entity01` to the North Corridor sightline `(11.50, 0.00, 17.80)` (inside `WatcherTerritoryBounds`, outside the staircase exclusion zone).
2. **Legacy Prefab Dimensions:** `Assets/Prefabs/Watcher.prefab` still has `CapsuleCollider.height = 1.16`, `NavMeshAgent.height = 1.16`, `Eye.y = 1.05`, and `WatcherAnimationController` driving procedural bob/sway on a static OBJ. All must be updated for the 2.65 m rigged Watcher.
3. **Unnamed Layer 8:** `Watcher_Entity01` in the scene has `m_Layer: 8`, which is unnamed in `ProjectSettings/TagManager.asset`. Leave `obstacleMask = ~0` or move `Watcher_Entity01` to `Default (0)` if needed; ensure gaze raycasts hit it cleanly.

---

## 5. Animator & Rig Contract (for `watcher-animator` and `watcher-integrator`)

### 5.1. Rig & Root Motion Rules
- **Height:** `2.65 m` standing upright (feet at `Y = 0.00`, crown at `Y = 2.65`, eyes at `Y = 2.38`).
- **Apply Root Motion:** **`false`** on `Animator` — `NavMeshAgent` is the sole owner of world-space translation/rotation.
- **Procedural Fallback Guard:** `WatcherAnimationController.cs` MUST automatically yield (skip `LateUpdate` bob/sway) whenever `Animator` has an active `runtimeAnimatorController` with bound skeletal clips, so procedural transforms never fight the rig.

### 5.2. Required Animation Clips (10 Clips)

| # | Clip Name | Loop | Target Duration | Target Animator State | Motion & Silhouette Notes |
| :-: | :--- | :---: | :---: | :--- | :--- |
| 1 | `Watcher_Idle` | `true` | `3.2 s` | `Idle` (Default) | Full `2.65 m` height; faint ribcage heave, elongated fingers twitching (`Dormant`, `Cooldown`). |
| 2 | `Watcher_Observe` | `true` | `3.6 s` | `Observe` | Unnaturally still torso, slow 15°–25° head tilt locking onto Daniel (`Observing`). |
| 3 | `Watcher_StalkWalk` | `true` | `1.6 s` | `StalkWalk` | Long-limbed creeping stride, slight forward stoop (`~2.20 m` head height) (`Stalking`, `Repositioning`, `LostTarget`). |
| 4 | `Watcher_ApproachCreep` | `true` | `1.4 s` | `ApproachCreep` | Deep predatory hunch, arms trailing low; scales smoothly with `MovementSpeed` when player's back is turned (`Approaching`). |
| 5 | `Watcher_ExposedFreeze` | `true` | `1.2 s` | `Exposed` | Abrupt halt when stared at; rigid spine, erratic head/shoulder vibration (`Exposed`). |
| 6 | `Watcher_AggressiveThreat` | `true` | `1.8 s` | `Aggressive` | Rears up to full `2.65 m`, arms splayed wide, head snapping toward player (`Aggressive`). |
| 7 | `Watcher_ChaseSprint` | `true` | `0.75 s` | `Chase` | Terrifying loping sprint, torso pitched forward (`~2.15 m` head clearance for `2.22 m` doorways) (`Chasing`). |
| 8 | `Watcher_SearchScan` | `true` | `2.4 s` | `Search` | Prowling walk with sweeping head/neck scans left-right (`Searching`). |
| 9 | `Watcher_InspectCloset` | `true` | `2.8 s` | `InspectCloset` | Hunched to `~1.75 m` peering into locker vents, long claws scraping metal door (`InspectingCloset`). |
| 10 | `Watcher_Retreat` | `true` | `1.1 s` | `Retreat` | Rapid slinking withdrawal back into corridor shadows (`Retreating`). |
| *(10b / One-Shot)* | `Watcher_AttackLunge` | `false` | `0.95 s` | `AttackLunge` | Violent forward two-handed lunge/grab triggered via `AttackTrigger` on capture or closet exposure. *(Note: if keeping strictly 10 clips, `Watcher_SearchScan` can blend `Watcher_StalkWalk` with head-scan or be the 10th clip alongside `Watcher_AttackLunge` — **recommended canonical 10 clips:** `Idle`, `Observe`, `StalkWalk`, `ApproachCreep`, `ExposedFreeze`, `AggressiveThreat`, `ChaseSprint`, `InspectCloset`, `Retreat`, `AttackLunge`, with `IsSearching` driving `StalkWalk` at `0.85×` speed + `TwitchTrigger` head-scans!)* |

### 5.3. Required Animator Parameters (11 Parameters)

| Parameter Name | Type | Default | Driven By (`WatcherController.UpdateAnimator()`) |
| :--- | :---: | :---: | :--- |
| `IsMoving` | `Bool` | `false` | `speed > 0.05f` |
| `MovementSpeed` | `Float` | `0.0` | `agent.velocity.magnitude` (normalized or m/s) |
| `IsObserving` | `Bool` | `false` | `_state == WatcherState.Observing` |
| `IsExposed` | `Bool` | `false` | `_state == WatcherState.Exposed` |
| `IsAggressive` | `Bool` | `false` | `_state == WatcherState.Aggressive` |
| `IsChasing` | `Bool` | `false` | `_state == WatcherState.Chasing` |
| `IsSearching` | `Bool` | `false` | `_state == WatcherState.Searching \|\| _state == WatcherState.LostTarget` |
| `IsInspectingCloset` | `Bool` | `false` | `_state == WatcherState.InspectingCloset` |
| `IsRetreating` | `Bool` | `false` | `_state == WatcherState.Retreating` |
| `AttackTrigger` | `Trigger` | — | Fired on `TryCapture` success and `InspectingCloset` exposure |
| `TwitchTrigger` | `Trigger` | — | Fired periodically (`3–7 s`) in `Observing`/`Exposed`/`Searching`, and on `DirectStare` onset |

### 5.4. Required Animation Events (3 Methods)
All 3 methods must exist on a `MonoBehaviour` on the same `GameObject` as the `Animator` (e.g., `WatcherAudioController` or `WatcherAnimationEvents` forwarding to `WatcherAudioController` & `WatcherVisualCorruption`):

| Method Name | Placed On Clips | Timing (Normalized / Seconds) | Runtime Effect |
| :--- | :--- | :--- | :--- |
| `OnWatcherFootstep()` | `Watcher_StalkWalk`, `Watcher_ApproachCreep`, `Watcher_ChaseSprint`, `Watcher_Retreat` | Left & right foot-plant frames (`~0.25`, `~0.75`) | Plays pitched-down 3D footstep (`Caminar concreto.mp3`); adds `0.06` shake trauma during `Chasing` within `8 m`. |
| `OnWatcherAttackHit()` | `Watcher_AttackLunge` | Impact frame (`~0.40` / `0.38 s`) | Plays `Ataque watcher.mp3` (2D), triggers `0.75` camera shake trauma and `1.0` chromatic aberration spike. |
| `OnWatcherClosetScrape()` | `Watcher_InspectCloset` | Claw-drag frames (`~0.32` / `0.9 s`, `~0.75` / `2.1 s`) | Plays pitched-down `Golpear puerta.mp3` at closet position, triggers `0.35` shake trauma and vignette pulse. |

---

## 6. PlayMode Test Matrix (`Assets/Tests/PlayMode/Watcher/WatcherPlayModeTests.cs`)

### 6.1. Existing Tests (MUST Remain Passing — 6/6)
1. `ActivationMovesOnlyFromDormantToObserving`
2. `AttentionAccumulatesAndDecaysWithoutResettingOnShortGap` *(protected by `_playerLooking` → `EffectiveGazeZone` seam)*
3. `ExistingFootstepSystemPublishesHearableNoiseWithoutAudioClips`
4. `PlayerAttentionRequiresCameraLineOfSight`
5. `SoundStimulusStoresItsPositionAsLastKnownPosition`
6. `CaptureKillsPlayerAtMostOnce`

### 6.2. New PlayMode Tests to Add (10 New Tests)

| # | Test Method Name | What It Verifies | Pass Criteria |
| :-: | :--- | :--- | :--- |
| 7 | `GazeZonesClassifyDirectStarePeripheralAndNotLooking` | Camera yaw at `0°` (`DirectStare`), `35°` (`Peripheral`), `75°` (`NotLooking`), and occluded at `0°` (`NotLooking`). | `perception.CurrentGazeZone` matches each expected `WatcherGazeZone`. |
| 8 | `PeripheralGazeCapsAttentionBelowMediumWhileDirectStareEscalates` | Tick `WatcherAttentionSystem` under `Peripheral` for `15 s`, then under `DirectStare` for `5 s`. | Under `Peripheral`, `AttentionLevel <= 0.38f` (`Band == Low`); under `DirectStare`, `AttentionLevel >= 0.70f` (`Band >= High`). |
| 9 | `BackTurnedAppliesOnePointFiveSpeedMultiplierInStalkingAndApproaching` | Compare computed movement speed when `EffectiveGazeZone == NotLooking` vs `Peripheral`. | `NotLooking` speed equals `baseSpeed * 1.5f` (`1.8 m/s` Stalking, `1.5 m/s` Approaching). |
| 10 | `FlashlightOffReducesPlayerVisibilityInDarkness` | Compare `WatcherPerception.VisibilityFactor` with `Flashlight.IsOn == false` vs `true` under low ambient (`0.1f`). | Dark/Off `VisibilityFactor <= 0.65f`; On `VisibilityFactor >= 1.2f`. |
| 11 | `ClosetClimaxSurvivesWhenFlashlightOffAndQuiet` | Transition Watcher from `Chasing` while player is hidden in `HidingSpot` (`CanBeSearched = true`, `Flashlight.IsOn = false`). Advance `inspectClosetDuration`. | Watcher enters `InspectingCloset`, does NOT kill player, raises `OnWatcherClosetInspectionSurvived`, transitions to `Retreating`. |
| 12 | `ClosetClimaxExposesAndCapturesPlayerWhenFlashlightOn` | Same setup as #11, but `Flashlight.IsOn == true` during `InspectingCloset`. | Immediate exposure: `OnWatcherPlayerCaught` fires once, `player.Health.IsAlive == false`. |
| 13 | `TerritoryBoundsRejectsFloorTransitionsAndStaircaseAscent` | Test `WatcherTerritoryBounds.IsPointAllowed` against Level -1 floor center `(20, 0, 12)`, `Trigger_Stairs_To_Level0` `(22.1, 3.9, 23.65)`, staircase mid `(22.1, 1.5, 22.0)`, and out-of-bounds `(45, 0, 10)`. | Floor center returns `true`; transition trigger, staircase, and out-of-bounds all return `false`. |
| 14 | `InteractableDoorTogglesNavMeshObstacleCarvingWithOpenState` | Create `InteractableDoor` closed → open (`TryOpen`) → close (`Close`). | `NavMeshObstacle.enabled == true && carving == true` when closed; `enabled == false` when open. |
| 15 | `VisualCorruptionScalesUrpOverridesWithoutMutatingBaseProfile` | Drive `WatcherVisualCorruption` from `AttentionLevel = 0` to `0.95` alongside a mock base `VolumeProfile`. | Runtime volume `ChromaticAberration`, `Vignette` (`#101315`), and `FilmGrain` scale per Section 3.2 table; base profile values remain untouched. |
| 16 | `FearSystemDetectsActiveWatcherControllerProximity` | Place active (`Chasing`) `WatcherController` within `8 m` of player with `FearSystem` and tick update. | `FearSystem.FearNormalized` increases above `0` (verifying `WatcherController` scan fix). |
