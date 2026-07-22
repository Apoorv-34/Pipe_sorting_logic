// ============================================================
// LevelBuilder.cs
// Reads a LevelData asset and builds the full level in scene.
// Supports variable slots per tube, compressing ball clusters to fit.
// Bidirectional Level Editor support via SaveSceneToLevelData().
// ============================================================

using System.Collections.Generic;
using UnityEngine;
using PipeSorting.Data;
using PipeSorting.Core;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace PipeSorting.Builder
{
    public class LevelBuilder : MonoBehaviour
    {
        // --------------------------------------------------------
        // Inspector — Configuration
        // --------------------------------------------------------

        [Header("Level Configuration")]
        public LevelData levelData;

        [Header("Prefabs")]
        public GameObject tubePrefab;
        public GameObject ballPrefab;
        public GameObject holderPrefab;

        [Header("Ball Grid Settings")]
        public float tubeInnerRadius  = 0.58f;
        public float ballDiameter     = 0.19f;
        public float tubeInnerHeight  = 2.6f;    // Fixed visual height for all tubes
        public float bottomSlotStartY = -1.30f;
        public float slotGap          = 0.05f;

        [Header("Ball Materials")]
        public Material matRed;
        public Material matGreen;
        public Material matOrange;
        public Material matBlue;
        public Material matYellow;
        public Material matPurple;
        public Material matPink;
        public Material matCyan;
        public Material matWhite;

        // --------------------------------------------------------
        // Events
        // --------------------------------------------------------

        public event System.Action OnLevelBuilt;

        // --------------------------------------------------------
        // Runtime References
        // --------------------------------------------------------

        [HideInInspector] public List<GameObject> spawnedTubes  = new List<GameObject>();
        [HideInInspector] public GameObject        spawnedHolder;

        // --------------------------------------------------------
        // Private — Scene Containers
        // --------------------------------------------------------

        private Transform _tubeContainer;
        private Transform _holderContainer;

        // --------------------------------------------------------
        // Unity Lifecycle
        // --------------------------------------------------------

        private void Start()
        {
            if (Application.isPlaying)
                BuildLevel();
        }

        // --------------------------------------------------------
        // Public API
        // --------------------------------------------------------

        [ContextMenu("Build Level")]
        public void BuildLevel()
        {
            if (levelData == null || !levelData.IsValid()) return;

            ClearLevel();
            CreateContainers();
            SpawnTubes();
            SpawnInitialHolder();

            OnLevelBuilt?.Invoke();

            Debug.Log($"[LevelBuilder] Level {levelData.levelNumber} built — {levelData.tubes.Count} tubes.");
        }

        [ContextMenu("Clear Level")]
        public void ClearLevel()
        {
            if (_tubeContainer   != null) DestroyImmediate(_tubeContainer.gameObject);
            if (_holderContainer != null) DestroyImmediate(_holderContainer.gameObject);
            spawnedTubes.Clear();
            spawnedHolder = null;
        }

        // --------------------------------------------------------
        // Scene Containers
        // --------------------------------------------------------

        private void CreateContainers()
        {
            var tubesGO = new GameObject("--- Tubes ---");
            _tubeContainer = tubesGO.transform;
            _tubeContainer.SetParent(transform);
            _tubeContainer.localPosition = Vector3.zero;

            var holdersGO = new GameObject("--- Holders ---");
            _holderContainer = holdersGO.transform;
            _holderContainer.SetParent(transform);
            _holderContainer.localPosition = Vector3.zero;
        }

        // --------------------------------------------------------
        // Tube Spawning
        // --------------------------------------------------------

        private void SpawnTubes()
        {
            if (tubePrefab == null) { Debug.LogError("[LevelBuilder] Tube Prefab missing!"); return; }

            int   count  = levelData.tubes.Count;
            float totalW = (count - 1) * levelData.tubeSpacing;
            float startX = -totalW / 2f;

            for (int i = 0; i < count; i++)
            {
                TubeData data = levelData.tubes[i];
                Vector3  pos  = new Vector3(startX + i * levelData.tubeSpacing, 0.8f, 0f);

                GameObject tubeGO = Instantiate(tubePrefab, pos, Quaternion.identity, _tubeContainer);
                tubeGO.name = $"Tube_{i:D2}";
                spawnedTubes.Add(tubeGO);

                // Create visual ball clusters
                Transform  ballsContainer = CreateBallsContainer(tubeGO.transform);
                
                // Attach TubeController
                TubeController tc = tubeGO.AddComponent<TubeController>();
                List<GameObject> slotGOs = RespawnTubeSlots(tc, data.slots, ballsContainer);
                tc.Initialize(data.slots, ballsContainer, slotGOs, this);
            }
        }

        // --------------------------------------------------------
        // Holder Spawning
        // --------------------------------------------------------

        private void SpawnInitialHolder()
        {
            HolderData data = levelData.GetRuntimeHolder();
            Vector3    pos  = new Vector3(0f, levelData.stagingAreaY, 0f);

            spawnedHolder = SpawnHolderAtPosition(pos, data.slotColor);
            spawnedHolder.name = "ActiveHolder";
        }

        public GameObject SpawnHolderAtPosition(Vector3 worldPos, BallColor color)
        {
            if (holderPrefab == null) return null;

            GameObject holderGO = Instantiate(holderPrefab, worldPos, Quaternion.identity, _holderContainer);
            holderGO.name = "Holder";

            GameObject ballClusterGO = null;
            if (color != BallColor.None)
                ballClusterGO = RespawnHolderBalls(holderGO.transform, color);

            HolderController hc = holderGO.AddComponent<HolderController>();
            hc.Initialize(color, ballClusterGO, this);

            return holderGO;
        }

        // --------------------------------------------------------
        // Visual Respawn Helpers
        // --------------------------------------------------------

        public List<GameObject> RespawnTubeSlots(TubeController tube, Transform ballsContainer)
        {
            return RespawnTubeSlots(tube, tube.Slots, ballsContainer);
        }

        public List<GameObject> RespawnTubeSlots(TubeController tube, List<BallColor> slots, Transform ballsContainer)
        {
            List<GameObject> spawned = new List<GameObject>();
            if (ballPrefab == null) return spawned;

            List<Vector2> cross = BuildCrossSection();
            
            int count = Mathf.Max(1, slots.Count);
            float slotHeight = (tubeInnerHeight / count) - slotGap;
            int layers = Mathf.Max(1, (int)(slotHeight / ballDiameter));
            
            float stepOffset = slotHeight + slotGap;

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == BallColor.None) continue;

                float startY = bottomSlotStartY + (i * stepOffset);
                GameObject slotGO = SpawnSlot(ballsContainer, cross, slots[i], startY, layers, $"Slot_{i}");
                spawned.Add(slotGO);
            }

            return spawned;
        }

        public GameObject RespawnHolderBalls(Transform holderTransform, BallColor color)
        {
            if (ballPrefab == null || color == BallColor.None) return null;

            List<Vector2> cross = BuildCrossSection();
            Material      mat   = GetMaterialForColor(color);

            var cluster = new GameObject($"Slot_{color}");
            cluster.transform.SetParent(holderTransform);
            cluster.transform.localPosition = Vector3.zero;

            // Holder always carries 1 medium slot (approx 4 layers)
            int holderLayers = 4;
            float startY = -(holderLayers * ballDiameter) * 0.48f;
            int   idx    = 0;

            for (int layer = 0; layer < holderLayers; layer++)
            {
                float y      = startY + layer * ballDiameter;
                float offset = (layer % 2 == 0) ? 0f : ballDiameter * 0.4f;

                foreach (Vector2 xz in cross)
                {
                    var ballGO = Instantiate(ballPrefab, cluster.transform);
                    ballGO.name = $"Ball_{idx:D3}";
                    ballGO.transform.localPosition = new Vector3(xz.x + offset, y, xz.y);
                    ballGO.transform.localScale    = Vector3.one * (ballDiameter * 1.05f);

                    if (mat != null)
                    {
                        var r = ballGO.GetComponentInChildren<Renderer>();
                        if (r) r.sharedMaterial = mat;
                    }
                    idx++;
                }
            }

            return cluster;
        }

        // --------------------------------------------------------
        // Internal Spawn Helpers
        // --------------------------------------------------------

        private Transform CreateBallsContainer(Transform tubeTransform)
        {
            var container = new GameObject("Balls");
            container.transform.SetParent(tubeTransform);
            container.transform.localPosition = Vector3.zero;
            return container.transform;
        }

        public GameObject SpawnSlot(
            Transform      parent,
            List<Vector2>  cross,
            BallColor      color,
            float          startY,
            int            layers,
            string         slotName)
        {
            Material mat    = GetMaterialForColor(color);
            var      slotGO = new GameObject($"{slotName}_{color}");
            slotGO.transform.SetParent(parent);
            slotGO.transform.localPosition = Vector3.zero;

            int idx = 0;
            for (int layer = 0; layer < layers; layer++)
            {
                float y      = startY + layer * ballDiameter;
                float offset = (layer % 2 == 0) ? 0f : ballDiameter * 0.4f;

                foreach (Vector2 xz in cross)
                {
                    var ballGO = Instantiate(ballPrefab, slotGO.transform);
                    ballGO.name = $"Ball_{idx:D3}";
                    ballGO.transform.localPosition = new Vector3(xz.x + offset, y, xz.y);
                    ballGO.transform.localScale    = Vector3.one * (ballDiameter * 1.05f);

                    if (mat != null)
                    {
                        var r = ballGO.GetComponentInChildren<Renderer>();
                        if (r) r.sharedMaterial = mat;
                    }
                    idx++;
                }
            }

            return slotGO;
        }

        public List<Vector2> BuildCrossSection()
        {
            var   positions = new List<Vector2>();
            float r2        = tubeInnerRadius * tubeInnerRadius;
            float step      = ballDiameter;

            for (float x = -tubeInnerRadius; x <= tubeInnerRadius + 0.001f; x += step)
                for (float z = -tubeInnerRadius; z <= tubeInnerRadius + 0.001f; z += step)
                    if (x * x + z * z <= r2 * 0.82f)
                        positions.Add(new Vector2(x, z));

            return positions;
        }

        public Material GetMaterialForColor(BallColor color) => color switch
        {
            BallColor.Red    => matRed,
            BallColor.Green  => matGreen,
            BallColor.Orange => matOrange,
            BallColor.Blue   => matBlue,
            BallColor.Yellow => matYellow,
            BallColor.Purple => matPurple,
            BallColor.Pink   => matPink,
            BallColor.Cyan   => matCyan,
            BallColor.White  => matWhite,
            _                => null
        };

        // --------------------------------------------------------
        // Dynamic Slot Math Helpers
        // --------------------------------------------------------

        public float GetSlotHeightForTube(TubeController tube)
        {
            int count = Mathf.Max(1, tube.Slots.Count);
            return tubeInnerHeight / count;
        }

        public int GetLayersPerSlot(TubeController tube)
        {
            float usableHeight = GetSlotHeightForTube(tube) - slotGap;
            return Mathf.Max(1, (int)(usableHeight / ballDiameter));
        }

#if UNITY_EDITOR
        // --------------------------------------------------------
        // Bidirectional Editing 
        // --------------------------------------------------------

        [ContextMenu("Save Scene → LevelData")]
        public void SaveSceneToLevelData()
        {
            if (levelData == null)
            {
                Debug.LogError("[LevelBuilder] No LevelData assigned to save to!");
                return;
            }

            if (_tubeContainer == null)
            {
                Debug.LogError("[LevelBuilder] No scene tubes found. Build Level first!");
                return;
            }

            // Read tube states from scene
            TubeController[] controllers = _tubeContainer.GetComponentsInChildren<TubeController>();
            
            List<TubeData> newTubes = new List<TubeData>();
            foreach (TubeController tc in controllers)
            {
                TubeData td = new TubeData();
                td.slots = new List<BallColor>(tc.Slots);
                newTubes.Add(td);
            }

            levelData.tubes = newTubes;

            // Read holder state if it exists
            if (_holderContainer != null)
            {
                HolderController hc = _holderContainer.GetComponentInChildren<HolderController>();
                if (hc != null && levelData.initialHolder != null)
                {
                    levelData.initialHolder.slotColor = hc.SlotColor;
                }
            }

            EditorUtility.SetDirty(levelData);
            AssetDatabase.SaveAssets();

            Debug.Log($"[LevelBuilder] Successfully saved {newTubes.Count} tubes to {levelData.name}!");
        }
#endif
    }
}
