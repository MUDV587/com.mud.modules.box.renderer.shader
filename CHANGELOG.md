# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.1] - 2026-12-25

### Fixed

- Falls back to `Camera.main` when `targetCamera` is not assigned.
- `OnEnable` and `LateUpdate` hide the `MeshRenderer` while the snapshot is hidden or the backend is unsupported.
- Uses the shared `box.core` 0.2.0 shader fixes (SDF aspect ratio and legacy `Custom` line mode).
- Demo scripts track and display `Last: none / confirmed / cleared` in the stats bar; refreshed README and preview screenshot.

## [0.1.0] - 2026-12-23

### Added

- Initial package: `ShaderSelectionBoxRenderer` and the `MUD/SelectionBox/Rect` single-pass fill + stroke shader.
