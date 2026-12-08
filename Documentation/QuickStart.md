# Runtime Scriptable Edit — Setup Guide and API Reference

Version 1.1 · Unity 6000.0.68f1 or newer · Editor-only

---

## Contents

1. [What the package does](#1-what-the-package-does)
2. [Installation](#2-installation)
3. [Setup, step by step](#3-setup-step-by-step)
4. [The demo scene](#4-the-demo-scene)
5. [Apply, Perma Save and Revert](#5-apply-perma-save-and-revert)
6. [Writing code that supports live tuning](#6-writing-code-that-supports-live-tuning)
7. [How it works](#7-how-it-works)
8. [API reference](#8-api-reference)
9. [Limitations](#9-limitations)
10. [Troubleshooting](#10-troubleshooting)

---

## 1. What the package does

Unity treats ScriptableObject assets as read-only-ish during Play Mode: you *can* edit them,
but the change is written straight to the asset on disk, and Unity restores the pre-play
values when you leave Play Mode. Tuning a jump height by feel therefore means either losing
the value on exit, or writing it down and typing it back in afterwards.

Runtime Scriptable Edit removes that choice:

- You list the assets you want to tune in one window. The list is per user and needs no setup
  asset.
- On entering Play Mode it makes an in-memory **runtime copy** of every listed asset, plus a
  **snapshot** used as the revert point.
- It then rewrites the references held by your scene objects to point at the runtime copy, so
  your game reads the copy rather than the asset.
- You edit the copy in the same window while the game runs.
- On exit, anything not explicitly **Perma Saved** is rolled back.

Your original assets are never modified unless you ask for it.

---

## 2. Installation

### Unity package (recommended)

Download `RuntimeScriptableEdit-vX.Y.Z.unitypackage` from the
[Releases page](https://github.com/BaranKoc/Runtime-Scriptable-Edit/releases) and import it
with `Assets > Import Package > Custom Package…`. It installs to `Assets/RuntimeScriptableEdit/`.

### From source

Clone or copy the repository into any folder inside your project's `Assets` folder.

It does **not** need to live in an `Editor` folder. The package ships three assembly
definitions and the editor assembly is already restricted to the Editor platform:

| Assembly | Location | Platforms |
|---|---|---|
| `BaranKoc.RuntimeScriptableEdit` | `Runtime/` | All |
| `BaranKoc.RuntimeScriptableEdit.Editor` | `Editor/` | Editor only |
| `BaranKoc.RuntimeScriptableEdit.Demo` | `Demo/` | All |

Only `RuntimeScriptableEditProfile` (the preset type) lives in the runtime assembly, so
referencing a preset from your own gameplay code will not break a player build. All behaviour
is editor-side.

### Upgrading from 1.0

Import over the old version. On first load, 1.1 copies the assets of your old active profile
into the window's list and keeps your confirmation choices, so nothing needs redoing. The
profile asset itself is kept and now appears as a preset.

### Removing the demo

The `Demo` folder is self-contained. Delete it and nothing else stops working.

---

## 3. Setup, step by step

**1 — Open the window.**

`Tools > RuntimeScriptableEdit > Runtime Scriptable Edit Window`

**2 — Add assets.**

Any of these adds a ScriptableObject asset to the list on the **Tune** tab:

- drag one or more assets from the Project window into the window;
- press `+` next to the drop zone and pick one;
- right-click assets in the Project window and choose `Runtime Scriptable Edit > Tune Live`.

There is no interface to implement and no base class to inherit — the package works with the
config assets you already have. Only assets on disk can be added, because Apply and Perma
Save write back to them. `✕` on a card, or `Runtime Scriptable Edit > Stop Tuning`, removes
an asset.

The list is stored per user in `UserSettings/RuntimeScriptableEdit.asset`, which Unity keeps
out of source control. Two people on the same project can tune different assets.

**3 — Enter Play Mode.**

Each card's inspector switches from the asset itself to its runtime copy, and the header shows
how many references were patched. Assets added during Play Mode go live immediately. Assets
removed during Play Mode are reverted (unless Perma Saved) and their references restored.

**4 — Presets (optional).**

The **Presets** tab lists every preset in the project. **Load** replaces the current list,
**Merge** adds to it, and **Save current list as preset…** writes a new preset asset. Dropping
a preset into the window merges it; `Runtime Scriptable Edit > Load as Preset` on the asset
loads it. Presets are ordinary assets, so unlike the list they can be committed and shared.

**5 — Settings (optional).**

The **Settings** tab controls which actions ask for confirmation (by default only Perma Save
does) and whether the window opens itself when you press Play.

---

## 4. The demo scene

`Demo/Scenes/RuntimeScriptableEditDemo.unity`

A capsule patrols left and right and bounces, driven entirely by `DemoMovementConfig`. An
on-screen readout prints the values being read on the current frame.

Open the scene, open the window, and drag `Demo/Data/DemoMovementConfig.asset` into it — or
load the shipped `DemoRuntimeScriptableEditProfile` preset from the Presets tab.

Then press Play and drag `Bounce Height` or `Move Speed`. The readout and the capsule change
together — that pairing is the proof that your scene is reading the runtime copy rather than
the asset.

`Body Color` is the fastest thing to try: the capsule recolours the instant the swatch
changes.

The demo moves itself instead of reading input, so it behaves the same whether your project
uses the legacy Input Manager, the Input System package, or both.

---

## 5. Apply, Perma Save and Revert

Three operations, available per asset and for all assets at once.

| Operation | Writes to the asset on disk | Survives leaving Play Mode | Moves the revert point |
|---|---|---|---|
| **Apply** | Yes | **No** — rolled back on exit | No |
| **Perma Save** | Yes | **Yes** | Yes |
| **Revert** | Only if Apply changed it | n/a | No — restores it |

**Apply** is a temporary apply. It exists for systems that read the asset directly rather
than through a patched reference — an asset loaded through `Resources.Load` or Addressables,
for example. Pushing the values onto the real asset makes those systems see them too, and the
change is still undone on exit.

**Perma Save** is the one that keeps your work. It writes the runtime values to the asset
*and* updates the snapshot, so exiting Play Mode has nothing to roll back.

**Revert** restores the values captured at the last Perma Save, or at the moment Play Mode
started if you have not Perma Saved. It writes to disk only when Apply had put temporary
values on the asset, so an asset you merely tuned in memory is never re-saved.

**On exiting Play Mode**, every entry that has not been Perma Saved is reverted
automatically. Perma Saved entries keep their values.

Each card shows the entry's state: `Queued` in Edit Mode, then `Live`, `Modified` while the
runtime copy differs from its revert point, and `Saved` after a Perma Save.

> Because Apply and Revert both write to the asset on disk, a crash or a forced quit during
> Play Mode can leave an asset holding temporary values. If you are tuning something you
> cannot afford to lose, commit it to source control first.

---

## 6. Writing code that supports live tuning

One rule: **read config values at the point of use, not at startup.**

```csharp
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private MovementConfig config;

    // Works. config.moveSpeed is read on the frame it is used, so it picks up
    // whatever the tuning window last set.
    private void Update()
    {
        transform.position += transform.forward * config.moveSpeed * Time.deltaTime;
    }
}
```

```csharp
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private MovementConfig config;
    private float moveSpeed;

    // Does not work. The value was copied out of the asset before you could edit it,
    // and nothing will ever update the copy.
    private void Awake()
    {
        moveSpeed = config.moveSpeed;
    }
}
```

The package redirects your component's **reference**. A value already copied into a local
field is out of reach — there is no way for any tool to find it.

Caching the *reference itself* is fine and expected. Only caching the *values* breaks.

### Supported field shapes

The reference replacer patches these on every `MonoBehaviour` in the loaded scenes
(including inactive ones) and on every non-asset ScriptableObject in memory, except editor
windows, inspectors and editor singletons:

- a single field of a ScriptableObject type
- an array of a ScriptableObject type
- a `List<T>` where `T` is a ScriptableObject type

Public and private fields are both handled. `readonly` fields are skipped.

Nested ScriptableObjects work: a config that references another config gets patched too,
because runtime copies are themselves scanned.

### Objects spawned during Play Mode

A prefab instantiated after Play Mode began holds the original reference, not the patched
one. Two options:

- press **Re-patch** in the window, or
- call `RuntimeScriptableEditReferenceReplacer.RepatchSingleObject(obj)` from your spawn code.

---

## 7. How it works

```
Entering Play Mode
   │
   ├─ RuntimeScriptableEditBootstrap hears EnteredPlayMode
   ├─ Registry builds, per asset in RuntimeScriptableEditSession:
   │      runtimeCopy     ← the object your scene will actually read
   │      revertSnapshot  ← the values restored by Revert
   └─ ReferenceReplacer walks every MonoBehaviour and in-memory
      ScriptableObject and repoints matching fields at runtimeCopy,
      recording each change so it can be undone

Leaving Play Mode
   │
   ├─ ReferenceReplacer puts every patched field back to the original asset
   ├─ Registry reverts every entry that was not Perma Saved
   └─ Registry destroys the runtime copies and snapshots
```

Restoring the references before destroying the copies is what makes the package safe under
**Fast Enter Play Mode** with *Reload Scene* disabled. In that configuration Unity does not
rebuild the scene on exit, so fields left pointing at destroyed copies would throw on the
next play session.

Patching happens on `EnteredPlayMode`, which fires after the first scene's `Awake` and
`OnEnable` but before the first `Update`. This is the reason for the rule in section 6:
anything read during `Awake` is read before the swap.

---

## 8. API reference

Everything except `RuntimeScriptableEditProfile` is in the Editor assembly. Wrap calls from
your own runtime scripts in `#if UNITY_EDITOR`.

Namespace: `BaranKoc.RuntimeScriptableEdit`

### RuntimeScriptableEditProfile : ScriptableObject

*Runtime assembly. A preset. Safe to reference from gameplay code.*

| Member | Type | Description |
|---|---|---|
| `tunableAssets` | `List<ScriptableObject>` | Assets the preset adds to the list when loaded |
| `autoRepatchOnInstantiate` | `bool` | Reserved for future automatic re-patching |

### RuntimeScriptableEditSession : ScriptableSingleton

*The per-user asset list and window settings. Use `RuntimeScriptableEditSession.instance`.*

| Member | Description |
|---|---|
| `Assets` | The listed assets |
| `Add(asset)` / `Remove(asset)` | Edit the list; during Play Mode the change goes live at once |
| `Contains(asset)` | Whether an asset is listed |
| `Clear()` / `RemoveMissing()` | Empty the list / drop deleted assets |
| `LoadPreset(preset, replace)` | Copy a preset's assets into the list |
| `SaveAsPreset(assetPath)` | Write the list to a new preset asset |
| `CanTune(asset)` | Static. Whether an asset can be listed (an asset on disk, not a preset) |
| `Changed` | Static event raised whenever the list changes |

### RuntimeScriptableEditBootstrap

*Static. Subscribes to Play Mode transitions via `[InitializeOnLoad]`.*

`GetActiveProfile()` and `SetActiveProfile(profile)` are obsolete since 1.1. The first returns
`null`; the second loads the profile as a preset, replacing the list.

### RuntimeScriptableEditRegistry

*Static. Owns the runtime copies.*

| Member | Description |
|---|---|
| `IsInitialized` | `true` once at least one entry exists |
| `Entries` | `IReadOnlyDictionary<ScriptableObject, ScriptableEditEntry>`, keyed by original asset |
| `Initialize(assets)` | Rebuilds the registry from a list of assets (or a preset) |
| `AddEntry(asset)` / `RemoveEntry(asset)` | Adds or drops one entry during Play Mode |
| `GetEntry(asset)` | Entry for an original asset, or `null` |
| `GetRuntimeCopy(asset)` | Runtime copy for an original asset, or `null` |
| `IsOriginalAsset(asset)` | Whether the asset is registered |
| `ApplyAll()` / `PermaSaveAll()` / `RevertAll()` | Bulk operations |
| `RevertTemporaryChanges()` | Reverts every entry not Perma Saved |
| `Clear()` | Destroys all copies and empties the registry |

### RuntimeScriptableEditRegistry.ScriptableEditEntry

| Member | Description |
|---|---|
| `originalAsset` | The asset on disk |
| `runtimeCopy` | The copy your scene reads |
| `revertSnapshot` | Values used by `Revert()` |
| `isPermaSaved` | Whether the entry survives Play Mode exit |
| `IsModified` | Whether the runtime copy differs from the revert point (cached) |
| `RefreshModified()` | Recomputes `IsModified` after editing the runtime copy from code |
| `Apply()` | Copies runtime values to the asset, without moving the revert point |
| `PermaSave()` | Copies runtime values to the asset and updates the revert point |
| `Revert()` | Restores the snapshot into the runtime copy, and into the asset if Apply changed it |
| `Cleanup()` | Destroys the copy and snapshot |

### RuntimeScriptableEditReferenceReplacer

| Member | Description |
|---|---|
| `ReplaceAllReferences()` | Scans all loaded objects and repoints matching fields |
| `RepatchSingleObject(obj)` | Patches one object — use for runtime-spawned objects |
| `RestoreAllReferences()` | Puts every patched field back to its original asset |
| `RestoreReferencesFor(asset)` | Puts back only the fields patched for one asset |
| `ReplacementCount` | Number of fields patched by the last run |
| `PatchedReferenceCount` | Number of fields currently pointing at a runtime copy |

---

## 9. Limitations

- **Editor-only.** There is no runtime tuning in a player build.
- **Values read during `Awake` or `OnEnable`** of the first scene are read before patching.
- **Values copied into local fields** cannot be tuned. See section 6.
- **`Dictionary` and nested serialized-struct fields** are not patched; single fields, arrays
  and `List<T>` are.
- **Assets loaded by path** (`Resources.Load`, Addressables), and references held by other
  assets on disk, are not reached by reference patching. Use **Apply** to push values onto the
  real asset for those systems.
- **The asset list is stored in `UserSettings/`**, so it is per-user and not shared through
  source control. Use a preset to share a list.
- **Apply and Revert write to disk.** A crash mid-session can leave temporary values in an
  asset.

---

## 10. Troubleshooting

**The header says "nothing to tune yet" in Play Mode.**
The list is empty. Add an asset; it goes live immediately, without leaving Play Mode.

**The header shows 0 references patched.**
Nothing in the loaded scenes holds the asset in a serialized field. If your code reaches it
by path or through another asset, use **Apply**. If the object was spawned later, press
**Re-patch**.

**Editing a value does nothing.**
Almost always the caching mistake in section 6. Check whether the value is read in `Update`
or copied in `Awake`. If your system loads the asset by path rather than through a
serialized field, use **Apply** instead.

**A newly spawned object ignores the tuning.**
It was created after patching. Press **Re-patch**, or call `RepatchSingleObject` when you
spawn it.

**My changes disappeared when I left Play Mode.**
They were not Perma Saved. Only **Perma Save** survives; **Apply** is rolled back by design.

**Values in the window look wrong after a crash.**
An interrupted session can leave temporarily applied values on the asset. Restore the asset
from source control.
