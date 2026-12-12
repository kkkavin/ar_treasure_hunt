using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Central finite state machine and session orchestrator for the Pass-and-Play AR Treasure Hunt.
    /// State flow: SetupMode -> Handoff -> SearchingNode -> PlayingMiniGame -> NodeVictory -> HuntComplete.
    /// </summary>
    public sealed class HuntManager : MonoBehaviour
    {
        [Header("Scene Dependencies")]
        [SerializeField] private ARSession arSession;
        [SerializeField] private Camera arCamera;
        [SerializeField] private AnchorPlacementController placementController;
        [SerializeField] private ProximityGazeScanner gazeScanner;
        [SerializeField] private CluePhotoCaptureService cluePhotoService;

        [Header("Mini-Game Catalog")]
        [SerializeField] private List<MiniGameData> availableMiniGames = new List<MiniGameData>();

        [Header("Hunt Rules")]
        [SerializeField] [Range(1, 5)] private int minTreasureNodes = 3;
        [SerializeField] [Range(3, 8)] private int maxTreasureNodes = 5;
        [SerializeField] [Min(0.5f)] private float nodeVictoryDuration = 2.5f;

        [Header("Final Reward")]
        [SerializeField] private GameObject treasureChestPrefab;
        [SerializeField] private string trackingLostMessage = "Pan slowly to resume tracking";

        public event Action<HuntState> OnStateChanged;
        public event Action<IReadOnlyList<TreasureNode>> OnNodesUpdated;
        public event Action<TreasureNode, int, int> OnActiveNodeChanged;
        public event Action<TreasureNode, int> OnNodeCompleted;
        public event Action<float, int, int> OnHuntCompleted;
        public event Action<bool, string> OnTrackingLossChanged;
        public event Action<string> OnStatusNotification;

        private readonly List<TreasureNode> _nodes = new List<TreasureNode>();
        private HuntState _currentState = HuntState.SetupMode;
        private int _activeNodeIndex = -1;
        private float _totalHuntElapsedSeconds;
        private float _activeNodeElapsedSeconds;
        private int _totalScore;

        private bool _isTrackingLost;
        private bool _hasObservedTracking;

        private MiniGameData _selectedMiniGame;
        private string _pendingTextHint = string.Empty;
        private Texture2D _pendingCluePhoto;

        private GameObject _activeMiniGameObject;
        private IMiniGame _activeMiniGame;
        private TreasureChestReward _spawnedChest;
        private Coroutine _victoryTransitionCoroutine;

        public HuntState CurrentState => _currentState;
        public IReadOnlyList<MiniGameData> AvailableMiniGames => availableMiniGames;
        public IReadOnlyList<TreasureNode> Nodes => _nodes;
        public int MinTreasureNodes => minTreasureNodes;
        public int MaxTreasureNodes => maxTreasureNodes;
        public int ActiveNodeIndex => _activeNodeIndex;
        public TreasureNode ActiveNode => (_activeNodeIndex >= 0 && _activeNodeIndex < _nodes.Count) ? _nodes[_activeNodeIndex] : null;
        public float TotalHuntElapsedSeconds => _totalHuntElapsedSeconds;
        public int TotalScore => _totalScore;
        public bool IsTrackingLost => _isTrackingLost;
        public MiniGameData SelectedMiniGame => _selectedMiniGame;
        public Texture2D PendingCluePhoto => _pendingCluePhoto;
        public bool CanStartHandoff => _nodes.Count >= minTreasureNodes && _nodes.Count <= maxTreasureNodes;
        public ARSession ActiveARSession => arSession;

        private void Awake()
        {
            if (arSession == null)
            {
                arSession = FindObjectOfType<ARSession>();
            }

            if (arCamera == null)
            {
                arCamera = Camera.main;
            }

            if (placementController != null)
            {
                placementController.ConfigureSpacingValidator(pos => placementController.IsPositionValidSpacing(pos, _nodes));
            }
        }

        private void OnEnable()
        {
            ARSession.stateChanged += HandleARSessionStateChanged;

            if (placementController != null)
            {
                placementController.OnPlacementConfirmed += HandleAnchorPlaced;
                placementController.OnPlacementStatusMessage += EmitStatusNotification;
            }

            if (gazeScanner != null)
            {
                gazeScanner.OnNodeUnlockedByGaze += HandleNodeUnlockedByGaze;
            }
        }

        private void OnDisable()
        {
            ARSession.stateChanged -= HandleARSessionStateChanged;

            if (placementController != null)
            {
                placementController.OnPlacementConfirmed -= HandleAnchorPlaced;
                placementController.OnPlacementStatusMessage -= EmitStatusNotification;
            }

            if (gazeScanner != null)
            {
                gazeScanner.OnNodeUnlockedByGaze -= HandleNodeUnlockedByGaze;
            }
        }

        private void Start()
        {
            if (arSession != null && !arSession.enabled)
            {
                arSession.enabled = true;
            }

            if (ARSession.state == ARSessionState.SessionTracking)
            {
                _hasObservedTracking = true;
            }

            if (availableMiniGames.Count > 0 && _selectedMiniGame == null)
            {
                _selectedMiniGame = availableMiniGames[0];
            }

            EnterSetupMode();
        }

        private void Update()
        {
            if (_isTrackingLost)
            {
                return;
            }

            if (_currentState == HuntState.SearchingNode || _currentState == HuntState.PlayingMiniGame)
            {
                _totalHuntElapsedSeconds += Time.deltaTime;
                _activeNodeElapsedSeconds += Time.deltaTime;
            }
        }

        private void OnDestroy()
        {
            CleanupAllHuntObjects();
        }

        public void SelectMiniGame(int index)
        {
            if (index < 0 || index >= availableMiniGames.Count)
            {
                return;
            }

            SelectMiniGame(availableMiniGames[index]);
        }

        public void SelectMiniGame(MiniGameData miniGame)
        {
            if (miniGame == null)
            {
                return;
            }

            _selectedMiniGame = miniGame;
            if (placementController != null && _currentState == HuntState.SetupMode)
            {
                placementController.SetSelectedMiniGame(_selectedMiniGame);
            }
        }

        public void SetPendingTextHint(string hintText)
        {
            _pendingTextHint = hintText ?? string.Empty;
        }

        public void CapturePendingCluePhoto(Action<Texture2D> onCaptured = null)
        {
            if (cluePhotoService == null)
            {
                EmitStatusNotification("CluePhotoCaptureService is not assigned.");
                onCaptured?.Invoke(null);
                return;
            }

            cluePhotoService.CaptureCluePhoto(captured =>
            {
                if (captured != null)
                {
                    if (_pendingCluePhoto != null)
                    {
                        Destroy(_pendingCluePhoto);
                    }

                    _pendingCluePhoto = captured;
                }

                onCaptured?.Invoke(captured);
            });
        }

        public void ClearPendingClue()
        {
            _pendingTextHint = string.Empty;
            if (_pendingCluePhoto != null)
            {
                Destroy(_pendingCluePhoto);
                _pendingCluePhoto = null;
            }
        }

        public void UndoLastNode()
        {
            if (_currentState != HuntState.SetupMode || _nodes.Count == 0)
            {
                return;
            }

            int lastIndex = _nodes.Count - 1;
            TreasureNode removed = _nodes[lastIndex];
            _nodes.RemoveAt(lastIndex);
            removed.Dispose();

            OnNodesUpdated?.Invoke(_nodes);
            EmitStatusNotification($"Removed node {lastIndex + 1}.");
        }

        public bool TryTransitionToHandoff()
        {
            if (_currentState != HuntState.SetupMode)
            {
                return false;
            }

            if (!CanStartHandoff)
            {
                EmitStatusNotification($"Place at least {minTreasureNodes} treasure nodes (max {maxTreasureNodes}) before starting.");
                return false;
            }

            if (placementController != null)
            {
                placementController.SetPlacementEnabled(false);
            }

            SetSetupBeaconsVisible(false);
            ClearPendingClue();

            TransitionToState(HuntState.Handoff);
            return true;
        }

        public void ConfirmHandoffStartSeeker()
        {
            if (_currentState != HuntState.Handoff || _nodes.Count == 0)
            {
                return;
            }

            _totalHuntElapsedSeconds = 0f;
            _totalScore = 0;
            _activeNodeIndex = 0;

            BeginSearchingCurrentNode();
        }

        public void RestartHunt()
        {
            if (_victoryTransitionCoroutine != null)
            {
                StopCoroutine(_victoryTransitionCoroutine);
                _victoryTransitionCoroutine = null;
            }

            CleanupAllHuntObjects();
            _totalHuntElapsedSeconds = 0f;
            _activeNodeElapsedSeconds = 0f;
            _totalScore = 0;
            _activeNodeIndex = -1;

            EnterSetupMode();
        }

        public void EnterSetupMode()
        {
            if (gazeScanner != null)
            {
                gazeScanner.StopScan();
            }

            TransitionToState(HuntState.SetupMode);
            SetSetupBeaconsVisible(true);

            if (placementController != null)
            {
                if (_selectedMiniGame == null && availableMiniGames.Count > 0)
                {
                    _selectedMiniGame = availableMiniGames[0];
                }

                placementController.SetSelectedMiniGame(_selectedMiniGame);
                placementController.SetPlacementEnabled(true);
            }

            OnNodesUpdated?.Invoke(_nodes);
        }

#if UNITY_EDITOR
        public void SetSimulatedTrackingLoss(bool lost)
        {
            ApplyTrackingLossState(lost);
        }
#endif

        private void HandleAnchorPlaced(ARAnchor anchor, Transform anchorTransform, MiniGameData miniGame)
        {
            if (_currentState != HuntState.SetupMode)
            {
                return;
            }

            if (_nodes.Count >= maxTreasureNodes)
            {
                if (anchor != null)
                {
                    Destroy(anchor.gameObject);
                }
                else if (anchorTransform != null)
                {
                    Destroy(anchorTransform.gameObject);
                }

                EmitStatusNotification($"Maximum of {maxTreasureNodes} nodes reached.");
                return;
            }

            int index = _nodes.Count;
            GameObject beacon = placementController != null
                ? placementController.SpawnSetupBeacon(anchorTransform, index)
                : null;

            Texture2D nodeClue = _pendingCluePhoto;
            _pendingCluePhoto = null;
            string nodeHint = _pendingTextHint;
            _pendingTextHint = string.Empty;

            TreasureNode node = new TreasureNode(index, anchor, anchorTransform, miniGame, nodeHint, nodeClue, beacon);
            _nodes.Add(node);

            OnNodesUpdated?.Invoke(_nodes);
            EmitStatusNotification($"Node {index + 1}/{maxTreasureNodes} placed ({miniGame.GameName}).");
        }

        private void BeginSearchingCurrentNode()
        {
            TreasureNode node = ActiveNode;
            if (node == null)
            {
                EnterHuntComplete();
                return;
            }

            _activeNodeElapsedSeconds = 0f;
            TransitionToState(HuntState.SearchingNode);
            OnActiveNodeChanged?.Invoke(node, _activeNodeIndex, _nodes.Count);

            if (gazeScanner != null)
            {
                gazeScanner.SetPaused(_isTrackingLost);
                gazeScanner.BeginScan(node);
            }
        }

        private void HandleNodeUnlockedByGaze(TreasureNode node)
        {
            if (_currentState != HuntState.SearchingNode || node == null || node != ActiveNode)
            {
                return;
            }

            LaunchMiniGameForNode(node);
        }

        private void LaunchMiniGameForNode(TreasureNode node)
        {
            if (node.MiniGame == null || node.MiniGame.GamePrefab == null)
            {
                EmitStatusNotification($"Missing prefab on MiniGameData '{node.MiniGame?.GameName}'. Auto-completing node.");
                HandleMiniGameWin();
                return;
            }

            CleanupActiveMiniGame();

            TransitionToState(HuntState.PlayingMiniGame);

            _activeMiniGameObject = Instantiate(node.MiniGame.GamePrefab, node.AnchorTransform);
            _activeMiniGameObject.transform.localPosition = Vector3.zero;
            _activeMiniGameObject.transform.localRotation = Quaternion.identity;
            _activeMiniGameObject.transform.localScale = Vector3.one * node.MiniGame.SpawnScale;

            _activeMiniGame = _activeMiniGameObject.GetComponentInChildren<IMiniGame>(true);
            if (_activeMiniGame == null)
            {
                EmitStatusNotification($"Prefab '{node.MiniGame.GamePrefab.name}' does not implement IMiniGame.");
                CleanupActiveMiniGame();
                BeginSearchingCurrentNode();
                return;
            }

            _activeMiniGame.Initialize(node.AnchorTransform, HandleMiniGameWin, HandleMiniGameFail);
            _activeMiniGame.StartGame();

            if (_isTrackingLost && _activeMiniGame is IPausableMiniGame pausable)
            {
                pausable.SetPaused(true);
            }
        }

        private void HandleMiniGameWin()
        {
            if (_currentState != HuntState.PlayingMiniGame)
            {
                return;
            }

            TreasureNode node = ActiveNode;
            int bonus = _activeMiniGame is IScorableMiniGame scorable ? Mathf.Max(0, scorable.BonusScore) : 0;
            int awarded = (node != null && node.MiniGame != null ? node.MiniGame.BaseScoreReward : 100) + bonus;

            CleanupActiveMiniGame();

            if (node != null)
            {
                node.MarkCleared(_activeNodeElapsedSeconds, awarded);
                _totalScore += awarded;
                OnNodeCompleted?.Invoke(node, awarded);
            }

            TransitionToState(HuntState.NodeVictory);

            if (_victoryTransitionCoroutine != null)
            {
                StopCoroutine(_victoryTransitionCoroutine);
            }

            _victoryTransitionCoroutine = StartCoroutine(VictoryAdvanceRoutine());
        }

        private void HandleMiniGameFail()
        {
            if (_currentState != HuntState.PlayingMiniGame)
            {
                return;
            }

            CleanupActiveMiniGame();
            EmitStatusNotification("Mini-game failed! Scan the spot again to retry.");
            BeginSearchingCurrentNode();
        }

        private IEnumerator VictoryAdvanceRoutine()
        {
            float elapsed = 0f;
            while (elapsed < nodeVictoryDuration)
            {
                if (!_isTrackingLost)
                {
                    elapsed += Time.deltaTime;
                }

                yield return null;
            }

            _victoryTransitionCoroutine = null;
            _activeNodeIndex++;

            if (_activeNodeIndex < _nodes.Count)
            {
                BeginSearchingCurrentNode();
            }
            else
            {
                EnterHuntComplete();
            }
        }

        private void EnterHuntComplete()
        {
            if (gazeScanner != null)
            {
                gazeScanner.StopScan();
            }

            TransitionToState(HuntState.HuntComplete);
            SpawnFinalTreasureChest();
            OnHuntCompleted?.Invoke(_totalHuntElapsedSeconds, _totalScore, _nodes.Count);
        }

        private void SpawnFinalTreasureChest()
        {
            Transform spawnParent = _nodes.Count > 0 ? _nodes[_nodes.Count - 1].AnchorTransform : null;

            GameObject chestObj;
            if (treasureChestPrefab != null)
            {
                chestObj = spawnParent != null
                    ? Instantiate(treasureChestPrefab, spawnParent)
                    : Instantiate(treasureChestPrefab);
            }
            else
            {
                chestObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chestObj.name = "AR_TreasureChest_Fallback";
                if (spawnParent != null)
                {
                    chestObj.transform.SetParent(spawnParent, false);
                }

                chestObj.transform.localScale = new Vector3(0.45f, 0.32f, 0.32f);
            }

            if (spawnParent != null)
            {
                chestObj.transform.localPosition = Vector3.up * 0.16f;
                chestObj.transform.localRotation = Quaternion.identity;
            }
            else if (arCamera != null)
            {
                Vector3 forwardFlat = new Vector3(arCamera.transform.forward.x, 0f, arCamera.transform.forward.z).normalized;
                chestObj.transform.position = arCamera.transform.position + forwardFlat * 1.8f;
                chestObj.transform.rotation = Quaternion.LookRotation(-forwardFlat, Vector3.up);
            }

            _spawnedChest = chestObj.GetComponent<TreasureChestReward>();
            if (_spawnedChest == null)
            {
                _spawnedChest = chestObj.AddComponent<TreasureChestReward>();
            }

            _spawnedChest.Configure(_totalHuntElapsedSeconds, _totalScore, _nodes.Count);
        }

        private void HandleARSessionStateChanged(ARSessionStateChangedEventArgs args)
        {
            if (args.state == ARSessionState.SessionTracking)
            {
                _hasObservedTracking = true;
                ApplyTrackingLossState(false);
                return;
            }

            bool shouldMonitor = _hasObservedTracking;
#if !UNITY_EDITOR
            shouldMonitor = shouldMonitor || args.state == ARSessionState.SessionInitializing;
#endif
            if (shouldMonitor)
            {
                ApplyTrackingLossState(true);
            }
        }

        private void ApplyTrackingLossState(bool lost)
        {
            if (_isTrackingLost == lost)
            {
                return;
            }

            _isTrackingLost = lost;

            if (gazeScanner != null)
            {
                gazeScanner.SetPaused(lost);
            }

            if (_activeMiniGame is IPausableMiniGame pausable)
            {
                pausable.SetPaused(lost);
            }

            OnTrackingLossChanged?.Invoke(lost, lost ? trackingLostMessage : string.Empty);
        }

        private void CleanupActiveMiniGame()
        {
            if (_activeMiniGame != null)
            {
                _activeMiniGame.Cleanup();
                _activeMiniGame = null;
            }

            if (_activeMiniGameObject != null)
            {
                Destroy(_activeMiniGameObject);
                _activeMiniGameObject = null;
            }
        }

        private void CleanupAllHuntObjects()
        {
            CleanupActiveMiniGame();
            ClearPendingClue();

            if (_spawnedChest != null)
            {
                Destroy(_spawnedChest.gameObject);
                _spawnedChest = null;
            }

            for (int i = 0; i < _nodes.Count; i++)
            {
                _nodes[i]?.Dispose();
            }

            _nodes.Clear();
        }

        private void SetSetupBeaconsVisible(bool visible)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                _nodes[i]?.SetBeaconVisible(visible);
            }
        }

        private void TransitionToState(HuntState nextState)
        {
            _currentState = nextState;
            OnStateChanged?.Invoke(_currentState);
        }

        private void EmitStatusNotification(string message)
        {
            if (!string.IsNullOrEmpty(message))
            {
                OnStatusNotification?.Invoke(message);
            }
        }
    }
}
