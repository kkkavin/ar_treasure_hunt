using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Runtime record for a spatial treasure node authored by Player 1 and hunted by Player 2.
    /// Clue photos are stored solely in memory as visual hints and are never used for image tracking.
    /// </summary>
    public sealed class TreasureNode : IDisposable
    {
        public int NodeIndex { get; }
        public ARAnchor Anchor { get; }
        public Transform AnchorTransform { get; }
        public MiniGameData MiniGame { get; }
        public string TextHint { get; private set; }
        public Texture2D CluePhoto { get; private set; }
        public GameObject SetupBeacon { get; private set; }

        public bool IsCleared { get; private set; }
        public float ClearDurationSeconds { get; private set; }
        public int AwardedScore { get; private set; }

        private bool _disposed;

        public TreasureNode(
            int nodeIndex,
            ARAnchor anchor,
            Transform anchorTransform,
            MiniGameData miniGame,
            string textHint,
            Texture2D cluePhoto,
            GameObject setupBeacon)
        {
            NodeIndex = nodeIndex;
            Anchor = anchor;
            AnchorTransform = anchorTransform != null
                ? anchorTransform
                : (anchor != null ? anchor.transform : throw new ArgumentNullException(nameof(anchorTransform)));
            MiniGame = miniGame != null ? miniGame : throw new ArgumentNullException(nameof(miniGame));
            TextHint = string.IsNullOrWhiteSpace(textHint) ? $"Locate the {miniGame.GameName} clue!" : textHint.Trim();
            CluePhoto = cluePhoto;
            SetupBeacon = setupBeacon;
        }

        public void SetBeaconVisible(bool visible)
        {
            if (SetupBeacon != null)
            {
                SetupBeacon.SetActive(visible);
            }
        }

        public void UpdateHint(string textHint, Texture2D newCluePhoto)
        {
            if (!string.IsNullOrWhiteSpace(textHint))
            {
                TextHint = textHint.Trim();
            }

            if (newCluePhoto != null && newCluePhoto != CluePhoto)
            {
                if (CluePhoto != null)
                {
                    UnityEngine.Object.Destroy(CluePhoto);
                }

                CluePhoto = newCluePhoto;
            }
        }

        public void MarkCleared(float durationSeconds, int awardedScore)
        {
            IsCleared = true;
            ClearDurationSeconds = Mathf.Max(0f, durationSeconds);
            AwardedScore = Mathf.Max(0, awardedScore);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (CluePhoto != null)
            {
                UnityEngine.Object.Destroy(CluePhoto);
                CluePhoto = null;
            }

            if (SetupBeacon != null)
            {
                UnityEngine.Object.Destroy(SetupBeacon);
                SetupBeacon = null;
            }

            if (Anchor != null)
            {
                UnityEngine.Object.Destroy(Anchor.gameObject);
            }
            else if (AnchorTransform != null)
            {
                UnityEngine.Object.Destroy(AnchorTransform.gameObject);
            }
        }
    }
}
