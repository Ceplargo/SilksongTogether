using System.Runtime.CompilerServices;
using GlobalEnums;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3) <see cref="GalleonBenchRule"/> on this player's own respawn and on the bench room's door: each frame, and as
/// the game asks where to wake its hero (a save loads there before any frame of play). Out of a session too: a save left
/// in this state is shut in without a connection as well.
/// </summary>
internal static class GalleonBench {
    /// <summary>Whether the player is let out. Not inlined: galleon_bench's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Frees() => true;

    /// <summary>Before GameManager.GetRespawnInfo.</summary>
    public static void Respawn() {
        var pd = PlayerData.instance;
        if (pd == null || !GalleonBenchRule.ShutIn(pd.destroyedBayGalleonEngine, pd.respawnScene) || !Frees()) return;
        Debug.Log("[BossRule] The galleon's engine is broken and its bench walled up: this player's respawn goes to the engine's room");
        // all that the engine's script gives its breaker (SetDeathRespawnSimple in Bay_Ship_08)
        pd.respawnScene = GalleonBenchRule.EscapeRoom;
        pd.respawnMarkerName = GalleonBenchRule.EscapeMarker;
        pd.respawnType = 0;
        pd.mapZone = MapZone.PHARLOOM_BAY;
        pd.extraRestZone = ExtraRestZones.PirateFlagshipEscape;
    }

    public static void Tick() {
        Respawn();
        var pd = PlayerData.instance;
        if (pd == null || !GalleonBenchRule.ShutIn(pd.destroyedBayGalleonEngine, GameManager.SilentInstance?.sceneName)) return;
        foreach (var door in TransitionPoint.TransitionPoints) {
            if (door == null || door.gameObject.scene.name != GalleonBenchRule.Room || door.name != GalleonBenchRule.Door
                || door.targetScene == GalleonBenchRule.OutRoom || !Frees()) continue;
            Debug.Log("[BossRule] The galleon's bench room is walled up: its door leads out by the engine's side");
            door.SetTargetScene(GalleonBenchRule.OutRoom);
            door.SetTargetDoor(GalleonBenchRule.OutDoor);
        }
    }
}
