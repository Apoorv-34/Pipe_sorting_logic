// ============================================================
// HolderController.cs
// Manages the runtime state of a holder:
//   - Single color slot
//   - Visual ball cluster (spawned/refreshed via LevelBuilder)
// ============================================================

using UnityEngine;
using PipeSorting.Data;

namespace PipeSorting.Core
{
    public class HolderController : MonoBehaviour
    {
        // --------------------------------------------------------
        // Runtime State
        // --------------------------------------------------------

        /// <summary>The color this holder is currently carrying. None = empty holder.</summary>
        public BallColor SlotColor { get; private set; } = BallColor.None;

        // --------------------------------------------------------
        // Visual Reference
        // --------------------------------------------------------

        private GameObject           _ballClusterGO;
        private Builder.LevelBuilder _levelBuilder;

        // --------------------------------------------------------
        // State Helper
        // --------------------------------------------------------

        /// <summary>True if this holder is carrying a real color (not empty).</summary>
        public bool IsValid => SlotColor != BallColor.None;

        // --------------------------------------------------------
        // Initialization
        // --------------------------------------------------------

        /// <summary>
        /// Called once after instantiation to wire up color, visual cluster, and builder reference.
        /// </summary>
        public void Initialize(
            BallColor            color,
            GameObject           ballClusterGO,
            Builder.LevelBuilder levelBuilder)
        {
            SlotColor      = color;
            _ballClusterGO = ballClusterGO;
            _levelBuilder  = levelBuilder;
        }

        // --------------------------------------------------------
        // Color Update
        // --------------------------------------------------------

        /// <summary>
        /// Updates the carried color and refreshes the visual ball cluster.
        /// Called when a new color is assigned (e.g., ejected from a tube).
        /// </summary>
        public void SetColor(BallColor newColor)
        {
            SlotColor = newColor;
            Debug.Log($"[HolderController] {name}: Color set to {newColor}");
            RefreshVisuals();
        }

        // --------------------------------------------------------
        // Visual Refresh
        // --------------------------------------------------------

        /// <summary>Destroys the current cluster and re-spawns it to match SlotColor.</summary>
        public void RefreshVisuals()
        {
            if (_ballClusterGO != null) Destroy(_ballClusterGO);
            _ballClusterGO = null;

            if (_levelBuilder != null && SlotColor != BallColor.None)
                _ballClusterGO = _levelBuilder.RespawnHolderBalls(transform, SlotColor);
        }
    }
}
