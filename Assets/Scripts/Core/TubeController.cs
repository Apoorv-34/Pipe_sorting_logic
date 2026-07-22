// ============================================================
// TubeController.cs
// Manages runtime state of a single tube with variable slots.
// AnimateTransfer uses DOTween to slide all slot GOs down.
// ============================================================

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DG.Tweening;
using PipeSorting.Data;

namespace PipeSorting.Core
{
    public class TubeController : MonoBehaviour
    {
        // --------------------------------------------------------
        // Runtime Slot State
        // --------------------------------------------------------

        // Slots[0] is the bottom-most slot.
        public List<BallColor> Slots { get; private set; } = new List<BallColor>();

        // --------------------------------------------------------
        // Anchor Points
        // --------------------------------------------------------

        public Transform TopTransferPoint    { get; private set; }
        public Transform BottomDispensePoint { get; private set; }

        // --------------------------------------------------------
        // Visual References
        // --------------------------------------------------------

        private Transform        _ballsContainer;
        private List<GameObject> _slotGOs = new List<GameObject>();

        private Builder.LevelBuilder _levelBuilder;

        // --------------------------------------------------------
        // State Helpers
        // --------------------------------------------------------

        public bool IsSorted => 
            Slots.Count > 0 && 
            Slots.All(c => c != BallColor.None && c == Slots[0]);

        public bool IsEmpty => Slots.Count == 0 || Slots.All(c => c == BallColor.None);

        public bool CanReceive => !IsSorted && !IsEmpty;

        // --------------------------------------------------------
        // Initialization
        // --------------------------------------------------------

        public void Initialize(
            List<BallColor>      slots,
            Transform            ballsContainer,
            List<GameObject>     slotGOs,
            Builder.LevelBuilder levelBuilder)
        {
            Slots           = new List<BallColor>(slots);
            _ballsContainer = ballsContainer;
            _slotGOs        = new List<GameObject>(slotGOs);
            _levelBuilder   = levelBuilder;

            TopTransferPoint    = transform.Find("TopTransferPoint");
            BottomDispensePoint = transform.Find("BottomDispensePoint");

            if (TopTransferPoint    == null) Debug.LogWarning($"[TubeController] {name}: TopTransferPoint not found.");
            if (BottomDispensePoint == null) Debug.LogWarning($"[TubeController] {name}: BottomDispensePoint not found.");
        }

        // --------------------------------------------------------
        // Instant Transfer (no animation)
        // --------------------------------------------------------

        public BallColor Transfer(BallColor incomingColor)
        {
            if (Slots.Count == 0) return BallColor.None;

            BallColor ejected = Slots[0];
            Slots.RemoveAt(0);
            Slots.Add(incomingColor);
            
            RefreshVisuals();
            return ejected;
        }

        // --------------------------------------------------------
        // Animated Transfer (DOTween)
        // --------------------------------------------------------

        /// <summary>
        /// Slides all ball clusters down by one slot position.
        /// </summary>
        public void AnimateTransfer(BallColor incomingColor, float duration, System.Action onComplete)
        {
            if (_levelBuilder == null || _ballsContainer == null || Slots.Count == 0)
            {
                Transfer(incomingColor);
                onComplete?.Invoke();
                return;
            }

            // Spawn the incoming slot one slot-height ABOVE the current top slot
            float slotHeight = _levelBuilder.GetSlotHeightForTube(this);
            float incomingStartY = _levelBuilder.bottomSlotStartY + (Slots.Count * slotHeight);

            GameObject incomingGO = null;
            if (incomingColor != BallColor.None)
            {
                var cross = _levelBuilder.BuildCrossSection();
                int layers = _levelBuilder.GetLayersPerSlot(this);
                incomingGO = _levelBuilder.SpawnSlot(
                    _ballsContainer, cross, incomingColor,
                    incomingStartY, layers,
                    "Incoming");
            }

            // Cache refs and data
            List<GameObject> oldSlotGOs = new List<GameObject>(_slotGOs);

            bool hasAnimation = oldSlotGOs.Any(go => go != null) || incomingGO != null;
            if (!hasAnimation)
            {
                Transfer(incomingColor);
                onComplete?.Invoke();
                return;
            }

            // All slot GOs slide DOWN by one slotHeight
            Sequence seq = DOTween.Sequence();

            foreach (var go in oldSlotGOs)
            {
                if (go != null)
                {
                    seq.Join(go.transform
                        .DOLocalMoveY(go.transform.localPosition.y - slotHeight, duration)
                        .SetEase(Ease.InOutQuad));
                }
            }

            if (incomingGO != null)
            {
                seq.Join(incomingGO.transform
                    .DOLocalMoveY(incomingGO.transform.localPosition.y - slotHeight, duration)
                    .SetEase(Ease.InOutQuad));
            }

            seq.OnComplete(() =>
            {
                // SetActive(false) BEFORE Destroy to prevent flicker
                foreach (var go in oldSlotGOs)
                {
                    if (go != null) { go.SetActive(false); Destroy(go); }
                }
                if (incomingGO != null) { incomingGO.SetActive(false); Destroy(incomingGO); }

                _slotGOs.Clear();

                // Commit new data
                Slots.RemoveAt(0);
                Slots.Add(incomingColor);

                // Rebuild visuals cleanly
                RefreshVisuals();

                onComplete?.Invoke();
            });
        }

        // --------------------------------------------------------
        // Visual Refresh
        // --------------------------------------------------------

        public void RefreshVisuals()
        {
            foreach (var go in _slotGOs)
            {
                if (go != null) { go.SetActive(false); Destroy(go); }
            }
            _slotGOs.Clear();

            if (_levelBuilder != null && _ballsContainer != null)
            {
                _slotGOs = _levelBuilder.RespawnTubeSlots(this, _ballsContainer);
            }
        }
    }
}
