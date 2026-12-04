# AGENTS.md — SMAPI Loader

Stardew Valley Android launcher: clone the installed game, extract its assemblies, Harmony-patch them,
load SMAPI, and drive it from a small C# Material 3 launcher UI.

Real work happens in `Launcher/`; `AssemblyStore/` is its assembly-store reader.
`LibPatcher/` and `MemoryViewer/` are throwaway experiments — do not invest in them.

**Read `Launcher/AGENTS.md` before touching that project.** Build/deploy/verify workflow,
UI conventions, C# style and the hard technical constraints live there.

## Non-negotiables

- Build with `.\tools.cmd dev` (build Dev + install). Other forms: `tools.cmd build|install <dev|release>`,
  `tools.cmd run`, `tools.cmd release`, `tools.cmd help`, plus `build-dev.cmd`, `build-dev-install-run.cmd`,
  `build-release.cmd`, `build-release-install-run.cmd`, `bump-version.cmd`.
- There is no test suite. The gate depends on the change:
  - code-only change (installer, file handling, SMAPI glue): `tools.cmd build dev` with 0 errors;
  - anything a user sees or taps (UI, dialogs, flows): build, install, and check on a real device
    with mobile-mcp — see `Launcher/AGENTS.md` §5 and §10.
- Never use Visual Studio debug/hot reload, `dotnet watch`, or fast deployment; verify on a real device.
- Never replace `SharedLibs/` Harmony/MonoMod or `libmonosgen-2.0.so` with stock/NuGet builds.
- arm64 only, 64-bit.
- Never commit or push unless asked. One commit per concern. No keystores, secrets, or unrelated binaries.
  Commit messages use Conventional Commits: `<type>(<scope>): <summary>` — types
  `feat`, `fix`, `docs`, `refactor`, `chore`, `build`, `perf`, `test`, `style`.
- Keep `.agents/skills/` whitelist in `.gitignore` in sync: only project-owned skills
  (`release-notes`, `discord-announcement`, `release`) are tracked; everything else stays local.
- If `Launcher/docs/` disagrees with the code, the code wins — report the difference, and update the
  doc as part of the same change when behaviour changes.
