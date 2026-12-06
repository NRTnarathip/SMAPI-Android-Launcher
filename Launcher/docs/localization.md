# Localization

All UI text goes through `Launcher/Tool/L10nTool.cs`. Keys are the English source
strings and English is both the default and the fallback, so wrapping a string never
changes the English UI — a missing entry simply shows English.

The selected language is stored in `Preferences` (`app_language`). On first launch
`L10nTool.Detect()` picks the language from the system locale; anything that does not
match a supported language stays English.

## Adding a language

1. In `L10nTool.Table`, add a dictionary for the language code (for example `["th"]`)
   and translate the entries. Copy an existing block to start from.
2. Add `(code, native name)` to `L10nTool.Languages`. This is what the Settings
   picker shows and what `Detect()` matches against the system language.
3. Optional: add `Launcher/Resources/Values-<code>/Strings.xml` with the localized
   `app_name` so the launcher icon label follows the system language too.

Any string that is still English in the new language is either missing from the
table or not wrapped in `L10nTool.T(...)` yet.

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
