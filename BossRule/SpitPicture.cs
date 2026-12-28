namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3764) A player stuck in the spit of the Slab's flies (the Slab Jailer's and the Broodmother's too) looks
/// stuck on the other screens: the rules of <see cref="SpitPictures"/>. Each step of a glob's hold has a look, and the
/// room is told of each change. Unity-free, so BossRule.Tests compiles it without the game.
/// </summary>
internal static class SpitPicture {
    public const string Prefix = "Spit Look: ", Hit = "Hit", Land = "Land", Shake = "Shake", Ready = "Ready", Free = "",
        GullHit = "Gull Hit", GullLand = "Gull Land", GullFly = "Gull Fly", GullShake = "Gull Shake";

    /// <summary>How far a gull's glob's sprite turns in a second.</summary>
    public const float SpinS = -120f;

    /// <summary>What a glob in that state shows of the player it holds (HeroHide.SpitHolds); Free when it holds none.</summary>
    public static string Look(string? state) =>
        !HeroHide.SpitHolds(state) ? Free
        : state switch { "Gooped Land" => Land, "Struggle" => Shake, "Struggle Ready" => Ready, _ => Hit };

    /// <summary>(0.7.3, NOTES 3796) What a gull's glob (the Huge Gull's, a large gull's) in that state shows of the player it has
    /// caught. It has no hero sprite: its own sprite plays Hornet Caught, tumbling, and Hornet Impact at each floor or wall.
    /// last: the look before, for the states of one frame between: Hero Caught's sprite still has its turn from before.</summary>
    public static string GullLook(string? state, bool caught, string last) =>
        !caught ? Free
        : state switch {
            "Ground Impact" or "Wall Impact" => GullLand,
            "Air Wobble" => GullShake,
            "Air" => last is Free or GullHit ? GullHit : GullFly,
            _ => last
        };

    /// <summary>The clip of a gull's glob for that look: by the look, as its sprite changes clip a step after the catch.</summary>
    public static string GullClip(string look) => look == GullLand ? "Hornet Impact" : "Hornet Caught";

    /// <summary>Whether that look tumbles (the glob's Air turns its sprite SpinS a second).</summary>
    public static bool Spins(string look) => look is GullHit or GullFly or GullShake;

    /// <summary>A gull's glob's sprite's own angle, and whether the glob is flipped against its hero (it flips at a wall).</summary>
    public static string Turn(float angle, bool flipped) =>
        (flipped ? "-" : "+") + ((int) System.Math.Round(angle)).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>That turn read back; null for a picture that has none (the flies' spit).</summary>
    public static (float Angle, bool Flipped)? Turned(string turn) =>
        turn is ['+' or '-', .. var angle] && int.TryParse(angle, System.Globalization.NumberStyles.AllowLeadingSign,
            System.Globalization.CultureInfo.InvariantCulture, out var degrees) ? (degrees, turn[0] == '-') : null;

    /// <summary>Whether the room is told: a new look, or a second glob in the first one's place. Ready keeps the picture.</summary>
    public static bool Tells(string look, string last, bool otherGlob) =>
        look != Ready && (look != last || otherGlob && look != Free);

    /// <summary>The room word: the look, the clip it plays, its turn (a gull's glob's, else empty), the sender's count and the
    /// player (last: a name may hold "|").</summary>
    public static string Word(string look, string clip, string turn, int seq, string player) => $"{look}|{clip}|{turn}|{seq}|{player}";

    public static (string Look, string Clip, string Turn, int Seq, string Player)? Parse(string word) =>
        word.Split(['|'], 5) is [var look, var clip, var turn, var count, { Length: > 0 } player] && int.TryParse(count, out var seq)
            ? (look, clip, turn, seq, player) : null;
}
