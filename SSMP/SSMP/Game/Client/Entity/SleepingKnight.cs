using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (0.7.4) The broken Second Sentinel in her glass (Cog_10, Song Knight Sleeping), whom a player gives the heart. Her name
/// and her "Control" FSM match the Second Sentinel's entry, so the registry took her for an enemy: a later visit's TUBE
/// BROKEN, which the glass sends as the room loads, never reached her, and no player could talk to her again. Each game
/// keeps its own instead, as with the scent piles (ScentPiles); the glass is in the shared save.
/// </summary>
internal static class SleepingKnight {
    /// <summary>Whether an object of this name is her (not the knight who fights or rests elsewhere).</summary>
    public static bool IsHer(string name) => name == "Song Knight Sleeping";

    /// <summary>The fix's switch (her check's twin skips it: registered again, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Excludes() => true;
}
