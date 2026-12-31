using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using GlobalEnums;
using SSMP.Api.Client;
using SSMP.Game.Server.Save;
using UnityEngine;
using UnityEngine.UI;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends) A player dead for good in their own game: no hero to see or to touch, the camera on
/// one living friend, whom this game follows from room to room by its own scene change with no door ("dreamGate": the hero
/// is just there). With nobody living in the game, a screen that says who still lives. When everyone is dead, the game's
/// own end of a Steel Soul run, once.
/// </summary>
internal sealed class GhostHero : MonoBehaviour {
    private const float LookAloneS = 3f;

    private static GhostHero? _instance;
    private static Action _tellDeath = () => { };
    private static Func<bool> _connected = () => false;

    private readonly GhostTrail _trail = new();
    private readonly HashSet<Renderer> _hidden = new();
    private readonly HashSet<Rigidbody2D> _still = new();
    private readonly List<Renderer> _renderers = new();
    private readonly List<Rigidbody2D> _bodies = new();
    private bool _on;
    private bool _in;  // this save has played once since the menu: a room change during its load leaves the hero no place to wake
    private bool _toFade;
    private bool _ended;
    private ushort? _watched;
    private bool _placed;  // the watched friend's room is known
    private float _playedAlone;   // how long this game has played with no server, until the save's list is read
    private GameObject? _screen;
    private Text? _words;

    public static bool Online => _connected();

    /// <summary>For the checks: the words on the waiting screen, "" for none.</summary>
    public static string Screen => _instance?._screen is { activeInHierarchy: true } ? _instance._words!.text : "";

    /// <summary>Whether a death in a Steel Soul save is one for good. Not inlined: the checks' twin switches it off.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ForGood() => true;

    public static void Make(IClientManager client, Func<bool> connected, Action tellDeath) {
        Ghosts.Client = client;
        (_connected, _tellDeath) = (connected, tellDeath);
        if (_instance != null) return;
        var go = new GameObject("BossRule Ghost");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GhostHero>();
    }

    /// <summary>With no server: whether others have played in this save.</summary>
    public static bool OthersPlayed() => SteelAlone.Read(GameManager.instance.profileID) != null;

    /// <summary>This player's death goes to the server, or with none to the save's own list.</summary>
    public static void TellDeath() {
        if (Online) {
            _tellDeath();
            return;
        }

        SteelAlone.Die(GameManager.instance.profileID);
        ReadAlone();
    }

    private static void ReadAlone() {
        if (SteelAlone.Read(GameManager.instance.profileID) is { } save) Ghosts.Alone(save.Dead, save.Living);
    }

    private void LateUpdate() {
        var gm = GameManager.SilentInstance;
        var hero = HeroController.SilentInstance;
        if (gm == null || hero == null || PlayerData.instance == null) {
            // at the menu
            (_on, _in, _ended, _toFade, _watched, _playedAlone) = (false, false, false, false, null, 0f);
            _hidden.Clear();
            _still.Clear();
            if (_screen != null) _screen.SetActive(false);
            if (!Online && Ghosts.Here) Ghosts.Reset();
            return;
        }

        if (Online) _playedAlone = 0f;
        else LookAlone(gm);
        Spectate.Instance?.LookBuried();
        if (Ghosts.Over && !_ended) {
            EndRun(gm, hero);
            return;
        }

        if (!Ghosts.Here || _ended) {
            if (_on) Stop(hero);
            return;
        }

        _on = true;
        Hide(hero);
        _in |= gm.GameState == GameState.PLAYING && !gm.IsInSceneTransition;
        if (!_in) return;
        Ghosts.Watch(Ghosts.Watched != null && gm.GameState == GameState.PLAYING && gm.inputHandler.inputActions.Attack.WasPressed);
        if (Ghosts.Watched != _watched) {
            _watched = Ghosts.Watched;
            _placed = false;
        }

        if (!_placed && Ghosts.WatchedRoom.Room != "") {
            _placed = true;
            _trail.Watch(gm.sceneName, Ghosts.WatchedRoom.Room, Ghosts.WatchedRoom.Word);
            Debug.Log($"[BossRule] The ghost watches {Ghosts.WatchedName}, in {Ghosts.WatchedRoom.Room}");
        }

        if (_placed) Follow(gm);
        Look(gm, hero);
    }

    /// <summary>With no server for a while: this save's own list says whether its player is dead.</summary>
    private void LookAlone(GameManager gm) {
        if (_playedAlone < 0f || gm.profileID <= 0 || gm.GameState != GameState.PLAYING || gm.IsInSceneTransition ||
            PlayerData.instance.permadeathMode != PermadeathModes.On || !ForGood()) return;
        _playedAlone += Time.unscaledDeltaTime;
        if (_playedAlone < LookAloneS) return;
        _playedAlone = -1f;
        ReadAlone();
    }

    private void Hide(HeroController hero) {
        hero.GetComponentsInChildren(true, _renderers);
        foreach (var r in _renderers) {
            if (!r.enabled || GhostSights.Lights(hero, r)) continue;
            r.enabled = false;
            _hidden.Add(r);
        }

        hero.GetComponentsInChildren(true, _bodies);
        foreach (var b in _bodies) {
            if (!b.simulated) continue;
            b.simulated = false;
            _still.Add(b);
        }

        HeroBox.Inactive = true;
        if (hero.damageMode != DamageMode.NO_DAMAGE) hero.SetDamageMode(DamageMode.NO_DAMAGE);
        Ghosts.Client!.SetLocalPlayerTargetable(false);
    }

    /// <summary>After the watched friend into their room, by the game's own scene change.</summary>
    private void Follow(GameManager gm) {
        var (room, word) = Ghosts.WatchedRoom;
        var busy = gm.IsInSceneTransition || gm.GameState == GameState.PAUSED;
        if (_trail.Next(Time.unscaledTimeAsDouble, gm.sceneName, busy, room, word) is not { } next) return;
        if (_trail.Late) Debug.LogWarning($"[BossRule] The ghost is still in {gm.sceneName} ({gm.GameState}): to {next} again");
        else Debug.Log($"[BossRule] The ghost follows {Ghosts.WatchedName} from {gm.sceneName} to {next}");
        _toFade = true;
        gm.BeginSceneTransition(new GameManager.SceneLoadInfo {
            SceneName = next, EntryGateName = "dreamGate", WaitForSceneTransitionCameraFade = true
        });
    }

    private void Look(GameManager gm, HeroController hero) {
        Waiting(gm);
        if (gm.IsInSceneTransition || gm.GameState != GameState.PLAYING) return;
        if (!hero.controlReqlinquished) hero.RelinquishControl();
        if (_toFade) {
            _toFade = false;
            gm.FadeSceneIn();
        }

        if (Ghosts.WatchedObject is { } friend) hero.transform.position = friend.transform.position;
    }

    /// <summary>Whom this ghost watches, low on the screen; from Update, where ReviveSign's own frame is.</summary>
    public static void Sign() {
        if (_instance?._on != true || Ghosts.Watched == null || GameManager.SilentInstance is not { GameState: GameState.PLAYING }) return;
        var others = Ghosts.Client!.Players.Count(p => !Ghosts.Is(p.Id)) > 1;
        ReviveSign.Show(null, $"Dead for good: watching {Ghosts.WatchedName}{(others ? ". Attack: the next friend" : "")}");
    }

    /// <summary>
    /// Nobody living is in the game: black, with who still lives. The pause menu, with its Quit to Menu, shows over it.
    /// </summary>
    private void Waiting(GameManager gm) {
        var waits = Ghosts.Watched == null && gm.GameState != GameState.PAUSED;
        if (!waits && _screen == null) return;
        if (_screen == null) MakeScreen();
        if (_screen!.activeSelf != waits) _screen.SetActive(waits);
        if (!waits) return;
        var words = $"You are dead for good.\n\nStill alive: {string.Join(", ", Ghosts.Living)}\n\n" +
                    (Online ? "You can watch as soon as one of them joins.\n\n" : "Host this save to watch them play on.\n\n") +
                    "To leave, pause and choose Quit to Menu.";
        if (_words!.text != words) _words.text = words;
    }

    private void MakeScreen() {
        _screen = new GameObject("Screen");
        _screen.transform.SetParent(transform);
        var canvas = _screen.AddComponent<Canvas>();
        (canvas.renderMode, canvas.sortingOrder) = (RenderMode.ScreenSpaceOverlay, 100);
        var scaler = _screen.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        var black = new GameObject("Black").AddComponent<Image>();
        (black.color, black.raycastTarget) = (Color.black, false);
        Fill(black.rectTransform);
        _words = new GameObject("Words").AddComponent<Text>();
        (_words.font, _words.fontSize, _words.alignment, _words.raycastTarget) =
            (Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f => f.name == "Perpetua"), 48, TextAnchor.MiddleCenter, false); // SSMP's own
        Fill(_words.rectTransform);

        void Fill(RectTransform part) {
            part.SetParent(_screen!.transform, false);
            (part.anchorMin, part.anchorMax, part.offsetMin, part.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }
    }

    /// <summary>
    /// Everyone is dead: the game's own end, in each game as soon as it can run. The save's own game keeps a copy first;
    /// a friend's game has no slot, and saves nothing.
    /// </summary>
    private void EndRun(GameManager gm, HeroController hero) {
        if (gm.IsInSceneTransition || gm.GameState != GameState.PLAYING || hero.cState.dead) return;
        _ended = true;
        Stop(hero);
        Debug.Log("[BossRule] Everyone is dead for good: the run is over");
        if (gm.profileID > 0) SteelAlone.KeepCopy(gm.profileID, End);
        else End();

        void End() => Spectate.Instance!.EndRun();
    }

    private void Stop(HeroController hero) {
        if (!_on) return;
        _on = false;
        (_watched, _toFade) = (null, false);
        foreach (var r in _hidden) if (r) r.enabled = true;
        foreach (var b in _still) if (b) b.simulated = true;
        _hidden.Clear();
        _still.Clear();
        if (_screen != null) _screen.SetActive(false);
        HeroBox.Inactive = false;
        hero.SetDamageMode(DamageMode.FULL_DAMAGE);
        hero.AffectedByGravity(true);
        hero.RegainControl();
        Ghosts.Client!.SetLocalPlayerTargetable(true);
    }
}
