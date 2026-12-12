namespace ARTreasureHunt.Core
{
    /// <summary>
    /// High-level finite state machine phases for a Pass-and-Play AR Treasure Hunt session.
    /// </summary>
    public enum HuntState
    {
        SetupMode = 0,
        Handoff = 1,
        SearchingNode = 2,
        PlayingMiniGame = 3,
        NodeVictory = 4,
        HuntComplete = 5
    }
}
