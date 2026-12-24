using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7 looks) In a game that follows the room, an enemy's original is hidden and its copy shows the scene host's.
/// The room's own objects still wake the original (the Fourth Chorus: her Boss Scene turns song_golem on in each game),
/// and SSMP hid it again only on its next Update, so for that one frame its FSMs ran their state with every action:
/// her wake's Big Shake, then the copy's replay of the host's (two shakes under lag; Clover Dancers' Dancer A once ran
/// its intro's title, roar and voice so). A hidden original's FSM components are held off while it is hidden, so a wake
/// runs none of its actions, as SSMP does for the copy's FSMs; a takeover gives them back. Unity-free, so SSMP.Tests
/// compiles it.
/// </summary>
internal static class HiddenFsms {
    /// <summary>Whether a controlled (hidden) original's FSMs are held off: always, but for an uninterrupted native
    /// startup before this game knows the room's runner (it runs them until then). The second game in a room never
    /// learns it (no InitializeClient: probe_wake_hold, the friend's song_golem), so it is no condition otherwise.</summary>
    internal static bool Holds(bool uninterruptedStartup, bool sceneHostDetermined) =>
        (!uninterruptedStartup || sceneHostDetermined) && HoldsOriginalFsms();

    /// <summary>Not inlined: wake_once's twin skips it, which gives false: the original's FSMs run a frame when woken.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool HoldsOriginalFsms() => true;

    /// <summary>Whether holding an original's FSMs reads their music cues and snapshots as their enabling would have
    /// (MusicComponent finds them in PlayMakerFSM.OnEnable, which a held FSM never runs).</summary>
    internal static bool ReadsMusic(bool holding) => holding && ReadsHeldMusic();

    /// <summary>Not inlined: chorus_voice's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool ReadsHeldMusic() => true;

    /// <summary>Whether a copy's FindChild that found nothing looks under its original (the child was an entity of its
    /// own, taken out of the copy).</summary>
    internal static bool LooksInOriginal(bool foundOnCopy, bool isCopy) => !foundOnCopy && isCopy && FindsTakenChildren();

    /// <summary>Whether a copy's FindChild takes the child found under its original: only one with a copy of its own (an
    /// entity taken out of the copy, shown as that copy). The original's own child is another enemy's object, which the
    /// copy must not hold (the Bone Hunters' Unalert Range; FindAlertRange's replay refuses such a reference).</summary>
    internal static bool TakesChild(bool foundOnCopy, bool isCopy, bool takenHasCopy) =>
        LooksInOriginal(foundOnCopy, isCopy) && takenHasCopy;

    /// <summary>Not inlined: chorus_voice's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool FindsTakenChildren() => true;

    /// <summary>(0.7 looks) Whether a copy's GetGuidReferenceHolderGameObject takes the object its holder names, as the
    /// game's does (the Fourth Chorus's Boss Scene). Not inlined: the twin of her particles skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool FollowsGuidHolders() => true;
}
