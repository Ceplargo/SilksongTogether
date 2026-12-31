using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

internal static class NativeStartup {
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsHiveRunning(EntityType type) => type == EntityType.ShellwoodHive;

    /// <summary>
    /// (coop, 0.4 enemies A) Whether SSMP leaves the original running while the room's host is not yet known, instead of
    /// switching it off at registration and on again: a hive (it loses its next-frame startup event), and an enemy in an
    /// arena's wave (its BattleScene, not SSMP, decides when it acts). Switched off and on, a wave enemy's FSMs restarted
    /// (PlayMaker's RestartOnEnable) after their first frames had used up their setup: Chapel_Wanderer's Wave 2 Pilgrim 02
    /// went through Battle Wait (Battler set False, its mesh off), then restarted in Idle and Walk, so its wave's BATTLE
    /// START found no state to take it and the wave never ended, undrawn (probe_pilgrim_wave; the game alone without SSMP
    /// brings it out: probe_pilgrim_vanilla, 2026-11-20). Unity-free, so it is tested without the game.
    /// </summary>
    internal static bool KeepsRunning(EntityType type, bool inBattleWave) =>
        KeepsHiveRunning(type) || KeepsGarmondRunning(type) || KeepsLanternRunning(type) ||
        inBattleWave && KeepsWaveRunning();

    /// <summary>
    /// (coop, 0.6 enemies A) A Wisp Flame Lantern (WispFlameLantern): its lamp hangs on a rope of hinge joints (rope's
    /// Pinned Joint, Attach Joint, Control Points). Switched off at registration and on again, the scene host's lamp
    /// hung about 7 units below its lantern in all three of Wisp_08's (y 26.6 to 19.6 and so on; the friend's copy, whose
    /// physics is off, stayed in place), so the lamp a player breaks and the fireballs' start were 7 units from the other
    /// game's (probe_wisp_lanterns lamps, 2026-12-05). Not inlined: the twin skips it, which gives false (switched off
    /// at registration, as before).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsLanternRunning(EntityType type) => type == EntityType.WispFlameLantern;

    /// <summary>
    /// (coop, 0.5.1 enemies B) Garmond (GarmondAndZaza): his room's Garmond Scene sets up his Library_09 return in its
    /// first frame (its Seen sets his Control's Citadel Remeet bool and sends CITADEL REMEET). Switched off at
    /// registration and on again, his Control missed both and stayed Dormant, hidden with no talk, in the scene host's
    /// game too: a player who had met him found no Garmond and no spar there (probe_spar_states; the game alone brings
    /// him to Cit NPC). Not inlined: the twin skips it, which gives false (switched off at registration, as before).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsGarmondRunning(EntityType type) => type == EntityType.GarmondAndZaza;

    /// <summary>
    /// (coop, 0.7.4) A Swamp Barnacle's tendril (its script Set Colliders) measures itself once: it takes its low end from
    /// the Tendril to the barnacle and makes its box as high as that lies below. PlayMaker starts a script that never
    /// started as its object is switched off (Fsm.ProcessEvent), which SSMP does as the room loads, and Unity moves no
    /// child at that moment: every box was some 9 units high, Aqueduct_07's of 24.1, so nobody was caught lower down. It
    /// measures just before that, its tendril at rest as in the game alone: left to when it comes on, the other game's
    /// original would measure at a takeover, wherever its tendril is then.
    /// </summary>
    internal static bool MeasuresFirst(EntityType type, string fsmName, bool started) =>
        type == EntityType.Barnak && fsmName == "Set Colliders" && !started && MeasuresTendrils();

    /// <summary>Not inlined: the twin skips it, which gives false (measured as it is switched off, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool MeasuresTendrils() => true;

    /// <summary>Not inlined: the twin skips it, which gives false (a wave enemy switched off at registration, as
    /// before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsWaveRunning() => true;

    /// <summary>
    /// (coop, 0.5 enemies B) Whether an entity registered from a room part loaded after this game knew it is a scene
    /// client (Hang_04_boss, beside Hang_04) is set up as a scene client then: one that SSMP holds running
    /// (KeepsRunning) skips the switch-off of its original until it knows its scene host, and the late load never told
    /// it, so in the friend's game Hang_04's wave enemies ran their own moves while their copies stayed hidden (the
    /// copies 0 of 10 within 3, the Song Handmaiden's "no copy"; probe_hang04_waves). Unity-free, so it is tested without
    /// the game. (0.7.1 looks) A hatched Gloomfly's copy too, spawned once the role is known: at health epoch 0 the
    /// room's runner dropped the other player's first hits on it (gloomfly_hatch, Abyss_05). (0.7.3 network) So does
    /// every copy of a spawn: once the Mist's room had changed hands, none of the other player's hits on a Wraith counted
    /// (probe_play_diffs), and the hive's wasps, a called Handmaiden or a thrown jelly come the same way.
    /// </summary>
    internal static bool LateClientKnowsHost(bool keepsRunning, bool spawned = false) =>
        spawned || keepsRunning && LateWavesKnowHost();

    /// <summary>Not inlined: the twin skips it, which gives false (a late-loaded wave enemy left unknowing, as
    /// before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool LateWavesKnowHost() => true;

    /// <summary>
    /// (coop, 0.7 update) The health epoch a late-loaded copy in a scene client's game starts at: the room's scene-host
    /// epoch, as its normally loaded copies get it (InitializeSceneClient). Given none (0), the scene host's game, its
    /// original at the room's epoch, dropped each of this game's health changes as older until the scene host's game
    /// sent one of its own: in Hang_04, its Battle Scene loading with Hang_04_boss after the role was known, every
    /// friend hit on Song Administrator and Pilgrim 03 Song was lost (scene epoch 8, "health dropped, older epoch:
    /// Song Administrator 60 to 54, epoch 0 against 2": run 2026-12-11_205000-enemies). Unity-free, so it is tested
    /// without the game.
    /// </summary>
    internal static uint LateClientEpoch(uint sceneHostEpoch) => LateCopiesKnowEpoch() ? sceneHostEpoch : 0;

    /// <summary>Not inlined: the twin skips it, which gives false (a late copy started at 0, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool LateCopiesKnowEpoch() => true;

    /// <summary>
    /// (coop, 0.5 enemies B) Whether a copy's initialization that hung it from one of its own children is undone: in an
    /// arena's wave, the game's Init leaves before it (a wave Song Handmaiden's Init sends BATTLE at its default clip
    /// "Battle", before its SetParents that hang it from its Rest Pivot), but SSMP runs every supported action of an Init
    /// on the copy. Hung there, its Battle Ready stored that pivot as its Battle Wave, its Wake kept it there and then
    /// switched the pivot off, so Hang_04's Handmaiden was hidden in the friend's game (probe_hang04_waves). Unity-free,
    /// so it is tested without the game.
    /// </summary>
    internal static bool UndoesWaveHang(bool inBattleWave, bool hungFromOwnChild) =>
        inBattleWave && hungFromOwnChild && UndoesWaveHangs();

    /// <summary>Not inlined: the twin skips it, which gives false (the copy left hung, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool UndoesWaveHangs() => true;
}
