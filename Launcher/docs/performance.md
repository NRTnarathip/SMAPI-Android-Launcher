# Performance Audit — Work List

Findings from a read-through of `Launcher/` on 2026-12-20. Nothing here is measured on
device yet; line numbers are the state of `master` at that date.

The game runs in the same process as the launcher (`SMAPIActivity` hosts it in
`abc.smapi.gameloader`), so every main-thread stall in launcher code competes with the
game's main thread — the same thread that gets blamed by the "App isn't responding"
dialog.

## High — blocks the main thread

### 1. `TaskTool.RunMainThread` busy-waits on a flag — fixed 2026-12-20
`Launcher/Tool/TaskTool.cs` — `while (!doneMainThread) {}` spun a full CPU core
whenever a background task called `NewLine` / `SetTitle` / `SetProgress` / `Fail` /
`CloseBusyDialog`. Measured at 1.35 billion loop iterations per second and 99–100 %
of one core while the main thread was blocked
(`research/runmainthread-profile/FINDINGS.md`).

Fixed: `RunMainThread` now runs directly on the main thread or blocks the caller with
`MainThread.InvokeOnMainThreadAsync(func).GetAwaiter().GetResult()`, which parks the
thread instead of spinning.

### 2. Every page is built eagerly at startup, and constructors do disk I/O — fixed 2026-12-20
`Launcher/UI/LauncherActivity.cs` constructed all five pages (plus the JSON editor) in
`SetupLauncherPage()`, so every page's constructor work ran on the UI thread at startup
and again on every `Recreate()` (theme, language, orientation change). Worse, the
constructors parsed/read disk directly:

- `ModManagerPage` ctor called `RefreshMods()` (`ModManagerPage.cs`), recursively walking
  `Mods/` and reading every `manifest.json` on the UI thread.
- `SaveManagerPage` ctor called `Refresh()`, which ran `SaveManagerTool.ListSaves()`
  (`XDocument.Load` per save + `ReadFarmType` opening the save file, reading a 256 KB tail
  and running a regex) and decoded the icon atlases + `FindAtlasBounds` (`Bitmap.GetPixel`
  per pixel) on the UI thread.
- `HomePage` ctor created `SMAPIInfoCard`, whose `Refresh()` ran Mono.Cecil
  `AssemblyDefinition.ReadAssembly` on `StardewModdingAPI.dll` on every metadata getter
  (`SMAPIInstaller.GetCommitHash` / `IsDirty` / `GetBuildTimestamp` / `GetCurrentVersion` / `GetBuildType`).
- `SettingsPage` ctor parsed `.smapi/settings.json` on the UI thread.

Fixed:

- `LauncherActivity.EnsurePage` creates each page (and the JSON editor) on first
  navigation; `AddPage` keeps the editor as the last child and carries the pending
  bottom inset. Startup builds only the selected tab.
- `ModManagerPage` scans/parses manifests on a background `Task`, applies the list on the
  main thread with a refresh token, keeps a pending `ScrollToMod` target for log links,
  and guards the size recompute against stale refreshes.
- `SaveManagerPage` lists saves, decodes the season/farm atlases and slices the icons on a
  background `Task`, then renders cards on the main thread (token-guarded).
- `SettingsPage` reads `.smapi/settings.json` on a background `Task`, applies toggle state
  on the main thread with a token; a user toggle invalidates a stale refresh.
- `SMAPIInstaller` caches `CommitHash` / `IsDirty` / `BuildTimestamp` / version / build type in one Cecil pass keyed by the
  DLL length + last-write time (invalidates on install/uninstall), and `SMAPIInfoCard`
  loads that metadata on a background `Task` before updating the card and update check.
- `LogPage` no longer reloads in its constructor (the tab's `ShowPage` still calls
  `Reload()`, which item 3 moved off the UI thread) and exposes `SetModNames` so log
  links fill in when the mod scan completes later.

Measured on the POCO F3: `LauncherActivity` displayed went from ~1.39 s to ~678 ms on the
observed runs; startup logcat no longer shows `Refresh Mods` until the Mods tab (or a Log
mod link) needs it. All five tabs, the JSON editor, and Play Game were checked on device.

### 3. `LogPage.Reload` reads and parses the whole SMAPI log on the UI thread — fixed 2026-12-20
`Launcher/UI/Pages/LogPage.cs` — `File.ReadAllLines` loaded the complete log before trimming
to the last 5000 lines, `LogEntry.Parse` ran per line, then `BuildFilteredLines` ran in
`RefreshView`; it ran every time the Log tab was selected.

Fixed: `Reload` reads the file and parses the last 5000 lines on a background `Task`, then
applies the lines, meta line and scroll restore on the main thread with a refresh token
(a newer `Reload` discards a stale result).

### 4. Log row binding is O(mod names) per row — fixed 2026-12-20
`Launcher/UI/LogEntryAdapter.cs` — every bind called `BuildLineWithModLinks`, which looped
over all installed mod names (126 on the test device) doing `IndexOf(..., OrdinalIgnoreCase)`,
allocated `new bool[text.Length]` and match lists, and called `Color.ParseColor` several
times per bind via `LauncherTheme.Parse`.

Fixed: `LogModMatcher` computes each line's mod matches on the background load task (and
again in the background when the mod list changes), storing spans on `LogEntry`. The
adapter binds from that precomputed data, caches theme colours per adapter, and caches the
built `SpannableString` per line; bind no longer scans mod names or parses colours.

## Medium

### 5. SMAPI zip install runs on the UI thread
`Launcher/UI/SMAPIInstaller.cs:145-170` — `OnClickInstallSMAPIZip` is `async void`;
after the picker await, `InstallSMAPIFromZipFile` extracts the zip and writes files on
the UI thread, then `OnInstalledSMAPI` → `SMAPIInfoCard.Refresh` re-reads the SMAPI
metadata (one cached Cecil pass) on the UI thread again. Move the install into `TaskTool.Run`.

### 6. JSON editor file I/O on the UI thread
`Launcher/UI/Pages/ModJsonEditorPage.cs:255-274` (`File.ReadAllText` + `JToken.Parse`),
`:391-430` (`File.WriteAllText` / `File.Move`), `:159` (recursive
`Directory.EnumerateFiles` when listing a mod folder). Files are small, but the list
walk can be large for asset-heavy mod folders.

### 7. `InstallDebug.Log` appends synchronously on every call
`Launcher/Tool/InstallDebug.cs:29-43` — `File.AppendAllText` opens and closes the file
each time, and is called from `LauncherActivity` lifecycle hooks and task progress
steps on the UI thread. Buffer lines and flush on a background thread.

### 8. Scrollbar parses a color every frame
`Launcher/UI/RecyclerScrollBar.cs:79-103` — `OnDraw` calls `LauncherTheme.Parse`
(`Color.ParseColor`) on every draw while scrolling, plus three
`ComputeVerticalScroll*` calls.

### 9. `LauncherTheme.Parse` is not cached
`Launcher/UI/LauncherTheme.cs:142` returns `Color.ParseColor(hex)`; there are 141 call
sites, some on bind/draw paths (`ModViewHolder.Bind`, `LogEntryAdapter`,
`RecyclerScrollBar`). Cache the parsed colors per theme.

### 10. Update checks fire on every Home page construction
`Launcher/UI/GameInfoCard.cs:63-64,90-105` and
`Launcher/UI/SMAPIInfoCard.cs:96-97,121-146` kick off two unauthenticated GitHub API
requests each time the cards are built (startup, every `Recreate()`, SMAPI refresh).
Async, so it does not freeze the UI, but it adds startup network/battery cost and hits
the unauthenticated rate limit. Throttle to once per session or on explicit tap.

## Heavy background / startup work

Not UI freezes, but they delay game launch, hammer I/O and battery, or spike memory.

### 11. `GameCloner.Setup` re-clones the game on every launcher build — not planned (intentional)
`Launcher/UI/GameCloner.cs:72-122` runs full asset copy (`GameAssetManager.VerifyAssets`,
`Launcher/Game/GameAssetManager.cs:60-88`), extracts every assembly with
`AssemblyStoreExplorer(..., keepStoreInMemory: true)`
(`Launcher/Game/GameAssemblyManager.cs:21-54`), clears the lib folder, and rewrites
`StardewValley.dll` with Mono.Cecil (`Launcher/Game/Rewriter/StardewGameRewriter.cs`;
instruction substitution for `MainActivity` → `SMAPIActivity`, validation, atomic `.new` write).
`IsNeedToCloneGame()` compares `ApkTool.LauncherBuildCode` (`GameCloner.cs:38-60`),
which is `ApplicationVersion` — the Unix timestamp set on every build in
`Launcher/Launcher.csproj`. So every reinstall copies the whole content tree again.

Keep this as-is: re-cloning on every launcher build is the safe invalidation path when
the launcher, bundled libs/assemblies or game files change. A hand-bumped clone-logic
version risks leaving stale extracted files after an update. The cost is paid only on
install/update, not on normal Play Game launches (cached fast path).

### 12. Mod sizes are recomputed for every mod on every refresh
`Launcher/UI/Pages/ModManagerPage.cs:591-606` and `Launcher/UI/ModInfo.cs:87-98` —
a background task enumerates every file under every mod sequentially on each
`RefreshMods` (startup, Mods tab open, after install). Cache per-mod sizes and only
recompute changed mods, or compute lazily when sorting by size.

### 13. SMAPI/game startup work runs on the main thread — game loop moved off the UI thread (2026-12-20)
`Launcher/Game/SMAPIActivity.cs:59-100,327-347` — `Harmony.PatchAll`,
`Assembly.LoadFrom(StardewValley.dll)`,
`NativeLibManager.Loads`, `Assembly.LoadFrom(StardewModdingAPI.dll)` and the reflected
`Program.Main` call all run in `SMAPIActivity.OnCreate`. The game loop also runs on the
Android UI thread, so a single load frame longer than 5 s (e.g. mod/asset init) makes
Android report an input-dispatch ANR if touch or hover is pending; MIUI then re-shows its
dialog after "Wait" until the process is restarted.

Fixed: `SMAPIActivity` sets `RenderOnUIThread = false` before `base.OnCreate`, so MonoGame runs
update/render on its dedicated game worker thread instead of dispatching every frame to the
Android UI thread; the UI thread stays free for lifecycle/input/overlays and a slow load frame
no longer blocks input dispatch. `MonoGameAndroidGameView.Run()` starts its worker while the
state is still `Exited_GameThread` (the loop cancels itself before `OnResume` calls `Resume()`,
which showed as a black screen), so `Launcher/Game/RenderThreadTool.cs` Harmony-prefixes `Run()`
to call `Resume()` first when `RenderOnUIThread` is false. `Game1.IsOnMainThread()` checks
`!Thread.CurrentThread.IsBackground`, which is false on MonoGame's background worker and made
Stardew skip `PushUIMode`/`SetRenderTarget` (black screen); the thread binding and
`Game1.IsOnMainThread()` prefix now live in SMAPI (`src/SMAPI/Android/Threading/GameThreadAffinity.cs`,
called on `Game.DoInitialize`/`Game.DoUpdate`) so there is a single owner, and
`Launcher/Game/RenderThreadTool.cs` only patches `Run()` → `Resume()`. The earlier
`InputGateTool` / `NotTouchable` input gate was removed once the
game loop left the UI thread: an 8 s freeze on the game thread during loading with touch spam
every 0.2 s produced 64 delivered touch events and no ANR (no new dropbox ANR, no
`is unresponsive`), so the window stays touchable throughout.

Follow-up: moving the game loop off the UI thread exposed a white-screen deadlock after
mods loaded — SMAPI's `MainThreadDispatcher` still pointed at the Android UI thread (bound
in `Program.Main` during `OnCreate`), so `AssetDataForImage.PatchImage` on the game thread
enqueued a main-thread task and blocked in `task.Wait()` while the queue could only drain
on that same blocked game thread. Fixed in SMAPI (`GameThreadAffinity` binds
`MainThreadDispatcher.BindCurrentThread()` on `Game.DoInitialize`/`Game.DoUpdate`; the
launcher needs the matching build because it no longer patches `Game1.IsOnMainThread`).
Full write-up and verification commands:
[`android-render-thread.md`](../../../SMAPI-Android-1.6/docs/android-render-thread.md).

### 14. Asset open hook does path work on every asset
`Launcher/Game/GameAssetManager.cs:21-46` — the Harmony prefix on
`TitleContainer.OpenStream` runs `SafePath` (two `Replace` calls), `Path.Combine` and
`File.OpenRead` for every game asset open, on the game's threads.

### 15. `Game1.emergencyBackup()` on pause
`Launcher/Game/SMAPIActivity.cs:139-145` calls the game's `Game1.emergencyBackup()`
from `OnPause` on the main thread. Pausing (Home button) during a save can stall; it is
game code, but the launcher controls when it runs.

## Measuring

- `Refresh Mods done: N mods in X ms` is logged at
  `Launcher/UI/Pages/ModManagerPage.cs:566` (check logcat on the POCO F3).
- Startup and tab-switch stalls: logcat timestamps around
  `LauncherActivity.Create`, `Refresh Mods done`, `LogPage` reload.
- Frame drops while scrolling Log/Mods: `adb shell dumpsys gfxinfo abc.smapi.gameloader`.

## Suggested order

Done 2026-12-20:

1. `TaskTool.RunMainThread` spin — item 1.
2. Lazy pages + move constructor I/O off the UI thread; cache the SMAPI Cecil reads — item 2.
3. `LogPage.Reload` and `LogEntryAdapter` binding — items 3–4.

Not planned: stop `GameCloner` re-cloning on every build code (item 11). Re-cloning on
every launcher build is the safe invalidation path for updated launcher code, libs,
assemblies and game files; the cost is paid only on install/update.
