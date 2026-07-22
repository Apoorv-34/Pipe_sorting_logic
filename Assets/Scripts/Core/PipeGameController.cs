// ============================================================
// PipeGameController.cs
// Central game manager — DOTween animated transfer sequence.
//
// NEW Animation Flow (both tubes visible simultaneously):
//   TAP TUBE
//   ├─ TOP TUBE (active holder) rises → attaches to tube top
//   └─ BOTTOM TUBE (collector)  pops in at tube bottom   ← simultaneous!
//   ↓
//   Both are positioned → inject pause
//   ↓
//   TOP TUBE shrinks + disappears (balls poured in)
//   TUBE ball clusters slide down (AnimateTransfer)      ← same time!
//   ↓
//   BOTTOM TUBE fills with ejected color
//   BOTTOM TUBE rises to staging → becomes new active holder
//   ↓
//   Win check / set Idle
// ============================================================

using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using PipeSorting.Data;

namespace PipeSorting.Core
{
    public class PipeGameController : MonoBehaviour
    {
        // --------------------------------------------------------
        // Game State
        // --------------------------------------------------------

        private enum GameState { Idle, Busy, Won }
        private GameState _state = GameState.Idle;

        // --------------------------------------------------------
        // References
        // --------------------------------------------------------

        private Builder.LevelBuilder _levelBuilder;
        private List<TubeController> _tubes        = new List<TubeController>();
        private HolderController     _activeHolder;
        private Camera               _camera;
        private Vector3              _stagingPosition;

        // --------------------------------------------------------
        // Animation Durations (tunable in Inspector)
        // --------------------------------------------------------

        [Header("Animation Timings (seconds)")]
        [SerializeField] private float _moveUpDuration   = 0.40f;  // top tube rises
        [SerializeField] private float _holderPopIn      = 0.25f;  // bottom tube pops in
        [SerializeField] private float _injectPause      = 0.10f;  // pause after both arrive
        [SerializeField] private float _topShrink        = 0.22f;  // top tube shrinks away
        [SerializeField] private float _transferDuration = 0.45f;  // balls slide through tube
        [SerializeField] private float _moveDownDuration = 0.40f;  // bottom tube rises to staging

        // --------------------------------------------------------
        // Unity Lifecycle
        // --------------------------------------------------------

        private void Awake()
        {
            _camera = Camera.main;

            _levelBuilder = FindFirstObjectByType<Builder.LevelBuilder>();
            if (_levelBuilder == null)
            {
                Debug.LogError("[PipeGameController] No LevelBuilder found!");
                return;
            }

            _levelBuilder.OnLevelBuilt += OnLevelBuilt;
        }

        private void OnDestroy()
        {
            if (_levelBuilder != null)
                _levelBuilder.OnLevelBuilt -= OnLevelBuilt;
        }

        // --------------------------------------------------------
        // Level Ready Callback
        // --------------------------------------------------------

        private void OnLevelBuilt()
        {
            _tubes.Clear();

            foreach (GameObject tubeGO in _levelBuilder.spawnedTubes)
            {
                TubeController tc = tubeGO.GetComponent<TubeController>();
                if (tc != null) _tubes.Add(tc);
                else Debug.LogWarning($"[PipeGameController] {tubeGO.name} has no TubeController!");
            }

            _activeHolder = _levelBuilder.spawnedHolder?.GetComponent<HolderController>();
            if (_activeHolder == null)
                Debug.LogError("[PipeGameController] Initial holder has no HolderController!");

            if (_activeHolder != null)
                _stagingPosition = _activeHolder.transform.position;

            _state = GameState.Idle;
            Debug.Log($"[PipeGameController] Ready — {_tubes.Count} tubes, holder: {_activeHolder?.SlotColor}");
        }

        // --------------------------------------------------------
        // Input
        // --------------------------------------------------------

        private void Update()
        {
            if (_state != GameState.Idle) return;
            if (_activeHolder == null)    return;

            bool    inputThisFrame = false;
            Vector3 screenPos      = Vector3.zero;

            if (Input.GetMouseButtonDown(0))
            {
                inputThisFrame = true;
                screenPos      = Input.mousePosition;
            }
            else if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
            {
                inputThisFrame = true;
                screenPos      = Input.GetTouch(0).position;
            }

            if (inputThisFrame) ProcessInput(screenPos);
        }

        // --------------------------------------------------------
        // Raycast → Tube Detection
        // --------------------------------------------------------

        private void ProcessInput(Vector3 screenPos)
        {
            if (_camera == null)
                _camera = Camera.main ?? FindFirstObjectByType<Camera>();

            if (_camera == null) { Debug.LogError("[PipeGameController] No Camera!"); return; }

            Ray          ray  = _camera.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 100f);

            if (hits == null || hits.Length == 0)
            {
                Debug.Log("[PipeGameController] Raycast missed.");
                return;
            }

            // Among all tubes hit, pick the one CLOSEST in screen-space to the tap point
            TubeController bestTube = null;
            float          bestDist = float.MaxValue;

            foreach (RaycastHit hit in hits)
            {
                TubeController tube =
                    hit.collider.GetComponent<TubeController>() ??
                    hit.collider.GetComponentInParent<TubeController>();

                if (tube == null) continue;

                Vector3 tubeSS = _camera.WorldToScreenPoint(tube.transform.position);
                float   dist   = Vector2.Distance(new Vector2(screenPos.x, screenPos.y),
                                                   new Vector2(tubeSS.x,   tubeSS.y));
                if (dist < bestDist) { bestDist = dist; bestTube = tube; }
            }

            if (bestTube != null)
            {
                Debug.Log($"[PipeGameController] Tapped: {bestTube.name}");
                OnTubeTapped(bestTube);
            }
        }

        // --------------------------------------------------------
        // Transfer Sequence — Two Tubes Visible Simultaneously
        // --------------------------------------------------------

        private void OnTubeTapped(TubeController tube)
        {
            if (tube.IsSorted)   { Debug.Log($"{tube.name} is sorted — skip."); return; }
            if (!tube.CanReceive){ Debug.Log($"{tube.name} is empty — skip.");  return; }

            _state = GameState.Busy;

            // Capture state BEFORE anything changes
            BallColor injectColor  = _activeHolder?.SlotColor ?? BallColor.None;
            BallColor ejectedColor = tube.Slots[0];

            // Anchor positions
            Vector3 tubeTopPos = tube.TopTransferPoint    != null
                ? tube.TopTransferPoint.position
                : tube.transform.position + Vector3.up * 3.1f;

            Vector3 tubeBottomPos = tube.BottomDispensePoint != null
                ? tube.BottomDispensePoint.position
                : tube.transform.position + Vector3.down * 2.8f;

            // Pull out the current holder — it becomes the "top tube"
            HolderController topTube = _activeHolder;
            _activeHolder = null;

            // ── STEP 1: Spawn the BOTTOM TUBE (collector) at tube bottom ─
            // Starts invisible (scale 0). It will pop in simultaneously
            // with the top tube rising — showing both tubes at once.
            GameObject       collectorGO = _levelBuilder.SpawnHolderAtPosition(tubeBottomPos, BallColor.None);
            HolderController bottomTube  = collectorGO?.GetComponent<HolderController>();

            if (bottomTube != null)
                bottomTube.transform.localScale = Vector3.zero;

            // ── STEP 2: TOP TUBE rises + BOTTOM TUBE pops in (simultaneous) ──
            if (topTube != null)
                topTube.transform
                    .DOMove(tubeTopPos, _moveUpDuration)
                    .SetEase(Ease.OutQuad);

            if (bottomTube != null)
                bottomTube.transform
                    .DOScale(Vector3.one, _holderPopIn)
                    .SetEase(Ease.OutBack);

            // Wait for both animations to finish, then start the inject
            float waitTime = Mathf.Max(
                topTube    != null ? _moveUpDuration : 0f,
                bottomTube != null ? _holderPopIn    : 0f)
                + _injectPause;

            DOVirtual.DelayedCall(waitTime, () =>
                StartInject(tube, topTube, bottomTube, injectColor, ejectedColor));
        }

        // --------------------------------------------------------
        // Inject Phase: top tube shrinks + tube animates (at same time)
        // --------------------------------------------------------

        private void StartInject(
            TubeController   tube,
            HolderController topTube,
            HolderController bottomTube,
            BallColor        injectColor,
            BallColor        ejectedColor)
        {
            Debug.Log($"[PipeGameController] StartInject → inject={injectColor}  eject={ejectedColor}  tube={tube.name}");

            // TOP TUBE shrinks and disappears (its balls are "pouring into" the tube)
            if (topTube != null)
            {
                topTube.transform
                    .DOScale(Vector3.zero, _topShrink)
                    .SetEase(Ease.InBack)
                    .OnComplete(() => { if (topTube != null) Destroy(topTube.gameObject); });
            }

            // TUBE BALLS animate sliding down (simultaneously with top tube shrinking)
            tube.AnimateTransfer(injectColor, _transferDuration, () =>
            {
                Debug.Log($"[PipeGameController] AnimateTransfer callback fired for {tube.name}");
                OnTransferComplete(bottomTube, ejectedColor);
            });
        }

        // --------------------------------------------------------
        // After Transfer: bottom tube fills + rises to staging
        // --------------------------------------------------------

        private void OnTransferComplete(HolderController bottomTube, BallColor ejectedColor)
        {
            Debug.Log($"[PipeGameController] OnTransferComplete → eject={ejectedColor}  bottomTube={(bottomTube != null ? bottomTube.name : "NULL")}");

            if (bottomTube == null) { FinishTransfer(); return; }

            // Give the bottom tube the ejected color (ball cluster spawns here)
            bottomTube.SetColor(ejectedColor);
            _activeHolder = bottomTube;

            // Bottom tube rises to staging area and becomes the new active holder
            bottomTube.transform
                .DOMove(_stagingPosition, _moveDownDuration)
                .SetEase(Ease.OutQuad)
                .OnComplete(FinishTransfer);
        }

        // --------------------------------------------------------
        // Finish: check win / re-enable input
        // --------------------------------------------------------

        private void FinishTransfer()
        {
            Debug.Log($"[PipeGameController] FinishTransfer called. Tube count: {_tubes.Count}");
            foreach (TubeController t in _tubes)
            {
                string slotsStr = string.Join(", ", t.Slots);
                Debug.Log($"  → {t.name}: slots=[{slotsStr}]  sorted={t.IsSorted}  empty={t.IsEmpty}");
            }

            if (CheckWinCondition())
            {
                _state = GameState.Won;
                OnLevelWon();
            }
            else
            {
                _state = GameState.Idle;
            }
        }

        // --------------------------------------------------------
        // Win Condition
        // --------------------------------------------------------

        private bool CheckWinCondition()
        {
            if (_tubes.Count == 0)
            {
                Debug.LogWarning("[PipeGameController] _tubes is EMPTY — win check skipped!");
                return false;
            }

            foreach (TubeController tube in _tubes)
            {
                if (tube.IsEmpty)   continue;
                if (!tube.IsSorted) return false;
            }
            return true;
        }

        private void OnLevelWon()
        {
            Debug.Log("🎉 [PipeGameController] LEVEL COMPLETE — All tubes are sorted!");
        }

        // --------------------------------------------------------
        // Public API
        // --------------------------------------------------------

        public bool IsIdle => _state == GameState.Idle;
        public bool HasWon => _state == GameState.Won;
    }
}
