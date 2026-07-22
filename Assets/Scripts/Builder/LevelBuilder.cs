// ============================================================
// LevelBuilder.cs
// Reads a LevelData asset and builds the full level in scene.
// Smart Multi-Row Layout:
//   - Dynamic row horizontal spacing per row (4+ tubes fit inside screen width).
//   - Dynamic vertical row Y spacing based on max tube slot count per row (zero clipping).
// 100% Designer Camera Control (reads & saves camera size & position directly from LevelData).
// Dynamic physical tube height (4 layers per slot, bottom cap attached).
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
    [ExecuteAlways]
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
        public int   layersPerSlot    = 4;        // 4 layers per slot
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

        private void OnValidate()
        {
            if (layersPerSlot <= 0) layersPerSlot = 4;
        }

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
            if (layersPerSlot <= 0) layersPerSlot = 4;

            if (levelData == null)
            {
                Debug.LogWarning("[LevelBuilder] No LevelData asset assigned!");
                return;
            }

            EnsureDefaultLevelData();

            ClearLevel();
            CreateContainers();
            SpawnTubes();
            SpawnInitialHolder();

            OnLevelBuilt?.Invoke();

            Debug.Log($"[LevelBuilder] Level {levelData.levelNumber} built — {levelData.tubes.Count} tubes.");
        }

        private void EnsureDefaultLevelData()
        {
            if (levelData == null) return;

            bool modified = false;

            // Default starting holder if unassigned or invalid
            if (levelData.initialHolder == null || levelData.initialHolder.slotColor == BallColor.None)
            {
                levelData.initialHolder = new HolderData { slotColor = BallColor.Red };
                modified = true;
            }

            // Default row spacing if unassigned
            if (levelData.rowSpacing <= 0f)
            {
                levelData.rowSpacing = 2.80f;
                modified = true;
            }

            // Default camera values if uninitialized
            if (levelData.cameraOrthographicSize <= 0f)
            {
                levelData.cameraOrthographicSize = 5.6f;
                levelData.cameraPosition = new Vector3(0f, 0f, -10f);
                modified = true;
            }

            // Default row limits if uninitialized
            if (levelData.rowTubeCounts == null || levelData.rowTubeCounts.Count == 0)
            {
                levelData.rowTubeCounts = new List<int> { 3, 3 };
                modified = true;
            }

            // Correct staging Y if positive
            if (levelData.stagingAreaY >= 0f)
            {
                levelData.stagingAreaY = -3.70f;
                modified = true;
            }

            // Default 2 starter tubes if asset is brand new and empty
            if (levelData.tubes == null || levelData.tubes.Count == 0)
            {
                levelData.tubes = new List<TubeData>
                {
                    new TubeData { slots = new List<BallColor> { BallColor.Green, BallColor.Orange } },
                    new TubeData { slots = new List<BallColor> { BallColor.Green, BallColor.Blue } }
                };
                modified = true;
            }

#if UNITY_EDITOR
            if (modified)
            {
                EditorUtility.SetDirty(levelData);
                AssetDatabase.SaveAssets();
            }
#endif
        }

        [ContextMenu("Clear Level")]
        public void ClearLevel()
        {
            Transform oldTubes = transform.Find("--- Tubes ---");
            if (oldTubes != null) DestroyImmediate(oldTubes.gameObject);

            Transform oldHolders = transform.Find("--- Holders ---");
            if (oldHolders != null) DestroyImmediate(oldHolders.gameObject);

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
        // Tube Spawning (Smart Multi-Row Layout)
        // --------------------------------------------------------

        private void SpawnTubes()
        {
            if (tubePrefab == null) { Debug.LogError("[LevelBuilder] Tube Prefab missing!"); return; }

            int totalTubes = levelData.tubes.Count;
            if (totalTubes == 0) return;

            // Apply designer's camera settings from LevelData
            Camera cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
            if (cam != null && levelData != null)
            {
                cam.orthographic = true;
                if (levelData.cameraOrthographicSize > 0f)
                    cam.orthographicSize = levelData.cameraOrthographicSize;
                
                cam.transform.position = levelData.cameraPosition;
            }

            // Determine visible camera width for horizontal auto-clamping
            float camSize = cam != null ? cam.orthographicSize : 5.6f;
            float aspect  = (cam != null && Screen.height > 0) ? (float)Screen.width / Screen.height : 0.5625f;
            if (aspect <= 0.01f) aspect = 0.5625f;
            float screenWidth = 2f * camSize * aspect;
            float maxRowWidth = Mathf.Max(2.0f, screenWidth - 1.6f); // 0.8u margin on left & right

            // Calculate tube distribution per row based on rowTubeCounts
            List<int> rowLimits = (levelData.rowTubeCounts != null && levelData.rowTubeCounts.Count > 0)
                ? levelData.rowTubeCounts
                : new List<int> { 3, 3 };

            List<List<TubeData>> rows = new List<List<TubeData>>();
            int tubesAssigned = 0;
            int limitIdx = 0;

            while (tubesAssigned < totalTubes)
            {
                int maxForThisRow = (limitIdx < rowLimits.Count) ? Mathf.Max(1, rowLimits[limitIdx]) : 3;
                int countInRow = Mathf.Min(maxForThisRow, totalTubes - tubesAssigned);

                List<TubeData> rowData = new List<TubeData>();
                for (int i = 0; i < countInRow; i++)
                {
                    rowData.Add(levelData.tubes[tubesAssigned + i]);
                }
                rows.Add(rowData);

                tubesAssigned += countInRow;
                limitIdx++;
            }

            int totalRows = rows.Count;

            // Calculate exact Y coordinates for each row to guarantee ZERO vertical clipping
            List<float> rowYPositions = new List<float>();
            float currentY = totalRows > 1 ? 1.50f : 0.80f;
            rowYPositions.Add(currentY);

            for (int r = 0; r < totalRows - 1; r++)
            {
                // Find maximum slots in row r+1 to ensure its top cap never clips into row r's bottom nozzle
                int maxSlotsNextRow = 2;
                foreach (var td in rows[r + 1])
                {
                    int slotsCount = (td.slots != null && td.slots.Count > 0) ? td.slots.Count : 2;
                    if (slotsCount > maxSlotsNextRow) maxSlotsNextRow = slotsCount;
                }

                // Base vertical gap (2.80f for 2-slot, extra height for 3+ slots)
                float rowGap = levelData.rowSpacing > 0 ? levelData.rowSpacing : 2.80f;
                if (maxSlotsNextRow > 2)
                {
                    rowGap += (maxSlotsNextRow - 2) * 0.85f;
                }

                currentY -= rowGap;
                rowYPositions.Add(currentY);
            }

            int tubeIndexTracker = 0;

            for (int r = 0; r < totalRows; r++)
            {
                List<TubeData> rowTubes = rows[r];
                int rowTubeCount = rowTubes.Count;

                // Auto-clamp horizontal spacing per row so 4+ tubes never overflow screen width
                float targetSpacing = levelData.tubeSpacing > 0 ? levelData.tubeSpacing : 1.80f;
                float rowSpacingX = targetSpacing;
                if (rowTubeCount > 1)
                {
                    float requiredWidth = (rowTubeCount - 1) * targetSpacing;
                    if (requiredWidth > maxRowWidth)
                    {
                        rowSpacingX = maxRowWidth / (rowTubeCount - 1);
                    }
                }

                float rowTotalW = (rowTubeCount - 1) * rowSpacingX;
                float rowStartX = -rowTotalW / 2f;
                float rowY      = rowYPositions[r];

                for (int k = 0; k < rowTubeCount; k++)
                {
                    int tubeIndex = tubeIndexTracker;
                    TubeData data = rowTubes[k];
                    Vector3  pos  = new Vector3(rowStartX + k * rowSpacingX, rowY, 0f);

                    GameObject tubeGO = Instantiate(tubePrefab, pos, Quaternion.identity, _tubeContainer);
                    tubeGO.name = $"Tube_{tubeIndex:D2}";
                    spawnedTubes.Add(tubeGO);

                    Transform ballsContainer = CreateBallsContainer(tubeGO.transform);
                    
                    TubeController tc = tubeGO.AddComponent<TubeController>();
                    List<GameObject> slotGOs = RespawnTubeSlots(tc, data.slots, ballsContainer);
                    tc.Initialize(data.slots, ballsContainer, slotGOs, this);

                    tubeIndexTracker++;
                }
            }
        }

        // --------------------------------------------------------
        // Holder Spawning
        // --------------------------------------------------------

        private void SpawnInitialHolder()
        {
            HolderData data = levelData.GetRuntimeHolder();

            int totalTubes = levelData.tubes != null ? levelData.tubes.Count : 0;
            
            // Calculate total rows
            List<int> rowLimits = (levelData.rowTubeCounts != null && levelData.rowTubeCounts.Count > 0)
                ? levelData.rowTubeCounts : new List<int> { 3, 3 };
            
            int totalRows = 1;
            int assigned = 0;
            int limitIdx = 0;
            while (assigned < totalTubes)
            {
                int maxRow = (limitIdx < rowLimits.Count) ? Mathf.Max(1, rowLimits[limitIdx]) : 3;
                assigned += maxRow;
                if (assigned < totalTubes) totalRows++;
                limitIdx++;
            }

            float holderY = levelData.stagingAreaY;
            if (totalRows > 1 && holderY == -2.80f)
            {
                holderY = -4.00f;
            }

            Vector3 pos = new Vector3(0f, holderY, 0f);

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
            if (ballPrefab == null || slots == null) return spawned;

            AdjustTubePhysicalHeight(tube, slots.Count);

            List<Vector2> cross = BuildCrossSection();
            
            int layers = GetLayersPerSlot(tube);
            float stepOffset = GetSlotHeightForTube(tube);

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == BallColor.None) continue;

                float startY = bottomSlotStartY + (i * stepOffset);
                GameObject slotGO = SpawnSlot(ballsContainer, cross, slots[i], startY, layers, $"Slot_{i}");
                spawned.Add(slotGO);
            }

            return spawned;
        }

        public void AdjustTubePhysicalHeight(TubeController tube, int slotCount)
        {
            if (tube == null) return;

            int count = Mathf.Max(1, slotCount);
            int layers = GetLayersPerSlot(tube);
            
            float slotHeight = layers * ballDiameter;
            float baseSlotOffset = slotHeight + slotGap;

            float botCapY = -1.50f;
            bottomSlotStartY = -1.30f;

            float highestBallTopY = bottomSlotStartY + ((count - 1) * baseSlotOffset) + slotHeight;
            float topCapY = highestBallTopY + 0.18f;

            Transform glassBody = tube.transform.Find("GlassBody");
            Transform topCap    = tube.transform.Find("TopCap");
            Transform botCap    = tube.transform.Find("BottomCap");
            Transform topPoint  = tube.transform.Find("TopTransferPoint");
            BoxCollider col     = tube.GetComponent<BoxCollider>();

            if (botCap != null)
            {
                botCap.localPosition = new Vector3(0f, botCapY, 0f);
            }

            if (glassBody != null)
            {
                float glassHeight = topCapY - (botCapY + 0.05f);
                float glassScaleY = glassHeight / 2.0f;
                float glassCenterY = (botCapY + 0.05f + topCapY) / 2.0f;
                glassBody.localScale = new Vector3(glassBody.localScale.x, glassScaleY, glassBody.localScale.z);
                glassBody.localPosition = new Vector3(0f, glassCenterY, 0f);
            }

            if (topCap != null)
            {
                topCap.localPosition = new Vector3(0f, topCapY, 0f);
            }

            if (topPoint != null)
            {
                topPoint.localPosition = new Vector3(0f, topCapY + 1.20f, 0f);
            }

            if (col != null)
            {
                float colHeight = (topCapY - botCapY) + 2.0f;
                col.size = new Vector3(col.size.x, colHeight, col.size.z);
                col.center = new Vector3(0f, (topCapY + botCapY) / 2.0f, 0f);
            }
        }

        public GameObject RespawnHolderBalls(Transform holderTransform, BallColor color)
        {
            if (ballPrefab == null || color == BallColor.None) return null;

            List<Vector2> cross = BuildCrossSection();
            Material      mat   = GetMaterialForColor(color);

            var cluster = new GameObject($"Slot_{color}");
            cluster.transform.SetParent(holderTransform);
            cluster.transform.localPosition = Vector3.zero;

            int holderLayers = GetLayersPerSlot(null);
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
            int layers = GetLayersPerSlot(tube);
            return (layers * ballDiameter) + slotGap;
        }

        public int GetLayersPerSlot(TubeController tube)
        {
            return layersPerSlot > 0 ? layersPerSlot : 4;
        }

#if UNITY_EDITOR
        // --------------------------------------------------------
        // Bidirectional Editing 
        // --------------------------------------------------------

        [ContextMenu("Save Scene → LevelData")]
        public void SaveSceneToLevelData()
        {
            if (levelData == null) return;

            Transform tubesRoot = _tubeContainer != null ? _tubeContainer : transform.Find("--- Tubes ---");
            if (tubesRoot == null) return;

            TubeController[] controllers = tubesRoot.GetComponentsInChildren<TubeController>();
            if (controllers == null || controllers.Length == 0) return;

            List<TubeData> newTubes = new List<TubeData>();
            foreach (TubeController tc in controllers)
            {
                TubeData td = new TubeData();
                td.slots = new List<BallColor>(tc.Slots);
                newTubes.Add(td);
            }

            levelData.tubes = newTubes;

            Transform holdersRoot = _holderContainer != null ? _holderContainer : transform.Find("--- Holders ---");
            if (holdersRoot != null)
            {
                HolderController hc = holdersRoot.GetComponentInChildren<HolderController>();
                if (hc != null && levelData.initialHolder != null)
                {
                    levelData.initialHolder.slotColor = hc.SlotColor;
                }
            }

            // Save camera position and orthographic size strictly from scene Camera
            Camera cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                levelData.cameraOrthographicSize = cam.orthographicSize;
                levelData.cameraPosition = cam.transform.position;
            }

            EditorUtility.SetDirty(levelData);
            AssetDatabase.SaveAssets();

            Debug.Log($"[LevelBuilder] Successfully saved {newTubes.Count} tubes and Camera settings to {levelData.name}!");
        }
#endif
    }
}
