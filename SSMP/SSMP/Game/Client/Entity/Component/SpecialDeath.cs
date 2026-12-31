using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

internal static class SpecialDeath {
    /// <summary>
    /// Whether the copy dies the regular way. A kind whose scripted death the copy follows (kindFollows: the Shellwood
    /// Wasp, marked dead while its native animation runs) keeps the special path; every other kind dies the regular way,
    /// as before 0.3.19 (NOTES 322; the Widow it was about lives on again since 0.7.4: KindRespawns, NOTES 4266).
    /// </summary>
    internal static bool UsesRegularPath(bool markedDead, bool scripted, bool overridden, bool kindFollows) =>
        markedDead && (!(FollowsNativeDeath() && kindFollows) || overridden || !scripted);

    /// <summary>The kinds whose copies follow their scripted death: the Wasp (wasp_death's, NOTES 128) and (0.4 enemies,
    /// CRAWLSPACE) the Crypt Worm, whose death flies up, rolls and lands with its damaging body on in the scene host's
    /// game; its copy died the regular way at once, and the friend's screen had no box, roll or landing (crypt_death).
    /// </summary>
    internal static bool KindFollows(EntityType type) =>
        type == EntityType.WoodWasp || (type == EntityType.Gromling && FollowsWormDeath());

    /// <summary>Not inlined: crypt_death's twin skips it, which gives false (the worm's copy dies the regular way).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool FollowsWormDeath() => true;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool FollowsNativeDeath() => true;

    /// <summary>(coop, 0.5 enemies B) The kinds whose scripted death hides them and whose own FSM brings them back: the
    /// Peaks Drifter (Driftlin), whose Die sets it dead and puts it at y 500, and whose Respawn, Fly In and Land bring it
    /// back 2.5 s later. Its copy keeps the scene host's special death, so it lives on and follows the scene host's hide
    /// and return (its health, boxes, renderer and place); marked dead at the death's send, it died the regular way and
    /// was removed for good, and after one kill the drifter hurt and could be hit in the scene host's game alone (PEAK's
    /// E2, probe_drifter_respawn). (0.5 enemies A, 5c A) The Swamp Mosquito (SwampSquit) too: its Control's Die marks
    /// it dead, and Pick New Node, Respawn Antic and Respawn bring it back about 5 s later. After a hazard kill (a spike,
    /// a Bounce Pod's blast) the scene host's mosquito flew and hurt again while the friend's copy was gone for good
    /// (Shadow_19's Swamp Mosquito (3), "no copy in 5" of 10). (0.7 Sounds A, known-differences row 68) Ward_02's
    /// Respawn Scene husks (Slasher: DregHusk, Slammer: Dregwheel): their Control's Die marks them dead, and Death Air,
    /// Death Land and Reset put them back in Dormant for the scene to send out again; each kill removed a copy for good,
    /// and the husks sent out again were not on the friend's screen (probe_husk_respawn). A battle's husks set their
    /// special death off, so they still die the regular way. (0.7.3 network) The Mist's Wraith: its
    /// Control's Gone refills its health, and it is back at another place 3 s later, once the camera is far from it; its
    /// copy was gone for good after the first kill (probe_play_diffs). (0.7.3 network) A Song Automaton Tiny, which the
    /// Maestro calls back from his Dead Flies. (0.7.4) The Pinstress: her Set Defeated marks her dead, and Recover sits her up
    /// again for her talk; her copy was gone, and only the scene host's player could have the talk and its reward (NOTES 4126).
    /// (0.7.4) The Widow, bound after her last hit: her own clips draw Hornet's bind on her while the binder's hero is
    /// hidden. Her copy was gone at the kill, so the friend's screen showed neither, and a friend left alone mid-bind had no
    /// Widow to finish it with: her gates shut, no win (widow_bind). Not in KindFollows: its copies hold a hide till they
    /// are dead (HideWaits), and she hides at each Tele Out of her fight. In 0.3.19 a copy of hers that lived on took the
    /// friend into her memory alone (NOTES 322): as the host left for it, the friend's game took the room over and ran her To
    /// Memory Scene. BossRule's memory follow (0.4) takes a living friend in before that, and
    /// TakeoverStates.WentWithItsRunner keeps her from waking for one who stays (NOTES 4266).
    /// </summary>
    internal static bool KindRespawns(EntityType type) =>
        (type is EntityType.Driftlin or EntityType.SwampSquit or EntityType.DregHusk or EntityType.Dregwheel or
            EntityType.Wraith or EntityType.SongAutomatonTiny or EntityType.Pinstress) && CopiesRespawns() ||
        type == EntityType.Widow && FollowsTheBind();

    /// <summary>Not inlined: widow_bind's twin skips it, which gives false (the Widow's copy dies the regular way).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool FollowsTheBind() => true;

    /// <summary>Not inlined: its check's twin skips it, which gives false (the drifter's copy dies the regular way).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool CopiesRespawns() => true;
}
