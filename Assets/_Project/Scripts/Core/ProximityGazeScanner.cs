using System;
using UnityEngine;

namespace ARTreasureHunt.Core
{
    public enum RadarHeatTier
    {
        Cold = 0,
        Warm = 1,
        Hot = 2,
        GazeLocking = 3
    }

    public readonly struct ProximityScanTelemetry
    {
        public readonly float DistanceMeters;
        public readonly float GazeAngleDegrees;
        public readonly float NormalizedHeat;
        public readonly float GazeLockProgress;
        public readonly bool IsWithinTriggerRange;
        public readonly bool IsGazeAligned;
        public readonly RadarHeatTier HeatTier;

        public ProximityScanTelemetry(
            float distanceMeters,
            float gazeAngleDegrees,
            float normalizedHeat,
            float gazeLockProgress,
            bool isWithinTriggerRange,
            bool isGazeAligned,
            RadarHeatTier heatTier)
        {
            DistanceMeters = distanceMeters;
            GazeAngleDegrees = gazeAngleDegrees;
            NormalizedHeat = normalizedHeat;
            GazeLockProgress = gazeLockProgress;
            IsWithinTriggerRange = isWithinTriggerRange;
            IsGazeAligned = isGazeAligned;
            HeatTier = heatTier;
        }
    }

    /// <summary>
    /// Tracks distance and camera gaze alignment toward the active TreasureNode during Seeker Mode.
    /// Triggers mini-game spawning once the player is within 1.5m-2.0m and holds gaze within ~20 degrees for 1.5s.
    /// </summary>
    public sealed class ProximityGazeScanner : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera arCamera;

        [Header("Trigger Thresholds")]
        [SerializeField] [Range(1.5f, 2.0f)] private float maxActivationDistance = 2.0f;
        [SerializeField] [Range(5f, 35f)] private float maxGazeAngleDegrees = 20f;
        [SerializeField] [Min(0.5f)] private float requiredGazeHoldSeconds = 1.5f;

        [Header("Hot/Cold Radar Tuning")]
        [SerializeField] [Min(3f)] private float maxRadarDistance = 10f;
        [SerializeField] [Min(0.5f)] private float gazeProgressDecayRate = 1.25f;

        public event Action<ProximityScanTelemetry> OnTelemetryUpdated;
        public event Action<TreasureNode> OnNodeUnlockedByGaze;

        private TreasureNode _targetNode;
        private bool _isScanning;
        private bool _isPaused;
        private float _gazeHoldTimer;
        private bool _hasTriggeredCurrentNode;

        public bool IsScanning => _isScanning;
        public float MaxActivationDistance => maxActivationDistance;

        private void Awake()
        {
            if (arCamera == null)
            {
                arCamera = Camera.main;
            }
        }

        public void BeginScan(TreasureNode node)
        {
            _targetNode = node;
            _gazeHoldTimer = 0f;
            _hasTriggeredCurrentNode = false;
            _isScanning = node != null && node.AnchorTransform != null;
        }

        public void StopScan()
        {
            _isScanning = false;
            _targetNode = null;
            _gazeHoldTimer = 0f;
            _hasTriggeredCurrentNode = false;
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
        }

#if UNITY_EDITOR
        public void ForceSimulateGazeLockStep(float deltaSeconds)
        {
            if (!_isScanning || _isPaused || _targetNode == null || _hasTriggeredCurrentNode)
            {
                return;
            }

            _gazeHoldTimer = Mathf.Min(requiredGazeHoldSeconds, _gazeHoldTimer + deltaSeconds);
            float progress = Mathf.Clamp01(_gazeHoldTimer / requiredGazeHoldSeconds);
            OnTelemetryUpdated?.Invoke(new ProximityScanTelemetry(
                maxActivationDistance * 0.85f,
                0f,
                1f,
                progress,
                true,
                true,
                RadarHeatTier.GazeLocking));

            if (_gazeHoldTimer >= requiredGazeHoldSeconds)
            {
                _hasTriggeredCurrentNode = true;
                _isScanning = false;
                OnNodeUnlockedByGaze?.Invoke(_targetNode);
            }
        }
#endif

        private void Update()
        {
            if (!_isScanning || _isPaused || _targetNode == null || _targetNode.AnchorTransform == null || _hasTriggeredCurrentNode)
            {
                return;
            }

            Camera cam = ResolveCamera();
            if (cam == null)
            {
                return;
            }

            Vector3 camPos = cam.transform.position;
            Vector3 targetPos = _targetNode.AnchorTransform.position;
            Vector3 toTarget = targetPos - camPos;
            float distance = toTarget.magnitude;

            float gazeAngle = distance > 0.001f
                ? Vector3.Angle(cam.transform.forward, toTarget / distance)
                : 0f;

            bool inRange = distance <= maxActivationDistance;
            bool gazeAligned = gazeAngle <= maxGazeAngleDegrees;

            if (inRange && gazeAligned)
            {
                _gazeHoldTimer = Mathf.Min(requiredGazeHoldSeconds, _gazeHoldTimer + Time.deltaTime);
            }
            else
            {
                _gazeHoldTimer = Mathf.Max(0f, _gazeHoldTimer - Time.deltaTime * gazeProgressDecayRate);
            }

            float heat = 1f - Mathf.InverseLerp(maxActivationDistance, maxRadarDistance, distance);
            float gazeProgress = Mathf.Clamp01(_gazeHoldTimer / requiredGazeHoldSeconds);
            RadarHeatTier tier = DetermineHeatTier(heat, inRange && gazeAligned);

            OnTelemetryUpdated?.Invoke(new ProximityScanTelemetry(
                distance,
                gazeAngle,
                heat,
                gazeProgress,
                inRange,
                gazeAligned,
                tier));

            if (_gazeHoldTimer >= requiredGazeHoldSeconds)
            {
                _hasTriggeredCurrentNode = true;
                _isScanning = false;
                OnNodeUnlockedByGaze?.Invoke(_targetNode);
            }
        }

        private static RadarHeatTier DetermineHeatTier(float normalizedHeat, bool isGazeLocking)
        {
            if (isGazeLocking)
            {
                return RadarHeatTier.GazeLocking;
            }

            if (normalizedHeat >= 0.72f)
            {
                return RadarHeatTier.Hot;
            }

            if (normalizedHeat >= 0.35f)
            {
                return RadarHeatTier.Warm;
            }

            return RadarHeatTier.Cold;
        }

        private Camera ResolveCamera()
        {
            if (arCamera == null)
            {
                arCamera = Camera.main;
            }

            return arCamera;
        }
    }
}
