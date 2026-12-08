using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BaranKoc.RuntimeScriptableEdit
{
    public static class RuntimeScriptableEditRegistry
    {
        public class ScriptableEditEntry
        {
            public ScriptableObject originalAsset;
            public ScriptableObject runtimeCopy;
            public ScriptableObject revertSnapshot;
            public bool isPermaSaved;

            // True while the asset on disk holds values Temporary Apply wrote, which only a
            // Revert puts back. Lets Revert skip the disk write for an untouched asset, so
            // leaving Play Mode does not re-save (and check out) every tuned asset.
            private bool originalHasTemporaryValues;

            private string snapshotJson;
            private string runtimeJson;
            private bool isModified;

            /// <summary>
            /// Whether the runtime copy differs from the revert point. Cached; call
            /// <see cref="RefreshModified"/> after editing the runtime copy.
            /// </summary>
            public bool IsModified => isModified;

            public ScriptableEditEntry(ScriptableObject original)
            {
                originalAsset = original;
                CreateRuntimeCopy();
                CreateRevertSnapshot();
                RefreshModified();
            }

            public void RefreshModified()
            {
                if (runtimeCopy == null || revertSnapshot == null)
                {
                    isModified = false;
                    return;
                }

                if (snapshotJson == null)
                    snapshotJson = ValuesToJson(revertSnapshot);

                runtimeJson = ValuesToJson(runtimeCopy);
                isModified = runtimeJson != snapshotJson;
            }

            // The copies are named "(Runtime)" and "(Snapshot)", so the name is cut out before
            // comparing. Everything else in the JSON is a serialized value.
            private static readonly Regex NameField = new Regex(@"""m_Name"":""(?:[^""\\]|\\.)*"",?");

            private static string ValuesToJson(ScriptableObject obj)
            {
                return NameField.Replace(EditorJsonUtility.ToJson(obj), "");
            }

            private void CreateRuntimeCopy()
            {
                if (originalAsset == null) return;

                runtimeCopy = Object.Instantiate(originalAsset);
                runtimeCopy.name = $"{originalAsset.name} (Runtime)";

                // These copies are not assets and must outlive any scene load that happens
                // during play mode. Without DontSave, loading a second scene destroys them
                // and every patched reference goes null mid-session.
                runtimeCopy.hideFlags = HideFlags.DontSave;
            }

            private void CreateRevertSnapshot()
            {
                if (originalAsset == null) return;

                revertSnapshot = Object.Instantiate(originalAsset);
                revertSnapshot.name = $"{originalAsset.name} (Snapshot)";
                revertSnapshot.hideFlags = HideFlags.DontSave;
            }

            public void Apply()
            {
                if (runtimeCopy == null || originalAsset == null)
                {
                    Debug.LogWarning("Cannot apply: missing runtime or asset reference");
                    return;
                }

                // CopySerialized overwrites every serialized field, including the name and the
                // hide flags. Both belong to the destination object rather than to the values
                // being copied, so they are captured and put back. Letting the copy's
                // DontSave flag through would stop the asset writing to disk entirely.
                string originalName = originalAsset.name;
                HideFlags originalHideFlags = originalAsset.hideFlags;

                Undo.RecordObject(originalAsset, "Apply Runtime Changes");
                EditorUtility.CopySerialized(runtimeCopy, originalAsset);
                originalAsset.name = originalName;
                originalAsset.hideFlags = originalHideFlags;
                EditorUtility.SetDirty(originalAsset);
                AssetDatabase.SaveAssetIfDirty(originalAsset);

                originalHasTemporaryValues = true;
                isPermaSaved = false;
            }

            public void PermaSave()
            {
                if (runtimeCopy == null || originalAsset == null || revertSnapshot == null)
                {
                    Debug.LogWarning("Cannot perma save: missing references");
                    return;
                }

                // See Apply() — name and hide flags survive the copy deliberately.
                string originalName = originalAsset.name;
                HideFlags originalHideFlags = originalAsset.hideFlags;

                Undo.RecordObject(originalAsset, "Perma Save Runtime Changes");
                EditorUtility.CopySerialized(runtimeCopy, originalAsset);
                originalAsset.name = originalName;
                originalAsset.hideFlags = originalHideFlags;
                EditorUtility.SetDirty(originalAsset);
                AssetDatabase.SaveAssetIfDirty(originalAsset);

                string snapshotName = revertSnapshot.name;
                EditorUtility.CopySerialized(runtimeCopy, revertSnapshot);
                revertSnapshot.name = snapshotName;
                revertSnapshot.hideFlags = HideFlags.DontSave;
                snapshotJson = null;
                RefreshModified();

                originalHasTemporaryValues = false;
                isPermaSaved = true;
            }

            public void Revert()
            {
                if (runtimeCopy == null || revertSnapshot == null)
                {
                    Debug.LogWarning("Cannot revert: missing runtime or snapshot reference");
                    return;
                }

                // Without this the runtime copy inherits the snapshot's "(Snapshot)" name and
                // shows up under the wrong label in the tuning window.
                string runtimeName = runtimeCopy.name;

                EditorUtility.CopySerialized(revertSnapshot, runtimeCopy);
                runtimeCopy.name = runtimeName;
                runtimeCopy.hideFlags = HideFlags.DontSave;

                if (originalHasTemporaryValues)
                {
                    Apply();
                    originalHasTemporaryValues = false;
                }

                RefreshModified();
                isPermaSaved = false;
            }

            public void Cleanup()
            {
                if (runtimeCopy != null)
                {
                    Object.DestroyImmediate(runtimeCopy);
                    runtimeCopy = null;
                }

                if (revertSnapshot != null)
                {
                    Object.DestroyImmediate(revertSnapshot);
                    revertSnapshot = null;
                }
            }
        }

        private static Dictionary<ScriptableObject, ScriptableEditEntry> registry = new Dictionary<ScriptableObject, ScriptableEditEntry>();
        private static RuntimeScriptableEditProfile activeProfile;

        public static bool IsInitialized => registry.Count > 0;
        public static RuntimeScriptableEditProfile ActiveProfile => activeProfile;
        public static IReadOnlyDictionary<ScriptableObject, ScriptableEditEntry> Entries => registry;

        public static void Initialize(RuntimeScriptableEditProfile profile)
        {
            if (profile == null)
            {
                Debug.LogWarning("Cannot initialize RuntimeScriptableEditRegistry: profile is null");
                return;
            }

            Initialize(profile.tunableAssets);
            activeProfile = profile;
        }

        public static void Initialize(IEnumerable<ScriptableObject> assets)
        {
            Clear();

            if (assets == null)
                return;

            // Empty and duplicated rows are skipped rather than reported. The session never
            // stores them, and a preset's "+" button produces both as a normal authoring state.
            foreach (var asset in assets)
            {
                AddEntry(asset);
            }
        }

        /// <summary>
        /// Creates a runtime copy for one more asset. Call
        /// <see cref="RuntimeScriptableEditReferenceReplacer.ReplaceAllReferences"/> afterwards
        /// to point the scene at it.
        /// </summary>
        public static ScriptableEditEntry AddEntry(ScriptableObject asset)
        {
            if (asset == null || registry.ContainsKey(asset))
                return null;

            var entry = new ScriptableEditEntry(asset);
            registry[asset] = entry;
            return entry;
        }

        /// <summary>
        /// Drops one asset from live tuning, reverting it unless it was Perma Saved. Restore its
        /// references with <see cref="RuntimeScriptableEditReferenceReplacer.RestoreReferencesFor"/>
        /// first, for the same reason the exit path restores before clearing.
        /// </summary>
        public static void RemoveEntry(ScriptableObject asset)
        {
            if (asset == null || !registry.TryGetValue(asset, out var entry))
                return;

            if (!entry.isPermaSaved)
                entry.Revert();

            entry.Cleanup();
            registry.Remove(asset);
        }

        public static ScriptableEditEntry GetEntry(ScriptableObject asset)
        {
            if (asset == null) return null;
            return registry.TryGetValue(asset, out var entry) ? entry : null;
        }

        public static ScriptableObject GetRuntimeCopy(ScriptableObject originalAsset)
        {
            var entry = GetEntry(originalAsset);
            return entry?.runtimeCopy;
        }

        public static bool IsOriginalAsset(ScriptableObject asset)
        {
            return registry.ContainsKey(asset);
        }

        public static void ApplyAll()
        {
            foreach (var entry in registry.Values)
            {
                entry.Apply();
            }
        }

        public static void PermaSaveAll()
        {
            foreach (var entry in registry.Values)
            {
                entry.PermaSave();
            }
        }

        public static void RevertAll()
        {
            foreach (var entry in registry.Values)
            {
                entry.Revert();
            }
        }

        public static void RevertTemporaryChanges()
        {
            foreach (var entry in registry.Values)
            {
                if (!entry.isPermaSaved)
                {
                    entry.Revert();
                }
            }
        }

        public static void Clear()
        {
            foreach (var entry in registry.Values)
            {
                entry.Cleanup();
            }

            registry.Clear();
            activeProfile = null;
        }
    }
}
