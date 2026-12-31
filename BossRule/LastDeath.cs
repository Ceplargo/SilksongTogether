namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends) When the game's own death, which ends a Steel Soul run, may run in this game before
/// everyone is dead. Unity-free.
/// </summary>
internal static class LastDeath {
    /// <summary>At once: nobody else has ever played in the save, so its Steel Soul is the game's own.</summary>
    /// <param name="playedAlone">The server's last word of it; false before its first.</param>
    /// <param name="others">The other players in the game now.</param>
    /// <param name="onRecord">With no server: whether the save's list has others.</param>
    public static bool GamesOwn(bool online, bool playedAlone, int others, bool onRecord) =>
        online ? playedAlone && others == 0 : !onRecord;

    /// <summary>The server was told of the death and answered that the save is no Steel Soul one.</summary>
    /// <param name="then">How many of its words had come when it was told.</param>
    public static bool Refused(bool told, int then, int now, bool? steel) => told && now > then && steel == false;
}
