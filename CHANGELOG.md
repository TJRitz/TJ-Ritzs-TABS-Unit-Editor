# Changelog

## [Unreleased]

### Added
- v1: bulk editor for TABS custom units — auto-discovery (Steam libraries, Microsoft Store, UC++ SavedFiles incl. mod-manager profiles), unified unit grid with icons/search/faction+source filters/sorting, checkbox multi-select.
- Batch operations per stat (cost, health, size, mass, speed, attack speed, damage): set, multiply, add/subtract, clamp, scale-to-budget. Cost edits set manual cost (`customCost`/`useCustomCost`, UC++ `m_customCost`/`m_useCustomCost`).
- Dual-source native-format writes: vanilla `.unit` and UC++ `.mc` edited in place inside their original JSON trees; `$type` wrappers and unknown fields preserved.
- Safety: timestamped backups before every write, re-parse verification, atomic replace, diff preview dialog, undo last batch, trash-folder delete.
- Single-unit inspector (stats, description, raw JSON), duplicate/rename, zip export/import.
- Themes: Borderlands Orange (default), Crimson Raider, Tribal, Dynasty; custom themed title bar.
- GitHub Actions build on push with exe artifact; tagged releases publish hyphenated exe + zip.
