using UnityEngine;

namespace ARTreasureHunt.MiniGames.Maze
{
    public class GhostSliding : MonoBehaviour
    {
        public Transform player;
        public float speed = 2.0f;
        private Rigidbody rb;
        public bool caught = false;
        private bool _isPaused;

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
        }

        private void Start()
        {
            rb = GetComponent<Rigidbody>();
        }

        private void FixedUpdate()
        {
            if (_isPaused || rb == null)
            {
                return;
            }

            if (player != null && caught && player != transform)
            {
                Vector3 targetPosition = Vector3.MoveTowards(transform.position, player.position, speed * Time.fixedDeltaTime);
                rb.MovePosition(targetPosition);
            }
        }

        public void caughtfunc()
        {
            caught = true;
        }
    }
}
