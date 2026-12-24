---
name: release
description: 'Use this skill when the user wants to cut a launcher release end to end: GitHub release notes, Discord announcement, version bump, build, commit, tag and push. Use it when the user types "/release" or says "release vX.Y.Z", "cut a release", "ปล่อยเวอร์ชัน". Do not use it when the user only wants one part (notes only, Discord only, or a bump only).'
license: MIT
compatibility: 'Windows. Requires Git, the Android SDK/JDK that build-release.cmd already detects, and a clean working tree.'
---

# Cut a Launcher Release

One pass from "last tag" to "master + tag pushed". The formats live in the two existing skills; read them, do not re-derive them.

## Inputs

- Target version: `x.y.z` or `major` | `minor` | `patch`. If the user gave none, ask one question and stop.
- Ask nothing else. The rest is decided below.

## Order (do not reorder)

1. **Preflight.**
   ```sh
   git status --short
   git fetch --tags
   git tag --list --sort=-v:refname
   ```
   Working tree must be clean. Stop if it is not.
   The previous version is the newest `x.y.z` tag (ignore non-semver tags such as `beta`). Stop if the target tag already exists.
   Range for the notes is `<previous-tag>..HEAD`.

2. **Read the range.** `git show <hash>` for every commit in range. Keep user-visible changes only. Never treat a commit subject as evidence.

3. **GitHub notes.** Read `.agents/skills/release-notes/SKILL.md` and follow its format exactly. Version comes from the target version, not the branch or a commit. Write to `Artifacts/Release/RELEASE_NOTES-<version>.md`, then print the full markdown in chat.

4. **Bump.** `bump-version.cmd <version>`. Confirm `ApplicationDisplayVersion` in `Launcher/Launcher.csproj` matches.

5. **Commit.** Only the version file; the notes are gitignored. Do this before the build: the build embeds `git rev-parse HEAD` and the dirty flag into `LauncherBuildInfo`, so an uncommitted bump would ship a `-dirty` label with the previous commit hash.
   ```sh
   git add Launcher/Launcher.csproj
   git commit -m "chore(release): bump version to <version>"
   ```

6. **Build.** `build-release.cmd`. Must finish with `0 Error(s)`. Record the APK path it prints. Stop here if the build fails: never tag or push a broken release.

7. **Discord.** Read `.agents/skills/discord-announcement/SKILL.md` and follow it, sourced from the notes just written. Print it in one fenced `markdown` block.

8. **Tag.** Lightweight, on the bump commit, matching the existing tags:
   ```sh
   git tag <version>
   ```

9. **Push.** Say in one line that you are pushing, then:
   ```sh
   git push origin master
   git push origin <version>
   ```

10. **Report.** Give the commit, the tag, the APK path, and the manual remainder: create the GitHub Release at the tag, attach the APK, paste the notes.

## Rules

- Invoking this skill is the authorization to commit, tag and push. Do not ask again mid-run.
- Do not commit anything except the version bump. No notes, no APK, no unrelated files.
- Do not include the bump commit in the notes; it is internal.
- Do not invent a feature, and do not claim behavior the diff does not show.
- If the user asked for only one part, use `release-notes`, `discord-announcement` or `bump-version.cmd` directly instead of this skill.
