using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SSMP.Game.Client.Save.Complex;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Spot = SteelSoulQuestSpot.Spot;

namespace SSMP.Game.Client.Save;

internal static partial class SteelSpots {
    /// <summary>The switch (its twin skips it: each player keeps the three their own game drew). Not inlined.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>
    /// Take the arrival into this game's save and, where its room is loaded, onto the object there. A room both lists have
    /// keeps its Spot: the loaded object holds it and marks that one.
    /// </summary>
    public static void Take(bool snapshot, IReadOnlyList<EntryChange> changes) {
        if (!Shares()) return;

        var own = (PlayerData.instance.SteelQuestSpots ?? []).Where(s => s != null).ToList();
        var after = Arrive(own.Select(s => (s.SceneName, s.IsSeen)).ToList(), snapshot, changes);
        if (after.Count == 0) return;

        PlayerData.instance.SteelQuestSpots = after.Select(r => {
            var spot = own.Find(s => s.SceneName == r.Room) ?? new Spot { SceneName = r.Room };
            spot.IsSeen = r.Seen;
            return spot;
        }).ToArray();
        Logger.Info($"(coop) Steel Sentinel's rooms: {string.Join(", ", after.Select(r => $"{r.Room} {(r.Seen ? "found" : "not found")}"))}");

        // what the finder's own game does in MarkSeen; the message is shared apart (BossRule)
        foreach (var place in Object.FindObjectsByType<SteelSoulQuestSpot>(FindObjectsSortMode.None)) {
            if (ThisSpot(place) is not { IsSeen: true }) continue;
            Plink(place).SetActive(false);
            place.Deactivate(false);
        }
    }

    private static readonly AccessTools.FieldRef<SteelSoulQuestSpot, Spot?> ThisSpot =
        AccessTools.FieldRefAccess<SteelSoulQuestSpot, Spot?>("thisSpot");
    private static readonly AccessTools.FieldRef<SteelSoulQuestSpot, GameObject> Plink =
        AccessTools.FieldRefAccess<SteelSoulQuestSpot, GameObject>("inspectPlink");
}
