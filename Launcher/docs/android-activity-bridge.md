# Android Activity Bridge — SMAPIActivity ↔ game MainActivity

Work log / design for the activity integration. Started 2026-12-21.

Related code:

- `Launcher/Game/Rewriter/StardewGameRewriter.cs` — clone-time IL rewrite
- `Launcher/UI/GameCloner.cs` — clone/rewrite pipeline
- `Launcher/Game/SMAPIActivity.cs` — host Android activity
- `SMAPI-Android-1.6/src/SMAPI/Android/Platform/GameActivity.cs` — SMAPI access to the host activity
- `SMAPI-Android-1.6/docs/android-title-menu-stuck.md` — the `IsDoingStorageMigration` incident

## Why this exists

The game assembly (`StardewValley.dll`) assumes the static field
`StardewValley.MainActivity.instance` holds a `StardewValley.MainActivity`. The launcher's
Android activity is `Launcher.SMAPIActivity : AndroidGameActivity`, a **sibling** type, so
previous rewriters retyped `MainActivity.instance` to `SMAPIActivity`. The field then
pointed at the host activity, but every other member reference in the game IL stayed typed
`MainActivity`:

- reading/writing `MainActivity.IsDoingStorageMigration` on a `SMAPIActivity` object reads
  past the object layout (random bool → title menu stuck; fixed by the partial 2026-12-21
  patch);
- `MainActivity.PromptForPermissionsIfNecessary` writes `MainActivity._callback` on a
  `SMAPIActivity` object → real heap corruption risk;
- the IL is invalid throughout and the `MainActivity` type itself contains invalid IL after
  the field is retyped (`instance = this`).

`MainActivity` usages outside the type (1.6.15.3, verified by Cecil inventory):

| Member | Declared usage |
|---|---|
| static field `instance` | 13 `ldsfld` sites (12 methods; `TitleMenu..ctor` loads it twice): `Game1.emergencyBackup`, `Rumble.SetVibration`, `SaveGame.Load`, `SaveGame.LoadAfterPermissionCheck`, `SaveGame.checkForDiskFull`, `LinkCreditsBlock.LaunchBrowser`, `LoadGameMenu..ctor`, `OptionsPage.SaveStartupPreferences`, `TitleMenu..ctor`, `TitleMenu.releaseLeftClick`, `TitleMenu.update`, `MobileDisplay.SetupDisplaySettings` |
| instance field `bool IsDoingStorageMigration` | `TitleMenu..ctor`, `TitleMenu.update` (reads) |
| method `bool get_HasPermissions()` (property getter) | `Game1.emergencyBackup`, `TitleMenu.releaseLeftClick` |
| method `void PromptForPermissionsIfNecessary(Action)` | `SaveGame.Load`, `LoadGameMenu..ctor` |
| method `void LogPermissions()` | `SaveGame.LoadAfterPermissionCheck` |
| method `void ShowDiskFullDialogue()` | `SaveGame.checkForDiskFull` |
| method `int GetBuild()` | `OptionsPage.SaveStartupPreferences` |
| method `bool CheckStorageMigration()` | `TitleMenu..ctor` |
| local `MainActivity` | `MobileDisplay.SetupDisplaySettings` (local 0) |

No casts/`isinst`, closure fields, or method signatures typed `MainActivity` were found
outside the type.

## Decision (2026-12-21): instruction substitution + SMAPI fallback

**Do not retype `MainActivity.instance`, and do not patch at runtime with Harmony for game
code.** Instead rewrite the game IL to target the host activity directly and leave the
`MainActivity` type contract untouched:

1. Keep `MainActivity.instance` field typed `MainActivity`; leave `MainActivity` and its
   nested types completely untouched (dead code stays valid, never instantiated).
2. In every type outside `StardewValley.MainActivity` (+ nested):
   - replace `ldsfld MainActivity::instance` with `call SMAPIActivity::get_Instance()`;
   - retarget every instance member reference that followed it to the matching public
     instance member on `SMAPIActivity`:
     - field `IsDoingStorageMigration` (bool)
     - `get_HasPermissions()` (property `HasPermissions`)
     - `PromptForPermissionsIfNecessary(Action)`
     - `LogPermissions()`
     - `ShowDiskFullDialogue()`
     - `GetBuild()`
     - `CheckStorageMigration()`
   - retype local variables typed `MainActivity` to `SMAPIActivity`
     (`MobileDisplay.SetupDisplaySettings` local 0).
3. Fail closed: any other reference to `MainActivity` (unknown member, static member,
   cast/`isinst`, field/parameter/return type, remaining member operand after rewrite)
   aborts the rewrite with a clear exception. Never continue with partially rewritten IL.
4. Transactional write: read the pristine DLL, rewrite in memory, validate, write
   `StardewValley.dll.new`, read it back with Cecil and validate, then `File.Move` over the
   original. On failure delete `.new` and do not mark the cloner done (next launch re-extracts
   from the game APK).
5. SMAPI: `GameActivity.Current` falls back to `SMAPIActivity.Instance` (via reflection,
   type `"Launcher.SMAPIActivity, SMAPIGameLoader"`) when `MainActivity.instance` is null.
   The launcher no longer writes `MainActivity.instance`.

Why this is the safest practical option:

- all reachable game IL is type-consistent (the `ldsfld` call site pushes `SMAPIActivity`,
  every member operand resolves to `SMAPIActivity` with matching signature);
- no object of a sibling type is ever stored in a `MainActivity`-typed field (no
  `Unsafe.As`, no invalid field store, no type confusion);
- the public `MainActivity` type contract is unchanged, so external assemblies compiled
  against the original game still resolve its members (field simply stays `null`);
- no runtime Harmony patch timing/coverage/inlining risk for game code; validation runs
  before the game starts.

Rejected alternatives:

- **Retype `MainActivity.instance` field** (previous technique / ReSDW `ActivityMemberRewriter`):
  works but changes the field signature, leaves invalid dead IL in `MainActivity`, and
  relies on rewriting every consumer exactly like this plan — strictly worse.
- **Harmony-only bridge** (prefixes on `MainActivity` methods + transpilers + `Unsafe.As`
  field store): no DLL write, but keeps type-unsound IL behind runtime patches; more timing
  and coverage risk; `Unsafe.As` bypasses the type system.
- **Subclass `StardewValley.MainActivity`**: the only truly type-safe option, but blocked:
  `StardewValley.dll` is `Private=False` (not in APK, no Java callable wrapper generated
  for `MainActivity`; `acw-map.txt` only has `SMAPIActivity`/`AndroidGameActivity`), and the
  managed base type would need to resolve before JNI activates the activity (before
  `OnCreate`, and on recents/process restore). Also inherits `MainActivity.OnDestroy`
  process-kill behavior and needs all lifecycle overrides.

## Host contract (`SMAPIActivity`)

`Launcher.SMAPIActivity` must expose public instance members with exact signatures:

```csharp
public bool IsDoingStorageMigration;                              // field
public bool HasPermissions { get; }                               // getter get_HasPermissions()
public void PromptForPermissionsIfNecessary(Action callback = null);
public void LogPermissions();
public void ShowDiskFullDialogue();
public int GetBuild();
public bool CheckStorageMigration() => false;
public static SMAPIActivity Instance { get; }                      // public getter get_Instance()
```

`Instance` is set at the top of `OnCreate` before `LaunchGame()` (already the case).
`PromptForPermissionsIfNecessary` needs a `_callback` field; `OnRequestPermissionsResult`
must be overridden on `SMAPIActivity` so a permission callback/`OnCreatePartTwo` still runs
when Android returns a result. (Adding that override adds `onRequestPermissionsResult` to
the generated Java ACW, so rebuild the APK; existing installs are fine.)

## SMAPI change

`SMAPI-Android-1.6/src/SMAPI/Android/Platform/GameActivity.cs`:

- `Current` reads `MainActivity.instance` via `AccessTools.Field(...)` as before, then falls
  back to `SMAPIActivity.Instance` via reflection (`Launcher.SMAPIActivity` in assembly
  `SMAPIGameLoader`, plus an `AppDomain` assembly scan fallback).
- All `GameActivity.Current` consumers are covered by that one property:
  `Program.cs` (Exit Game), `SCore.cs`, `GameUpdateDispatcher.cs`, `LogManager.cs`.

Trade-off / release coupling: the launcher and SMAPI must be released together. An older
SMAPI installed against a new launcher sees `MainActivity.instance == null`; the game then
fails to start (`SCore.cs:334` uses `GameActivity.Current` for `SetContentView`) as well as
failing on Exit Game/activity-dependent paths. The launcher enforces this with
`SMAPIInstaller.MinimumRequiredVersion = 4.5.2.2` (SMAPI bumped `AndroidPatchNumber` to `2`)
on both the cached fast path and the task launch path, failing before the game activity is
started with the installed version in the message.

## Mods that touch `MainActivity`

Mod assemblies compiled against the original game that reference `MainActivity.instance`
resolve the field but get `null` → `NullReferenceException` (fail loud, no memory
corruption). This is expected and accepted: very few mods touch `MainActivity`. If one
shows up, add a targeted fix in `SMAPI-Android-1.6/src/SMAPI/Android/ModFixes/` using
`ModFixRegistry.RegisterAssemblyLoaded(...)` (existing pattern) — either a Harmony patch
or an IL rewrite replacing `ldsfld MainActivity::instance` with `GameActivity.Current` /
`SMAPIActivity.Instance` for that mod only. An optional detection pass could log loaded mods
that have a MemberRef to `MainActivity::instance` without patching them.

## Implementation checklist

- [x] docs written (this file + SMAPI doc note)
- [x] `StardewGameRewriter`: ldsfld substitution + member redirection + local rewrite + fail-closed validation
- [x] `GameCloner`: transactional `.new` write + readback verify + atomic move
- [x] `SMAPIActivity`: add missing contract members (`PromptForPermissionsIfNecessary`, `_callback`, `ShowDiskFullDialogue`, `OnRequestPermissionsResult`, `OpenAppSettingsOnPhone`); remove `MainActivity.instance` set
- [x] SMAPI `GameActivity.Current` fallback to `SMAPIActivity.Instance`
- [x] remove `MainActivityPatcher` (`MainActivityPatcher.cs` deleted; the Harmony prefix on
      `MainActivity.CheckStorageMigration` is no longer needed because game IL now calls
      `SMAPIActivity.CheckStorageMigration`)
- [x] build Launcher Dev (`tools.cmd build dev`) 0 errors
- [x] build SMAPI (`dotnet build src/SMAPI/SMAPI.csproj -c Android -p:Platform=ARM64 -p:BuildType=Debug`) 0 errors (run from SMAPI repo root so `global.json` picks SDK 9.0.312)
- [x] device verify (POCO F3 `2cd8cc45`, 2026-12-21): fresh install + new SMAPI pushed; launch 1 (clone/rewrite) + launch 2 (cached) reach `Title menu ready`; Home/`OnPause` hits `bypass Game1.emergencyBackup()` with no exception
- [x] `GameActivity.Current` fallback exercised on device during game start (`SCore.cs:334`
      needs it for `SetContentView`; title menu loaded with `MainActivity.instance == null`)
- [ ] Exit Game button (`GameActivity.FinishGame`) trigger itself (fallback already proven via `Current`)
- [ ] permission-denied callback path (normal permissions auto-granted; `OnRequestPermissionsResult` now in ACW)
- [x] SMAPI minimum version guard (`SMAPIInstaller.MinimumRequiredVersion = 4.5.2.2`,
      `IsSupportedVersion` checked in cached fast path + `LaunchGameActivityInternal`)
- [x] verify guard on device: installed SMAPI 4.5.2.1 blocked before launch with
      `SMAPI 4.5.2.2 or newer is required (installed: 4.5.2.1-Debug)…`; after pushing
      SMAPI 4.5.2.2 the game launched and reached `Title menu ready`
- [x] update docs status / release notes

## Verification results (2026-12-21)

- Launcher Dev build: 0 errors. SMAPI Android Debug build (repo root, SDK 9.0.312): 0 errors.
- Fresh clone/rewrite log: `Rewrote MainActivity host access -> SMAPIActivity: instance=13, members=10, locals=1` then `Patched assembly verified`.
- Pulled rewritten `StardewValley.dll` checked with Cecil: `MainActivity.instance` field type is still
  `StardewValley.MainActivity`; 13 calls to `SMAPIActivity.get_Instance`, 10 `SMAPIActivity` member
  references, **0 remaining `MainActivity` member references** outside its own type.
- Launch 1 (fresh clone): `Title menu ready: Load/New Game buttons are available.` (title menu screenshot
  shows NEW/LOAD).
- Launch 2 (cached clone path): `Game files are up to date (cached)`, title menu ready again
  (~27 s after `setGameMode`).
- Home key (`OnPause`) logged `bypass Game1.emergencyBackup()` with no exception.
- `GameActivity.Current` fallback verified indirectly: `SCore.cs:334` uses it for
  `activity.SetContentView(gameView)` during game start and the title menu rendered with
  `MainActivity.instance` left null.
- SMAPI version guard verified on device (2026-12-21):
  - old SMAPI `4.5.2.1-Debug` → Play Game blocked with dialog:
    `SMAPI 4.5.2.2 or newer is required (installed: 4.5.2.1-Debug). Update SMAPI from the SMAPI card first.`
  - pushed SMAPI `4.5.2.2` (Debug) → clone/rewrite + launch reached `Title menu ready`.
- Generated `SMAPIActivity.java` ACW includes `onRequestPermissionsResult`.

## Verification notes

- Rewriter log lines to expect:
  `Redirected MainActivity.instance -> SMAPIActivity.Instance: <N> sites; members: <M>; locals: 1`
  and `Validated rebuilt StardewValley.dll` (no remaining external `MainActivity` references).
- `GameCloner` must not mark clone done when rewrite/verify fails.
- SMAPIActivity log: `IntegrateStardewMainActivity` logs that `MainActivity.instance` is no
  longer used; game title menu should still load (no `IsDoingStorageMigration` gating bug).
