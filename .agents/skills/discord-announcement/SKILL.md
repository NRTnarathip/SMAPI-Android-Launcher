---
name: discord-announcement
description: 'Use this skill when the user wants a Discord announcement text for a new launcher release. It reads the release notes for the version and writes a copy-paste Discord message with the download link. Use it when the user types "/discord-announcement" or asks for an update announcement, patch post, or release ping for Discord.'
license: MIT
compatibility: 'Requires network access to read the GitHub release page.'
---

# Discord Release Announcement

Write the message the community reads in Discord when a new APK ships. Short, scannable, and faithful to the release notes.

## Source

Get the version first, then the content:

1. Read the release page: `https://github.com/NRTnarathip/SMAPI-Android-Launcher/releases/tag/<version>`.
2. If the page is unreachable or the version is not published yet, use `Artifacts/Release/RELEASE_NOTES-<version>.md` or ask the user for the notes.

Never invent a feature. Every bullet must trace back to the release notes or the diff behind them.

## Format

````markdown
# 🎉 SMAPI Launcher <version> is out!

<One sentence with the headline change, framed as what the player can do.>

## ✨ What's new
- **Short feature name** — what it does, in one line
- ...

## 🔧 Fixes
- What was broken, now fixed
- ...

**⬇️ Download:** https://github.com/NRTnarathip/SMAPI-Android-Launcher/releases/tag/<version>

<One closing line about installing over the old version.>
````

## Rules

- Discord markdown only: `#`, `##`, `-`, `**bold**`. No tables, no HTML, no images.
- Two emoji, one per section heading, plus one on the download line. Nothing else.
- Merge release note bullets that describe the same behavior. Discord readers skim; keep it to a handful of bullets per section.
- Keep one line per bullet where possible. No nested lists.
- Drop the GitHub "Notes" section (Android version, APK file name, breaking changes) unless the user asks for it.
- Use the full release URL as plain text; do not wrap it in `<>` or a link label.
- Do not add server invites, roles, pings, or channel references. The user decides where it posts.
- Output the message inside one fenced `markdown` block so it copies cleanly, then one short line offering a shorter ping variant only if asked.
