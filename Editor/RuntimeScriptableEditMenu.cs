using UnityEngine;
using UnityEditor;

namespace BaranKoc.RuntimeScriptableEdit
{
    /// <summary>
    /// Project window shortcuts, so an asset can be put under live tuning without opening the
    /// window first.
    /// </summary>
    public static class RuntimeScriptableEditMenu
    {
        private const string ROOT = "Assets/Runtime Scriptable Edit/";

        [MenuItem(ROOT + "Tune Live", false, 1100)]
        private static void TuneLive()
        {
            foreach (var asset in Selection.GetFiltered<ScriptableObject>(SelectionMode.Assets))
            {
                RuntimeScriptableEditSession.instance.Add(asset);
            }

            RuntimeScriptableEditWindow.ShowWindow();
        }

        [MenuItem(ROOT + "Tune Live", true)]
        private static bool TuneLiveValidate()
        {
            foreach (var asset in Selection.GetFiltered<ScriptableObject>(SelectionMode.Assets))
            {
                if (RuntimeScriptableEditSession.CanTune(asset) && !RuntimeScriptableEditSession.instance.Contains(asset))
                    return true;
            }
            return false;
        }

        [MenuItem(ROOT + "Stop Tuning", false, 1101)]
        private static void StopTuning()
        {
            foreach (var asset in Selection.GetFiltered<ScriptableObject>(SelectionMode.Assets))
            {
                RuntimeScriptableEditSession.instance.Remove(asset);
            }
        }

        [MenuItem(ROOT + "Stop Tuning", true)]
        private static bool StopTuningValidate()
        {
            foreach (var asset in Selection.GetFiltered<ScriptableObject>(SelectionMode.Assets))
            {
                if (RuntimeScriptableEditSession.instance.Contains(asset))
                    return true;
            }
            return false;
        }

        [MenuItem(ROOT + "Load as Preset", false, 1102)]
        private static void LoadAsPreset()
        {
            if (Selection.activeObject is RuntimeScriptableEditProfile preset)
            {
                RuntimeScriptableEditSession.instance.LoadPreset(preset, replace: true);
                RuntimeScriptableEditWindow.ShowWindow();
            }
        }

        [MenuItem(ROOT + "Load as Preset", true)]
        private static bool LoadAsPresetValidate()
        {
            return Selection.activeObject is RuntimeScriptableEditProfile;
        }
    }
}
