using System.Collections.Generic;
using ARTreasureHunt.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARTreasureHunt.UI
{
    /// <summary>
    /// Decoupled UI presenter subscribing to HuntManager and ProximityGazeScanner events.
    /// Drives SetupMode, Handoff, SearchingNode radar, PlayingMiniGame header, NodeVictory,
    /// HuntComplete, and the non-destructive TrackingLost overlay.
    /// </summary>
    public sealed class HuntHUDController : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private HuntManager huntManager;
        [SerializeField] private ProximityGazeScanner gazeScanner;

        [Header("FSM State Panels")]
        [SerializeField] private GameObject setupPanel;
        [SerializeField] private GameObject handoffPanel;
        [SerializeField] private GameObject searchingPanel;
        [SerializeField] private GameObject miniGameHudPanel;
        [SerializeField] private GameObject nodeVictoryPanel;
        [SerializeField] private GameObject huntCompletePanel;
        [SerializeField] private GameObject trackingLostOverlay;

        [Header("Architect (SetupMode) Widgets")]
        [SerializeField] private TMP_Text nodeCounterText;
        [SerializeField] private TMP_Text selectedGameText;
        [SerializeField] private TMP_InputField hintInputField;
        [SerializeField] private RawImage cluePhotoPreview;
        [SerializeField] private Button startHandoffButton;

        [Header("Seeker (SearchingNode) Widgets")]
        [SerializeField] private TMP_Text activeHintText;
        [SerializeField] private RawImage seekerCluePhotoImage;
        [SerializeField] private TMP_Text radarZoneText;
        [SerializeField] private TMP_Text distanceText;
        [SerializeField] private Image radarHeatBar;
        [SerializeField] private Image gazeProgressRing;
        [SerializeField] private Color coldColor = new Color(0.24f, 0.56f, 0.96f, 1f);
        [SerializeField] private Color warmColor = new Color(0.98f, 0.72f, 0.18f, 1f);
        [SerializeField] private Color hotColor = new Color(0.95f, 0.25f, 0.22f, 1f);

        [Header("Progression & Status")]
        [SerializeField] private TMP_Text miniGameTitleText;
        [SerializeField] private TMP_Text victorySummaryText;
        [SerializeField] private TMP_Text finalResultsText;
        [SerializeField] private TMP_Text trackingLostText;
        [SerializeField] private TMP_Text toastStatusText;

        private void OnEnable()
        {
            if (huntManager != null)
            {
                huntManager.OnStateChanged += HandleStateChanged;
                huntManager.OnNodesUpdated += HandleNodesUpdated;
                huntManager.OnActiveNodeChanged += HandleActiveNodeChanged;
                huntManager.OnNodeCompleted += HandleNodeCompleted;
                huntManager.OnHuntCompleted += HandleHuntCompleted;
                huntManager.OnTrackingLossChanged += HandleTrackingLossChanged;
                huntManager.OnStatusNotification += HandleStatusNotification;
            }

            if (gazeScanner != null)
            {
                gazeScanner.OnTelemetryUpdated += HandleTelemetryUpdated;
            }
        }

        private void OnDisable()
        {
            if (huntManager != null)
            {
                huntManager.OnStateChanged -= HandleStateChanged;
                huntManager.OnNodesUpdated -= HandleNodesUpdated;
                huntManager.OnActiveNodeChanged -= HandleActiveNodeChanged;
                huntManager.OnNodeCompleted -= HandleNodeCompleted;
                huntManager.OnHuntCompleted -= HandleHuntCompleted;
                huntManager.OnTrackingLossChanged -= HandleTrackingLossChanged;
                huntManager.OnStatusNotification -= HandleStatusNotification;
            }

            if (gazeScanner != null)
            {
                gazeScanner.OnTelemetryUpdated -= HandleTelemetryUpdated;
            }
        }

        private void Start()
        {
            if (huntManager != null)
            {
                HandleStateChanged(huntManager.CurrentState);
                HandleNodesUpdated(huntManager.Nodes);
                RefreshSelectedGameLabel();
            }

            if (trackingLostOverlay != null)
            {
                trackingLostOverlay.SetActive(false);
            }
        }

        public void OnSelectGameButton(int index)
        {
            if (huntManager == null)
            {
                return;
            }

            huntManager.SelectMiniGame(index);
            RefreshSelectedGameLabel();
        }

        public void OnHintTextChanged(string text)
        {
            huntManager?.SetPendingTextHint(text);
        }

        public void OnCaptureCluePhotoClicked()
        {
            if (huntManager == null)
            {
                return;
            }

            huntManager.CapturePendingCluePhoto(photo =>
            {
                if (cluePhotoPreview != null)
                {
                    cluePhotoPreview.texture = photo;
                    cluePhotoPreview.enabled = photo != null;
                }
            });
        }

        public void OnUndoLastNodeClicked()
        {
            huntManager?.UndoLastNode();
        }

        public void OnStartHandoffClicked()
        {
            if (huntManager == null)
            {
                return;
            }

            if (hintInputField != null)
            {
                huntManager.SetPendingTextHint(hintInputField.text);
            }

            huntManager.TryTransitionToHandoff();
        }

        public void OnConfirmHandoffClicked()
        {
            huntManager?.ConfirmHandoffStartSeeker();
        }

        public void OnRestartHuntClicked()
        {
            huntManager?.RestartHunt();
            if (hintInputField != null)
            {
                hintInputField.text = string.Empty;
            }

            if (cluePhotoPreview != null)
            {
                cluePhotoPreview.texture = null;
                cluePhotoPreview.enabled = false;
            }
        }

        private void HandleStateChanged(HuntState state)
        {
            SetActiveSafe(setupPanel, state == HuntState.SetupMode);
            SetActiveSafe(handoffPanel, state == HuntState.Handoff);
            SetActiveSafe(searchingPanel, state == HuntState.SearchingNode);
            SetActiveSafe(miniGameHudPanel, state == HuntState.PlayingMiniGame);
            SetActiveSafe(nodeVictoryPanel, state == HuntState.NodeVictory);
            SetActiveSafe(huntCompletePanel, state == HuntState.HuntComplete);

            if (state == HuntState.PlayingMiniGame && huntManager?.ActiveNode != null && miniGameTitleText != null)
            {
                miniGameTitleText.text = huntManager.ActiveNode.MiniGame.GameName;
            }
        }

        private void HandleNodesUpdated(IReadOnlyList<TreasureNode> nodes)
        {
            if (huntManager == null)
            {
                return;
            }

            int count = nodes?.Count ?? 0;
            if (nodeCounterText != null)
            {
                nodeCounterText.text = $"Nodes: {count}/{huntManager.MaxTreasureNodes} (Min {huntManager.MinTreasureNodes})";
            }

            if (startHandoffButton != null)
            {
                startHandoffButton.interactable = huntManager.CanStartHandoff;
            }

            if (hintInputField != null && count > 0)
            {
                hintInputField.text = string.Empty;
            }

            if (cluePhotoPreview != null)
            {
                cluePhotoPreview.texture = huntManager.PendingCluePhoto;
                cluePhotoPreview.enabled = huntManager.PendingCluePhoto != null;
            }

            RefreshSelectedGameLabel();
        }

        private void HandleActiveNodeChanged(TreasureNode node, int index, int totalCount)
        {
            if (node == null)
            {
                return;
            }

            if (activeHintText != null)
            {
                activeHintText.text = $"Clue {index + 1}/{totalCount}: {node.TextHint}";
            }

            if (seekerCluePhotoImage != null)
            {
                seekerCluePhotoImage.texture = node.CluePhoto;
                seekerCluePhotoImage.gameObject.SetActive(node.CluePhoto != null);
            }

            if (gazeProgressRing != null)
            {
                gazeProgressRing.fillAmount = 0f;
            }
        }

        private void HandleTelemetryUpdated(ProximityScanTelemetry telemetry)
        {
            if (distanceText != null)
            {
                distanceText.text = $"{telemetry.DistanceMeters:0.0}m";
            }

            if (radarZoneText != null)
            {
                radarZoneText.text = telemetry.HeatTier switch
                {
                    RadarHeatTier.GazeLocking => "HOLD GAZE...",
                    RadarHeatTier.Hot => "HOT!",
                    RadarHeatTier.Warm => "WARM",
                    _ => "COLD"
                };
            }

            if (radarHeatBar != null)
            {
                radarHeatBar.fillAmount = telemetry.NormalizedHeat;
                radarHeatBar.color = telemetry.NormalizedHeat < 0.5f
                    ? Color.Lerp(coldColor, warmColor, telemetry.NormalizedHeat * 2f)
                    : Color.Lerp(warmColor, hotColor, (telemetry.NormalizedHeat - 0.5f) * 2f);
            }

            if (gazeProgressRing != null)
            {
                gazeProgressRing.fillAmount = telemetry.GazeLockProgress;
            }
        }

        private void HandleNodeCompleted(TreasureNode node, int awardedScore)
        {
            if (victorySummaryText != null && node != null)
            {
                victorySummaryText.text = $"{node.MiniGame.GameName} Cleared!\n+{awardedScore} pts";
            }
        }

        private void HandleHuntCompleted(float totalSeconds, int totalScore, int nodeCount)
        {
            if (finalResultsText != null)
            {
                int minutes = Mathf.FloorToInt(totalSeconds / 60f);
                float seconds = totalSeconds % 60f;
                finalResultsText.text = $"All {nodeCount} Treasures Found!\nTime: {minutes:00}:{seconds:00.0}\nTotal Score: {totalScore}";
            }
        }

        private void HandleTrackingLossChanged(bool isLost, string message)
        {
            SetActiveSafe(trackingLostOverlay, isLost);
            if (trackingLostText != null && isLost)
            {
                trackingLostText.text = message;
            }
        }

        private void HandleStatusNotification(string message)
        {
            if (toastStatusText != null)
            {
                toastStatusText.text = message;
            }
        }

        private void RefreshSelectedGameLabel()
        {
            if (selectedGameText == null || huntManager == null || huntManager.SelectedMiniGame == null)
            {
                return;
            }

            MiniGameData selected = huntManager.SelectedMiniGame;
            selectedGameText.text = $"{selected.GameName} ({selected.RequiredPlaneAlignment})";
        }

        private static void SetActiveSafe(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}
