# Localization

Only a small, stable set of UI text is translated through `Launcher/Tool/L10nTool.cs`:
navigation, page titles, primary actions and status labels, Settings labels, common
dialog buttons, and the few warnings a user must understand to act. Everything else
stays English on purpose. English is also the default and the fallback, so the app
shows English unless the system language matches a supported language or the user
picks one in Settings.

The selected language is stored in `Preferences` (`app_language`). On first launch
`L10nTool.Detect()` picks the language from the system locale; anything that does not
match a supported language stays English.

## Scope — what is translated

- Navigation and page titles: Home, Mods, Log, Saves, Settings
- Home actions: Play Game, Download Game From Store, Please Update Game
- SMAPI/launcher status and buttons: Installed, Missing, New Version, Install,
  Reinstall, Uninstall, Check Update, Download, Latest, Checking…
- Settings labels and values: Language, Theme, Screen Orientation, Play Game
  Shortcut, Install Debug Log, Dark, Christmas, Auto, Portrait, Landscape,
  Add to Home Screen, View Log
- Common buttons: OK, Cancel, Delete
- Mods basics: Search mods, All/Enable/Disable (with counts), + Add, No mods found.
- Saves basics: Export
- Warnings: SMAPI not installed, unsupported game version, another task running

Deliberately **not** translated: log content, JSON editor internals, error and
exception text, install diagnostics, technical terms (SMAPI, APK, JSON, mod,
manifest), long paragraphs such as the thanks text, and channel/project names
(Discord, GitHub, Nexus, Eky-Cinderbox).

## Adding a language

1. In `L10nTool.Table`, add a dictionary for the language code (for example `["th"]`)
   and translate the keys above. Copy an existing block to start from.
2. Add `(code, native name)` to `L10nTool.Languages`. This is what the Settings
   picker shows and what `Detect()` matches against the system language.
3. Optional: add `Launcher/Resources/Values-<code>/Strings.xml` with the localized
   `app_name` so the launcher icon label follows the system language too.

## Translator credits

- 简体中文: Tangobear
- 繁體中文: Tangobear
- 日本語: 高橋 美咲
- Русский: Дмитрий Волков
- Tiếng Việt: ADon

## Notes

- For text with values, use `string.Format(L10nTool.T("… {0} …"), value)` and keep the
  same `{n}` placeholders in every translation.
- Diagnostic output (busy-dialog trace lines, `InstallDebug`, `Console.WriteLine`) is
  intentionally not translated.
- Switching the language recreates the Activity so every view is rebuilt.
