using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Part = BossRule.FleaPicture.Part;

namespace BossRule;

/// <summary>
/// (0.7.2, NOTES 3460) The game side of <see cref="FleaPicture"/>: while this game's player plays one of the Flea
/// Festival's games, the room is told of the sprites it draws; for another player's, this game draws them there, as
/// sprites alone, so with nothing solid, nothing that hurts and no score. Its own of that game, and the fleas that sit
/// by until one is on, are not drawn meanwhile, as on the player's screen; the game's host is, as she can be talked to.
/// </summary>
internal static class FleaPictures {
    public const string Prefix = "Flea:";
    private const string Room = "Aqueduct_05", Root = "Caravan_States/Flea Festival/Flea Game - ", Master = "flea_game_master_control", Host = "Flea Games Host NPC";
    private const float LookEvery = 0.5f;

    /// <summary>Sends a room word to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private sealed class Game(string name) {
        public readonly string Name = name;
        public PlayMakerFSM? Master;
        // as the room loaded them, so in the same order in each game; each sheet they or their clips use, the same way
        // (none, the first, is a plain sprite's: its picture is this game's own)
        public Renderer[] Own = [];
        public int Most;
        public readonly List<tk2dSpriteCollectionData?> Sheets = [null];
        public float NextTell;
        public bool Told;
        // by the players of it: the first is drawn
        public readonly List<Play> Plays = [];
        public GameObject? Picture;
        public readonly Dictionary<int, Renderer> Drawn = [];
        public Renderer[] Hidden = [];
    }

    private sealed class Play(string player) {
        public readonly string Player = player;
        public readonly FleaPicture.Show Show = new();
        public float At;
    }

    private static string? _room;
    private static Game[] _games = [];
    private static float _nextLook;

    /// <summary>Once per frame: this game's own told to the room, and the others' drawn.</summary>
    public static void Tick() {
        var room = GameManager.SilentInstance?.sceneName;
        if (room != _room) {  // the pictures went with the room
            _room = room;
            _games = room == Room ? [new Game("Juggling"), new Game("Bouncing"), new Game("Dodging")] : [];
            _nextLook = 0f;
        }

        if (_games.Length == 0 || HeroController.SilentInstance is not { } hero) return;
        var look = Time.unscaledTime >= _nextLook;
        if (look) _nextLook = Time.unscaledTime + LookEvery;
        foreach (var game in _games) {
            if (game.Master == null && (!look || !Find(game))) continue;
            var plays = FleaPicture.Plays(game.Master!.ActiveStateName);
            Tell(game, plays && !hero.cState.dead);
            Draw(game, plays);
        }
    }

    /// <summary>Another player plays one: what their game draws.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // flea_picture's twin skips it
    public static void Echo(string word) {
        if (FleaPicture.Parse(word) is not { } w || _games.FirstOrDefault(g => g.Name == w.Game) is not { } game) return;
        var play = game.Plays.FirstOrDefault(p => p.Player == w.Player);
        if (w.Parts.Length == 0) {
            if (play != null) game.Plays.Remove(play);
            return;
        }

        if (play == null) game.Plays.Add(play = new Play(w.Player));
        if (play.Show.Add(w.Ms, w.Parts, Time.unscaledTime)) play.At = Time.unscaledTime;
    }

    private static bool Find(Game game) {
        if (GameObject.Find(Root + game.Name) is not { } root) return false;
        game.Master = root.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == Master);
        if (game.Master == null) return false;
        // found again when its player went down and woke in this same room: nothing of the old room's is kept
        (game.Hidden, game.Told) = ([], false);
        game.Sheets.RemoveRange(1, game.Sheets.Count - 1);
        game.Own = root.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.name != Host && (r is SpriteRenderer || r.GetComponent<tk2dBaseSprite>())).ToArray();
        foreach (var part in game.Own) {
            if (!part.TryGetComponent<tk2dBaseSprite>(out var sprite)) continue;
            Sheet(game, sprite.Collection);
            if (!sprite.TryGetComponent<tk2dSpriteAnimator>(out var animator) || animator.Library == null) continue;
            foreach (var clip in animator.Library.clips) {
                foreach (var frame in clip.frames ?? []) Sheet(game, frame.spriteCollection);
            }
        }

        return true;
    }

    private static void Sheet(Game game, tk2dSpriteCollectionData? sheet) {
        if (sheet != null && !game.Sheets.Contains(sheet)) game.Sheets.Add(sheet);
    }

    private static void Tell(Game game, bool plays) {
        if (!plays && !game.Told || plays && Time.unscaledTime < game.NextTell) return;
        game.NextTell = Time.unscaledTime + FleaPicture.EveryS;
        game.Told = plays;
        if (HeroHides.Username?.Invoke() is not { } me) return;
        var parts = new List<Part>();
        for (var i = 0; plays && i < game.Own.Length; i++) {
            var own = game.Own[i];
            if (!own || !own.enabled || !own.gameObject.activeInHierarchy) continue;
            var (at, size, sheet, id) = (own.transform.position, own.transform.lossyScale, 0, 0);
            if (own.TryGetComponent<tk2dBaseSprite>(out var sprite)) {
                sheet = game.Sheets.IndexOf(sprite.Collection);
                if (sheet < 1) continue;
                (id, size) = (sprite.spriteId, Vector3.Scale(size, sprite.scale));
            }
            parts.Add(new Part(i, sheet, id, at.x, at.y, size.x, size.y, own.transform.eulerAngles.z));
        }

        var word = FleaPicture.Word(game.Name, (int) (Time.unscaledTime * 1000f), parts, me);
        if (parts.Count > game.Most) Debug.Log($"[BossRule] Flea game told: {game.Name}, {game.Most = parts.Count} sprites, {word.Length} letters");
        Send?.Invoke(Room, Prefix + word);
    }

    private static void Draw(Game game, bool plays) {
        game.Plays.RemoveAll(p => Time.unscaledTime - p.At > FleaPicture.GoneS);
        if (plays || game.Plays.Count == 0) {
            if (game.Picture != null) UnityEngine.Object.Destroy(game.Picture);
            game.Picture = null;
            game.Drawn.Clear();
            HideOwn(game, false);
            return;
        }

        if (game.Picture == null) {
            game.Drawn.Clear();
            game.Picture = new GameObject("Flea Picture");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(game.Picture, game.Master!.gameObject.scene);
            HideOwn(game, true);
            Debug.Log($"[BossRule] Flea game by the room: {game.Plays[0].Player}'s {game.Name}, {game.Own.Length} sprites, {game.Sheets.Count} sheets");
        }

        var parts = game.Plays[0].Show.At(Time.unscaledTime);
        foreach (var gone in game.Drawn.Where(d => parts.All(p => p.Index != d.Key)).ToList()) gone.Value.gameObject.SetActive(false);
        foreach (var part in parts) {
            if (part.Index >= game.Own.Length || part.Sheet >= game.Sheets.Count || !game.Own[part.Index]) continue;
            var (own, sheet) = (game.Own[part.Index], game.Sheets[part.Sheet]);
            if (sheet != null && part.Id >= sheet.Count) continue;
            if (!game.Drawn.TryGetValue(part.Index, out var drawn)) {
                var copy = new GameObject(own.name) { layer = own.gameObject.layer };
                copy.transform.SetParent(game.Picture.transform, false);
                if (sheet != null) tk2dSprite.AddComponent(copy, sheet, part.Id);
                else if (own is SpriteRenderer from) {
                    var s = copy.AddComponent<SpriteRenderer>();
                    (s.sprite, s.color, s.flipX, s.flipY, s.drawMode) = (from.sprite, from.color, from.flipX, from.flipY, from.drawMode);
                    if (s.drawMode != SpriteDrawMode.Simple) s.size = from.size;
                    s.sharedMaterials = from.sharedMaterials;
                } else continue;
                game.Drawn[part.Index] = drawn = copy.GetComponent<Renderer>();
                (drawn.sortingLayerID, drawn.sortingOrder) = (own.sortingLayerID, own.sortingOrder);
            }

            drawn.gameObject.SetActive(true);
            if (sheet != null && drawn.TryGetComponent<tk2dSprite>(out var sprite)) sprite.SetSprite(sheet, part.Id);
            drawn.transform.SetPositionAndRotation(new Vector3(part.X, part.Y, own.transform.position.z), Quaternion.Euler(0f, 0f, part.Turn));
            drawn.transform.localScale = new Vector3(part.ScaleX, part.ScaleY, 1f);
        }
    }

    /// <summary>This game's own of it drawn or not; what they are and do is left as it is.</summary>
    private static void HideOwn(Game game, bool hide) {
        if (hide == game.Hidden.Length > 0) return;
        if (hide) {
            var idle = game.Master!.FsmVariables.FindFsmGameObject("Scene Fleas")?.Value;
            game.Hidden = game.Master.GetComponentsInChildren<Renderer>(true).Where(r => r.name != Host)
                .Concat(idle != null ? idle.GetComponentsInChildren<Renderer>(true) : []).ToArray();
        }
        foreach (var part in game.Hidden) {
            if (part != null) part.forceRenderingOff = hide;
        }
        if (!hide) game.Hidden = [];
    }
}
