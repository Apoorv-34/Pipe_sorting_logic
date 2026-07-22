// ============================================================
// LevelData.cs
// ScriptableObject that defines a complete level.
// Each tube has exactly 2 color slots (top and bottom).
// Create via: Right-click → Create → PipeSorting → Level Data
// ============================================================

using System.Collections.Generic;
using UnityEngine;

namespace PipeSorting.Data
{
    [CreateAssetMenu(
        fileName = "LevelData_00",
        menuName  = "PipeSorting/Level Data",
        order     = 0)]
    public class LevelData : ScriptableObject
    {
        // --------------------------------------------------------
        // Level Identity
        // --------------------------------------------------------

        [Header("Level Identity")]
        public int    levelNumber = 1;
        public string levelName   = "";

        // --------------------------------------------------------
        // Tube Configuration
        // --------------------------------------------------------

        [Header("Tubes  (each has a top slot and a bottom slot)")]
        [Tooltip("All tubes in this level. Each tube has a topSlot and bottomSlot color.")]
        public List<TubeData> tubes = new List<TubeData>();

        // --------------------------------------------------------
        // Holder Configuration
        // --------------------------------------------------------

        [Header("Starting Holder")]
        [Tooltip("The color block the player starts with in the active holder.")]
        public HolderData initialHolder = new HolderData();

        // --------------------------------------------------------
        // Layout
        // --------------------------------------------------------

        [Header("Layout")]
        [Tooltip("Horizontal spacing between tubes in world units.")]
        public float tubeSpacing = 3.0f;

        [Tooltip("World Y position of the staging area where the holder rests.")]
        public float stagingAreaY = -5.5f;

        // --------------------------------------------------------
        // Helpers
        // --------------------------------------------------------

        /// <summary>Returns deep-cloned runtime copies of all tubes.</summary>
        public List<TubeData> GetRuntimeTubes()
        {
            var list = new List<TubeData>(tubes.Count);
            foreach (var t in tubes) list.Add(t.Clone());
            return list;
        }

        /// <summary>Returns a deep-cloned runtime copy of the initial holder.</summary>
        public HolderData GetRuntimeHolder() => initialHolder.Clone();

        /// <summary>Returns true if the level is properly set up.</summary>
        public bool IsValid()
        {
            if (tubes == null || tubes.Count == 0)
            {
                Debug.LogWarning($"[LevelData] Level {levelNumber}: No tubes configured.");
                return false;
            }
            if (!initialHolder.IsValid)
            {
                Debug.LogWarning($"[LevelData] Level {levelNumber}: Initial holder has no color.");
                return false;
            }
            return true;
        }
    }
}
