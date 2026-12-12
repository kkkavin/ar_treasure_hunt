# AR Treasure Hunt — Session Handoff

**Last Updated:** 2026-12-12  
**Unity Version:** `2022.3.62f3`  
**Target Platform:** Android (ARCore via Unity AR Foundation `5.2.2`, New Input System `1.14.0`)

---

## 1. Completed Modules

### Legacy Marker SDK Cleanup
- Removed `com.ptc.vuforia.engine` (`11.4.4`) from `Packages/manifest.json` and deleted `Packages/com.ptc.vuforia.engine-11.4.4.tgz`.
- Removed `Assets/Editor/Migration/`, `Assets/Editor/Vuforia/`, `Assets/Resources/VuforiaConfiguration.asset`, `Assets/StreamingAssets/Vuforia/`.
- Removed `Assets/Game2/Basketball/Store/MarioParadiso/BasketballRing/Materials/CameraFocusController.cs` (`using Vuforia;` dependency).

### Step 2: Core Scaffold (`Assets/_Project/Scripts/`)
- **Assembly Definitions:**
  - `Assets/_Project/Scripts/Core/ARTreasureHunt.Core.asmdef` (`ARTreasureHunt.Core`)
  - `Assets/_Project/Scripts/UI/ARTreasureHunt.UI.asmdef` (`ARTreasureHunt.UI`)
- **Contracts & Data Models (`ARTreasureHunt.Core`):**
  - `HuntState.cs`: `SetupMode` → `Handoff` → `SearchingNode` → `PlayingMiniGame` → `NodeVictory` → `HuntComplete`
  - `PlaneAlignmentRequirement.cs`: `Horizontal` | `Vertical`
  - `IMiniGame.cs`: `Initialize(Transform anchorTransform, Action onWin, Action onFail)`, `StartGame()`, `Cleanup()`
  - `MiniGameCapabilities.cs`: `IPausableMiniGame` (for tracking-loss pause/resume), `IScorableMiniGame` (optional bonus score)
  - `MiniGameData.cs`: ScriptableObject registry (`gameName`, `description`, `icon`, `requiredPlaneAlignment`, `gamePrefab`, `spawnScale`, `baseScoreReward`) with Editor `OnValidate()` check
  - `TreasureNode.cs`: Runtime spatial node state (`ARAnchor`, `AnchorTransform`, `MiniGameData`, `TextHint`, in-memory `Texture2D CluePhoto`, setup beacon, `Dispose()`)
  - `TreasureChestReward.cs`: Final AR Treasure Chest animation & total time/score summary presenter
- **Controllers (`ARTreasureHunt.Core` & `ARTreasureHunt.UI`):**
  - `HuntManager.cs`: FSM orchestrator, 3–5 node validation, persistent `ARSession` + `ARSession.stateChanged` tracking-loss pause/resume, mini-game lifecycle, reward chest spawning
  - `AnchorPlacementController.cs`: Alignment-filtered `ARRaycastManager` / `ARPlaneManager` reticle + `ARAnchorManager.AttachAnchor` placement, plus `#if UNITY_EDITOR` floor/wall mock raycast fallback
  - `ProximityGazeScanner.cs`: 1.5m–2.0m proximity + ≤20° camera gaze lock for 1.5s + Hot/Cold radar telemetry (`Cold`, `Warm`, `Hot`, `GazeLocking`)
  - `CluePhotoCaptureService.cs`: In-memory downscaled `Texture2D` clue snapshot (never passed to image tracking)
  - `HuntEditorMockRig.cs`: `#if UNITY_EDITOR` desktop camera & hotkey simulator
  - `HuntHUDController.cs`: Event-driven UI presenter for all 6 FSM panels + `"Pan slowly to resume tracking"` overlay

### Compile Verification
- Compiled `ARTreasureHunt.Core`, `ARTreasureHunt.UI`, `ARTreasureHunt.Maze`, `ARTreasureHunt.Basketball` (for both `UNITY_EDITOR` and Player builds), `ARTreasureHunt.Editor`, and legacy `Assets/Game*` scripts via Unity `2022.3.62f3` Roslyn (`csc.dll`): **0 errors, 0 warnings**.

### Step 3b: Basketball Mini-Game Port (`Assets/_Project/MiniGames/Basketball/`)
- **Preserved GUIDs:** Moved `ball.cs` and `HoopScore.cs` with `.meta` files into `Assets/_Project/MiniGames/Basketball/Scripts/` (`ARTreasureHunt.Basketball.asmdef`).
- **Refactored for Vertical Wall Anchors & `IMiniGame`:**
  - `BasketballMiniGame.cs`: Implements `IMiniGame`, `IPausableMiniGame`, and `IScorableMiniGame` (`+75` accuracy bonus). Attaches `ball` to `Camera.main` on `StartGame()` and explicitly destroys it on `Cleanup()` so nothing leaks onto the camera rig.
  - `ball.cs`: Uses anchor-relative Y reset threshold (`environmentParent.position.y + resetYThreshold`) + 4.0s flight timeout fallback, ignores UI pointer hits, supports pause/resume velocity preservation, and adds `#if UNITY_EDITOR` `Space` hotkey for desktop shooting tests.
  - `HoopScore.cs`: Detects ball via `GetComponentInParent<ball>()` (with `"ball"` tag fallback), filters upward net bounces, prevents double-triggering via cooldown, and notifies `BasketballMiniGame` at `winCondition = 3`.
- **Editor Builder:** Added **AR Treasure Hunt → Step 3b - Build Basketball Prefab & Data** (`Vertical` plane alignment).

### Step 3a: Maze Mini-Game Port (`Assets/_Project/MiniGames/Maze/`)
- **Preserved GUIDs:** Moved `PlayerController.cs`, `GhostSliding.cs`, `DualTrigger.cs`, `PowerPellet.cs`, `MazeGameManager.cs`, `Level 1.prefab`, and `Level 2.prefab` with their `.meta` files into `Assets/_Project/MiniGames/Maze/` (`ARTreasureHunt.Maze.asmdef`).
- **Refactored for Markerless AR & `IMiniGame`:**
  - `MazeMiniGame.cs`: Implements `IMiniGame`, `IPausableMiniGame`, and `IScorableMiniGame` (no-retry bonus `+50`). Spawns Level 1 → Boss transition → Level 2 → Win without mutating global `Time.timeScale` so AR tracking stays alive.
  - `PlayerController.cs`: Bound directly via `BindMiniGame()` (removes fragile `FindWithTag("GameController")`), moves in anchor-local XZ space, supports both mobile `OnScreenStick` (`<Gamepad>/leftStick`) and Editor Arrow keys, and pauses cleanly on tracking loss.
  - `GhostSliding.cs`, `PowerPellet.cs`, `DualTrigger.cs`: Added pause gating, fixed `Time.fixedDeltaTime` pellet rotation, and single-shot trigger guard.
- **Editor Builder:** `Assets/_Project/Editor/MiniGamePrefabBuilders.cs` adds menu item **AR Treasure Hunt → Step 3a - Build Maze Prefab & Data**.

---

## 2. Manual Unity Editor & Inspector Wiring Steps

### A. Project Settings Verification (One-Time)
1. Focus the Unity Editor window to reimport assets and regenerate `.meta` files for `Assets/_Project/`.
2. Open **Edit → Project Settings → XR Plug-in Management → Android** and ensure **ARCore** is checked (also verify `Assets/XR/XRGeneralSettings.asset` is valid—if it still shows as a Git LFS pointer, run `git lfs pull` or re-enable XR Plug-in Management).
3. In **Edit → Project Settings → Tags and Layers**, add tag `ball` (needed later for Step 3b Basketball `HoopScore`).

### B. Main Scene Hierarchy (`Assets/_Project/Scenes/TreasureHunt_Main.unity`)
Create a new scene and add:

1. **`AR Session`** (`GameObject → XR → AR Session`):
   - Components: `ARSession`, `ARInputManager`.
2. **`XR Origin`** (`GameObject → XR → XR Origin (Mobile AR)`):
   - Components on root: `XROrigin`, `ARPlaneManager`, `ARRaycastManager`, `ARAnchorManager`.
   - Child **`Camera Offset` → `Main Camera`** (tag `MainCamera`): `Camera`, `AudioListener`, `ARCameraManager`, `ARCameraBackground`, `TrackedPoseDriver` (Input System).
   - **Important:** Assign a default `ARPlane` visualizer prefab to `ARPlaneManager.planePrefab` (e.g., Unity's default AR Plane debug prefab) so detected planes render during `SetupMode`.
3. **`HuntSystem`** (Empty GameObject) with components:
   - `HuntManager`:
     - `Ar Session` ← `AR Session` (`ARSession`)
     - `Ar Camera` ← `Main Camera` (`Camera`)
     - `Placement Controller` ← `HuntSystem` (`AnchorPlacementController`)
     - `Gaze Scanner` ← `HuntSystem` (`ProximityGazeScanner`)
     - `Clue Photo Service` ← `HuntSystem` (`CluePhotoCaptureService`)
     - `Available Mini Games` ← Add `MiniGameData` assets (created in Step 3)
     - `Treasure Chest Prefab` ← Chest prefab with `TreasureChestReward` (optional; falls back to primitive if unset)
   - `AnchorPlacementController`:
     - `Ar Raycast Manager` ← `XR Origin` (`ARRaycastManager`)
     - `Ar Plane Manager` ← `XR Origin` (`ARPlaneManager`)
     - `Ar Anchor Manager` ← `XR Origin` (`ARAnchorManager`)
     - `Ar Camera` ← `Main Camera` (`Camera`)
     - `Placement Reticle Prefab` / `Setup Beacon Prefab` ← Optional prefabs (beacon falls back to sphere if unset)
   - `ProximityGazeScanner`:
     - `Ar Camera` ← `Main Camera` (`Camera`)
   - `CluePhotoCaptureService`:
     - `Hud Groups To Hide During Capture` ← Root `CanvasGroup` on HUD Canvas
   - `HuntEditorMockRig`:
     - `Hunt Manager`, `Placement Controller`, `Gaze Scanner` ← `HuntSystem`
     - `Camera Rig Transform` ← `Main Camera` transform (when testing in Editor without XR Simulation)
4. **`HuntCanvas`** (`Canvas` + `CanvasScaler` + `GraphicRaycaster` + `CanvasGroup`) + **`EventSystem`** (`InputSystemUIInputModule`):
   - Attach `HuntHUDController` and wire:
     - `Hunt Manager`, `Gaze Scanner` ← `HuntSystem`
     - State Panels: `SetupPanel`, `HandoffPanel`, `SearchingPanel`, `MiniGameHudPanel`, `NodeVictoryPanel`, `HuntCompletePanel`, `TrackingLostOverlay`
     - Setup Widgets: `nodeCounterText`, `selectedGameText`, `hintInputField`, `cluePhotoPreview` (`RawImage`), `startHandoffButton`
     - Seeker Widgets: `activeHintText`, `seekerCluePhotoImage` (`RawImage`), `radarZoneText`, `distanceText`, `radarHeatBar` (`Image` Filled), `gazeProgressRing` (`Image` Radial360)
     - Status Widgets: `miniGameTitleText`, `victorySummaryText`, `finalResultsText`, `trackingLostText`, `toastStatusText`
   - Wire UI Buttons:
     - Game select buttons → `HuntHUDController.OnSelectGameButton(0/1/2)`
     - Capture Clue button → `HuntHUDController.OnCaptureCluePhotoClicked()`
     - Undo Node button → `HuntHUDController.OnUndoLastNodeClicked()`
     - Start Handoff button → `HuntHUDController.OnStartHandoffClicked()`
     - Player 2 Ready button → `HuntHUDController.OnConfirmHandoffClicked()`
     - Play Again button → `HuntHUDController.OnRestartHuntClicked()`

---

## 3. Desktop Editor Mock Controls (`#if UNITY_EDITOR`)
- **Move / Look:** Hold **Right Mouse Button** + **WASD / Q / E**
- **Select Mini-Game:** Keys **`1`**, **`2`**, **`3`**
- **Place Mock Anchor:** Left-click on floor/wall or press **`P`**
- **Capture Clue Photo:** Press **`C`**
- **Advance Setup → Handoff → Seeker:** Press **`H`**
- **Warp Near Active Node (Seeker):** Press **`M`**
- **Hold Gaze Lock (1.5s):** Hold **`G`**
- **Toggle Simulated Tracking Loss:** Press **`T`**

---

## 4. Step 3a Inspector & Prefab Wiring (Maze)
1. Focus Unity Editor and wait for script compilation to finish (verify **0 errors** in Console).
2. In the Unity top menu, click **AR Treasure Hunt → Step 3a - Build Maze Prefab & Data** to generate:
   - `Assets/_Project/MiniGames/Maze/Prefabs/MazeMiniGame.prefab` (self-contained `MazeMiniGame` + `BoardRoot` + `MazeCanvas` with `OnScreenStick`, `GameOverPanel`, `BossPanel`, `WinPanel`, and no `ARCamera`/`EventSystem`).
   - `Assets/_Project/ScriptableObjects/MazeData.asset` (`MiniGameData` configured for `Horizontal` plane alignment).
3. On your main scene's `HuntManager` Inspector, add `MazeData.asset` to **Available Mini Games** (index `0`).
4. *(Optional)* Adjust `Spawn Scale` on `MazeData.asset` if you want the tabletop maze larger or smaller (`Level 1`/`Level 2` prefabs default to `0.02` local scale).

## 5. Step 3b Inspector & Prefab Wiring (Basketball)
1. Focus Unity Editor and confirm **0 Console errors**.
2. Click **AR Treasure Hunt → Step 3b - Build Basketball Prefab & Data** to generate:
   - `Assets/_Project/MiniGames/Basketball/Prefabs/BasketballMiniGame.prefab` (wall-mounted hoop oriented for `Vertical` anchors + `BasketballBall` + `BasketballCanvas`).
   - `Assets/_Project/ScriptableObjects/BasketballData.asset` (`MiniGameData` configured for `Vertical` plane alignment).
3. On `TreasureHunt_Main.unity` → `HuntManager` → **Available Mini Games**, add `BasketballData.asset` (index `1`).
4. **Important `TreasureHunt_Main.unity` Wiring Still Needed:**
   - Replace `StandaloneInputModule` on `EventSystem` with `InputSystemUIInputModule`.
   - Assign `ARPlaneManager.m_PlanePrefab` on `XR Origin (Mobile AR)`.
   - Wire `HuntSystem` (`HuntManager`, `AnchorPlacementController`, `ProximityGazeScanner`, `HuntEditorMockRig`) and `HuntCanvas` (`HuntHUDController`) Inspector references per Section 2B.

## 6. Next Actions
1. **Commit Step 3b Checkpoint** in Git once Unity generates `.meta` files.
2. **Step 3c — Archery Mini-Game Port (`Vertical`):** Consolidate duplicate managers and port `Assets/Game3/Archery/` into `Assets/_Project/MiniGames/Archery/` implementing `IMiniGame` + `IPausableMiniGame`, create `ArcheryData.asset` (`Vertical`), verify zero errors.
