using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARTreasureHunt.MiniGames.Basketball
{
    public class HoopScore : MonoBehaviour
    {
        public int score = 0;
        public int winCondition = 3;
        public Text scoreText;
        public TMP_Text tmpScoreText;
        public GameObject victoryUI;

        [SerializeField] private float scoreCooldownSeconds = 0.65f;

        private bool isGameOver = false;
        private float _lastScoreTime = -10f;
        private BasketballMiniGame _miniGame;

        public void Configure(BasketballMiniGame miniGame)
        {
            _miniGame = miniGame;
            score = 0;
            isGameOver = false;
            _lastScoreTime = -10f;
            UpdateScoreUI();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isGameOver || Time.time < _lastScoreTime + scoreCooldownSeconds)
            {
                return;
            }

            bool isBall = other.GetComponentInParent<ball>() != null || other.CompareTag("ball");
            if (!isBall)
            {
                return;
            }

            Rigidbody ballRb = other.attachedRigidbody;
            if (ballRb != null && ballRb.velocity.y > 0.35f)
            {
                // Ignore balls popping upward through the bottom of the net.
                return;
            }

            _lastScoreTime = Time.time;
            score++;
            UpdateScoreUI();
            _miniGame?.NotifyScoreUpdated(score, winCondition);

            if (score >= winCondition)
            {
                WinGame();
            }
        }

        private void UpdateScoreUI()
        {
            if (scoreText != null)
            {
                scoreText.text = $"Score: {score}/{winCondition}";
            }

            if (tmpScoreText != null)
            {
                tmpScoreText.text = $"Baskets: {score}/{winCondition}";
            }
        }

        private void WinGame()
        {
            isGameOver = true;

            if (victoryUI != null)
            {
                victoryUI.SetActive(true);
            }

            _miniGame?.NotifyWin();
        }
    }
}
