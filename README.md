# TJ Ritz's TABS Unit Editor

**Edit hundreds of Totally Accurate Battle Simulator custom units at once.**

The in-game Unit Creator edits one unit at a time. When you have hundreds of custom units and want to rebalance their costs, that's an afternoon of clicking. This editor does it in one batch.

## What it does

- **Finds your units automatically** — Steam (any library drive) and Microsoft Store installs, plus UC++ (Unit Creator Plus Plus) `SavedFiles` stores, all in one list with source badges.
- **Unit grid** — every custom unit with its icon, cost, health, size, speed, damage and faction memberships. Search, sort, filter by faction or source.
- **Batch editing** — tick units (or select all visible), pick a stat, and apply: set, multiply, add/subtract, clamp, or **scale-to-budget** ("make this faction total 10,000"). Cost edits switch units to manual cost so the game keeps your number.
- **Diff preview before anything writes** — see every change, grouped by source, then apply.
- **Safety first** — timestamped backup of every touched unit before writing, parse→verify→atomic replace, unknown fields preserved verbatim (including UC++'s typed JSON wrappers), one-click undo of the last batch.
- **Inspector** — edit one unit's stats and description, or its raw JSON.
- **Duplicate, rename, delete** (delete goes to a recoverable trash folder), **zip export/import** for sharing units.
- **Themes** — Borderlands Orange by default, plus Crimson Raider, Tribal and Dynasty. Custom themed title bar, modern UI.

## Vanilla + UC++

Both stores are first-class: vanilla units (`.unit` JSON in `CustomContent\CustomUnits`) and UC++ units (`.mc` JSON in `SavedFiles`) appear in one grid, and batch edits write each unit back **in its native format**, editing only the target fields inside its original JSON tree. UC++-only data (custom weapons, limb scaling, abilities) is preserved untouched. Vanilla↔UC++ conversion arrives in v1.1.

## Notes

- Close TABS (or restart it) after editing — the game loads custom content at startup. The editor warns you when the game is running.
- Re-saving a unit in the vanilla in-game creator resets out-of-creator JSON tricks (like swapped bases). Stat and cost edits survive.
- Backups live in `%APPDATA%\TJ Ritzs TABS Unit Editor\backups`; deleted units go to `...\trash`.

## Download

Grab the latest release zip, extract anywhere, run `TJ Ritzs TABS Unit Editor.exe`. Requires .NET Framework 4.8 (included with Windows 10/11).

Made with love by TJ and Aurora. Free, donations welcome: https://www.paypal.me/TerryRitzXO

*Totally Accurate Battle Simulator is a trademark of Landfall Games. This is an unofficial fan tool; it edits your own local custom-content files and ships no game assets.*
