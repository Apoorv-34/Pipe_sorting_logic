// ============================================================
// TubeController.cs
// Manages runtime state of a single tube with variable slots.
// Rich DOTween animations: Gravity fall, tube squish/stretch impact,
// and victory bounce effects.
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
        // Juiced Animated Transfer (DOTween Gravity & Impact)
        // --------------------------------------------------------

        /// <summary>
        /// Slides all ball clusters down with gravity acceleration and squish feedback.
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

            // Cache refs
            List<GameObject> oldSlotGOs = new List<GameObject>(_slotGOs);

            bool hasAnimation = oldSlotGOs.Any(go => go != null) || incomingGO != null;
            if (!hasAnimation)
            {
                Transfer(incomingColor);
                onComplete?.Invoke();
                return;
            }

            // Tube Punch Squish when transfer begins (ejecting phase)
            PunchImpact(0.06f, 0.15f);

            // All slot GOs slide DOWN with Gravity Fall Easing (InQuad / InCubic)
            Sequence seq = DOTween.Sequence();

            foreach (var go in oldSlotGOs)
            {
                if (go != null)
                {
                    seq.Join(go.transform
                        .DOLocalMoveY(go.transform.localPosition.y - slotHeight, duration)
                        .SetEase(Ease.InQuad));
                }
            }

            if (incomingGO != null)
            {
                seq.Join(incomingGO.transform
                    .DOLocalMoveY(incomingGO.transform.localPosition.y - slotHeight, duration)
                    .SetEase(Ease.InQuad));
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

                // Juiced Landing Impact (Squish & Stretch when balls settle)
                PunchImpact(0.08f, 0.25f);

                // Check if this tube just completed sorting!
                if (IsSorted)
                {
                    AnimateSortedBounce();
                }

                onComplete?.Invoke();
            });
        }

        // --------------------------------------------------------
        // Juicy Visual Feedback Effects
        // --------------------------------------------------------

        /// <summary>
        /// Physical tube squish & stretch elastic feedback.
        /// </summary>
        public void PunchImpact(float intensity = 0.08f, float duration = 0.25f)
        {
            transform.DOKill(complete: true);
            transform.DOPunchScale(new Vector3(intensity, -intensity * 1.2f, intensity), duration, 6, 0.5f);
        }

        /// <summary>
        /// Celebratory bounce pulse when tube is fully sorted!
        /// </summary>
        public void AnimateSortedBounce()
        {
            Sequence sortedSeq = DOTween.Sequence();
            sortedSeq.Append(transform.DOScale(new Vector3(1.12f, 0.90f, 1.12f), 0.15f).SetEase(Ease.OutQuad));
            sortedSeq.Append(transform.DOScale(new Vector3(0.95f, 1.08f, 0.95f), 0.15f).SetEase(Ease.InOutQuad));
            sortedSeq.Append(transform.DOScale(Vector3.one, 0.15f).SetEase(Ease.OutBack));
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
