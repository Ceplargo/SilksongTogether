namespace SSMP.Game.Server;

/// <summary>
/// (coop, 0.7.4) The health the server keeps of an enemy, for a player who comes into the room later. Each game puts
/// another player's change (a hit, a heal) onto its own health; the server kept the last sender's number as it
/// was, so of two hits that crossed one was lost: Dust_04's Roachfeeder Tall, 45 to 5 by the host and 45 to 40 by the
/// friend, was dead in both games and at 40 for the friend who came back. Unity-free, so it is tested without the game.
/// </summary>
internal static class StoredHealth {
    /// <summary>What is kept after a change from previous to next.</summary>
    /// <param name="kept">The health kept so far.</param>
    /// <param name="keptEpoch">The scene host's epoch it was sent in.</param>
    /// <param name="previous">The sender's health before. From 0 or less it is an enemy brought back, whose health is
    /// the scene host's number.</param>
    /// <param name="next">The sender's health after.</param>
    /// <param name="epoch">The scene host's epoch the change was sent in. The games drop an older one; a newer one is
    /// the first word after a takeover and stands as it is.</param>
    public static int After(int kept, uint keptEpoch, int previous, int next, uint epoch) =>
        epoch < keptEpoch ? kept : epoch > keptEpoch || previous <= 0 ? next : kept + next - previous;
}
