using UnityEngine;

namespace ARTreasureHunt.MiniGames.Maze
{
    /// <summary>
    /// Legacy standalone level manager preserved for reference compatibility.
    /// AR Treasure Hunt uses MazeMiniGame (IMiniGame) directly without global Time.timeScale mutations.
    /// </summary>
    public class MazeGameManager : MonoBehaviour
    {
        public PlayerController pc;

        [Header("Level Prefabs")]
        public GameObject level1Prefab;
        public GameObject level2Prefab;

        [Header("UI & References")]
        public GameObject gameOverPanel;
        public GameObject bossPanel;
        public GameObject winPanel;
        public Transform mazeParent;
        public GameObject currentLevelInstance;

        private int currentLevel = 1;

        private void Start()
        {
            if (currentLevelInstance == null)
            {
                RestartCurrentLevel();
            }
        }

        public void RestartCurrentLevel()
        {
            if (currentLevelInstance != null)
            {
                Destroy(currentLevelInstance);
            }

            GameObject prefabToSpawn = (currentLevel == 1) ? level1Prefab : level2Prefab;
            if (prefabToSpawn == null || mazeParent == null)
            {
                return;
            }

            currentLevelInstance = Instantiate(prefabToSpawn, mazeParent.position, mazeParent.rotation, mazeParent);
            pc = currentLevelInstance.GetComponentInChildren<PlayerController>();

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(false);
            }
        }

        public void LoadLevel2()
        {
            if (bossPanel != null)
            {
                bossPanel.SetActive(false);
            }

            currentLevel = 2;
            RestartCurrentLevel();
        }

        private void Update()
        {
            if (pc != null && pc.ShowGameOver)
            {
                if (gameOverPanel != null)
                {
                    gameOverPanel.SetActive(true);
                }

                pc.SetPaused(true);
                pc.ShowGameOver = false;
            }
        }

        public void enterBoss()
        {
            if (bossPanel != null)
            {
                bossPanel.SetActive(true);
            }

            if (pc != null)
            {
                pc.SetPaused(true);
            }
        }

        public void finishGame()
        {
            if (winPanel != null)
            {
                winPanel.SetActive(true);
            }

            if (pc != null)
            {
                pc.SetPaused(true);
            }
        }
    }
}
