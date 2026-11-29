---
name: release-notes
description: 'Use this skill when the user wants GitHub release notes (changelog) for an APK release of this launcher. It finds the commits since the last released tag, filters out internal-only changes, and writes end-user release notes in the project format. Use it when the user types "/release-notes" or asks to write or update the release notes for a version.'
license: MIT
compatibility: 'Requires Git. Run from the repository root.'
allowed-tools: shell(git:*)
---

# Release Notes for a GitHub APK Release

Write release notes for the people who download and install the APK. They do not read the source, so they get behavior, not implementation.

## Format

```markdown
## SMAPI Launcher <version>

<One or two sentences: the headline change, then what else ships in this release.>

### What's new

- **Short feature name.** What the user can now do and why it matters.
- **Short feature name.** ...

### Fixes

- What was broken from the user's point of view, and what now happens.
- ...
```

Rules:

- Version comes from `<ApplicationDisplayVersion>` in `Launcher/Launcher.csproj`. Do not trust the branch name or the latest commit subject.
- Bold lead-in on every bullet, sentence case, period at the end.
- Include only the sections that have content. No "Notes", requirements, APK file name, or build details.
- No commit hashes, file names, class names, script names, or internal refactors.
- One bullet per user-visible behavior. Merge commits that describe the same behavior into one bullet.
- Do not claim anything the diff does not show. Read the diff; a commit subject is not evidence.

## Workflow

### 1. Find the version range

```sh
git tag --list --sort=-v:refname | head -5
git log --oneline <last-released-tag>..HEAD
```

Use the newest version tag, not the newest tag of any kind. If an intermediate patch version was bumped but never tagged or released, it is part of this release range: cover its user-facing changes too, without mentioning the skipped version.

If the user names the range explicitly, use that range instead.

### 2. Read the changes

For every commit in range:

```sh
git show --stat <hash>
git show <hash>
```

Decide what a user sees. Keep a change when it alters UI, behavior, error handling, requirements, or install steps.

Drop internal-only changes: project or namespace renames, moving docs, solution file churn, build scripts, CI, refactors with identical behavior, test-only work, and asset changes with no visible result. Exception: keep a build change when it changes what the user downloads or runs (for example the APK naming or supported architectures).

### 3. Write the notes

Order by impact for a user, not by commit date. Put the headline feature in the intro sentence and in the first bullet.

Use the project's existing English tone. If the previous release notes exist, match their wording for shared ideas.

### 4. Deliver

Write the notes to `Artifacts/Release/RELEASE_NOTES-<version>.md`. That directory is gitignored, which is intended: these notes are pasted into the GitHub release, not committed.

Then print the full markdown in chat so the user can copy it directly. Mention any repository inconsistency you noticed (a stale version badge in README, a missing tag), but do not fix it unless asked.
