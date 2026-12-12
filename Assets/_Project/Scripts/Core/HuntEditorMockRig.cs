using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Desktop Editor Play Mode test rig allowing full end-to-end Architect -> Handoff -> Seeker
    /// -> MiniGame -> Victory -> HuntComplete verification without building an Android APK.
    /// Compiled out in device builds while keeping component serialization intact.
    /// </summary>
#if !UNITY_EDITOR
#pragma warning disable CS0169, CS0414
#endif
    public sealed class HuntEditorMockRig : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private HuntManager huntManager;
        [SerializeField] private AnchorPlacementController placementController;
        [SerializeField] private ProximityGazeScanner gazeScanner;
        [SerializeField] private Transform cameraRigTransform;

        [Header("Editor Camera Controls")]
        [SerializeField] private float moveSpeed = 2.5f;
        [SerializeField] private float lookSensitivity = 0.15f;
        [SerializeField] private bool enableEditorControls = true;

#if UNITY_EDITOR
        private float _yaw;
        private float _pitch;
        private bool _simulatedTrackingLost;

        private void Start()
        {
            if (cameraRigTransform == null && Camera.main != null)
            {
                cameraRigTransform = Camera.main.transform;
            }

            if (cameraRigTransform != null)
            {
                Vector3 euler = cameraRigTransform.eulerAngles;
                _yaw = euler.y;
                _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            }
        }

        private void Update()
        {
            if (!enableEditorControls)
            {
                return;
            }

            HandleCameraMovement();
            HandleHotkeys();
        }

        private void HandleCameraMovement()
        {
            if (cameraRigTransform == null)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * lookSensitivity, -80f, 80f);
                cameraRigTransform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            if (kb == null)
            {
                return;
            }

            Vector3 move = Vector3.zero;
            if (kb.wKey.isPressed) move += cameraRigTransform.forward;
            if (kb.sKey.isPressed) move -= cameraRigTransform.forward;
            if (kb.dKey.isPressed) move += cameraRigTransform.right;
            if (kb.aKey.isPressed) move -= cameraRigTransform.right;
            if (kb.eKey.isPressed) move += Vector3.up;
            if (kb.qKey.isPressed) move -= Vector3.up;

            if (move.sqrMagnitude > 0.001f)
            {
                cameraRigTransform.position += move.normalized * (moveSpeed * Time.deltaTime);
            }
        }

        private void HandleHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || huntManager == null)
            {
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame) huntManager.SelectMiniGame(0);
            if (kb.digit2Key.wasPressedThisFrame) huntManager.SelectMiniGame(1);
            if (kb.digit3Key.wasPressedThisFrame) huntManager.SelectMiniGame(2);

            if (kb.pKey.wasPressedThisFrame && huntManager.CurrentState == HuntState.SetupMode && placementController != null)
            {
                placementController.PlaceMockNodeAtCameraCenter();
            }

            if (kb.cKey.wasPressedThisFrame && huntManager.CurrentState == HuntState.SetupMode)
            {
                huntManager.CapturePendingCluePhoto();
            }

            if (kb.hKey.wasPressedThisFrame)
            {
                if (huntManager.CurrentState == HuntState.SetupMode)
                {
                    huntManager.TryTransitionToHandoff();
                }
                else if (huntManager.CurrentState == HuntState.Handoff)
                {
                    huntManager.ConfirmHandoffStartSeeker();
                }
            }

            if (kb.mKey.wasPressedThisFrame && huntManager.CurrentState == HuntState.SearchingNode)
            {
                WarpNearActiveNode();
            }

            if (kb.gKey.isPressed && huntManager.CurrentState == HuntState.SearchingNode && gazeScanner != null)
            {
                gazeScanner.ForceSimulateGazeLockStep(Time.deltaTime);
            }

            if (kb.tKey.wasPressedThisFrame)
            {
                _simulatedTrackingLost = !_simulatedTrackingLost;
                huntManager.SetSimulatedTrackingLoss(_simulatedTrackingLost);
            }
        }

        private void WarpNearActiveNode()
        {
            TreasureNode node = huntManager.ActiveNode;
            if (node == null || node.AnchorTransform == null || cameraRigTransform == null)
            {
                return;
            }

            Vector3 targetPos = node.AnchorTransform.position;
            Vector3 offsetDir = node.MiniGame.RequiredPlaneAlignment == PlaneAlignmentRequirement.Vertical
                ? node.AnchorTransform.forward
                : (cameraRigTransform.position - targetPos);

            offsetDir.y = 0f;
            if (offsetDir.sqrMagnitude < 0.01f)
            {
                offsetDir = Vector3.back;
            }

            Vector3 newCamPos = targetPos + offsetDir.normalized * 1.65f;
            newCamPos.y = Mathf.Max(1.2f, targetPos.y + 0.35f);
            cameraRigTransform.position = newCamPos;
            cameraRigTransform.LookAt(targetPos);

            Vector3 euler = cameraRigTransform.eulerAngles;
            _yaw = euler.y;
            _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        }
#endif
    }
#if !UNITY_EDITOR
#pragma warning restore CS0169, CS0414
#endif
}
