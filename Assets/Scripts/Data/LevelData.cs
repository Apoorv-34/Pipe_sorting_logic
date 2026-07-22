// ============================================================
// LevelData.cs
// ScriptableObject that defines a complete level.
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

        [Header("Tubes")]
        [Tooltip("All tubes in this level.")]
        public List<TubeData> tubes = new List<TubeData>();

        // --------------------------------------------------------
        // Holder Configuration
        // --------------------------------------------------------

        [Header("Starting Holder")]
        [Tooltip("The color block the player starts with in the active holder.")]
        public HolderData initialHolder = new HolderData { slotColor = BallColor.Red };

        // --------------------------------------------------------
        // Layout
        // --------------------------------------------------------

        [Header("Layout")]
        [Tooltip("Horizontal spacing between tubes in world units.")]
        public float tubeSpacing = 2.2f;

        [Tooltip("World Y position of the staging area where the holder rests.")]
        public float stagingAreaY = -2.60f;

        // --------------------------------------------------------
        // Helpers
        // --------------------------------------------------------

        /// <summary>Returns deep-cloned runtime copies of all tubes.</summary>
        public List<TubeData> GetRuntimeTubes()
        {
            var list = new List<TubeData>(tubes.Count);
            if (tubes != null)
            {
                foreach (var t in tubes) list.Add(t.Clone());
            }
            return list;
        }

        /// <summary>Returns a deep-cloned runtime copy of the initial holder.</summary>
        public HolderData GetRuntimeHolder() => initialHolder != null ? initialHolder.Clone() : new HolderData { slotColor = BallColor.Red };

        /// <summary>Returns true if the level has tubes configured.</summary>
        public bool IsValid()
        {
            if (tubes == null || tubes.Count == 0)
            {
                return false;
            }
            return true;
        }
    }
}
