using UnityEngine;
using UnityEditor;
using PipeSorting.Builder;
using PipeSorting.Data;

namespace PipeSorting.Editor
{
    [CustomEditor(typeof(LevelBuilder))]
    public class LevelBuilderEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            LevelBuilder builder = (LevelBuilder)target;

            GUILayout.Space(20);
            EditorGUILayout.LabelField("Bidirectional Level Editor", EditorStyles.boldLabel);
            
            if (GUILayout.Button("⚡ Build Level", GUILayout.Height(30)))
            {
                builder.BuildLevel();
            }

            GUILayout.Space(10);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add Tube", GUILayout.Height(25)))
            {
                AddTube(builder);
            }
            if (GUILayout.Button("- Remove Tube", GUILayout.Height(25)))
            {
                RemoveTube(builder);
            }
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.2f); // Green tint
            if (GUILayout.Button("💾 Save Scene → LevelData", GUILayout.Height(30)))
            {
                builder.SaveSceneToLevelData();
            }
            GUI.backgroundColor = Color.white; // Reset color
        }

        private void AddTube(LevelBuilder builder)
        {
            if (builder.levelData == null)
            {
                Debug.LogWarning("[LevelBuilderEditor] No LevelData assigned. Cannot add tube.");
                return;
            }

            // Read existing scene tubes if any exist
            builder.SaveSceneToLevelData();
            
            // Add a new tube with a default slot
            if (builder.levelData.tubes == null)
                builder.levelData.tubes = new System.Collections.Generic.List<TubeData>();

            TubeData newTube = new TubeData();
            newTube.slots.Add(BallColor.Orange);
            newTube.slots.Add(BallColor.Green);
            builder.levelData.tubes.Add(newTube);

            EditorUtility.SetDirty(builder.levelData);

            // Rebuild scene
            builder.BuildLevel();
        }

        private void RemoveTube(LevelBuilder builder)
        {
            if (builder.levelData == null || builder.levelData.tubes == null) return;
            if (builder.levelData.tubes.Count <= 1) return; // Keep at least 1 tube

            // Read existing scene tubes if any exist
            builder.SaveSceneToLevelData();

            // Remove last tube
            builder.levelData.tubes.RemoveAt(builder.levelData.tubes.Count - 1);

            EditorUtility.SetDirty(builder.levelData);

            // Rebuild scene
            builder.BuildLevel();
        }
    }
}
