using UnityEngine;
using UnityEditor;
using UnityEditorInternal;
using System.Collections.Generic;

namespace BaranKoc.RuntimeScriptableEdit
{
    public class RuntimeScriptableEditWindow : EditorWindow
    {
        private enum Tab { Tune, Presets, Settings }

        private static readonly string[] TabNames = { "Tune", "Presets", "Settings" };

        private static readonly Color PillColor = new Color(0.17f, 0.32f, 0.52f);
        private static readonly Color LiveColor = new Color(0.27f, 0.68f, 0.38f);
        private static readonly Color ModifiedColor = new Color(0.90f, 0.62f, 0.16f);
        private static readonly Color SavedColor = new Color(0.27f, 0.55f, 0.92f);
        private static readonly Color IdleColor = new Color(0.45f, 0.45f, 0.45f);
        private static readonly Color MissingColor = new Color(0.85f, 0.30f, 0.25f);

        private static readonly Color ApplyTint = new Color(0.55f, 0.90f, 0.60f);
        private static readonly Color SaveTint = new Color(0.55f, 0.80f, 1.00f);
        private static readonly Color RevertTint = new Color(1.00f, 0.70f, 0.55f);

        [SerializeField] private Tab currentTab = Tab.Tune;
        private Vector2 scrollPosition;

        private readonly Dictionary<ScriptableObject, Editor> cachedEditors = new Dictionary<ScriptableObject, Editor>();
        private readonly Dictionary<ScriptableObject, bool> foldouts = new Dictionary<ScriptableObject, bool>();
        private ReorderableList assetList;
        private readonly List<ScriptableObject> assetRows = new List<ScriptableObject>();
        private int emptyRows;

        [System.NonSerialized] private GUIStyle titleStyle;
        [System.NonSerialized] private GUIStyle pillStyle;
        [System.NonSerialized] private GUIStyle chipStyle;
        [System.NonSerialized] private GUIStyle cardStyle;
        [System.NonSerialized] private GUIStyle dropZoneStyle;
        [System.NonSerialized] private GUIStyle typeStyle;
        [System.NonSerialized] private GUIStyle sectionStyle;
        [System.NonSerialized] private GUIStyle foldoutStyle;

        [MenuItem("Tools/RuntimeScriptableEdit/Runtime Scriptable Edit Window")]
        public static void ShowWindow()
        {
            var window = GetWindow<RuntimeScriptableEditWindow>();
            window.titleContent = new GUIContent("Runtime Scriptable Edit", EditorGUIUtility.IconContent("ScriptableObject Icon").image);
        }

        private RuntimeScriptableEditSession Session => RuntimeScriptableEditSession.instance;

        private void OnEnable()
        {
            titleContent = new GUIContent("Runtime Scriptable Edit", EditorGUIUtility.IconContent("ScriptableObject Icon").image);
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            RuntimeScriptableEditSession.Changed += Repaint;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            RuntimeScriptableEditSession.Changed -= Repaint;
            CleanupEditors();
        }

        private void OnInspectorUpdate()
        {
            // The game can change values on the runtime copy too, so keep the inspectors fresh
            // while playing. Edit Mode repaints on demand.
            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode || state == PlayModeStateChange.EnteredEditMode)
            {
                // Inspectors point at the asset in Edit Mode and at the runtime copy in Play
                // Mode. Dropping them lets the next repaint build the right one.
                CleanupEditors();
                Repaint();
            }
        }

        private void CleanupEditors()
        {
            foreach (var editor in cachedEditors.Values)
            {
                if (editor != null)
                {
                    DestroyImmediate(editor);
                }
            }
            cachedEditors.Clear();
        }

        private void OnGUI()
        {
            InitStyles();

            DrawHeader();

            EditorGUILayout.Space(4);
            currentTab = (Tab)GUILayout.Toolbar((int)currentTab, TabNames, GUILayout.Height(24));
            EditorGUILayout.Space(6);

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            switch (currentTab)
            {
                case Tab.Tune:
                    DrawTuneTab();
                    break;
                case Tab.Presets:
                    DrawPresetsTab();
                    break;
                case Tab.Settings:
                    DrawSettingsTab();
                    break;
            }

            EditorGUILayout.EndScrollView();

            HandleDragAndDrop(new Rect(0, 0, position.width, position.height));
        }

        #region Header

        private void DrawHeader()
        {
            EditorGUILayout.BeginVertical(cardStyle);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(EditorGUIUtility.IconContent("ScriptableObject Icon"), GUILayout.Width(22), GUILayout.Height(22));
            GUILayout.Label("Runtime Scriptable Edit", titleStyle, GUILayout.Height(22));
            GUILayout.FlexibleSpace();
            DrawFilledLabel("v" + RuntimeScriptableEditInfo.Version, PillColor, pillStyle);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(2);

            GetStatus(out Color statusColor, out string statusText);
            EditorGUILayout.BeginHorizontal();
            DrawDot(statusColor);
            GUILayout.Label(statusText, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void GetStatus(out Color color, out string text)
        {
            int assetCount = Session.Assets.Count;

            if (!Application.isPlaying)
            {
                color = IdleColor;
                text = assetCount == 0
                    ? "Edit Mode  ·  add an asset to start"
                    : $"Edit Mode  ·  {assetCount} asset{Plural(assetCount)} go live on Play";
                return;
            }

            if (!RuntimeScriptableEditRegistry.IsInitialized)
            {
                color = ModifiedColor;
                text = "Play Mode  ·  nothing to tune yet, add an asset";
                return;
            }

            int entryCount = RuntimeScriptableEditRegistry.Entries.Count;
            int patched = RuntimeScriptableEditReferenceReplacer.PatchedReferenceCount;
            color = LiveColor;
            text = $"Live  ·  {entryCount} asset{Plural(entryCount)}  ·  {patched} reference{Plural(patched)} patched";
        }

        #endregion

        #region Tune Tab

        private void DrawTuneTab()
        {
            GUILayout.Box("Drop ScriptableObjects here", dropZoneStyle, GUILayout.ExpandWidth(true), GUILayout.Height(30));
            EditorGUILayout.Space(2);
            DrawAssetList();

            IReadOnlyList<ScriptableObject> assets = Session.Assets;

            if (assets.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Add assets with + in the list, by dropping them into this window, or with " +
                    "Runtime Scriptable Edit > Tune Live on the asset. Then press Play and edit the values here.\n\n" +
                    "Changes are reverted when Play Mode ends unless you Save them.",
                    MessageType.None);
                return;
            }

            if (Application.isPlaying && RuntimeScriptableEditRegistry.IsInitialized)
            {
                EditorGUILayout.Space(6);
                DrawGlobalActions();
            }

            EditorGUILayout.Space(6);

            // Copy, because a card's remove button edits the list mid-loop.
            var snapshot = new List<ScriptableObject>(assets);
            foreach (var asset in snapshot)
            {
                DrawAssetCard(asset);
            }

            if (snapshot.Contains(null))
            {
                if (GUILayout.Button("Remove missing assets"))
                {
                    Session.RemoveMissing();
                }
            }
        }

        private void DrawAssetList()
        {
            // The list shows the session's assets plus empty rows added with +. Empty rows live
            // only in the window, so the session never stores a null placeholder.
            assetRows.Clear();
            assetRows.AddRange(Session.Assets);
            for (int i = 0; i < emptyRows; i++)
            {
                assetRows.Add(null);
            }

            if (assetList == null)
            {
                assetList = new ReorderableList(assetRows, typeof(ScriptableObject), true, true, true, true);
                assetList.elementHeight = EditorGUIUtility.singleLineHeight + 4;
                assetList.drawHeaderCallback = rect => EditorGUI.LabelField(rect, $"Assets ({Session.Assets.Count})");
                assetList.drawElementCallback = DrawAssetRow;
                assetList.onAddCallback = list => emptyRows++;
                assetList.onRemoveCallback = list => RemoveAssetRow(list.index);
                assetList.onReorderCallbackWithDetails = (list, from, to) => Session.Move(from, to);
            }

            assetList.DoLayoutList();
        }

        private void DrawAssetRow(Rect rect, int index, bool isActive, bool isFocused)
        {
            if (index >= assetRows.Count) return;

            rect.y += 2;
            rect.height = EditorGUIUtility.singleLineHeight;

            ScriptableObject current = assetRows[index];
            ScriptableObject picked = (ScriptableObject)EditorGUI.ObjectField(rect, current, typeof(ScriptableObject), false);
            if (picked == current)
                return;

            bool isEmptyRow = index >= Session.Assets.Count;

            if (picked == null)
            {
                // Clearing a filled row takes that asset out of tuning.
                if (!isEmptyRow)
                    RemoveAssetRow(index);
                return;
            }

            if (!RuntimeScriptableEditSession.CanTune(picked))
            {
                ShowNotification(new GUIContent($"{picked.name} cannot be tuned"));
                return;
            }

            bool changed = isEmptyRow ? Session.Add(picked) : Session.Replace(current, picked);
            if (!changed)
            {
                ShowNotification(new GUIContent($"{picked.name} is already listed"));
                return;
            }

            if (isEmptyRow)
                emptyRows--;
        }

        private void RemoveAssetRow(int index)
        {
            IReadOnlyList<ScriptableObject> assets = Session.Assets;

            if (index < 0)
                return;

            if (index >= assets.Count)
            {
                emptyRows = Mathf.Max(0, emptyRows - 1);
                return;
            }

            if (assets[index] == null)
                Session.RemoveMissing();
            else
                Session.Remove(assets[index]);
        }

        private void DrawGlobalActions()
        {
            EditorGUILayout.BeginHorizontal();

            if (TintedButton("Test All", ApplyTint, "Write all runtime values to the assets for testing; rolled back when Play Mode ends"))
            {
                if (Confirm(Session.confirmOnApply, "Test all runtime values on the assets? They are rolled back when Play Mode ends."))
                    RuntimeScriptableEditRegistry.ApplyAll();
            }

            if (TintedButton("Save All", SaveTint, "Write all runtime values to the assets and keep them"))
            {
                if (Confirm(Session.confirmOnPermaSave, "Save all changes to the assets and keep them?"))
                    RuntimeScriptableEditRegistry.PermaSaveAll();
            }

            if (TintedButton("Revert All", RevertTint, "Restore every asset to its revert point"))
            {
                if (Confirm(Session.confirmOnRevert, "Revert all changes to snapshot?"))
                    RuntimeScriptableEditRegistry.RevertAll();
            }

            if (GUILayout.Button(new GUIContent("Re-patch", "Point objects spawned since Play began at the runtime copies"), GUILayout.Height(24), GUILayout.Width(70)))
            {
                RuntimeScriptableEditReferenceReplacer.ReplaceAllReferences();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawAssetCard(ScriptableObject asset)
        {
            EditorGUILayout.BeginVertical(cardStyle);

            if (asset == null)
            {
                EditorGUILayout.BeginHorizontal();
                DrawFilledLabel("Missing", MissingColor, chipStyle);
                GUILayout.Label("Asset was deleted or moved out of the project", EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return;
            }

            RuntimeScriptableEditRegistry.ScriptableEditEntry entry = Application.isPlaying
                ? RuntimeScriptableEditRegistry.GetEntry(asset)
                : null;

            if (!foldouts.TryGetValue(asset, out bool expanded))
            {
                expanded = true;
            }

            EditorGUILayout.BeginHorizontal();
            GUIContent nameContent = new GUIContent(asset.name);
            Rect foldoutRect = GUILayoutUtility.GetRect(nameContent, foldoutStyle, GUILayout.ExpandWidth(false));
            expanded = EditorGUI.Foldout(foldoutRect, expanded, nameContent, true, foldoutStyle);
            foldouts[asset] = expanded;
            GUILayout.Label(asset.GetType().Name, typeStyle, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();

            GetChip(entry, out Color chipColor, out string chipText);
            DrawFilledLabel(chipText, chipColor, chipStyle);

            if (GUILayout.Button(new GUIContent(EditorGUIUtility.IconContent("d_Search Icon").image, "Ping the asset"), EditorStyles.iconButton, GUILayout.Width(20)))
            {
                EditorGUIUtility.PingObject(asset);
            }

            if (GUILayout.Button(new GUIContent("✕", "Stop tuning this asset"), EditorStyles.iconButton, GUILayout.Width(20)))
            {
                Session.Remove(asset);
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();

            if (expanded)
            {
                EditorGUILayout.Space(2);
                DrawCardBody(asset, entry);
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(2);
        }

        private void DrawCardBody(ScriptableObject asset, RuntimeScriptableEditRegistry.ScriptableEditEntry entry)
        {
            if (!Application.isPlaying)
            {
                // In Edit Mode this is the asset itself, so edits land on disk as usual.
                DrawInspector(asset, asset);
                return;
            }

            if (entry == null)
            {
                EditorGUILayout.HelpBox("Not live. Remove and re-add the asset to tune it.", MessageType.Warning);
                return;
            }

            EditorGUI.BeginChangeCheck();
            DrawInspector(asset, entry.runtimeCopy);
            if (EditorGUI.EndChangeCheck())
            {
                entry.RefreshModified();
            }

            EditorGUILayout.Space(4);
            DrawEntryActions(entry);
        }

        private void DrawInspector(ScriptableObject key, ScriptableObject target)
        {
            if (target == null) return;

            cachedEditors.TryGetValue(key, out Editor editor);
            Editor.CreateCachedEditor(target, null, ref editor);
            cachedEditors[key] = editor;

            if (editor != null)
            {
                editor.OnInspectorGUI();
            }
        }

        private void DrawEntryActions(RuntimeScriptableEditRegistry.ScriptableEditEntry entry)
        {
            EditorGUILayout.BeginHorizontal();

            if (TintedButton("Test", ApplyTint, "Write the runtime values to the asset for testing; rolled back when Play Mode ends", 20))
            {
                if (Confirm(Session.confirmOnApply, "Test the runtime values on the asset? They are rolled back when Play Mode ends."))
                    entry.Apply();
            }

            if (TintedButton("Save", SaveTint, "Write the runtime values to the asset and keep them", 20))
            {
                if (Confirm(Session.confirmOnPermaSave, "Save the changes to the asset and keep them?"))
                    entry.PermaSave();
            }

            using (new EditorGUI.DisabledScope(!entry.IsModified))
            {
                if (TintedButton("Revert", RevertTint, "Restore the values from the last Save, or from when Play began", 20))
                {
                    if (Confirm(Session.confirmOnRevert, "Revert to snapshot?"))
                        entry.Revert();
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        private static void GetChip(RuntimeScriptableEditRegistry.ScriptableEditEntry entry, out Color color, out string text)
        {
            if (!Application.isPlaying)
            {
                color = IdleColor;
                text = "Queued";
            }
            else if (entry == null)
            {
                color = MissingColor;
                text = "Not live";
            }
            else if (entry.IsModified)
            {
                color = ModifiedColor;
                text = "Modified";
            }
            else if (entry.isPermaSaved)
            {
                color = SavedColor;
                text = "Saved";
            }
            else
            {
                color = LiveColor;
                text = "Live";
            }
        }

        #endregion

        #region Presets Tab

        private void DrawPresetsTab()
        {
            EditorGUILayout.LabelField("Presets", sectionStyle);
            EditorGUILayout.LabelField("A preset is a saved list of assets. Load replaces the current list; Merge adds to it; ✕ deletes the preset.",EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(4);

            string[] guids = AssetDatabase.FindAssets("t:" + nameof(RuntimeScriptableEditProfile));

            if (guids.Length == 0)
            {
                EditorGUILayout.HelpBox("No presets in this project yet.", MessageType.None);
            }

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var preset = AssetDatabase.LoadAssetAtPath<RuntimeScriptableEditProfile>(path);
                if (preset == null) continue;

                int count = preset.tunableAssets != null ? preset.tunableAssets.Count : 0;

                EditorGUILayout.BeginHorizontal(cardStyle);
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(preset, typeof(RuntimeScriptableEditProfile), false);
                }
                GUILayout.Label($"{count} asset{Plural(count)}", EditorStyles.miniLabel, GUILayout.Width(60));

                if (GUILayout.Button("Load", GUILayout.Width(55)))
                {
                    Session.LoadPreset(preset, replace: true);
                    currentTab = Tab.Tune;
                }

                if (GUILayout.Button("Merge", GUILayout.Width(55)))
                {
                    Session.LoadPreset(preset, replace: false);
                    currentTab = Tab.Tune;
                }

                if (GUILayout.Button(new GUIContent("✕", "Delete this preset asset"), EditorStyles.iconButton, GUILayout.Width(20)))
                {
                    // Deleting a preset never touches the assets it lists, or the current list.
                    if (EditorUtility.DisplayDialog("Runtime Scriptable Edit", $"Delete preset '{preset.name}'?\n\n{path}\n\nThe assets it lists are not affected.", "Delete", "Cancel"))
                    {
                        AssetDatabase.DeleteAsset(path);
                        GUIUtility.ExitGUI();
                    }
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(8);

            using (new EditorGUI.DisabledScope(Session.Assets.Count == 0))
            {
                if (GUILayout.Button("Save current list as preset…", GUILayout.Height(24)))
                {
                    string path = EditorUtility.SaveFilePanelInProject("Save Preset", "RuntimeScriptableEditPreset", "asset", "Choose where to save the preset");
                    if (!string.IsNullOrEmpty(path))
                    {
                        EditorGUIUtility.PingObject(Session.SaveAsPreset(path));
                    }
                }
            }
        }

        #endregion

        #region Settings Tab

        private void DrawSettingsTab()
        {
            EditorGUILayout.LabelField("Confirmations", sectionStyle);

            EditorGUI.BeginChangeCheck();
            Session.confirmOnApply = EditorGUILayout.Toggle("Confirm Test", Session.confirmOnApply);
            Session.confirmOnPermaSave = EditorGUILayout.Toggle("Confirm Save", Session.confirmOnPermaSave);
            Session.confirmOnRevert = EditorGUILayout.Toggle("Confirm Revert", Session.confirmOnRevert);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Window", sectionStyle);
            Session.openWindowOnPlay = EditorGUILayout.Toggle("Open on Play", Session.openWindowOnPlay);

            if (EditorGUI.EndChangeCheck())
            {
                Session.SavePreferences();
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("About", sectionStyle);
            EditorGUILayout.LabelField("Your asset list and these settings are stored per user in UserSettings/RuntimeScriptableEdit.asset.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(4);

            EditorGUILayout.BeginHorizontal();
            if (EditorGUILayout.LinkButton("GitHub"))
            {
                Application.OpenURL(RuntimeScriptableEditInfo.RepositoryUrl);
            }
            if (EditorGUILayout.LinkButton("Releases"))
            {
                Application.OpenURL(RuntimeScriptableEditInfo.ReleasesUrl);
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        #endregion

        #region Input

        private void HandleDragAndDrop(Rect dropArea)
        {
            Event evt = Event.current;
            if (evt.type != EventType.DragUpdated && evt.type != EventType.DragPerform)
                return;

            if (!dropArea.Contains(evt.mousePosition))
                return;

            bool hasTunable = false;
            foreach (Object obj in DragAndDrop.objectReferences)
            {
                if (obj is ScriptableObject so && (RuntimeScriptableEditSession.CanTune(so) || so is RuntimeScriptableEditProfile))
                {
                    hasTunable = true;
                    break;
                }
            }

            if (!hasTunable)
                return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

            if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                foreach (Object obj in DragAndDrop.objectReferences)
                {
                    if (obj is RuntimeScriptableEditProfile preset)
                    {
                        // Dropping a preset merges its assets, the same as the Merge button.
                        Session.LoadPreset(preset, replace: false);
                    }
                    else if (obj is ScriptableObject so)
                    {
                        AddWithFeedback(so);
                    }
                }
                currentTab = Tab.Tune;
            }

            evt.Use();
        }

        private void AddWithFeedback(ScriptableObject asset)
        {
            if (!RuntimeScriptableEditSession.CanTune(asset))
            {
                ShowNotification(new GUIContent($"{asset.name} is not an asset on disk"));
                return;
            }

            if (!Session.Add(asset))
            {
                ShowNotification(new GUIContent($"{asset.name} is already listed"));
            }
        }

        #endregion

        #region Drawing Helpers

        private void InitStyles()
        {
            if (titleStyle != null) return;

            titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15, alignment = TextAnchor.MiddleLeft };

            pillStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 2, 2),
                fontStyle = FontStyle.Bold
            };
            pillStyle.normal.textColor = Color.white;

            chipStyle = new GUIStyle(pillStyle) { padding = new RectOffset(6, 6, 1, 1), fontSize = 9 };

            cardStyle = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(8, 8, 6, 6) };

            dropZoneStyle = new GUIStyle(EditorStyles.helpBox)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Italic
            };
            dropZoneStyle.normal.textColor = EditorStyles.centeredGreyMiniLabel.normal.textColor;

            typeStyle = new GUIStyle(EditorStyles.miniLabel);
            typeStyle.normal.textColor = EditorStyles.centeredGreyMiniLabel.normal.textColor;

            sectionStyle = new GUIStyle(EditorStyles.boldLabel);
            foldoutStyle = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
        }

        private static void DrawFilledLabel(string text, Color color, GUIStyle style)
        {
            GUIContent content = new GUIContent(text);
            Vector2 size = style.CalcSize(content);
            Rect rect = GUILayoutUtility.GetRect(size.x, size.y, GUILayout.ExpandWidth(false));
            rect.y += 1;
            EditorGUI.DrawRect(rect, color);
            GUI.Label(rect, content, style);
        }

        private static void DrawDot(Color color)
        {
            Rect rect = GUILayoutUtility.GetRect(10, 14, GUILayout.ExpandWidth(false));
            rect = new Rect(rect.x + 1, rect.y + 4, 8, 8);
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, EditorGUIUtility.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 4);
            GUI.color = previous;
        }

        private static bool TintedButton(string label, Color tint, string tooltip, float height = 24)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = tint;
            bool clicked = GUILayout.Button(new GUIContent(label, tooltip), GUILayout.Height(height));
            GUI.backgroundColor = previous;
            return clicked;
        }

        private static bool Confirm(bool requiresConfirmation, string message)
        {
            if (!requiresConfirmation)
                return true;

            return EditorUtility.DisplayDialog("Runtime Scriptable Edit", message, "Yes", "No");
        }

        private static string Plural(int count)
        {
            return count == 1 ? "" : "s";
        }

        #endregion
    }
}
