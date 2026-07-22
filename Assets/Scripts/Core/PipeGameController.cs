// ============================================================
// PipeGameController.cs
// Central game manager — AAA DOTween animated transfer sequence & Victory FX.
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
        [SerializeField] private float _moveUpDuration   = 0.35f;  // top tube rises
        [SerializeField] private float _holderPopIn      = 0.25f;  // bottom tube pops in
        [SerializeField] private float _injectPause      = 0.08f;  // pause after both arrive
        [SerializeField] private float _topShrink        = 0.20f;  // top tube shrinks away
        [SerializeField] private float _transferDuration = 0.40f;  // balls fall through tube
        [SerializeField] private float _moveDownDuration = 0.38f;  // bottom tube rises to staging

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

            // Pick the tube CLOSEST in screen-space to the tap point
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
        // Transfer Sequence — AAA Juiced Animation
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
            GameObject       collectorGO = _levelBuilder.SpawnHolderAtPosition(tubeBottomPos, BallColor.None);
            HolderController bottomTube  = collectorGO?.GetComponent<HolderController>();

            if (bottomTube != null)
                bottomTube.transform.localScale = Vector3.zero;

            // ── STEP 2: TOP TUBE rises + BOTTOM TUBE pops in (simultaneous) ──
            if (topTube != null)
            {
                // Smooth rise with elastic tilt & stretch feedback
                topTube.transform
                    .DOMove(tubeTopPos, _moveUpDuration)
                    .SetEase(Ease.OutCubic);

                topTube.transform
                    .DOPunchRotation(new Vector3(0f, 0f, 6f), _moveUpDuration, 3, 0.4f);
            }

            if (bottomTube != null)
            {
                // Pop in with elastic overshoot bounce
                bottomTube.transform
                    .DOScale(Vector3.one, _holderPopIn)
                    .SetEase(Ease.OutBack);
            }

            // Wait for both arrival animations, then start inject
            float waitTime = Mathf.Max(
                topTube    != null ? _moveUpDuration : 0f,
                bottomTube != null ? _holderPopIn    : 0f)
                + _injectPause;

            DOVirtual.DelayedCall(waitTime, () =>
                StartInject(tube, topTube, bottomTube, injectColor, ejectedColor));
        }

        // --------------------------------------------------------
        // Inject Phase: top tube pours in + tube animates (simultaneous)
        // --------------------------------------------------------

        private void StartInject(
            TubeController   tube,
            HolderController topTube,
            HolderController bottomTube,
            BallColor        injectColor,
            BallColor        ejectedColor)
        {
            Debug.Log($"[PipeGameController] StartInject → inject={injectColor}  eject={ejectedColor}  tube={tube.name}");

            // TOP TUBE shrinks & squeezes away (pouring balls into the top nozzle)
            if (topTube != null)
            {
                Sequence pourSeq = DOTween.Sequence();
                pourSeq.Append(topTube.transform.DOScale(new Vector3(1.15f, 0.85f, 1.15f), _topShrink * 0.4f).SetEase(Ease.OutQuad));
                pourSeq.Append(topTube.transform.DOScale(Vector3.zero, _topShrink * 0.6f).SetEase(Ease.InBack));
                pourSeq.OnComplete(() => { if (topTube != null) Destroy(topTube.gameObject); });
            }

            // TUBE BALLS gravity fall animation
            tube.AnimateTransfer(injectColor, _transferDuration, () =>
            {
                Debug.Log($"[PipeGameController] AnimateTransfer callback fired for {tube.name}");
                OnTransferComplete(bottomTube, ejectedColor);
            });
        }

        // --------------------------------------------------------
        // After Transfer: bottom tube receives balls + flies to staging
        // --------------------------------------------------------

        private void OnTransferComplete(HolderController bottomTube, BallColor ejectedColor)
        {
            Debug.Log($"[PipeGameController] OnTransferComplete → eject={ejectedColor}  bottomTube={(bottomTube != null ? bottomTube.name : "NULL")}");

            if (bottomTube == null) { FinishTransfer(); return; }

            // Give bottom tube the ejected color block
            bottomTube.SetColor(ejectedColor);
            _activeHolder = bottomTube;

            // Elastic pop when receiving ejected block
            bottomTube.transform.DOPunchScale(new Vector3(0.12f, 0.12f, 0.12f), 0.20f, 5, 0.5f);

            // Bottom tube flies back to staging area with OutBack ease
            bottomTube.transform
                .DOMove(_stagingPosition, _moveDownDuration)
                .SetEase(Ease.OutBack)
                .OnComplete(FinishTransfer);
        }

        // --------------------------------------------------------
        // Finish: check win / re-enable input
        // --------------------------------------------------------

        private void FinishTransfer()
        {
            Debug.Log($"[PipeGameController] FinishTransfer called. Tube count: {_tubes.Count}");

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
        // Win Condition & Celebratory Animations
        // --------------------------------------------------------

        private bool CheckWinCondition()
        {
            if (_tubes.Count == 0) return false;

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

            // 1. Camera Punch Shake
            if (_camera != null)
            {
                _camera.transform.DOPunchPosition(new Vector3(0f, 0.25f, 0f), 0.5f, 6, 0.5f);
            }

            // 2. Sequential Wave Bounce on all tubes
            for (int i = 0; i < _tubes.Count; i++)
            {
                TubeController tube = _tubes[i];
                if (tube == null) continue;

                float delay = i * 0.10f;
                DOVirtual.DelayedCall(delay, () =>
                {
                    if (tube != null) tube.TriggerSortedHeartbeatBeat();
                });
            }

            // 3. Active Holder Bounce
            if (_activeHolder != null)
            {
                _activeHolder.transform
                    .DOPunchScale(new Vector3(0.25f, 0.25f, 0.25f), 0.6f, 5, 0.5f);
            }
        }

        // --------------------------------------------------------
        // Public API
        // --------------------------------------------------------

        public bool IsIdle => _state == GameState.Idle;
        public bool HasWon => _state == GameState.Won;
    }
}
