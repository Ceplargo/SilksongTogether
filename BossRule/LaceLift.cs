using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.2) The lift to Lace's tower (Cog_Dancers, Boss Scene's Sequence) takes both players up together: its first ride
/// waits, as a boss's start does (WaitRule, /set bosswait), until every connected player is at the lift, names who is
/// missing, and then every game's lift takes its own hero. Before, it went up with the one who used it, and a friend in
/// the room as it unlocked kept a locked lift until they came in again (probe_lace_lift). A held press gives its hero
/// back at once (PlayMakerNPC's own way when nothing takes its event) and stays wanted while that hero is at the lift.
/// (0.7.4) The room's gates too: the Cogwork Dancers' fight shuts them, and only the talk at the lectern that begins the
/// quest Citadel Ascent Melodies opens them. That quest is everyone's, so the other player's own talk opened nothing and
/// they stayed shut in (probe_dancers_doors). Once it is begun, gates still shut open here.
/// </summary>
internal static class LaceLift {
    public const string Prefix = "LaceLift:";
    private const string Room = "Cog_Dancers", Root = "Boss Scene", Inspect = "Lift Unlocked Inspect", Press = "LIFT INSPECTED";
    private const string Quest = "Citadel Ascent Melodies", Floor = "Battle Gates/gate ground";
    private const float LookEvery = 0.5f;
    private const float AlongS = 5f; // a player in mid jump or a menu as the ride goes has this long to be taken along

    /// <summary>SSMP's client manager; set by the client add-on.</summary>
    public static IClientManager? Client;

    /// <summary>Sends the waiting line for a scene to the server; set by the client add-on.</summary>
    public static Action<string, string>? SendStatus;

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private static PlayMakerFSM? _lift;
    private static PlayMakerNPC? _press;
    private static PlayMakerFSM? _floor; // the gate in the floor: Closed until the gates open
    private static float _nextLook;
    private static bool _wanted; // this game's player used the lift and it waits for the others
    private static bool _sent; // the press was used again for them, and has not come through yet
    private static string _message = "";
    private static float _alongUntil; // another player's ride went: this game's hero is taken along until then

    /// <summary>Whether the first ride waits. Not inlined: lace_lift's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Waits() => true;

    /// <summary>Whether a lift another game unlocked opens here. Not inlined: a twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool OpensHere() => true;

    /// <summary>Whether gates another player's talk opened open here. Not inlined: a twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool GatesOpen() => true;

    /// <summary>Prefix on <c>PlayMakerNPC.SendEvent</c>: the lift's press, refused while a player is missing.</summary>
    public static bool PressPrefix(PlayMakerNPC __instance, string eventName, ref bool __result) {
        if (eventName != Press || __instance != _press || !InSession() || RiddenBefore) return true;
        _sent = false;
        if (Time.unscaledTime < _alongUntil) {
            _alongUntil = 0f;
            return true;
        }

        if (Held()) {
            if (!_wanted) Debug.Log("[BossRule] Holding Lace's lift until everyone is at it");
            _wanted = true;
            __result = false;
            return false;
        }

        Debug.Log("[BossRule] Lace's lift goes up");
        Forget();
        Send?.Invoke(Room, Prefix);
        return true;
    }

    /// <summary>Another player's lift went up: this game's takes its hero too, if they are at it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Echo() {
        Forget();
        _alongUntil = Time.unscaledTime + AlongS;
    }

    /// <summary>Once per frame: the lift unlocked elsewhere, the waiting line, and the ride once everyone is at the lift.</summary>
    public static void Tick() {
        if (GameManager.SilentInstance?.sceneName != Room || !InSession() || !Find()) {
            Forget();
            _alongUntil = 0f;
            return;
        }

        if (LaceLiftRule.OpensHere(PlayerData.instance.UnlockedMelodyLift, _lift!.ActiveStateName) && OpensHere()) {
            Debug.Log("[BossRule] Lace's lift was unlocked in another game: it opens here");
            _lift.SetState("Gates Opened"); // as for a player who comes in after
        } else if (_floor != null && LaceLiftRule.GatesOpenHere(QuestManager.GetQuest(Quest)?.IsAccepted == true,
                       _lift.ActiveStateName, _floor.ActiveStateName) && GatesOpen()) {
            Debug.Log("[BossRule] The Cogwork Dancers' gates were opened in another game: they open here");
            _lift.SetState("Gates Opened 2"); // as for a player who comes in after the talk
        }

        var along = Time.unscaledTime < _alongUntil;
        if (!_wanted && !along) return;
        var hero = HeroController.instance;
        var atLift = At(hero.transform.position);
        if (_wanted && !atLift || _lift.ActiveStateName != "Idle Unlocked") {
            Forget();
            return;
        }

        if (_wanted && Held()) return;
        if (_sent || !LaceLiftRule.Rides(_lift.ActiveStateName, atLift, hero.cState.onGround, hero.acceptingInput)) return;
        _sent = true;
        if (along) _alongUntil = Time.unscaledTime + AlongS; // the walk to the lift takes up to 3 s
        _press!.QueueInteraction();
    }

    private static bool RiddenBefore => PlayerData.instance.encounteredLaceTower;

    /// <summary>Whether the ride waits for a player now; the room is told who, as that changes.</summary>
    private static bool Held() {
        var result = Evaluate(Client!);
        var held = Waits() && LaceLiftRule.Holds(Client!.ServerSettings.BossWaitRule, RiddenBefore, result);
        var message = held ? WaitRule.Message(result, LaceLiftRule.Place) : "";
        if (message != _message && message != "") SendStatus?.Invoke(Room, message);
        _message = message;
        return held;
    }

    private static WaitResult Evaluate(IClientManager client) {
        var players = new List<PlayerPresence> {
            new(Presence.LocalId, client.Username, true, At(HeroController.instance.transform.position))
        };
        players.AddRange(client.Players.Select(p => new PlayerPresence(p.Id, p.Username, !Presence.Down(p.Id),
            p.IsInLocalScene && p.PlayerObject != null && At(p.PlayerObject.transform.position))));
        return WaitRule.Evaluate(players);
    }

    private static bool At(Vector3 hero) {
        var box = Presence.ArenaBounds(_press!.GetComponent<Collider2D>()).center;
        return LaceLiftRule.AtLift(hero.x - box.x, hero.y - box.y);
    }

    /// <summary>This room's lift; one gone with its room (a respawn loads the same room again) is looked for anew.</summary>
    private static bool Find() {
        if (_lift != null && _press != null) return true;
        if (Time.unscaledTime < _nextLook) return false;
        _nextLook = Time.unscaledTime + LookEvery;
        var root = UnityEngine.SceneManagement.SceneManager.GetSceneByName(Room).GetRootGameObjects().FirstOrDefault(o => o.name == Root);
        if (root == null) return false;
        _lift = root.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Sequence");
        _press = root.transform.Find(Inspect) is { } press ? press.GetComponent<PlayMakerNPC>() : null;
        _floor = root.transform.Find(Floor) is { } floor ? floor.GetComponent<PlayMakerFSM>() : null;
        return _lift != null && _press != null;
    }

    private static void Forget() {
        _wanted = _sent = false;
        _message = "";
    }

    /// <summary>In a session (ArenaWins' scene host tests are true only then): the game alone holds nothing.</summary>
    private static bool InSession() => ArenaWins.SceneHost?.Invoke() == true || ArenaWins.NotSceneHost?.Invoke() == true;
}
