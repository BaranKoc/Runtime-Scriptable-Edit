using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

namespace BaranKoc.RuntimeScriptableEdit
{
    /// <summary>
    /// The list of assets this user is tuning, plus the window's preferences. Stored under
    /// UserSettings/, so it is per-user and stays out of source control the same way the old
    /// EditorPrefs profile path did, but without needing a profile asset to exist first.
    /// </summary>
    [FilePath("UserSettings/RuntimeScriptableEdit.asset", FilePathAttribute.Location.ProjectFolder)]
    public class RuntimeScriptableEditSession : ScriptableSingleton<RuntimeScriptableEditSession>
    {
        private const string LEGACY_PROFILE_PREF_KEY = "RuntimeScriptableEdit_ActiveProfilePath";
        private const string LEGACY_CONFIRM_APPLY_KEY = "RuntimeScriptableEdit_ConfirmApply";
        private const string LEGACY_CONFIRM_PERMA_SAVE_KEY = "RuntimeScriptableEdit_ConfirmPermaSave";
        private const string LEGACY_CONFIRM_REVERT_KEY = "RuntimeScriptableEdit_ConfirmRevert";

        [SerializeField] private List<ScriptableObject> assets = new List<ScriptableObject>();
        [SerializeField] private bool migratedLegacyPrefs;

        public bool confirmOnApply = false;
        public bool confirmOnPermaSave = true;
        public bool confirmOnRevert = false;
        public bool openWindowOnPlay = false;

        /// <summary>Raised whenever the asset list changes, from any source.</summary>
        public static event System.Action Changed;

        public IReadOnlyList<ScriptableObject> Assets => assets;

        private void OnEnable()
        {
            MigrateLegacyPrefs();
        }

        public bool Contains(ScriptableObject asset)
        {
            return asset != null && assets.Contains(asset);
        }

        /// <summary>
        /// Adds an asset to the list. During Play Mode the asset becomes live immediately.
        /// Returns false for assets that cannot be tuned or are already listed.
        /// </summary>
        public bool Add(ScriptableObject asset)
        {
            if (!CanTune(asset) || assets.Contains(asset))
                return false;

            assets.Add(asset);
            Persist();

            if (Application.isPlaying)
            {
                RuntimeScriptableEditRegistry.AddEntry(asset);
                RuntimeScriptableEditReferenceReplacer.ReplaceAllReferences();
            }

            return true;
        }

        /// <summary>
        /// Removes an asset from the list. During Play Mode its references are put back and any
        /// change that was not Perma Saved is reverted first.
        /// </summary>
        public bool Remove(ScriptableObject asset)
        {
            if (asset == null || !assets.Remove(asset))
                return false;

            Persist();

            if (Application.isPlaying)
            {
                RuntimeScriptableEditReferenceReplacer.RestoreReferencesFor(asset);
                RuntimeScriptableEditRegistry.RemoveEntry(asset);
            }

            return true;
        }

        /// <summary>
        /// Swaps one listed asset for another in the same position. During Play Mode the old
        /// asset is taken out of live tuning and the new one goes live.
        /// </summary>
        public bool Replace(ScriptableObject oldAsset, ScriptableObject newAsset)
        {
            int index = assets.IndexOf(oldAsset);
            if (index < 0 || !CanTune(newAsset) || assets.Contains(newAsset))
                return false;

            if (Application.isPlaying)
            {
                RuntimeScriptableEditReferenceReplacer.RestoreReferencesFor(oldAsset);
                RuntimeScriptableEditRegistry.RemoveEntry(oldAsset);
            }

            assets[index] = newAsset;
            Persist();

            if (Application.isPlaying)
            {
                RuntimeScriptableEditRegistry.AddEntry(newAsset);
                RuntimeScriptableEditReferenceReplacer.ReplaceAllReferences();
            }

            return true;
        }

        /// <summary>Changes an asset's position in the list. Order is display only.</summary>
        public void Move(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || fromIndex >= assets.Count || toIndex < 0 || toIndex >= assets.Count || fromIndex == toIndex)
                return;

            ScriptableObject asset = assets[fromIndex];
            assets.RemoveAt(fromIndex);
            assets.Insert(toIndex, asset);
            Persist();
        }

        /// <summary>Drops rows whose asset was deleted.</summary>
        public void RemoveMissing()
        {
            if (assets.RemoveAll(asset => asset == null) > 0)
                Persist();
        }

        public void Clear()
        {
            for (int i = assets.Count - 1; i >= 0; i--)
            {
                Remove(assets[i]);
            }

            // Missing (deleted) assets are not reached by Remove, which needs a live reference.
            assets.Clear();
            Persist();
        }

        /// <summary>
        /// Copies a preset's assets into the list. With replace, the current list is cleared first.
        /// </summary>
        public void LoadPreset(RuntimeScriptableEditProfile preset, bool replace)
        {
            if (preset == null || preset.tunableAssets == null)
                return;

            if (replace)
                Clear();

            foreach (var asset in preset.tunableAssets)
            {
                Add(asset);
            }
        }

        /// <summary>
        /// Writes the current list to a new preset asset at a project-relative path.
        /// </summary>
        public RuntimeScriptableEditProfile SaveAsPreset(string assetPath)
        {
            var preset = CreateInstance<RuntimeScriptableEditProfile>();
            foreach (var asset in assets)
            {
                if (asset != null)
                    preset.tunableAssets.Add(asset);
            }

            AssetDatabase.CreateAsset(preset, assetPath);
            AssetDatabase.SaveAssetIfDirty(preset);
            return preset;
        }

        public void SavePreferences()
        {
            Save(true);
        }

        public static bool CanTune(ScriptableObject asset)
        {
            // Presets are lists of assets, not tuning targets. Only assets on disk can be
            // written back by Apply and Perma Save.
            return asset != null
                && !(asset is RuntimeScriptableEditProfile)
                && AssetDatabase.Contains(asset);
        }

        private void Persist()
        {
            Save(true);
            Changed?.Invoke();
        }

        /// <summary>
        /// Version 1.0 kept an active profile path and three confirmation flags in EditorPrefs.
        /// Bring them over once, so upgrading keeps the user's assets listed with no clicks.
        /// </summary>
        private void MigrateLegacyPrefs()
        {
            if (migratedLegacyPrefs)
                return;

            migratedLegacyPrefs = true;

            string profilePath = EditorPrefs.GetString(LEGACY_PROFILE_PREF_KEY, "");
            if (!string.IsNullOrEmpty(profilePath) && assets.Count == 0)
            {
                var profile = AssetDatabase.LoadAssetAtPath<RuntimeScriptableEditProfile>(profilePath);
                if (profile != null && profile.tunableAssets != null)
                {
                    foreach (var asset in profile.tunableAssets)
                    {
                        if (CanTune(asset) && !assets.Contains(asset))
                            assets.Add(asset);
                    }
                }
            }

            if (EditorPrefs.HasKey(LEGACY_CONFIRM_APPLY_KEY))
                confirmOnApply = EditorPrefs.GetBool(LEGACY_CONFIRM_APPLY_KEY);
            if (EditorPrefs.HasKey(LEGACY_CONFIRM_PERMA_SAVE_KEY))
                confirmOnPermaSave = EditorPrefs.GetBool(LEGACY_CONFIRM_PERMA_SAVE_KEY);
            if (EditorPrefs.HasKey(LEGACY_CONFIRM_REVERT_KEY))
                confirmOnRevert = EditorPrefs.GetBool(LEGACY_CONFIRM_REVERT_KEY);

            EditorPrefs.DeleteKey(LEGACY_PROFILE_PREF_KEY);
            EditorPrefs.DeleteKey(LEGACY_CONFIRM_APPLY_KEY);
            EditorPrefs.DeleteKey(LEGACY_CONFIRM_PERMA_SAVE_KEY);
            EditorPrefs.DeleteKey(LEGACY_CONFIRM_REVERT_KEY);

            Save(true);
        }
    }
}
