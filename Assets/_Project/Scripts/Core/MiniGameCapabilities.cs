namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Optional contract for mini-games that support pausing gameplay and timers during AR tracking loss.
    /// </summary>
    public interface IPausableMiniGame
    {
        void SetPaused(bool paused);
    }

    /// <summary>
    /// Optional contract for mini-games that report a custom performance bonus score upon completion.
    /// </summary>
    public interface IScorableMiniGame
    {
        int BonusScore { get; }
    }
}
