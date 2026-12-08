using UnityEngine;
using UnityEditor;

namespace BaranKoc.RuntimeScriptableEdit
{
    [InitializeOnLoad]
    public static class RuntimeScriptableEditBootstrap
    {
        static RuntimeScriptableEditBootstrap()
        {
            // Fast Enter Play Mode keeps the editor domain alive between play sessions, so the
            // subscription can survive a re-initialization. Detach first to stay idempotent.
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            switch (state)
            {
                case PlayModeStateChange.EnteredPlayMode:
                    InitializeScriptableEditSystem();
                    break;

                case PlayModeStateChange.ExitingPlayMode:
                    CleanupScriptableEditSystem();
                    break;
            }
        }

        private static void InitializeScriptableEditSystem()
        {
            RuntimeScriptableEditSession session = RuntimeScriptableEditSession.instance;

            if (session.openWindowOnPlay)
            {
                RuntimeScriptableEditWindow.ShowWindow();
            }

            if (session.Assets.Count == 0)
            {
                return;
            }

            RuntimeScriptableEditRegistry.Initialize(session.Assets);
            RuntimeScriptableEditReferenceReplacer.ReplaceAllReferences();
        }

        private static void CleanupScriptableEditSystem()
        {
            // Order matters. References must point back at the original assets before the
            // registry destroys the runtime copies, otherwise a project running with Reload
            // Scene disabled is left holding destroyed objects after play mode ends.
            RuntimeScriptableEditReferenceReplacer.RestoreAllReferences();
            RuntimeScriptableEditRegistry.RevertTemporaryChanges();
            RuntimeScriptableEditRegistry.Clear();
        }

        [System.Obsolete("Profiles are presets since 1.1. Use RuntimeScriptableEditSession.instance.Assets.")]
        public static RuntimeScriptableEditProfile GetActiveProfile()
        {
            return null;
        }

        [System.Obsolete("Profiles are presets since 1.1. Use RuntimeScriptableEditSession.instance.LoadPreset(profile, true).")]
        public static void SetActiveProfile(RuntimeScriptableEditProfile profile)
        {
            if (profile == null)
            {
                RuntimeScriptableEditSession.instance.Clear();
                return;
            }

            RuntimeScriptableEditSession.instance.LoadPreset(profile, replace: true);
            Debug.Log($"[Runtime Scriptable Edit] Loaded preset '{profile.name}'");
        }
    }
}
