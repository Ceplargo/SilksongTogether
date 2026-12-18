namespace BossRule;

/// <summary>What a weaver heat lamp does in this game for its heroes (LampFollow).</summary>
internal enum LampStep { None, Light, Dim }

/// <summary>
/// (0.7 looks, an easy small difference of 0.6.0's notes) The room word for a weaver heat lamp (the game's
/// WeaverHeatLamp: Mount Fay's and the Weavers' shrines' lamps) that a hero came into or left in one game ("path|1" or
/// "path|0"), and the step a game's lamp takes. Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class LampWords {
    public static string Word(string path, bool inside) => path + "|" + (inside ? "1" : "0");

    /// <summary>A word's parts, or null for one that is not a lamp word (the path may hold "|").</summary>
    public static (string Path, bool Inside)? Parse(string word) {
        var last = word.LastIndexOf('|');
        if (last <= 0) return null;
        var flag = word.Substring(last + 1);
        if (flag != "0" && flag != "1") return null;
        return (word.Substring(0, last), flag == "1");
    }

    /// <summary>
    /// A lamp is lit while any hero is in it, as the game alone lights it for its one hero: Light when one came in and it
    /// is dark, Dim when the last one left, else None (a second hero in, or one out while another stays, changes nothing:
    /// no second enter or exit sound).
    /// </summary>
    public static LampStep Step(bool lit, bool ownInside, bool otherInside) =>
        (ownInside || otherInside) == lit ? LampStep.None : lit ? LampStep.Dim : LampStep.Light;
}
