using UnityEngine;
using UnityEngine.Events;

namespace ARTreasureHunt.MiniGames.Maze
{
    public class DualTrigger : MonoBehaviour
    {
        private bool isPlayerInside = false;
        private bool isGhostInside = false;
        private bool _hasTriggered = false;
        public Animator ghostAnim;
        public UnityEvent Triggered;

        public void StopGhostAnimation()
        {
            if (ghostAnim != null)
            {
                ghostAnim.enabled = false;
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (_hasTriggered)
            {
                return;
            }

            if (other.CompareTag("Player"))
            {
                isPlayerInside = true;
            }

            if (other.CompareTag("Ghost"))
            {
                isGhostInside = true;
            }

            CheckConditions();
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                isPlayerInside = false;
            }

            if (other.CompareTag("Ghost"))
            {
                isGhostInside = false;
            }
        }

        private void CheckConditions()
        {
            if (!_hasTriggered && isPlayerInside && isGhostInside)
            {
                _hasTriggered = true;
                StopGhostAnimation();
                Triggered.Invoke();
            }
        }
    }
}
