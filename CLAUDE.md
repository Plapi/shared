# Shared package (`com.adrian.shared`)

Reusable Unity code shared across my projects. Lives in its own repo (github.com/Plapi/shared) and is added to each project as a git submodule at `Packages/com.adrian.shared` (embedded package).

## Module rules

- One folder per module: `Runtime/<Module>/`, namespace `com.Plapamaru.Shared.<Module>`.
- Core assembly `Shared` (`Runtime/Shared.asmdef`) has **no** third-party or optional-package references. Anything needing UniTask, Newtonsoft, DOTween, uGUI or the Input System gets its own small asmdef (e.g. `Shared.UniTask`) inside its module folder.
- Editor-only code goes under `Editor/<Module>/` (assembly `Shared.Editor`) and uses the module's namespace — never a `...Shared.Editor` namespace, it would shadow `UnityEditor.Editor`. Editor-only members of runtime components stay in the runtime file under `#if UNITY_EDITOR` so game code can still call them.
- Commit the `.meta` files Unity generates; projects rely on their GUIDs.
- Components that old projects have on scenes/prefabs: reuse the old script GUID in the new `.meta` (check `grep guid <old>.cs.meta`) and keep renamed fields readable with `[FormerlySerializedAs("oldName")]`, so references and values survive migration.
- Update the module list in `README.md` when adding a module.

## Code style

- Allman braces, 4-space indent, `_camelCase` private fields, file ends with a newline, no BOM.
- No comments or doc summaries unless truly necessary.
- Prefer `IReadOnlyList<T>` / `IList<T>` parameters over concrete arrays/lists.

## Importing a module from an old project

Sources are the sibling repos in the same GitHub folder: `townbuilder/Assets/Plugins` and `lanes/Assets/Plugins`. Where both have a module, townbuilder's copy is newer (namespaced, asmdefs) and is the base.

1. Read both copies; check what other code uses (`grep` usages in both projects) before renaming anything.
2. Port into `Runtime/<Module>/`, change the namespace, clean up, fix obvious bugs, drop what Unity already provides. Renames are fine — old projects migrate when they adopt the package.
3. Verify in the host project with the editor open: `unity recompile .` (no rows = no errors). For logic changes, sanity-check with `unity cmd script eval --file <check.cs>`.
4. Commit inside the submodule (message = module name), then the host project commits the new submodule pointer.

## Status

All modules from the old projects are imported; the module list and APIs are in `README.md`.

Never import: paid Asset Store code (OSA, MantisLOD), vendored third-party libs (DOTween, UniTask, JsonFX, ParticleEffectForUGUI; use UPM/Asset Store per project), per-game platform files (Android templates, Tenjin SDK).

## Pitfalls

- Kept old script GUIDs (old scenes/prefabs reference them): `MeshCombiner`, `MeshPivotChanger`, `UITextMeshProAutoWidth`, `ScreenshotTaker`, `SceneGameViewResolutionSettings`, `UIEase` (moved from `Views`, same namespace).
- Optional references use `versionDefines` symbols (`SHARED_UGUI`, `SHARED_TMP`, `SHARED_INPUT_SYSTEM`; legacy `Input` otherwise). `versionDefines` only see UPM packages, so UniTask must come from UPM (`com.cysharp.unitask` git URL), never copied into `Assets/`.
- Native symbols are prefixed (`PlapamaruHaptics_Impact`, `PlapamaruRegion_CountryCode`) so they can't clash with a project's own `.mm`; the `.mm` files are iOS-only in their `.meta`. `PlapamaruRegion_CountryCode` returns a `strdup` string that IL2CPP frees. Haptics and Region are not yet tested on a device.
- Android `VIBRATE` is added by `AndroidVibratePermission` (`IPostGenerateGradleAndroidProject`, UTF-8 without BOM); `AndroidProjectFilesModifier.UnityLibraryManifest` is internal in 6000.6.
- `DeviceRegion`: Android prefers SIM / network country over `Locale.getDefault()` (many phones run `en_US`); the editor's Mono culture is always `en-US`, so the macOS editor reads `defaults read -g AppleLocale` (`rg=` override first).
- `InAppReview` gets Java task callbacks on an Android thread, so it only writes volatile state there; callers poll `PrepareState` / `LaunchState` on the main thread. Play review 2.x tasks are `com.google.android.gms.tasks.Task`. Not yet tested on a device.
- `InstallReferrer` follows the same pattern as `InAppReview`: Java callbacks only write volatile state. Not yet tested on a device.
- `PushMessages` follows the same pattern. Messages with a `notification` part are shown by Firebase itself while the app is in the background, and dropped in the foreground.
- `GizmosController` draw calls are `[Conditional("UNITY_EDITOR")]`.
- `AudioMixer.SetFloat` is ignored in `Awake`, so `AudioManager` applies volumes in `Start`. It never saves volumes; the game persists them and calls `SetVolume`.
- `UIPressScale` ignores pointer exit on purpose: shrinking the raycast target would fire exit/enter at its edges and jitter.
- `SelectableRegistryFix` (`Shared.UI.Editor`): uGUI 2.x resets `Selectable.s_Selectables`/`s_SelectableCount` on entering Play mode, but a button open in prefab mode stays enabled and unlisted, so closing prefab mode drives the count to -1 and the next `Selectable.OnEnable` throws (Selectable.cs:529). On `EnteredPlayMode` it rebuilds the list by reflection from Selectables with `m_EnableCalled`; logs a warning and does nothing if the fields are renamed.
- `UISafeArea` uses normalized anchors (pixel offsets break under a `CanvasScaler`), re-applies when the whole rect or screen size changes, and drives its RectTransform with `DrivenRectTransformTracker`. Put it on a stretched child of a full-screen rect; backgrounds stay siblings.
- `UIFillBar` edit-mode changes preview through `delayCall`, never on a persistent asset.
- `UIModelPreview` frames the cylinder the model sweeps while turning (mesh bounds, so non-readable meshes work in builds). Needs a layer no other camera renders, or keep the stage beyond other cameras' far plane (default y = -5000). With a `RawImage` it renders to a texture; without one its camera draws to the full screen, and the object needs another raycast `Graphic` for dragging. `FrameSize` fits a fixed size instead of the model, so the surroundings stay still between models.
- `DebugMenu` restores time on close only if it is still 0, so a game that changed it meanwhile wins.
- `UIView` `Show`/`Hide` tasks can be awaited by several callers at once (not `Preserve()`, which allows one awaiter). A new Show/Hide cancels the running transition.
- `GameState` field is `_context` (and `UIView<TData>` uses `Model`) so the nested `Context` / `Data` classes compile. A pushed child is awaited by its parent; the machine never touches UI or input.
- `RecompileProject`: on 6000.6 `RequestScriptCompilation(CleanBuildCache)` doesn't rebuild (`assemblyCompilationFinished` never fires) and Unity replays cached warnings after `compilationFinished`, so the summary reads `LogEntries.GetCountsByType` once compiling and any domain reload settle (`SessionState` flag across the reload).
- `TimeScaleToolbar` uses `MainToolbarElement`; Unity hides custom toolbar elements by default, so it shows its overlays once per project (EditorPrefs flag). It never writes `Time.timeScale` in Edit mode, so `TimeManager.asset` stays clean.
- Game view resolution uses Unity internals via reflection (verified on 6000.6; failures only log a warning).
- `TextLocalizer`: labels created at runtime get their translation from `TEXT_CHANGED_EVENT`, after their first mesh, so code that measures a fresh label must use `label.Shown()`. `FontFallbacks` changes font assets only while playing and restores them on quit; without that the editor would save the fallbacks into the assets.
