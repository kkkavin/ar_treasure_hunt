using System;
using System.Collections;
using ARTreasureHunt.Core;
using TMPro;
using UnityEngine;

namespace ARTreasureHunt.MiniGames.Maze
{
    /// <summary>
    /// AR Foundation wrapper for the Maze mini-game implementing IMiniGame, IPausableMiniGame, and IScorableMiniGame.
    /// Avoids mutating global Time.timeScale so AR tracking remains responsive during pauses/panels.
    /// </summary>
    public sealed class MazeMiniGame : MonoBehaviour, IMiniGame, IPausableMiniGame, IScorableMiniGame
    {
        [Header("Level Prefabs")]
        [SerializeField] private GameObject level1Prefab;
        [SerializeField] private GameObject level2Prefab;
        [SerializeField] private Transform mazeBoardParent;

        [Header("Self-Contained UI")]
        [SerializeField] private GameObject controlsOverlay;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private GameObject bossPanel;
        [SerializeField] private GameObject winPanel;
        [SerializeField] private TMP_Text progressText;

        [Header("Rules")]
        [SerializeField] [Min(0)] private int noRetryBonusScore = 50;
        [SerializeField] [Min(0.2f)] private float winAutoCompleteDelay = 0.9f;

        private Transform _anchorTransform;
        private Action _onWin;
        private Action _onFail;

        private GameObject _currentLevelInstance;
        private PlayerController _player;
        private GhostSliding[] _ghosts = Array.Empty<GhostSliding>();
        private PowerPellet[] _pellets = Array.Empty<PowerPellet>();
        private Animator[] _animators = Array.Empty<Animator>();

        private int _currentLevel = 1;
        private int _retryCount;
        private bool _isGameStarted;
        private bool _isExternallyPaused;
        private bool _isStageOverlayPaused;
        private bool _hasFinished;
        private Coroutine _winRoutine;

        public int BonusScore => _retryCount == 0 ? noRetryBonusScore : 0;
        public bool IsPaused => _isExternallyPaused || _isStageOverlayPaused;

        public void Initialize(Transform anchorTransform, Action onWin, Action onFail)
        {
            _anchorTransform = anchorTransform;
            _onWin = onWin;
            _onFail = onFail;

            if (_anchorTransform != null)
            {
                transform.SetParent(_anchorTransform, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }

            if (mazeBoardParent == null)
            {
                mazeBoardParent = transform;
            }

            _currentLevel = 1;
            _retryCount = 0;
            _hasFinished = false;
            _isExternallyPaused = false;
            _isStageOverlayPaused = false;

            HideAllPanels();
        }

        public void StartGame()
        {
            _isGameStarted = true;
            SpawnLevel(_currentLevel);
        }

        public void SetPaused(bool paused)
        {
            _isExternallyPaused = paused;
            ApplyPauseState();
        }

        public void Cleanup()
        {
            _isGameStarted = false;

            if (_winRoutine != null)
            {
                StopCoroutine(_winRoutine);
                _winRoutine = null;
            }

            DestroyCurrentLevel();
            _onWin = null;
            _onFail = null;
        }

        public void RestartCurrentLevel()
        {
            if (_hasFinished)
            {
                return;
            }

            _retryCount++;
            _isStageOverlayPaused = false;
            HideAllPanels();
            SpawnLevel(_currentLevel);
        }

        public void LoadLevel2()
        {
            if (_hasFinished)
            {
                return;
            }

            _currentLevel = 2;
            _isStageOverlayPaused = false;
            HideAllPanels();
            SpawnLevel(_currentLevel);
        }

        public void NotifyStageCleared(bool isBossStage)
        {
            if (!_isGameStarted || _hasFinished)
            {
                return;
            }

            if (!isBossStage)
            {
                _isStageOverlayPaused = true;
                ApplyPauseState();
                if (bossPanel != null)
                {
                    bossPanel.SetActive(true);
                }
                else
                {
                    LoadLevel2();
                }

                return;
            }

            _hasFinished = true;
            _isStageOverlayPaused = true;
            ApplyPauseState();

            if (controlsOverlay != null)
            {
                controlsOverlay.SetActive(false);
            }

            if (winPanel != null)
            {
                winPanel.SetActive(true);
            }

            if (_winRoutine != null)
            {
                StopCoroutine(_winRoutine);
            }

            _winRoutine = StartCoroutine(CompleteWinAfterDelay());
        }

        public void NotifyPlayerCaught()
        {
            if (!_isGameStarted || _hasFinished)
            {
                return;
            }

            _isStageOverlayPaused = true;
            ApplyPauseState();

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(true);
            }
            else
            {
                _onFail?.Invoke();
            }
        }

        public void NotifyScoreChanged(int score, int targetScore)
        {
            if (progressText != null)
            {
                progressText.text = $"Level {_currentLevel}  •  Pellets: {score}/{targetScore}";
            }
        }

        public void TriggerWinImmediately()
        {
            if (!_hasFinished)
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

        private void SpawnLevel(int levelNumber)
        {
            DestroyCurrentLevel();

            GameObject prefabToSpawn = levelNumber == 1 ? level1Prefab : level2Prefab;
            if (prefabToSpawn == null)
            {
                Debug.LogError($"[MazeMiniGame] Missing prefab for Level {levelNumber}.", this);
                _onFail?.Invoke();
                return;
            }

            Transform parent = mazeBoardParent != null ? mazeBoardParent : transform;
            _currentLevelInstance = Instantiate(prefabToSpawn, parent);

            _player = _currentLevelInstance.GetComponentInChildren<PlayerController>(true);
            _ghosts = _currentLevelInstance.GetComponentsInChildren<GhostSliding>(true);
            _pellets = _currentLevelInstance.GetComponentsInChildren<PowerPellet>(true);
            _animators = _currentLevelInstance.GetComponentsInChildren<Animator>(true);

            if (_player != null)
            {
                _player.BindMiniGame(this, parent);
                NotifyScoreChanged(0, _player.PelletsRequired);
            }

            if (controlsOverlay != null)
            {
                controlsOverlay.SetActive(true);
            }

            ApplyPauseState();
        }

        private void DestroyCurrentLevel()
        {
            if (_currentLevelInstance != null)
            {
                Destroy(_currentLevelInstance);
                _currentLevelInstance = null;
            }

            _player = null;
            _ghosts = Array.Empty<GhostSliding>();
            _pellets = Array.Empty<PowerPellet>();
            _animators = Array.Empty<Animator>();
        }

        private void ApplyPauseState()
        {
            bool paused = IsPaused;

            if (_player != null)
            {
                _player.SetPaused(paused);
            }

            for (int i = 0; i < _ghosts.Length; i++)
            {
                if (_ghosts[i] != null)
                {
                    _ghosts[i].SetPaused(paused);
                }
            }

            for (int i = 0; i < _pellets.Length; i++)
            {
                if (_pellets[i] != null)
                {
                    _pellets[i].SetPaused(paused);
                }
            }

            for (int i = 0; i < _animators.Length; i++)
            {
                if (_animators[i] != null)
                {
                    _animators[i].speed = paused ? 0f : 1f;
                }
            }
        }

        private void HideAllPanels()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (bossPanel != null) bossPanel.SetActive(false);
            if (winPanel != null) winPanel.SetActive(false);
        }

        private IEnumerator CompleteWinAfterDelay()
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
