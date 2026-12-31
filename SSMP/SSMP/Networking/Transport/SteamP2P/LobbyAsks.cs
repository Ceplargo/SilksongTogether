namespace SSMP.Networking.Transport.SteamP2P;

/// <summary>
/// (coop, 0.7.4) What was asked of Steam's lobbies, and which answers still count. A lobby is made or entered some
/// seconds after it was asked for, and the player may have gone back since (Back or Escape in the Multiplayer menu), or
/// asked for another: only the last one asked for and not given up counts. The lobby of another answer is left, but never
/// one the player is in, or is about to enter, by a later ask. Used on the main thread only. Unity-free.
/// </summary>
internal sealed class LobbyAsks {
    private int _last;
    private bool _givenUp;
    private ulong _lobby;

    /// <summary>A lobby is asked for: to enter that one, or (0) to make one. Returns the ask's number.</summary>
    public int Ask(ulong lobby = 0) {
        _lobby = lobby;
        _givenUp = false;
        return ++_last;
    }

    /// <summary>The player went back: no answer still to come counts.</summary>
    public void GiveUp() => _givenUp = true;

    /// <summary>Whether that ask's answer still counts.</summary>
    public bool Wanted(int ask) => ask == _last && !_givenUp;

    /// <summary>Whether the lobby an ask made or entered is to be left. current: the lobby the player is in, 0 for none.</summary>
    public bool Leaves(int ask, ulong lobby, ulong current) =>
        !Wanted(ask) && lobby != current && (_givenUp || lobby != _lobby);
}
