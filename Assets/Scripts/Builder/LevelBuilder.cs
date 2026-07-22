// ============================================================
// LevelBuilder.cs
// Reads a LevelData asset and builds the full level in scene:
//   - Spawns tube GameObjects + attaches TubeController
//   - Spawns initial holder + attaches HolderController
//   - Provides SpawnHolderAtPosition() for runtime holder creation
// Raises OnLevelBuilt after everything is ready.
// ============================================================

using System.Collections.Generic;
using UnityEngine;
using PipeSorting.Data;
using PipeSorting.Core;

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
        public int   layersPerSlot    = 7;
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

        /// <summary>Raised after the level is fully built and all controllers initialized.</summary>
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

        private void Start() => BuildLevel();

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

            Debug.Log($"[LevelBuilder] Level {levelData.levelNumber} built — " +
                      $"{levelData.tubes.Count} tubes.");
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
                RespawnTubeSlots(ballsContainer, data.bottomSlot, data.topSlot,
                                 out GameObject bottomSlotGO, out GameObject topSlotGO);

                // Attach TubeController
                TubeController tc = tubeGO.AddComponent<TubeController>();
                tc.Initialize(data.bottomSlot, data.topSlot,
                              ballsContainer, bottomSlotGO, topSlotGO, this);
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

        /// <summary>
        /// Spawns a new holder at the given world position with the given color.
        /// Attaches HolderController and spawns ball cluster visuals.
        /// Called by PipeGameController at runtime to create the new holder after each transfer.
        /// </summary>
        public GameObject SpawnHolderAtPosition(Vector3 worldPos, BallColor color)
        {
            if (holderPrefab == null)
            {
                Debug.LogError("[LevelBuilder] Holder Prefab missing!");
                return null;
            }

            GameObject holderGO = Instantiate(holderPrefab, worldPos, Quaternion.identity, _holderContainer);
            holderGO.name = "Holder";

            // Spawn ball cluster if color is valid
            GameObject ballClusterGO = null;
            if (color != BallColor.None)
                ballClusterGO = RespawnHolderBalls(holderGO.transform, color);

            // Attach HolderController
            HolderController hc = holderGO.AddComponent<HolderController>();
            hc.Initialize(color, ballClusterGO, this);

            return holderGO;
        }

        // --------------------------------------------------------
        // Visual Respawn Helpers (public — used by controllers on refresh)
        // --------------------------------------------------------

        /// <summary>
        /// Spawns both slot ball clusters inside a tube's balls container.
        /// Returns the spawned GOs via out params.
        /// </summary>
        public void RespawnTubeSlots(
            Transform      ballsContainer,
            BallColor      bottomColor,
            BallColor      topColor,
            out GameObject bottomSlotGO,
            out GameObject topSlotGO)
        {
            bottomSlotGO = null;
            topSlotGO    = null;

            if (ballPrefab == null) return;

            List<Vector2> cross = BuildCrossSection();

            float slotHeight    = layersPerSlot * ballDiameter;
            float topSlotStartY = bottomSlotStartY + slotHeight + slotGap;

            if (bottomColor != BallColor.None)
                bottomSlotGO = SpawnSlot(ballsContainer, cross, bottomColor, bottomSlotStartY, "Bottom");

            if (topColor != BallColor.None)
                topSlotGO = SpawnSlot(ballsContainer, cross, topColor, topSlotStartY, "Top");
        }

        /// <summary>
        /// Spawns a single-slot ball cluster for a holder.
        /// Returns the spawned cluster root GO.
        /// </summary>
        public GameObject RespawnHolderBalls(Transform holderTransform, BallColor color)
        {
            if (ballPrefab == null || color == BallColor.None) return null;

            List<Vector2> cross = BuildCrossSection();
            Material      mat   = GetMaterialForColor(color);

            var cluster = new GameObject($"Slot_{color}");
            cluster.transform.SetParent(holderTransform);
            cluster.transform.localPosition = Vector3.zero;

            float startY = -(layersPerSlot * ballDiameter) * 0.48f;
            int   idx    = 0;

            for (int layer = 0; layer < layersPerSlot; layer++)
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
            string         slotName)
        {
            Material mat    = GetMaterialForColor(color);
            var      slotGO = new GameObject($"Slot_{slotName}_{color}");
            slotGO.transform.SetParent(parent);
            slotGO.transform.localPosition = Vector3.zero;

            int idx = 0;
            for (int layer = 0; layer < layersPerSlot; layer++)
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
        // Helper
        // --------------------------------------------------------

        /// <summary>Vertical distance between slot centres = slotHeight + slotGap.</summary>
        public float SlotOffset => layersPerSlot * ballDiameter + slotGap;
    }
}
