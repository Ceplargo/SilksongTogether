using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.5.1 World A Task 5; the project's ruling 2, NOTES 905) Every game in Slab_16 plays the scene host's fight.
/// Event Control picks the cloaked or the cloakless fight by the crest its own hero wears (Init's CheckIfCrestEquipped,
/// then Battle Scene's BoolTest), and each fight state only switches its scenes on. A player outside the Jailer's room
/// at a capture is not captured (probe_jailer_capture), so when both then came to Slab_16 the captured one fought the
/// cloakless fight and the other the cloaked one, in the same room (local/t5_fight_red_p3_01.log). The scene host's
/// game tells the room its fight every second while it is not won; a game that does not run the room and is in the
/// other fight switches its own fight's scenes off and takes the host's state, which switches the host's on. At the
/// win (both fights save slab_cloak_battle_completed) SlabCrests gives a captured player the crest back. Its live
/// check: slab_fight.
/// </summary>
internal static class SlabFights {
    /// <summary>A follow message's state that is the scene host's fight: "Slab Fight: " and its Event Control state.</summary>
    public const string Prefix = "Slab Fight: ";

    private const string Room = "Slab_16";
    private const string Control = "Event Control";
    private static string? _room, _hostFight;
    private static float _nextLook, _nextSend;

    /// <summary>Whether this game already has that fight from the room's scene host (a resend, not logged again).</summary>
    public static bool Told(string room, string state) =>
        state.StartsWith(Prefix) && _room == room && _hostFight == state.Substring(Prefix.Length);

    /// <summary>The scene host's game in room is in that fight.</summary>
    public static void Received(string room, string fight) {
        _room = room;
        _hostFight = fight;
        _nextLook = 0f;
    }

    /// <summary>Every 0.5 s while in a session (the client add-on): tell the room this game's fight, or take the host's.</summary>
    public static void Tick() {
        var room = GameManager.SilentInstance?.sceneName;
        if (room != Room) {
            _room = _hostFight = null;
            return;
        }

        if (Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 0.5f;
        var pd = PlayerData.instance;
        var go = GameObject.Find(Control);
        var fsm = go == null ? null : go.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control");
        if (pd == null || fsm == null || pd.slab_cloak_battle_completed) return;
        var own = fsm.ActiveStateName;
        if (ArenaWins.SceneHost?.Invoke() == true) {
            if (Time.unscaledTime < _nextSend || (own != SlabCrest.CloakedFight && own != SlabCrest.CloaklessFight)) return;
            _nextSend = Time.unscaledTime + 1f;
            try {
                ArenaWins.Send?.Invoke(room, Prefix + own);
            } catch (System.InvalidOperationException e) {
                Debug.Log($"[BossRule] The Slab's fight was not sent: {e.Message}");
            }

            return;
        }

        if (ArenaWins.NotSceneHost?.Invoke() != true || _room != room ||
            SlabCrest.FightToTake(own, _hostFight) is not { } take || !Takes()) return;
        foreach (var scene in ScenesOf(own)) {
            var child = go!.transform.Find(scene);
            if (child != null) child.gameObject.SetActive(false);
        }

        fsm.Fsm.SetState(take);
        Debug.Log($"[BossRule] The Slab's fight follows the scene host's: {own} off, {take} here");
    }

    /// <summary>The scenes a fight state switches on.</summary>
    private static string[] ScenesOf(string fight) => fight == SlabCrest.CloaklessFight
        ? new[] { "Battle Cloakless Scene", "Battle Cloakless Start Scene" }
        : new[] { "Battle Cloaked Scene" };

    /// <summary>The switch slab_fight's twin turns off (a skipped bool method returns false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Takes() => true;
}
