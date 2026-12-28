using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Save;

/// <summary>How an arrived break breaks the live FSM: an event sent to it, or a state it is moved into, with its Hits set
/// first when given.</summary>
internal readonly record struct ArrivedBreak(string? Event, string? State, int? Hits = null);

/// <summary>
/// (coop, 0.3.21) An object that breaks by its FSM (Bone_07's tool_metal_deposit: Control's Idle takes hits by
/// ReceivedDamage and goes HIT, then BREAK at its count; Break sets its persistent "Activated") broken in one game
/// only: the other player's copied swing landed there while their own swing missed, and the arrived "Activated" only
/// set the variable on the live FSM, which stayed in Idle (the world sweep, both ways, 2026-11-10: state, solids,
/// break sound and shake in one game). An arrived break now sends the FSM its own BREAK when its state takes one, so
/// it breaks the game's own way here too. (0.3.23) The same for the two walls whose idle state takes no BREAK: a One
/// Way Wall (break_floor) broken from outside stayed standing in the other game, whose hero was out of its range
/// (probe_remask_false, 3 of 3). Unity-free, so it is tested without the game.
/// </summary>
internal static class ArrivedBreaks {
    /// <summary>
    /// The objects whose BREAK from Idle is their own break, by how the name starts: Bone_07's deposit, and Bone_01's
    /// Collapser Small (Antic Type, as BossRule's trap follow sends it). Not the Chain Drop Platform: its BREAK is the
    /// chain slash's, straight to Plat Fall, skipping the landing's antic the trap follow gives it (probe_chain_drop,
    /// 2026-11-11_025520-pair2: the other game fell 1.1 s early without the start move, lift arrive and shakes). Tonight's
    /// final-build runs sent it to these three alone.
    /// </summary>
    private static readonly string[] Breakers = ["tool_metal_deposit", "Collapser Small"];

    /// <summary>
    /// How an arrived value breaks the live FSM (fsm: its name; stateEvents: its active state's events): only true now,
    /// not before; one of the Breakers whose state takes BREAK, or one of the walls in its idle state; else nothing.
    /// sameKey: how many live objects here save under its id. (0.4, stage3c) More than one, nothing: Under_27's two
    /// "Shellwood Twig Wall (1)" share one id, and the game alone breaks only the one hit (the other stands till a
    /// reload), so an arrived value cannot say which; it opened the other one (the world sweep, four orders).
    /// held: (0.7.1) the break waited for the copy of the last swing (HoldS) and none broke the wall.
    /// </summary>
    public static ArrivedBreak? Of(string name, string fsm, bool value, bool before, ICollection<string> stateEvents,
        int sameKey = 1, bool held = false) {
        if (!value || before || sameKey > 1 || !Breaks()) return null;
        if (stateEvents.Contains("BREAK") && (!ByName() || Breakers.Any(name.StartsWith))) return new ArrivedBreak("BREAK", null);
        // (0.3.23) the walls whose idle state takes no BREAK, by their FSM: breakable_wall_v2's Idle takes the game's
        // own QUICK BREAK; break_floor's Idle takes hits only, each checking this game's hero range, so its Break state
        // (its last hit's) is entered
        // (0.7.1) QUICK BREAK skips the last hit's sounds. When its swing never came (a lost packet: SSMP sends none again),
        // the wall takes that hit itself, from the state past the check of this game's hero range: hit, secret and break
        // sounds, then Break. A copy that comes later finds it broken
        if (fsm == "breakable_wall_v2" && stateEvents.Contains("QUICK BREAK"))
            return held && PlaysLastHit() ? new ArrivedBreak(null, "Hit Effects?", 1) : new ArrivedBreak("QUICK BREAK", null);
        if (fsm == "break_floor" && stateEvents.Contains("NAIL HIT")) return new ArrivedBreak(null, "Break");
        // (0.4) Shellwood's Twig Walls (Control): Idle takes hits, the load's ACTIVATED and the game's own DESTROY (PD
        // Bool, Hit 4, End): the friend broke Shellwood_25's (2) with a copied hit lost, the host's stayed standing
        if (name.StartsWith("Shellwood Twig Wall") && stateEvents.Contains("DESTROY")) return new ArrivedBreak("DESTROY", null);
        // (0.5, 5c B) the Mount Fay crystal one-way walls (Control): Idle takes DAMAGE, and Check tests this game's own
        // hero range (else CANCEL), as break_floor's hits do, so its Break state (after Set PD Bool) is entered: the
        // friend broke Peak_04c's at lag 50 with a copied hit lost, the host's stayed standing and solid
        if (name.StartsWith("One Way Wall Crystal") && fsm == "Control" && stateEvents.Contains("DAMAGE")) return new ArrivedBreak(null, "Break");
        // (0.6 world A) the bell walls (Control): Idle takes DAMAGE and BREAK, and BREAK checks this game's own hero range
        // (Range Check 2, else CANCEL), so the state an in-range BREAK goes to is entered: Heavy Break, then the game's own
        // Hit, Strike Effect, Break and Broken (Hit, Strike Effect and Broken take BREAK too; Idle alone takes DAMAGE). The
        // host broke Shellwood_13's (2) at lag 50 with the copy's last swing lost; the friend's stayed standing and solid
        // (and the Coral Crust walls and Arborium_06's Crust Wall, the same Control: Coral_26's stayed Idle in the other game)
        if ((name.StartsWith("Bell Wall") || name.Contains("Crust Wall")) && fsm == "Control" && stateEvents.Contains("DAMAGE") && stateEvents.Contains("BREAK"))
            return new ArrivedBreak(null, "Heavy Break");
        // (0.4.1) Greymoor_06's drop platform (Drop: Idle takes DROP, then Jitter, Go to BG, Drop, Land): the load hid it
        // in place in the other game, with no fall, shake or sounds (a test PC's jobs 143 and 144)
        if (name.StartsWith("belltown_lever_drop_plat") && fsm == "Drop" && stateEvents.Contains("DROP")) return new ArrivedBreak("DROP", null);
        // (0.6 world A) Bone_12's Act 3 craft table (FSM: Idle takes INTERACT; it reads its saved value in Init only):
        // the other game's craft left it out here, and the friend crafted a second Tool Pouch at it (probe_craft_pouch);
        // its own Gone takes the table and its materials away
        if (name.StartsWith("Ladybug Craft Pickup") && fsm == "FSM" && stateEvents.Contains("INTERACT")) return new ArrivedBreak(null, "Gone");
        // (0.7.3) the Citadel's and Bay_Island's cog levers (Control: Inert, Hit and Wind Back take LEVER HIT): a hit counts
        // only with this game's own hero beside the lever, and the saved value is read in Init only, so the other game's
        // finished lever stayed down here, its gate or door machine too (probe_arrived_doors). Complete is where the last
        // hit sends it: then the game's own pause, shake and OPEN
        if (name.StartsWith("cog_lever") && fsm == "Control" && stateEvents.Contains("LEVER HIT")) return new ArrivedBreak(null, "Complete");
        // (0.7.3) and Bay_Island's door those levers ready (door_control: Idle takes INTERACT and MACHINE ACTIVATED): the
        // press the other player made opens it here too, from the state past the hero's own press
        if (name == "door_control" && fsm == "Control" && stateEvents.Contains("MACHINE ACTIVATED")) return new ArrivedBreak(null, "Open");
        return null;
    }

    /// <summary>How long a break that arrived while the object took none (mid-hit) is tried again, each frame.</summary>
    public const float RetryS = 2f;

    /// <summary>Whether an arrived value that broke nothing now is tried again (a new break: true now, not before).</summary>
    public static bool Waits(bool value, bool before, int sameKey = 1) => value && !before && sameKey <= 1 && Breaks();

    /// <summary>(0.7.1) How long an arrived break of this FSM's live wall waits for the copy of the other player's last
    /// swing, which breaks it with its own hit, break and secret sounds: the break came first in 5 of 12 real breaks
    /// (NOTES 2919), and QUICK BREAK skips them all. The one-way walls' last hit has sounds of its own too, which
    /// entering Break skips (all 11 early breaks of 28 real ones, NOTES 3041); (0.7.3) a cog lever's too (far_hits). A swing that never lands leaves the break to fall after the wait. Only
    /// for a player already in the room (entered): one walking in finds the wall broken at once.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // wall_sounds reads its calls
    public static float HoldS(string name, string fsm, bool entered) =>
        entered && (fsm is "breakable_wall_v2" or "break_floor" || name.StartsWith("One Way Wall Crystal") || name.StartsWith("cog_lever")) && HoldsWalls()
            ? GeoRockHold.GraceS : 0f;

    /// <summary>The lost swing's switch (wall_sounds+lost skips it): a held wall falls by QUICK BREAK again, silent.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlaysLastHit() => true;

    /// <summary>The hold's switch (the wall_sounds check's twin skips it).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsWalls() => true;

    /// <summary>
    /// The name check's switch (local_traps' chain-drop twin skips it, which gives false: every object breaks on an
    /// arrived value again, the Chain Drop Platform without its antic).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ByName() => true;

    /// <summary>The switch the twin skips (a skipped bool method returns false): the variable alone is set again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Breaks() => true;
}
