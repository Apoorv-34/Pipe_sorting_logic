using UnityEngine;
using UnityEditor;
using PipeSorting.Core;
using PipeSorting.Data;

namespace PipeSorting.Editor
{
    [CustomEditor(typeof(TubeController))]
    public class TubeControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            TubeController tube = (TubeController)target;

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Runtime state view. Changes here won't save back to LevelData.", MessageType.Info);
                DrawDefaultInspector();
                return;
            }

            if (tube.Slots == null) return;

            EditorGUILayout.LabelField("Tube Slots Setup", EditorStyles.boldLabel);
            
            // Slot Count
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Slot Count: {tube.Slots.Count}", GUILayout.Width(100));
            
            if (GUILayout.Button("▼", GUILayout.Width(30)))
            {
                if (tube.Slots.Count > 1)
                {
                    tube.Slots.RemoveAt(tube.Slots.Count - 1);
                    tube.RefreshVisuals();
                    MarkDirty();
                }
            }
            if (GUILayout.Button("▲", GUILayout.Width(30)))
            {
                tube.Slots.Add(BallColor.None);
                tube.RefreshVisuals();
                MarkDirty();
            }
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(10);

            // Display slots from TOP to BOTTOM for intuitive editing (top is highest index)
            for (int i = tube.Slots.Count - 1; i >= 0; i--)
            {
                string label = $"Slot {i}";
                if (i == tube.Slots.Count - 1) label += " (Top)";
                if (i == 0) label += " (Bottom)";

                EditorGUI.BeginChangeCheck();
                BallColor newColor = (BallColor)EditorGUILayout.EnumPopup(label, tube.Slots[i]);
                if (EditorGUI.EndChangeCheck())
                {
                    tube.Slots[i] = newColor;
                    tube.RefreshVisuals();
                    MarkDirty();
                }
            }

            GUILayout.Space(15);
            if (GUILayout.Button("↺ Rebuild Visuals", GUILayout.Height(25)))
            {
                tube.RefreshVisuals();
            }
        }

        private void MarkDirty()
        {
            Undo.RecordObject(target, "Change Tube Slots");
            if (!Application.isPlaying)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                    UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            }
        }
    }
}
