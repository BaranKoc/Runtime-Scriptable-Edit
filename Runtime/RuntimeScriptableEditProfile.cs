using UnityEngine;
using System.Collections.Generic;

namespace BaranKoc.RuntimeScriptableEdit
{
    /// <summary>
    /// A saved list of assets to tune. Since 1.1 this is an optional preset: the window keeps its
    /// own per-user list, and a preset is loaded into it from the window's Presets tab.
    /// </summary>
    [CreateAssetMenu(fileName = "RuntimeScriptableEditPreset", menuName = "Runtime Scriptable Edit/Preset")]
    public class RuntimeScriptableEditProfile : ScriptableObject
    {
        [Header("Tunable Assets")]
        [Tooltip("ScriptableObjects this preset adds to the Runtime Scriptable Edit window when loaded")]
        public List<ScriptableObject> tunableAssets = new List<ScriptableObject>();

        [Header("Settings")]
        [Tooltip("Automatically re-patch references when new objects are instantiated")]
        public bool autoRepatchOnInstantiate = true;

        // No OnValidate stripping of nulls or duplicates. Unity's list "+" button adds an
        // empty slot on an empty list, and clones the last element on a populated one, so
        // stripping either on validate deleted the new row the moment it appeared and made
        // "+" do nothing. Both cases are handled without side effects where they matter, in
        // RuntimeScriptableEditSession, which skips them when the preset is loaded.
    }
}
