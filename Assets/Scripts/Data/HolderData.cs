// ============================================================
// HolderData.cs
// The holder carries ONE color slot — a block of same-colored
// balls. It transfers that block into/out of a tube.
// ============================================================

using System;
using UnityEngine;

namespace PipeSorting.Data
{
    [Serializable]
    public class HolderData
    {
        [Tooltip("The single color this holder carries.")]
        public BallColor slotColor = BallColor.None;

        // --------------------------------------------------------
        // Helpers
        // --------------------------------------------------------

        /// <summary>Returns true if this holder has a valid color assigned.</summary>
        public bool IsValid => slotColor != BallColor.None;

        /// <summary>Deep copy for runtime use.</summary>
        public HolderData Clone() => new HolderData { slotColor = this.slotColor };
    }
}
