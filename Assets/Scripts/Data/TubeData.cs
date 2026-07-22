// ============================================================
// TubeData.cs
// Each tube has exactly TWO color slots: a bottom half and a
// top half. Each slot is a dense block of same-colored balls.
// Win condition: both slots in a tube are the same color.
// ============================================================

using System;
using UnityEngine;

namespace PipeSorting.Data
{
    [Serializable]
    public class TubeData
    {
        [Tooltip("Color of the BOTTOM half of this tube. None = empty slot.")]
        public BallColor bottomSlot = BallColor.None;

        [Tooltip("Color of the TOP half of this tube. None = empty slot.")]
        public BallColor topSlot = BallColor.None;

        // --------------------------------------------------------
        // State Helpers
        // --------------------------------------------------------

        /// <summary>True if both slots are the same non-None color — tube is sorted.</summary>
        public bool IsSorted =>
            bottomSlot != BallColor.None &&
            topSlot    != BallColor.None &&
            bottomSlot == topSlot;

        /// <summary>True if both slots are empty.</summary>
        public bool IsEmpty => bottomSlot == BallColor.None && topSlot == BallColor.None;

        /// <summary>True if the top slot is empty (can receive a new color).</summary>
        public bool TopSlotEmpty => topSlot == BallColor.None;

        /// <summary>True if the bottom slot is empty.</summary>
        public bool BottomSlotEmpty => bottomSlot == BallColor.None;

        /// <summary>Deep copy for runtime use.</summary>
        public TubeData Clone() => new TubeData
        {
            bottomSlot = this.bottomSlot,
            topSlot    = this.topSlot
        };
    }
}
