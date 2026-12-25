namespace BossRule;

/// <summary>
/// (0.7.2) A player another player's scene took along stays held while its film plays. What the scene cut off can give
/// them back in the middle of it (the caravan's leader's Spool Fragment, whose message ends behind the Citadel gate's
/// film), and they then dashed and jumped about the room behind it. Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal sealed class FilmHold {
    /// <summary>What to do with this game's hero.</summary>
    public enum Act { Nothing, Take, GiveBack }

    private bool _took;

    /// <summary>Once per frame. A hero taken here is given back only when the film ends into play in the same room, with
    /// the hero still held: a room change gives its hero back itself.</summary>
    /// <param name="film">A film plays (GameState.CUTSCENE) in a scene this game follows.</param>
    /// <param name="playing">The game is in play (GameState.PLAYING).</param>
    /// <param name="control">The hero takes input.</param>
    public Act Frame(bool film, bool playing, bool control) {
        if (film) {
            if (!control) return Act.Nothing;
            _took = true;
            return Act.Take;
        }

        var gives = _took && playing && !control;
        _took = false;
        return gives ? Act.GiveBack : Act.Nothing;
    }
}
