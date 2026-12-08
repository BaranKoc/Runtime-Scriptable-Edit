# Changelog

## 1.1.0 — 2026-12-08

Distributed on GitHub only, as a `.unitypackage` on the Releases page. The Asset Store
listing is dropped.

### Added
- One-window workflow with a reorderable `Assets` list: pick assets with `+`, drag them into
  the window, or right-click `Runtime Scriptable Edit > Tune Live`. No profile asset is needed.
- Assets can be added and removed during Play Mode and go live, or are restored, at once.
- Header with version and live status (assets, patched references); per-asset state chips
  (`Queued`, `Live`, `Modified`, `Saved`); `Tune`, `Presets` and `Settings` tabs.
- Edit Mode shows each asset's inspector in the window too.
- Presets tab: load, merge, delete, or save the current list as a preset.
- "Open on Play" setting.

### Removed
- The demo scene, sample config and demo preset from the package. They existed for the
  Asset Store listing; the README animation now shows the demo instead.

### Changed
- Profiles are now optional presets. The asset list and settings live per user in
  `UserSettings/RuntimeScriptableEdit.asset` instead of `EditorPrefs`; 1.0 settings migrate
  automatically.
- Buttons renamed: "Temporary Apply" is now "Test" and "Perma Save" is now "Save". By default
  only Save asks for confirmation. The API keeps `Apply()` and `PermaSave()`.
- Revert, which also runs on Play Mode exit, writes to disk only when Test had changed the
  asset, so tuned assets are no longer re-saved (and checked out) after every play session.
- Writes save only the affected asset instead of every dirty asset in the project.
- `RuntimeScriptableEditBootstrap.GetActiveProfile` / `SetActiveProfile` are obsolete.

### Fixed
- Editor windows, inspectors and editor singletons are no longer reference-patched.
- The window no longer creates and destroys an inspector per asset on every repaint.

## 1.0.0

First release: runtime copies, reference patching, Temporary Apply / Perma Save / Revert,
profile-based setup and demo scene.
