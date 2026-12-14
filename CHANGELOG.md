# Changelog

This file tracks notable changes to Silksong Text Modder. It follows
[Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [2.0.2] - 2026-12-14

### Fixed

- Fixed metadata and corrected the changelog.

## [2.0.1] - 2026-12-12

### Added

- Added a changelog to document updates to the mod.

### Changed

- Made minor updates to the mod's metadata.

## [2.0.0] - 2026-12-12

### Added

- Added XML text overrides alongside the existing TXT format. XML supports multiline text, exact whitespace, and empty replacements.
- Added an optional in-game export of the active language's text sheets to XML, including applied overrides and mod text already loaded into Silksong's localization tables.
- Added optional I18N compatibility so TXT and XML files can override text from mods that use I18N.

### Changed

- Made override order predictable when several files edit the same entry. Personal overrides take priority over overrides shipped by other mods.
- Added clearer warnings for malformed overrides and language codes Silksong does not support.
- Refactored much of the mod to improve stability and modestly reduce its performance impact.

[//]: # "This is a comment and won't be visasble outside editing! If there aren't any unreleased changes set [Unreleased]: https://github.com/ to [Unreleased]::"
[Unreleased]::
[2.0.2]: https://github.com/dr-0ne/SilkSongTextModder/compare/d08bcaf...main
[2.0.1]: https://github.com/dr-0ne/SilkSongTextModder/compare/f57826e...d08bcaf
[2.0.0]: https://github.com/dr-0ne/SilkSongTextModder/compare/0388e6e...f57826e
