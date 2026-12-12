using TMPro;
using UnityEngine;

namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Final AR Treasure Chest reward spawned upon clearing all nodes in HuntComplete.
    /// Displays total elapsed hunt time and cumulative score.
    /// </summary>
    public sealed class TreasureChestReward : MonoBehaviour
    {
        [Header("Optional World-Space Summary UI")]
        [SerializeField] private TMP_Text summaryText;
        [SerializeField] private Transform lidPivot;
        [SerializeField] private float openAngle = -55f;
        [SerializeField] private float openSpeed = 2.5f;
        [SerializeField] private float bobAmplitude = 0.03f;
        [SerializeField] private float bobFrequency = 1.6f;

        private Vector3 _baseLocalPosition;
        private float _elapsed;
        private bool _initialized;

        private void Awake()
        {
            _baseLocalPosition = transform.localPosition;
        }

        public void Configure(float totalTimeSeconds, int totalScore, int clearedNodeCount)
        {
            _initialized = true;
            _elapsed = 0f;

            if (summaryText != null)
            {
                int minutes = Mathf.FloorToInt(totalTimeSeconds / 60f);
                float seconds = totalTimeSeconds % 60f;
                summaryText.text =
                    $"TREASURE UNLOCKED!\nNodes: {clearedNodeCount}\nTime: {minutes:00}:{seconds:00.0}\nScore: {totalScore}";
            }
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            float bobOffset = Mathf.Sin(_elapsed * bobFrequency) * bobAmplitude;
            transform.localPosition = _baseLocalPosition + Vector3.up * bobOffset;

            if (lidPivot != null)
            {
                Quaternion targetLid = Quaternion.Euler(openAngle, 0f, 0f);
                lidPivot.localRotation = Quaternion.Slerp(lidPivot.localRotation, targetLid, Time.deltaTime * openSpeed);
            }
        }
    }
}
