using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.2) A respawn in the room the hero died in loads that room again under its own name. The follows below tell a new
/// room by its name, so they kept the old room's objects, which were gone, and what the player did there after reached no
/// other game (bench bells and crumbling platforms, a test PC, 4 of 4 each). Each forgets its room here, and its own
/// next look takes the room as a new one. CutsceneFollower stops at every room change already; BrokenProps goes by the
/// scene's handle.
/// </summary>
internal static class RoomAgain {
    private static readonly RoomAgainRule Rule = new();

    /// <summary>The active scene changed (the client add-on), before any of the follows' own Ticks in it.</summary>
    public static void SceneChanged(string next, RoomEnd? end) {
        if (!Rule.Again(next) || !Forgets()) return;
        Debug.Log($"[BossRule] {next} loaded again: its follows start over");
        end?.LeftRoom();
        ArenaWaves.LeftRoom();
        ArenaWins.LeftRoom();
        BenchBells.LeftRoom();
        ClockFollow.LeftRoom();
        CopyTalk.LeftRoom();
        PinstressTalk.LeftRoom();
        PodFollow.LeftRoom();
        DirectorTakeover.LeftRoom();
        FightFollow.LeftRoom();
        FreeStarts.LeftRoom();
        GreetingFollow.LeftRoom();
        GroundBells.LeftRoom();
        GroundPins.LeftRoom();
        HeroHides.LeftRoom();
        JailerCatches.LeftRoom();
        FlyGrabs.LeftRoom();
        LampFollow.LeftRoom();
        LiftPictures.LeftRoom();
        LilyTrapFollow.LeftRoom();
        MazeFollow.LeftRoom();
        NeedolinHeard.LeftRoom();
        NpcPlaces.LeftRoom();
        SeaFollow.LeftRoom();
        SkyFollow.LeftRoom();
        StateEcho.LeftRoom();
        StepFollow.LeftRoom();
        TollFollow.LeftRoom();
        TrapFollow.LeftRoom();
    }

    /// <summary>Whether the follows forget a room loaded again. Not inlined: respawn_shares' twin switches it off.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Forgets() => true;
}
