using System;
using System.Collections;
using ARTreasureHunt.Core;
using TMPro;
using UnityEngine;

namespace ARTreasureHunt.MiniGames.Basketball
{
    /// <summary>
    /// AR Foundation wrapper for the Vertical-aligned Basketball mini-game.
    /// Attaches the throwable ball rig to the active AR Camera on StartGame and destroys it on Cleanup.
    /// </summary>
    public sealed class BasketballMiniGame : MonoBehaviour, IMiniGame, IPausableMiniGame, IScorableMiniGame
    {
        [Header("Scene Rig References")]
        [SerializeField] private ball ballController;
        [SerializeField] private HoopScore hoopScore;
        [SerializeField] private Transform hoopRoot;

        [Header("Ball Camera Attachment")]
        [SerializeField] private Vector3 cameraBallLocalPosition = new Vector3(0f, -0.2f, 0.55f);

        [Header("Self-Contained UI")]
        [SerializeField] private GameObject hudOverlay;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text instructionText;
        [SerializeField] private GameObject winPanel;

        [Header("Scoring & Flow")]
        [SerializeField] [Min(0)] private int accuracyBonus = 75;
        [SerializeField] [Min(0.2f)] private float winAutoCompleteDelay = 0.9f;

        private Transform _anchorTransform;
        private Camera _arCamera;
        private Action _onWin;
        private Action _onFail;

        private int _throwsAttempted;
        private bool _isExternallyPaused;
        private bool _hasWon;
        private Coroutine _winRoutine;

        public Transform HoopRoot => hoopRoot;

        public int BonusScore
        {
            get
            {
                int target = hoopScore != null ? hoopScore.winCondition : 3;
                return _throwsAttempted <= target + 2 ? accuracyBonus : 0;
            }
        }

        public void Initialize(Transform anchorTransform, Action onWin, Action onFail)
        {
            _anchorTransform = anchorTransform;
            _onWin = onWin;
            _onFail = onFail;
            _arCamera = Camera.main;

            if (_anchorTransform != null)
            {
                transform.SetParent(_anchorTransform, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }

            _throwsAttempted = 0;
            _hasWon = false;
            _isExternallyPaused = false;

            if (winPanel != null)
            {
                winPanel.SetActive(false);
            }

            if (hudOverlay != null)
            {
                hudOverlay.SetActive(false);
            }

            if (ballController != null)
            {
                Transform camTransform = _arCamera != null ? _arCamera.transform : transform;
                ballController.Configure(this, camTransform, transform, cameraBallLocalPosition);
                ballController.gameObject.SetActive(false);
            }

            if (hoopScore != null)
            {
                hoopScore.Configure(this);
            }
        }

        public void StartGame()
        {
            if (hudOverlay != null)
            {
                hudOverlay.SetActive(true);
            }

            if (instructionText != null)
            {
                instructionText.text = "Swipe up toward the hoop to shoot!";
            }

            if (hoopRoot != null)
            {
                hoopRoot.gameObject.SetActive(true);
            }

            if (ballController != null)
            {
                ballController.gameObject.SetActive(true);
                ballController.ResetBall();
            }

            if (hoopScore != null)
            {
                NotifyScoreUpdated(0, hoopScore.winCondition);
            }
        }

        public void SetPaused(bool paused)
        {
            _isExternallyPaused = paused;
            if (ballController != null)
            {
                ballController.SetPaused(paused);
            }
        }

        public void Cleanup()
        {
            if (_winRoutine != null)
            {
                StopCoroutine(_winRoutine);
                _winRoutine = null;
            }

            // Ball may currently be parented to Camera.main; destroy explicitly so nothing leaks onto the camera rig.
            if (ballController != null)
            {
                Destroy(ballController.gameObject);
                ballController = null;
            }

            _onWin = null;
            _onFail = null;
        }

        public void NotifyThrowAttempted()
        {
            _throwsAttempted++;
        }

        public void NotifyScoreUpdated(int currentScore, int targetScore)
        {
            if (scoreText != null)
            {
                scoreText.text = $"Baskets: {currentScore}/{targetScore}";
            }
        }

        public void NotifyWin()
        {
            if (_hasWon)
            {
                return;
            }

            _hasWon = true;

            if (ballController != null)
            {
                ballController.SetPaused(true);
            }

            if (hudOverlay != null)
            {
                hudOverlay.SetActive(false);
            }

            if (winPanel != null)
            {
                winPanel.SetActive(true);
            }

            if (_winRoutine != null)
            {
                StopCoroutine(_winRoutine);
            }

            _winRoutine = StartCoroutine(CompleteWinRoutine());
        }

        public void TriggerWinImmediately()
        {
            if (!_hasWon)
            {
                return;
            }

            if (_winRoutine != null)
            {
                StopCoroutine(_winRoutine);
                _winRoutine = null;
            }

            _onWin?.Invoke();
        }

        private IEnumerator CompleteWinRoutine()
        {
            float elapsed = 0f;
            while (elapsed < winAutoCompleteDelay)
            {
                if (!_isExternallyPaused)
                {
                    elapsed += Time.deltaTime;
                }

                yield return null;
            }

            _winRoutine = null;
            _onWin?.Invoke();
        }
    }
}
