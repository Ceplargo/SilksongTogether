namespace BossRule;

/// <summary>
/// (0.7.2) Whether a room that loads is the one before it loaded again, as a respawn in the room the hero died in does.
/// Unity-free, so it is tested without the game.
/// </summary>
internal sealed class RoomAgainRule {
    private string? _last;

    public bool Again(string next) {
        var again = next == _last;
        _last = next;
        return again;
    }
}
