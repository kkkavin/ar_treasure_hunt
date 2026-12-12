using UnityEngine;

namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Data-driven registry entry describing a playable AR mini-game, its required plane alignment, and prefab.
    /// </summary>
    [CreateAssetMenu(menuName = "AR Treasure Hunt/Mini-Game Data", fileName = "MiniGameData")]
    public sealed class MiniGameData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string gameName = "New Mini-Game";
        [SerializeField] [TextArea(2, 4)] private string description = string.Empty;
        [SerializeField] private Sprite icon;

        [Header("AR Placement & Spawning")]
        [SerializeField] private PlaneAlignmentRequirement requiredPlaneAlignment = PlaneAlignmentRequirement.Horizontal;
        [SerializeField] private GameObject gamePrefab;
        [SerializeField] [Min(0.05f)] private float spawnScale = 1f;

        [Header("Rewards")]
        [SerializeField] [Min(0)] private int baseScoreReward = 250;

        public string GameName => gameName;
        public string Description => description;
        public Sprite Icon => icon;
        public PlaneAlignmentRequirement RequiredPlaneAlignment => requiredPlaneAlignment;
        public GameObject GamePrefab => gamePrefab;
        public float SpawnScale => spawnScale;
        public int BaseScoreReward => baseScoreReward;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (gamePrefab != null && gamePrefab.GetComponentInChildren<IMiniGame>(true) == null)
            {
                Debug.LogWarning(
                    $"[MiniGameData] Prefab '{gamePrefab.name}' on '{name}' does not contain a component implementing {nameof(IMiniGame)}.",
                    this);
            }
        }
#endif
    }
}
