// ============================================================
// TubeController.cs
// Manages runtime state of a single tube.
// AnimateTransfer uses DOTween to slide ball clusters through.
// Fix: SetActive(false) before Destroy prevents 1-frame flicker.
// ============================================================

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

        public BallColor BottomSlot { get; private set; } = BallColor.None;
        public BallColor TopSlot    { get; private set; } = BallColor.None;

        // --------------------------------------------------------
        // Anchor Points
        // --------------------------------------------------------

        public Transform TopTransferPoint    { get; private set; }
        public Transform BottomDispensePoint { get; private set; }

        // --------------------------------------------------------
        // Visual References
        // --------------------------------------------------------

        private Transform  _ballsContainer;
        private GameObject _topSlotGO;
        private GameObject _bottomSlotGO;

        private Builder.LevelBuilder _levelBuilder;

        // --------------------------------------------------------
        // State Helpers
        // --------------------------------------------------------

        public bool IsSorted =>
            BottomSlot != BallColor.None &&
            TopSlot    != BallColor.None &&
            BottomSlot == TopSlot;

        public bool IsEmpty   => BottomSlot == BallColor.None && TopSlot == BallColor.None;
        public bool CanReceive => !IsSorted && !IsEmpty;

        // --------------------------------------------------------
        // Initialization
        // --------------------------------------------------------

        public void Initialize(
            BallColor            bottom,
            BallColor            top,
            Transform            ballsContainer,
            GameObject           bottomSlotGO,
            GameObject           topSlotGO,
            Builder.LevelBuilder levelBuilder)
        {
            BottomSlot      = bottom;
            TopSlot         = top;
            _ballsContainer = ballsContainer;
            _bottomSlotGO   = bottomSlotGO;
            _topSlotGO      = topSlotGO;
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
            BallColor ejected = BottomSlot;
            BottomSlot        = TopSlot;
            TopSlot           = incomingColor;
            RefreshVisuals();
            return ejected;
        }

        // --------------------------------------------------------
        // Animated Transfer (DOTween)
        // --------------------------------------------------------

        /// <summary>
        /// Slides all ball clusters through the tube:
        ///   incomingGO  slides DOWN from above → lands at top slot position
        ///   old top GO  slides DOWN             → lands at bottom slot position
        ///   old bottom GO slides DOWN           → exits the tube below
        /// On complete: old GOs are hidden + destroyed, data updated, visuals rebuilt cleanly.
        /// onComplete callback is fired after rebuild.
        /// </summary>
        public void AnimateTransfer(BallColor incomingColor, float duration, System.Action onComplete)
        {
            if (_levelBuilder == null || _ballsContainer == null)
            {
                Transfer(incomingColor);
                onComplete?.Invoke();
                return;
            }

            float topSlotStartY = _levelBuilder.bottomSlotStartY + _levelBuilder.SlotOffset;

            // ── Spawn incoming slot above the tube ──────────────────────
            // Slot GO is at localPosition zero; balls inside it are offset to
            // y = topSlotStartY + SlotOffset (one slot above the tube top).
            // Sliding the GO down by SlotOffset lands its balls at the top slot position.
            GameObject incomingGO = null;
            if (incomingColor != BallColor.None)
            {
                var cross = _levelBuilder.BuildCrossSection();
                incomingGO = _levelBuilder.SpawnSlot(
                    _ballsContainer, cross, incomingColor,
                    topSlotStartY + _levelBuilder.SlotOffset,
                    "Incoming");
            }

            // ── Cache refs and target data ──────────────────────────────
            GameObject oldBottom = _bottomSlotGO;
            GameObject oldTop    = _topSlotGO;
            BallColor  newBottom = TopSlot;
            BallColor  newTop    = incomingColor;

            bool hasAnimation = oldTop != null || oldBottom != null || incomingGO != null;
            if (!hasAnimation)
            {
                BottomSlot = newBottom;
                TopSlot    = newTop;
                RefreshVisuals();
                onComplete?.Invoke();
                return;
            }

            // ── All slot GOs slide DOWN by one SlotOffset ───────────────
            float slideAmt = _levelBuilder.SlotOffset;
            Sequence seq   = DOTween.Sequence();

            if (oldTop != null)
                seq.Join(oldTop.transform
                    .DOLocalMoveY(oldTop.transform.localPosition.y - slideAmt, duration)
                    .SetEase(Ease.InOutQuad));

            if (oldBottom != null)
                seq.Join(oldBottom.transform
                    .DOLocalMoveY(oldBottom.transform.localPosition.y - slideAmt, duration)
                    .SetEase(Ease.InOutQuad));

            if (incomingGO != null)
                seq.Join(incomingGO.transform
                    .DOLocalMoveY(incomingGO.transform.localPosition.y - slideAmt, duration)
                    .SetEase(Ease.InOutQuad));

            seq.OnComplete(() =>
            {
                // ── FIX: SetActive(false) BEFORE Destroy ───────────────
                // Prevents the 1-frame overlap where destroyed and new GOs
                // are both rendered, causing a visible flicker/disappear.
                if (oldBottom  != null) { oldBottom.SetActive(false);  Destroy(oldBottom); }
                if (oldTop     != null) { oldTop.SetActive(false);     Destroy(oldTop); }
                if (incomingGO != null) { incomingGO.SetActive(false); Destroy(incomingGO); }

                _bottomSlotGO = null;
                _topSlotGO    = null;

                // Commit new data
                BottomSlot = newBottom;
                TopSlot    = newTop;

                // Rebuild at correct positions (clean slate, no position accumulation)
                RefreshVisuals();

                onComplete?.Invoke();
            });
        }

        // --------------------------------------------------------
        // Visual Refresh
        // --------------------------------------------------------

        public void RefreshVisuals()
        {
            if (_topSlotGO    != null) { _topSlotGO.SetActive(false);    Destroy(_topSlotGO); }
            if (_bottomSlotGO != null) { _bottomSlotGO.SetActive(false); Destroy(_bottomSlotGO); }
            _topSlotGO    = null;
            _bottomSlotGO = null;

            if (_levelBuilder != null && _ballsContainer != null)
            {
                _levelBuilder.RespawnTubeSlots(
                    _ballsContainer,
                    BottomSlot,
                    TopSlot,
                    out _bottomSlotGO,
                    out _topSlotGO);
            }
        }
    }
}
