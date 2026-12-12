using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ARTreasureHunt.MiniGames.Basketball
{
    public class ball : MonoBehaviour
    {
        public float throwForce = 8f;
        public float upwardForce = 20f;
        public float maxSwipeTime = 0.5f;

        [Header("AR Setup")]
        [Tooltip("Container object where thrown balls live so they clean up cleanly with the mini-game.")]
        public Transform environmentParent;

        [Header("Reset Settings")]
        [Tooltip("Relative Y drop below the anchor/environment height before auto-resetting.")]
        public float resetYThreshold = -1f;
        [SerializeField] [Min(1.5f)] private float maxFlightResetSeconds = 4.0f;

        private Vector2 startTouchPos;
        private Vector2 endTouchPos;
        private float swipeStartTime;
        private bool isSwiping = false;

        private Rigidbody rb;
        private bool hasThrown = false;
        private float _flightElapsed;
        private bool _isPaused;
        private bool _wasKinematicBeforePause;
        private Vector3 _savedVelocity;
        private Vector3 _savedAngularVelocity;

        private Transform initialParent;
        private Vector3 initialLocalPosition;
        private Quaternion initialLocalRotation;
        private BasketballMiniGame _miniGame;

        public void Configure(
            BasketballMiniGame miniGame,
            Transform cameraParent,
            Transform throwEnvironmentParent,
            Vector3 cameraLocalOffset)
        {
            _miniGame = miniGame;
            initialParent = cameraParent;
            environmentParent = throwEnvironmentParent;
            initialLocalPosition = cameraLocalOffset;
            initialLocalRotation = Quaternion.identity;

            EnsureRigidbody();
            ResetBall();
        }

        public void SetPaused(bool paused)
        {
            if (_isPaused == paused)
            {
                return;
            }

            _isPaused = paused;
            EnsureRigidbody();
            if (rb == null)
            {
                return;
            }

            if (paused)
            {
                _wasKinematicBeforePause = rb.isKinematic;
                _savedVelocity = rb.velocity;
                _savedAngularVelocity = rb.angularVelocity;
                rb.isKinematic = true;
                rb.useGravity = false;
                isSwiping = false;
            }
            else if (!_wasKinematicBeforePause)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.velocity = _savedVelocity;
                rb.angularVelocity = _savedAngularVelocity;
            }
        }

        private void Awake()
        {
            EnsureRigidbody();
        }

        private void Start()
        {
            EnsureRigidbody();

            if (initialParent == null)
            {
                initialParent = transform.parent;
                initialLocalPosition = transform.localPosition;
                initialLocalRotation = transform.localRotation;
            }

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        private void Update()
        {
            if (_isPaused)
            {
                return;
            }

            if (hasThrown)
            {
                _flightElapsed += Time.deltaTime;
                float anchorBaseY = environmentParent != null ? environmentParent.position.y : 0f;
                if (transform.position.y < anchorBaseY + resetYThreshold || _flightElapsed >= maxFlightResetSeconds)
                {
                    ResetBall();
                }

                return;
            }

            SwipeInput();
        }

        private void SwipeInput()
        {
            Pointer pointer = Pointer.current;
            if (pointer != null)
            {
                if (pointer.press.wasPressedThisFrame && !IsPointerOverUI())
                {
                    startTouchPos = pointer.position.ReadValue();
                    swipeStartTime = Time.time;
                    isSwiping = true;
                }

                if (isSwiping && pointer.press.wasReleasedThisFrame)
                {
                    endTouchPos = pointer.position.ReadValue();
                    isSwiping = false;
                    ThrowBall();
                }
            }

#if UNITY_EDITOR
            if (!hasThrown && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                startTouchPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.25f);
                endTouchPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.65f);
                swipeStartTime = Time.time - 0.12f;
                isSwiping = false;
                ThrowBall();
            }
#endif
        }

        private void ThrowBall()
        {
            float swipeTime = Time.time - swipeStartTime;
            if (swipeTime > maxSwipeTime || initialParent == null)
            {
                return;
            }

            Vector2 swipeDir = endTouchPos - startTouchPos;
            if (swipeDir.sqrMagnitude < 400f)
            {
                return;
            }

            transform.SetParent(environmentParent, true);

            Vector3 force = new Vector3(swipeDir.x, swipeDir.y, swipeDir.y * 1.5f) * throwForce / 100f;
            Vector3 worldForce = initialParent.TransformDirection(force);
            worldForce.y += upwardForce;

            rb.isKinematic = false;
            rb.useGravity = true;
            rb.AddForce(worldForce, ForceMode.Impulse);

            hasThrown = true;
            _flightElapsed = 0f;
            _miniGame?.NotifyThrowAttempted();
        }

        public void ResetBall()
        {
            EnsureRigidbody();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            if (initialParent != null)
            {
                transform.SetParent(initialParent, false);
                transform.localPosition = initialLocalPosition;
                transform.localRotation = initialLocalRotation;
            }

            hasThrown = false;
            isSwiping = false;
            _flightElapsed = 0f;
        }

        private void EnsureRigidbody()
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody>();
            }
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
