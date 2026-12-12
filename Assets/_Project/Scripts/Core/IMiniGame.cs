using System;
using UnityEngine;

namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Modular plugin contract implemented by every AR mini-game root controller.
    /// </summary>
    public interface IMiniGame
    {
        void Initialize(Transform anchorTransform, Action onWin, Action onFail);
        void StartGame();
        void Cleanup();
    }
}
