using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Handles Architect Mode (Player 1) plane filtering, reticle feedback, and ARAnchor creation.
    /// Includes a desktop Unity Editor fallback when no AR subsystem is active.
    /// </summary>
    public sealed class AnchorPlacementController : MonoBehaviour
    {
        [Header("AR Foundation References")]
        [SerializeField] private ARRaycastManager arRaycastManager;
        [SerializeField] private ARPlaneManager arPlaneManager;
        [SerializeField] private ARAnchorManager arAnchorManager;
        [SerializeField] private Camera arCamera;

        [Header("Visuals")]
        [SerializeField] private GameObject placementReticlePrefab;
        [SerializeField] private GameObject setupBeaconPrefab;
        [SerializeField] private Color validReticleColor = new Color(0.18f, 0.85f, 0.45f, 0.9f);
        [SerializeField] private Color invalidReticleColor = new Color(0.92f, 0.28f, 0.24f, 0.75f);

        [Header("Placement Rules")]
        [SerializeField] [Min(0.25f)] private float minNodeSpacingMeters = 0.75f;
#if UNITY_EDITOR
        [SerializeField] private float editorMockWallDistance = 2.8f;
        [SerializeField] private float editorMockWallHeight = 1.4f;
#endif

        public event Action<ARAnchor, Transform, MiniGameData> OnPlacementConfirmed;
        public event Action<string> OnPlacementStatusMessage;

        private readonly List<ARRaycastHit> _raycastHits = new List<ARRaycastHit>();
        private GameObject _reticleInstance;
        private Renderer[] _reticleRenderers;
        private MiniGameData _selectedMiniGame;
        private bool _placementEnabled;
        private bool _hasValidHoverPose;
        private Pose _hoverPose;
        private ARPlane _hoverPlane;
        private Func<Vector3, bool> _spacingValidator;

        public MiniGameData SelectedMiniGame => _selectedMiniGame;
        public bool IsPlacementEnabled => _placementEnabled;
        public bool HasValidHoverPose => _hasValidHoverPose;

        private void Awake()
        {
            if (arCamera == null)
            {
                arCamera = Camera.main;
            }

            if (placementReticlePrefab != null)
            {
                _reticleInstance = Instantiate(placementReticlePrefab);
                _reticleInstance.name = "AR_PlacementReticle";
                _reticleInstance.SetActive(false);
                _reticleRenderers = _reticleInstance.GetComponentsInChildren<Renderer>(true);
            }
        }

        private void OnDestroy()
        {
            if (_reticleInstance != null)
            {
                Destroy(_reticleInstance);
            }
        }

        public void ConfigureSpacingValidator(Func<Vector3, bool> validator)
        {
            _spacingValidator = validator;
        }

        public void SetSelectedMiniGame(MiniGameData miniGame)
        {
            _selectedMiniGame = miniGame;
            ApplyPlaneDetectionMode();
        }

        public void SetPlacementEnabled(bool enabled)
        {
            _placementEnabled = enabled;

            if (!enabled)
            {
                _hasValidHoverPose = false;
                _hoverPlane = null;
                if (_reticleInstance != null)
                {
                    _reticleInstance.SetActive(false);
                }
            }

            SetPlaneVisualizationEnabled(enabled);
            if (enabled)
            {
                ApplyPlaneDetectionMode();
            }
        }

        public GameObject SpawnSetupBeacon(Transform anchorTransform, int nodeIndex)
        {
            if (anchorTransform == null)
            {
                return null;
            }

            GameObject beacon;
            if (setupBeaconPrefab != null)
            {
                beacon = Instantiate(setupBeaconPrefab, anchorTransform);
                beacon.transform.localPosition = Vector3.zero;
                beacon.transform.localRotation = Quaternion.identity;
            }
            else
            {
                beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                beacon.transform.SetParent(anchorTransform, false);
                beacon.transform.localPosition = Vector3.up * 0.08f;
                beacon.transform.localScale = Vector3.one * 0.14f;
                Collider col = beacon.GetComponent<Collider>();
                if (col != null)
                {
                    Destroy(col);
                }
            }

            beacon.name = $"NodeBeacon_{nodeIndex + 1}";
            return beacon;
        }

        private void Update()
        {
            if (!_placementEnabled || _selectedMiniGame == null)
            {
                return;
            }

            UpdateHoverReticle();
            HandleTapInput();
        }

        private void UpdateHoverReticle()
        {
            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            bool hitFound = TryRaycastForSelectedAlignment(screenCenter, out Pose pose, out ARPlane plane, out bool alignmentMatches);

            _hasValidHoverPose = hitFound && alignmentMatches;
            _hoverPose = pose;
            _hoverPlane = plane;

            if (_reticleInstance == null)
            {
                return;
            }

            if (!hitFound)
            {
                _reticleInstance.SetActive(false);
                return;
            }

            _reticleInstance.SetActive(true);
            _reticleInstance.transform.SetPositionAndRotation(pose.position, pose.rotation);
            SetReticleTint(alignmentMatches ? validReticleColor : invalidReticleColor);
        }

        private void HandleTapInput()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame)
            {
                return;
            }

            if (IsPointerOverUI())
            {
                return;
            }

            Vector2 tapPosition = pointer.position.ReadValue();
            TryPlaceAtScreenPoint(tapPosition);
        }

        public bool TryPlaceAtScreenPoint(Vector2 screenPoint)
        {
            if (!_placementEnabled || _selectedMiniGame == null)
            {
                return false;
            }

            if (!TryRaycastForSelectedAlignment(screenPoint, out Pose pose, out ARPlane plane, out bool alignmentMatches))
            {
                OnPlacementStatusMessage?.Invoke(
                    $"Aim at a {_selectedMiniGame.RequiredPlaneAlignment.ToString().ToLowerInvariant()} surface to place {_selectedMiniGame.GameName}.");
                return false;
            }

            if (!alignmentMatches)
            {
                string expected = _selectedMiniGame.RequiredPlaneAlignment == PlaneAlignmentRequirement.Vertical
                    ? "wall / vertical plane"
                    : "floor / horizontal plane";
                OnPlacementStatusMessage?.Invoke($"{_selectedMiniGame.GameName} requires a {expected}.");
                return false;
            }

            if (_spacingValidator != null && !_spacingValidator(pose.position))
            {
                OnPlacementStatusMessage?.Invoke($"Move at least {minNodeSpacingMeters:0.0}m away from other treasure nodes.");
                return false;
            }

            return CreateAnchorAndNotify(pose, plane);
        }

#if UNITY_EDITOR
        public bool PlaceMockNodeAtCameraCenter()
        {
            if (!_placementEnabled || _selectedMiniGame == null)
            {
                return false;
            }

            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (!TryEditorMockRaycast(center, out Pose pose, out bool alignmentMatches) || !alignmentMatches)
            {
                Camera cam = ResolveCamera();
                if (cam == null)
                {
                    return false;
                }

                Vector3 fallbackPos = _selectedMiniGame.RequiredPlaneAlignment == PlaneAlignmentRequirement.Vertical
                    ? cam.transform.position + cam.transform.forward * editorMockWallDistance
                    : cam.transform.position + new Vector3(cam.transform.forward.x, 0f, cam.transform.forward.z).normalized * 2.2f;

                if (_selectedMiniGame.RequiredPlaneAlignment == PlaneAlignmentRequirement.Horizontal)
                {
                    fallbackPos.y = 0f;
                }

                pose = BuildOrientedPose(fallbackPos, Vector3.up, _selectedMiniGame.RequiredPlaneAlignment);
            }

            if (_spacingValidator != null && !_spacingValidator(pose.position))
            {
                OnPlacementStatusMessage?.Invoke($"Move at least {minNodeSpacingMeters:0.0}m away from other treasure nodes.");
                return false;
            }

            return CreateAnchorAndNotify(pose, null);
        }
#endif

        public bool IsPositionValidSpacing(Vector3 candidate, IReadOnlyList<TreasureNode> existingNodes)
        {
            if (existingNodes == null)
            {
                return true;
            }

            float minSq = minNodeSpacingMeters * minNodeSpacingMeters;
            for (int i = 0; i < existingNodes.Count; i++)
            {
                TreasureNode node = existingNodes[i];
                if (node == null || node.AnchorTransform == null)
                {
                    continue;
                }

                if ((node.AnchorTransform.position - candidate).sqrMagnitude < minSq)
                {
                    return false;
                }
            }

            return true;
        }

        private bool CreateAnchorAndNotify(Pose pose, ARPlane plane)
        {
            ARAnchor anchor = null;
            Transform anchorTransform;

            if (plane != null && arAnchorManager != null && arAnchorManager.enabled && arAnchorManager.subsystem != null)
            {
                anchor = arAnchorManager.AttachAnchor(plane, pose);
                if (anchor == null)
                {
                    OnPlacementStatusMessage?.Invoke("Failed to attach ARAnchor to plane. Scan slightly more of the surface.");
                    return false;
                }

                anchorTransform = anchor.transform;
            }
            else if (arAnchorManager != null && arAnchorManager.enabled && arAnchorManager.subsystem != null)
            {
                GameObject anchorGo = new GameObject($"TreasureAnchor_{_selectedMiniGame.GameName}");
                anchorGo.transform.SetPositionAndRotation(pose.position, pose.rotation);
                anchor = anchorGo.AddComponent<ARAnchor>();
                anchorTransform = anchorGo.transform;
            }
            else
            {
#if UNITY_EDITOR
                GameObject mockGo = new GameObject($"MockAnchor_{_selectedMiniGame.GameName}");
                mockGo.transform.SetPositionAndRotation(pose.position, pose.rotation);
                anchorTransform = mockGo.transform;
#else
                OnPlacementStatusMessage?.Invoke("ARAnchorManager subsystem is not ready yet.");
                return false;
#endif
            }

            OnPlacementConfirmed?.Invoke(anchor, anchorTransform, _selectedMiniGame);
            return true;
        }

        private bool TryRaycastForSelectedAlignment(
            Vector2 screenPoint,
            out Pose orientedPose,
            out ARPlane hitPlane,
            out bool alignmentMatches)
        {
            orientedPose = default;
            hitPlane = null;
            alignmentMatches = false;

            if (arRaycastManager != null && arRaycastManager.subsystem != null &&
                arRaycastManager.Raycast(screenPoint, _raycastHits, TrackableType.PlaneWithinPolygon))
            {
                for (int i = 0; i < _raycastHits.Count; i++)
                {
                    ARRaycastHit hit = _raycastHits[i];
                    ARPlane plane = arPlaneManager != null ? arPlaneManager.GetPlane(hit.trackableId) : null;
                    if (plane == null)
                    {
                        continue;
                    }

                    bool matches = MatchesAlignment(plane.alignment, _selectedMiniGame.RequiredPlaneAlignment);
                    Pose candidate = BuildOrientedPose(hit.pose.position, plane.normal, _selectedMiniGame.RequiredPlaneAlignment);

                    if (matches)
                    {
                        orientedPose = candidate;
                        hitPlane = plane;
                        alignmentMatches = true;
                        return true;
                    }

                    if (hitPlane == null)
                    {
                        orientedPose = candidate;
                        hitPlane = plane;
                        alignmentMatches = false;
                    }
                }

                return hitPlane != null;
            }

#if UNITY_EDITOR
            return TryEditorMockRaycast(screenPoint, out orientedPose, out alignmentMatches);
#else
            return false;
#endif
        }

#if UNITY_EDITOR
        private bool TryEditorMockRaycast(Vector2 screenPoint, out Pose orientedPose, out bool alignmentMatches)
        {
            orientedPose = default;
            alignmentMatches = false;

            Camera cam = ResolveCamera();
            if (cam == null)
            {
                return false;
            }

            Ray ray = cam.ScreenPointToRay(screenPoint);
            PlaneAlignmentRequirement req = _selectedMiniGame.RequiredPlaneAlignment;

            if (Physics.Raycast(ray, out RaycastHit physHit, 25f))
            {
                bool isVertical = Mathf.Abs(physHit.normal.y) < 0.35f;
                bool isHorizontalUp = physHit.normal.y >= 0.7f;
                alignmentMatches = req == PlaneAlignmentRequirement.Vertical ? isVertical : isHorizontalUp;
                orientedPose = BuildOrientedPose(physHit.point, physHit.normal, req);
                return true;
            }

            if (req == PlaneAlignmentRequirement.Horizontal)
            {
                Plane floor = new Plane(Vector3.up, Vector3.zero);
                if (floor.Raycast(ray, out float enter) && enter > 0.3f && enter < 20f)
                {
                    orientedPose = BuildOrientedPose(ray.GetPoint(enter), Vector3.up, req);
                    alignmentMatches = true;
                    return true;
                }
            }
            else
            {
                Vector3 wallCenter = cam.transform.position + cam.transform.forward * editorMockWallDistance;
                wallCenter.y = editorMockWallHeight;
                Vector3 wallNormal = -new Vector3(cam.transform.forward.x, 0f, cam.transform.forward.z).normalized;
                if (wallNormal.sqrMagnitude < 0.01f)
                {
                    wallNormal = -Vector3.forward;
                }

                Plane virtualWall = new Plane(wallNormal, wallCenter);
                if (virtualWall.Raycast(ray, out float enter) && enter > 0.3f && enter < 20f)
                {
                    orientedPose = BuildOrientedPose(ray.GetPoint(enter), wallNormal, req);
                    alignmentMatches = true;
                    return true;
                }
            }

            return false;
        }
#endif

        private Pose BuildOrientedPose(Vector3 position, Vector3 planeNormal, PlaneAlignmentRequirement alignment)
        {
            if (alignment == PlaneAlignmentRequirement.Vertical)
            {
                Vector3 forward = planeNormal.sqrMagnitude > 0.001f ? planeNormal.normalized : Vector3.forward;
                if (Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.95f)
                {
                    forward = Vector3.forward;
                }

                return new Pose(position, Quaternion.LookRotation(forward, Vector3.up));
            }

            Camera cam = ResolveCamera();
            Vector3 toCam = cam != null ? cam.transform.position - position : Vector3.back;
            toCam.y = 0f;
            Quaternion yawRot = toCam.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(toCam.normalized, Vector3.up)
                : Quaternion.identity;

            return new Pose(position, yawRot);
        }

        private static bool MatchesAlignment(PlaneAlignment planeAlignment, PlaneAlignmentRequirement required)
        {
            return required switch
            {
                PlaneAlignmentRequirement.Horizontal => planeAlignment == PlaneAlignment.HorizontalUp,
                PlaneAlignmentRequirement.Vertical => planeAlignment == PlaneAlignment.Vertical,
                _ => false
            };
        }

        private void ApplyPlaneDetectionMode()
        {
            if (arPlaneManager == null || _selectedMiniGame == null)
            {
                return;
            }

            arPlaneManager.requestedDetectionMode =
                _selectedMiniGame.RequiredPlaneAlignment == PlaneAlignmentRequirement.Vertical
                    ? PlaneDetectionMode.Vertical
                    : PlaneDetectionMode.Horizontal;
        }

        private void SetPlaneVisualizationEnabled(bool visible)
        {
            if (arPlaneManager == null)
            {
                return;
            }

            arPlaneManager.enabled = visible;
            foreach (ARPlane plane in arPlaneManager.trackables)
            {
                if (plane == null)
                {
                    continue;
                }

                if (plane.TryGetComponent(out MeshRenderer meshRenderer))
                {
                    meshRenderer.enabled = visible;
                }

                if (plane.TryGetComponent(out LineRenderer lineRenderer))
                {
                    lineRenderer.enabled = visible;
                }
            }
        }

        private void SetReticleTint(Color tint)
        {
            if (_reticleRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _reticleRenderers.Length; i++)
            {
                if (_reticleRenderers[i] != null && _reticleRenderers[i].material != null)
                {
                    _reticleRenderers[i].material.color = tint;
                }
            }
        }

        private Camera ResolveCamera()
        {
            if (arCamera == null)
            {
                arCamera = Camera.main;
            }

            return arCamera;
        }

        private static bool IsPointerOverUI()
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                int touchId = Touchscreen.current.primaryTouch.touchId.ReadValue();
                if (EventSystem.current.IsPointerOverGameObject(touchId))
                {
                    return true;
                }
            }

            return EventSystem.current.IsPointerOverGameObject();
        }
    }
}
