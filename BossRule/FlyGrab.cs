using System;
using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 3793, 4241) A Gloomfly (The Abyss: Abyss_02, 02b, 05, 13) holds any player its dash meets. Its Control
/// holds "Hero", in each game that game's own hero, and only the game running the room runs it: another player was never
/// held. The rules of FlyGrabs. Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class FlyGrab {
    public const string Prefix = "FlyGrab:";

    /// <summary>The hold's first state, the one it waits in between presses and bites, and the one a fly that lets a player
    /// go without dying goes to.</summary>
    public const string First = "Grab Start", Rest = "Capture Rise", Away = "Follow";

    /// <summary>The words that are no state: the hold is over, and the room's game has no such fly to hold with.</summary>
    public const string Free = "Free", No = "No";

    /// <summary>The rooms with Gloomflies (every room dump with a Capture Rise state).</summary>
    public static bool HasFlies(string? scene) => scene is "Abyss_02" or "Abyss_02b" or "Abyss_05" or "Abyss_13";

    public static bool Holds(string? state) => state is First or "Set Facing" or "Capture" or "Check Weight" or Rest or
        "Capture Float" or "Struggle F" or "Struggle D" or "Struggle U" or "Struggle L" or "Struggle R" or "Do Struggle" or
        "Chomp" or "Deal Damage To Hero" or "Chomp End";

    /// <summary>The states the held player's game tells the room of: what of a hold is seen and heard.</summary>
    public static readonly string[] Told = ["Capture", "Do Struggle", "Chomp"];

    /// <summary>The states past a hold, which only the room's own fly runs through: in the held player's game the copy waits
    /// for the room's.</summary>
    public static bool Ends(string state) => state is "Die" or "End";

    /// <summary>Whether the room's fly can show another player's hold: out and flying, wherever it has got to since (the word
    /// comes a delay late), and holding nobody itself.</summary>
    public static bool CanShow(bool alive, string? state) => alive && state != null && !Holds(state) &&
        state is not ("Init" or "Respawner?" or "Respawn Ready" or "Die" or "Ungrab Hero?" or "Ungrab" or "End" or "Leave");

    /// <summary>Whether a step of a hold that is another player's runs in the room's game: the fly's own clips, sounds, place
    /// and hit effects. Not one on that game's hero, its presses, its camera or its music.</summary>
    public static bool Shows(string step, bool onHero) => !onHero && step is "SetAudioClip" or "SetAudioPitch" or
        "SetAudioVolume" or "PlayAudioEvent" or "PlayAudioEventRandom" or "PlayRandomAudioClipTable" or "SetRotation" or
        "Tk2dPlayAnimation" or "Tk2dPlayFrame" or "SetPositionToObject2D" or "SetVelocity2d" or "SpawnObjectFromGlobalPool" or
        "Wait";

    public enum Next { Goes, Ended, TakesOriginal, Waits, Frees }

    /// <summary>How long a hold whose copy went waits for this game's own fly to run.</summary>
    private const float WaitS = 1f;

    /// <summary>
    /// The held player's own hold, each frame. runs: the copy is there and its Control on; state: where that is. Past the
    /// hold's states the hero is free already. A copy that went is a fly killed meanwhile, or the room's game leaving: this
    /// game's own fly then goes on with the hold.
    /// </summary>
    public static Next Step(bool runs, string? state, bool refused, bool leaving, bool originalRuns, float goneFor) => 
        runs && !Holds(state) ? Next.Ended
        : refused || leaving ? Next.Frees
        : runs ? Next.Goes
        : originalRuns ? Next.TakesOriginal
        : goneFor < WaitS ? Next.Waits
        : Next.Frees;

    /// <summary>A word: which fly (SSMP's id, the same in every game), what of it, which way it faces, and who is held.</summary>
    public static string Text(int id, string word, bool right, string player) =>
        id.ToString(CultureInfo.InvariantCulture) + "|" + word + "|" + (right ? "1" : "0") + "|" + player;

    public static (int Id, string Word, bool Right, string Player)? Parse(string text) => 
        text.Split(['|'], 4) is [var id, var word, var right, { Length: > 0 } player] &&
        int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var fly) &&
        (word is Free or No || Array.IndexOf(Told, word) >= 0)
            ? (fly, word, right == "1", player)
            : null;
}
