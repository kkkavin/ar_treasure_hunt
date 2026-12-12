using UnityEngine;

namespace ARTreasureHunt.MiniGames.Maze
{
    public class PowerPellet : MonoBehaviour
    {
        public float rotSpeed = 10f;
        private bool _isPaused;

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
        }

        private void FixedUpdate()
        {
            if (_isPaused)
            {
                return;
            }

            transform.Rotate(0f, 0f, rotSpeed * Time.fixedDeltaTime);
        }
    }
}
