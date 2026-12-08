<h1 align="center">Runtime Scriptable Edit</h1>

<p align="center">
  <em>Tune your ScriptableObject config assets while the game is running &mdash; and keep the changes when you stop.</em>
</p>

<p align="center">
  <a href="https://github.com/BaranKoc/Runtime-Scriptable-Edit/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/BaranKoc/Runtime-Scriptable-Edit?label=release"></a>
  <img alt="Unity 6000.0.68f1 or newer" src="https://img.shields.io/badge/Unity-6000.0.68f1%2B-000000?logo=unity&logoColor=white">
  <img alt="Editor only" src="https://img.shields.io/badge/scope-Editor%20only-blue">
  <img alt="No dependencies" src="https://img.shields.io/badge/dependencies-none-brightgreen">
</p>

---

Unity throws away ScriptableObject edits made during Play Mode the moment you leave it. So
the usual tuning loop is: play, guess, stop, edit, play again.

Runtime Scriptable Edit replaces that loop. Drop an asset into one window, press Play, and
edit a disposable copy of it live. When you are happy, **Perma Save** writes the values back
to the real asset. Everything else is thrown away when you stop.

<p align="center">
  <img alt="The Runtime Scriptable Edit window in Play Mode" src="Documentation/Images/window.png" width="551">
</p>

<p align="center">
  <strong>Editor-only.</strong> Nothing in this package is compiled into a build.
</p>

---

<h2>📋 Requirements</h2>

<table>
  <tr><td><strong>Unity</strong></td><td>6000.0.68f1 or newer</td></tr>
  <tr><td><strong>Render pipeline</strong></td><td>Any &mdash; Built-in, URP and HDRP all work</td></tr>
  <tr><td><strong>Dependencies</strong></td><td>None</td></tr>
</table>

---

<h2>⚙️ Installation</h2>

<details open>
<summary><strong>Unity package (recommended)</strong></summary>

<br>

1. Download `RuntimeScriptableEdit-vX.Y.Z.unitypackage` from the
   [latest release](https://github.com/BaranKoc/Runtime-Scriptable-Edit/releases/latest).
2. In Unity: `Assets > Import Package > Custom Package…` and pick the file.

It installs to `Assets/RuntimeScriptableEdit/` and needs no further setup.

</details>

<details>
<summary><strong>From source</strong></summary>

<br>

Clone or download this repository into any folder inside your project's `Assets` folder:

```
git clone https://github.com/BaranKoc/Runtime-Scriptable-Edit.git Assets/RuntimeScriptableEdit
```

> **Note**
> It does **not** need to go in an `Editor` folder. The package carries its own assembly
> definitions, and the editor code is already restricted to the Editor platform. Placing the
> whole package inside `Assets/Editor/` would force the runtime and demo code into the
> Editor assembly too, which breaks the demo scene.

</details>

---

<h2>🚀 Quick start</h2>

<table>
  <tr>
    <td align="center"><strong>1</strong></td>
    <td><strong>Open the window.</strong><br><code>Tools &gt; RuntimeScriptableEdit &gt; Runtime Scriptable Edit Window</code></td>
  </tr>
  <tr>
    <td align="center"><strong>2</strong></td>
    <td><strong>Add the assets you want to tune.</strong><br>Drag ScriptableObjects into the window, press <code>+</code>, or right-click them in the Project window and choose <code>Runtime Scriptable Edit &gt; Tune Live</code>.</td>
  </tr>
  <tr>
    <td align="center"><strong>3</strong></td>
    <td><strong>Press Play and tune.</strong><br>Each asset gets an inspector in the window. Edits apply on the next frame. Press <strong>Perma Save</strong> to keep them.</td>
  </tr>
</table>

You can add and remove assets at any time, including during Play Mode. The list is stored
per user in `UserSettings/`, so it never ends up in source control.

<h3>What the three buttons do</h3>

<table>
  <tr>
    <th align="left">Button</th>
    <th align="left">Effect</th>
  </tr>
  <tr>
    <td><strong>Apply</strong></td>
    <td>Writes to the real asset now, but it is rolled back when Play Mode ends</td>
  </tr>
  <tr>
    <td><strong>Perma Save</strong></td>
    <td>Writes to the real asset and keeps it after Play Mode ends</td>
  </tr>
  <tr>
    <td><strong>Revert</strong></td>
    <td>Restores the values from the last Perma Save, or from when Play Mode began</td>
  </tr>
</table>

Each asset card shows its state: <code>Queued</code> (waiting for Play), <code>Live</code>,
<code>Modified</code> (differs from its revert point) or <code>Saved</code>.

> **Warning**
> Anything you have not **Perma Saved** is reverted automatically on exiting Play Mode.

<h3>Presets</h3>

A preset is a saved list of assets, handy when you switch between tuning sessions
(`CombatTuning`, `MovementTuning`). Save the current list from the **Presets** tab, and load
or merge it later from the same tab, by dropping it into the window, or with
`Runtime Scriptable Edit > Load as Preset` on the asset. Presets are optional.

---

<h2>🎮 Demo scene</h2>

`Demo/Scenes/RuntimeScriptableEditDemo.unity`

A capsule patrols and bounces using nothing but the values in `DemoMovementConfig`. The
on-screen readout shows the values being read on the current frame, so dragging a slider in
the window while the scene runs shows the number and the motion changing together.

Open the scene, drag `Demo/Data/DemoMovementConfig` into the window (or load the demo
preset), press Play, and start tuning.

---

<h2>⚠️ The one rule your own code has to follow</h2>

Read config values **when you use them**. Do not copy them into fields at startup:

```csharp
// Live tuning works — the value is read on the frame it is needed.
void Update()
{
    transform.position += transform.forward * config.moveSpeed * Time.deltaTime;
}

// Live tuning silently does nothing — the value was captured before you could edit it.
void Awake()
{
    cachedSpeed = config.moveSpeed;
}
```

The package swaps your component's *reference* to point at a runtime copy. A value already
copied out of the asset is beyond its reach. Assets reached only through another asset or
loaded by path (`Resources.Load`, Addressables) are not repointed either; press **Apply** to
push the values onto the real asset for those.

---

<h2>📖 Documentation</h2>

Full setup guide, API reference and troubleshooting:

* **[Documentation/QuickStart.md](Documentation/QuickStart.md)**
* **[CHANGELOG.md](CHANGELOG.md)**

---

<h2>📁 Package layout</h2>

```
RuntimeScriptableEdit/
├── Runtime/          RuntimeScriptableEditProfile (presets) — the only type your build-time code sees
├── Editor/           Session, bootstrap, registry, reference replacer, editor window
├── Demo/             Sample config, mover, HUD and the demo scene
└── Documentation/    Setup guide and images
```

---

<h2>📦 Releases</h2>

Every version is published on the
[Releases page](https://github.com/BaranKoc/Runtime-Scriptable-Edit/releases) as a
`.unitypackage`. Bug reports and ideas are welcome in
[Issues](https://github.com/BaranKoc/Runtime-Scriptable-Edit/issues).
