using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Save;
using SSMP.Game.Client.Save.Complex;

namespace SSMP.Game.Server.Save;

/// <summary>
/// (coop) Which player a one-of-a-kind action belongs to (a mask shard picked up, a wish handed in, a one-of-a-kind shop
/// item bought; named by its marker): the first player whose save update carries the marker. The server refuses
/// another player's updates with it, so two players doing it at the same moment count it once (decision "The lock").
/// Kept free of Unity types so it can be tested without the game.
/// </summary>
internal class ActionClaims {
    /// <summary>
    /// How long a marker stays with its player after their last update with it, in seconds: longer than any action's
    /// changes take to arrive, and short enough that a later repeat of a repeatable wish is the next player's. No const:
    /// a check shortens it.
    /// </summary>
    public static double KeepSeconds = 60;

    private readonly Dictionary<string, (string Player, double Time)> _claims = new();

    /// <summary>
    /// Whether a second player's update with a claimed marker is refused and put back to the server's value: a shared
    /// value (a count, an item, a world object's saved value), or the player's money (a price paid, a reward). Not
    /// another of the player's own values: the game works some out from shared ones (maxHealth from maxHealthBase), so
    /// putting the old one back would take what the first player's action gave everyone.
    /// </summary>
    /// <param name="shared">Whether the value is shared.</param>
    /// <param name="name">The PlayerData name, or null for a world object's saved value.</param>
    public static bool PutsBack(bool shared, string? name) => shared || name is "geo" or "ShellShards";

    /// <summary>
    /// Whether a quest's end opens its marker: only one that ends it (forced, or its targets met). An NPC's talk tries to
    /// end its quest to see whether it is ready, and a try that ends nothing must not make the talker its owner.
    /// </summary>
    public static bool EndOpens(bool forceEnd, bool canComplete) => forceEnd || canComplete;

    /// <summary>
    /// Whether a change made while an action is open is that action's own, and so carries its marker: what the action
    /// pays or gives (rosaries, shell shards, an item or upgrade) or the one value it sets (a quest's completion, a shop
    /// item's purchase flag, a picked-up object's saved value). Any other change the game makes meanwhile goes unmarked,
    /// so the server never refuses it for another player's action: in 0.3.14's gate the host's game ended a quest the
    /// friend's had ended first, and four unrelated changes it made while its marker was open were put back.
    /// </summary>
    /// <param name="own">The action's one value: a PlayerData name, or a world object as "scene:object".</param>
    /// <param name="name">The changed PlayerData name, or null for a world object's saved value.</param>
    /// <param name="item">Whether the changed value is an item or upgrade (save-data.json's Kind Item).</param>
    /// <param name="objectKey">The changed world object as "scene:object", or null for a PlayerData value.</param>
    public static bool Owns(string? own, string? name, bool item, string? objectKey) =>
        name is "geo" or "ShellShards" || item || own != null && (name ?? objectKey) == own;

    /// <summary>
    /// Whether an open action's marker closes now: its room left, its longest time over, or its shortest time over and
    /// the hero's hold with the moment after it.
    /// </summary>
    public static bool Closes(double now, double opened, double busyUntil, bool roomLeft, double min, double max) =>
        roomLeft || now > opened + max || now > System.Math.Max(opened + min, busyUntil);

    /// <summary>
    /// Whether the player may send updates with this marker: it is theirs, or nobody's in the last KeepSeconds (a crest
    /// slot's: nobody's at all, it never closes, and a held second payment can come with a much later rejoin). A
    /// marker this returns true for is kept for the player from now. (0.7.4) A done quest's stays too, until the quest is
    /// taken again: in a room where another player just ended it, its giver can still offer the end and what it gives.
    /// </summary>
    /// <param name="marker">The action's marker.</param>
    /// <param name="player">The player's auth key, which a rejoin keeps.</param>
    /// <param name="now">The time in seconds.</param>
    /// <param name="quests">The stored quests (QuestCompletionData's snapshot), or null when none are.</param>
    public bool Claim(string marker, string player, double now, byte[]? quests = null) {
        if (_claims.TryGetValue(marker, out var claim) && claim.Player != player &&
            (now - claim.Time < KeepSeconds || OpenSlots.IsSlot(marker) || IsDone(marker, quests))) {
            return false;
        }

        _claims[marker] = (player, now);
        return true;
    }

    /// <summary>
    /// (0.7.4) An enemy's death as a marker, by the number the game that runs it drew for that death: every game whose
    /// player hit the enemy counts the kill in its journal, and one of them counts.
    /// </summary>
    // shortcut: a death's marker stays until the server closes, about 100 bytes a kill; drop old ones if that grows
    public static string Kill(uint death) => $"kill:{death}";

    /// <summary>
    /// (0.7.4) A placed pickup's take as a marker: by the PlayerData flag that saves it, else its room and saved id. Null
    /// where a second take can be a real one: a pickup nothing saves, one that comes back after a rest, or one of
    /// several with that id in the room.
    /// </summary>
    public static string? Take(string room, string? flag, string? savedId, bool comesBack, int named) =>
        !string.IsNullOrEmpty(flag) ? $"take:{flag}"
        : string.IsNullOrEmpty(savedId) || comesBack || named != 1 ? null
        : $"take:{room}:{savedId}";

    /// <summary>
    /// (0.7.4) Whether the marker is one change's that goes out alone, an enemy's death or a pickup's take: refused, it goes
    /// back as its opposite.
    /// </summary>
    public static bool GoesAlone(string marker) =>
        marker.StartsWith("kill:", StringComparison.Ordinal) || marker.StartsWith("take:", StringComparison.Ordinal);

    /// <summary>Whether the marker is a quest's that these stored quests read as done.</summary>
    private static bool IsDone(string marker, byte[]? quests) =>
        quests != null && marker.StartsWith("quest:", StringComparison.Ordinal) &&
        ProjectionOps.Decode(quests).Changes.Contains(new EntryChange(marker.Substring("quest:".Length), "IsCompleted", 1));
}
