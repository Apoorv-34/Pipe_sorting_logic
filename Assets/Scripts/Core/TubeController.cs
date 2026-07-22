// ============================================================
// TubeController.cs
// Manages runtime state of a single tube with variable slots.
// Rich organic DOTween animations:
//   - Natural ball drop with squash & stretch (gravity + OutBounce landing)
//   - Sorted Tube Heartbeat pulse & continuous rhythmic breathing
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
        private Tween                _heartbeatTween;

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

            // If initialized as sorted, start heartbeat breathing immediately
            if (IsSorted)
            {
                StartSortedHeartbeat();
            }
        }

        private void OnDestroy()
        {
            _heartbeatTween?.Kill();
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
        // Organic Juiced Animated Transfer (Natural Fall + Squash/Stretch)
        // --------------------------------------------------------

        /// <summary>
        /// Animates balls sliding down with natural gravity, organic squash/stretch, and bounce landing.
        /// </summary>
        public void AnimateTransfer(BallColor incomingColor, float duration, System.Action onComplete)
        {
            if (_levelBuilder == null || _ballsContainer == null || Slots.Count == 0)
            {
                Transfer(incomingColor);
                onComplete?.Invoke();
                return;
            }

            // Kill any active heartbeat during transfer
            StopSortedHeartbeat();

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

                // Start incoming cluster slightly compressed before falling
                if (incomingGO != null)
                    incomingGO.transform.localScale = new Vector3(1.12f, 0.82f, 1.12f);
            }

            List<GameObject> oldSlotGOs = new List<GameObject>(_slotGOs);

            bool hasAnimation = oldSlotGOs.Any(go => go != null) || incomingGO != null;
            if (!hasAnimation)
            {
                Transfer(incomingColor);
                onComplete?.Invoke();
                return;
            }

            // Initial tube squish on transfer start
            PunchImpact(0.06f, 0.15f);

            Sequence seq = DOTween.Sequence();

            // Slide existing slots down
            foreach (var go in oldSlotGOs)
            {
                if (go != null)
                {
                    seq.Join(go.transform
                        .DOLocalMoveY(go.transform.localPosition.y - slotHeight, duration)
                        .SetEase(Ease.InQuad));
                }
            }

            // Slide incoming slot down with natural squash & stretch
            if (incomingGO != null)
            {
                // Move down with gravity fall
                seq.Join(incomingGO.transform
                    .DOLocalMoveY(incomingGO.transform.localPosition.y - slotHeight, duration)
                    .SetEase(Ease.InQuad));

                // Stretch vertically during middle of fall
                seq.Insert(0.05f, incomingGO.transform
                    .DOScale(new Vector3(0.88f, 1.18f, 0.88f), duration * 0.5f)
                    .SetEase(Ease.OutQuad));

                // Squash horizontally on landing impact
                seq.Insert(duration * 0.6f, incomingGO.transform
                    .DOScale(new Vector3(1.16f, 0.78f, 1.16f), duration * 0.4f)
                    .SetEase(Ease.OutBounce));
            }

            seq.OnComplete(() =>
            {
                foreach (var go in oldSlotGOs)
                {
                    if (go != null) { go.SetActive(false); Destroy(go); }
                }
                if (incomingGO != null) { incomingGO.SetActive(false); Destroy(incomingGO); }

                _slotGOs.Clear();

                // Commit data
                Slots.RemoveAt(0);
                Slots.Add(incomingColor);

                // Rebuild visuals cleanly
                RefreshVisuals();

                // Juiced Landing Impact on entire tube
                PunchImpact(0.08f, 0.25f);

                // Check if this tube just completed sorting!
                if (IsSorted)
                {
                    TriggerSortedHeartbeatBeat();
                }

                onComplete?.Invoke();
            });
        }

        // --------------------------------------------------------
        // Visual Feedback & Heartbeat Effects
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
        /// Triggers a double-beat heartbeat pulse when this specific tube is sorted!
        /// </summary>
        public void TriggerSortedHeartbeatBeat()
        {
            StopSortedHeartbeat();

            Sequence beatSeq = DOTween.Sequence();
            
            // Beat 1 (Big pulse)
            beatSeq.Append(transform.DOScale(new Vector3(1.18f, 0.86f, 1.18f), 0.12f).SetEase(Ease.OutQuad));
            beatSeq.Append(transform.DOScale(new Vector3(0.92f, 1.12f, 0.92f), 0.10f).SetEase(Ease.InOutQuad));
            
            // Beat 2 (Medium pulse)
            beatSeq.Append(transform.DOScale(new Vector3(1.10f, 0.92f, 1.10f), 0.10f).SetEase(Ease.OutQuad));
            beatSeq.Append(transform.DOScale(Vector3.one, 0.12f).SetEase(Ease.OutBack));

            beatSeq.OnComplete(() =>
            {
                StartSortedHeartbeat();
            });
        }

        /// <summary>
        /// Continuous subtle breathing rhythm for completed/sorted tubes.
        /// </summary>
        private void StartSortedHeartbeat()
        {
            StopSortedHeartbeat();

            _heartbeatTween = transform
                .DOScale(new Vector3(1.04f, 0.96f, 1.04f), 0.75f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine);
        }

        private void StopSortedHeartbeat()
        {
            if (_heartbeatTween != null && _heartbeatTween.IsActive())
            {
                _heartbeatTween.Kill();
                transform.localScale = Vector3.one;
            }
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
