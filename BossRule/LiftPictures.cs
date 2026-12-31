using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 looks, S44) The game side of <see cref="LiftPicture"/>: while this game's hero is on a lift, the room is told
/// where it is; for another player on one this game draws a picture of its own lift there, made of its sprites and
/// chains alone, so with nothing solid and nothing that hurts. Its own lift is not drawn while the picture is on
/// camera, unless this player is on it or in its way: then both are (0.7.4), each under who uses it. A player dead for
/// good uses none: their hidden hero only stands where the player they watch does.
/// </summary>
internal static class LiftPictures {
    public const string Prefix = "Lift:";
    private const string Picture = "Lift Picture";
    private const float LookEvery = 0.25f, EaseS = 0.1f, SnapU = 4f;

    /// <summary>Sends a room word to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private sealed class Lift(string path) {
        public readonly string Path = path;
        public Transform? Own;
        public float Y, Speed, ToldY, ToldSpeed, ToldAt;
        public bool ToldMoving;
        public float MovedAt = float.NegativeInfinity;
        // by its rider, in the order they set off: the first is drawn
        public readonly List<Ride> Rides = [];
        public GameObject? Picture;
        public SpriteRenderer[] Sprites = [];
        public Renderer[] Hidden = [];
    }

    private sealed class Ride(string player) {
        public readonly string Player = player;
        public float Y, Speed, At, Off;
        public float Now => LiftPicture.At(Y, Speed, Time.unscaledTime - At);
    }

    private static string? _room;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _room = null;

    private static Lift[] _lifts = [];
    private static float _nextLook, _dtBefore;

    /// <summary>Once per frame: this game's ridden lift told to the room, and the others' drawn.</summary>
    public static void Tick() {
        var room = GameManager.SilentInstance?.sceneName;
        if (room != _room) {  // the pictures went with the room
            _room = room;
            _lifts = room != null && LiftPicture.Lifts.TryGetValue(room, out var paths) ? paths.Select(p => new Lift(p)).ToArray() : [];
            _nextLook = 0f;
        }

        if (_lifts.Length == 0 || HeroController.SilentInstance is not { } hero) return;
        var look = Time.unscaledTime >= _nextLook;
        if (look) _nextLook = Time.unscaledTime + LookEvery;
        foreach (var lift in _lifts) {
            if (lift.Own == null) {
                if (!look || GameObject.Find(lift.Path) is not { } found) continue;
                lift.Own = found.transform;
                lift.Y = lift.Own.position.y;
            }

            var from = lift.Own.position;
            var to = hero.transform.position - from;
            Tell(lift, room!, from.y, !Ghosts.Here && LiftPicture.On(to.x, to.y));
            Draw(lift, !Ghosts.Here && LiftPicture.InUse(to.x, to.y, Time.unscaledTime - lift.MovedAt < LookEvery));
        }
        _dtBefore = Time.unscaledDeltaTime;
    }

    /// <summary>Another player is on their lift: where it is, and its speed.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // lift_picture's twin skips it
    public static void Echo(string word) {
        if (LiftPicture.Parse(word) is not { } w || _lifts.FirstOrDefault(l => l.Path == w.Path) is not { } lift) return;
        var ride = lift.Rides.FirstOrDefault(r => r.Player == w.Player);
        if (ride == null) lift.Rides.Add(ride = new Ride(w.Player) { Y = w.Y });
        else ride.Off += ride.Now - w.Y;  // eased to the new word, from where it is drawn
        if (Mathf.Abs(ride.Off) > SnapU) ride.Off = 0f;
        (ride.Y, ride.Speed, ride.At) = (w.Y, w.Speed, Time.unscaledTime);
    }

    private static void Tell(Lift lift, string room, float y, bool on) {
        var step = Mathf.Abs(y - lift.Y) > 0.001f ? y - lift.Y : 0f;
        var moves = step != 0f;
        lift.Speed = LiftPicture.Speed(lift.Speed, step, Time.unscaledDeltaTime, _dtBefore);
        lift.Y = y;
        if (moves) lift.MovedAt = Time.unscaledTime;
        var since = Time.unscaledTime - lift.ToldAt;
        if (!on || !LiftPicture.Tells(moves, lift.ToldMoving, since,
                y - LiftPicture.At(lift.ToldY, lift.ToldSpeed, since))) return;
        (lift.ToldY, lift.ToldSpeed, lift.ToldAt, lift.ToldMoving) = (y, lift.Speed, Time.unscaledTime, moves);
        if (HeroHides.Username?.Invoke() is { } me) Send?.Invoke(room, Prefix + LiftPicture.Word(lift.Path, y, lift.Speed, me));
    }

    private static void Draw(Lift lift, bool inUse) {
        lift.Rides.RemoveAll(r => Time.unscaledTime - r.At > LiftPicture.GoneS);
        if (lift.Rides.Count == 0) {
            if (lift.Picture != null) UnityEngine.Object.Destroy(lift.Picture);
            lift.Picture = null;
            HideOwn(lift, false);
            return;
        }

        var ride = lift.Rides[0];
        ride.Off *= Mathf.Exp(-Time.unscaledDeltaTime / EaseS);
        var y = ride.Now + ride.Off;
        if (lift.Picture == null) Make(lift);
        var at = lift.Own!.position;
        lift.Picture!.transform.position = new Vector3(at.x, y, at.z);
        var shows = LiftPicture.Shows(inUse, Mathf.Abs(y - at.y), ShowsBoth());
        lift.Picture.SetActive(shows);
        HideOwn(lift, LiftPicture.HidesOwn(inUse, shows) && HidesOwn() && lift.Sprites.Any(s => s.isVisible));
    }

    /// <summary>The own lift drawn or not; its colliders and its control are left as they are.</summary>
    private static void HideOwn(Lift lift, bool hide) {
        if (hide == lift.Hidden.Length > 0) return;
        if (hide) lift.Hidden = lift.Own!.GetComponentsInChildren<Renderer>(true);
        foreach (var part in lift.Hidden) {
            if (part != null) part.forceRenderingOff = hide;
        }
        if (!hide) lift.Hidden = [];
    }

    /// <summary>Not inlined: lift_picture+two switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HidesOwn() => true;

    /// <summary>(0.7.4) Not inlined: lift_picture+both switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ShowsBoth() => true;

    /// <summary>A copy of the lift's drawn sprites and chain meshes, part by part: nothing else of it comes along.</summary>
    private static void Make(Lift lift) {
        var picture = lift.Picture = new GameObject(Picture);
        picture.transform.position = lift.Own!.position;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(picture, lift.Own.gameObject.scene);
        foreach (var part in lift.Own.GetComponentsInChildren<Renderer>()) {
            if (!part.enabled || part is not (SpriteRenderer or MeshRenderer)) continue;
            var copy = new GameObject(part.name) { layer = part.gameObject.layer };
            copy.transform.SetPositionAndRotation(part.transform.position, part.transform.rotation);
            copy.transform.localScale = part.transform.lossyScale;
            copy.transform.SetParent(picture.transform, true);
            Renderer drawn;
            if (part is SpriteRenderer sprite) {
                var s = copy.AddComponent<SpriteRenderer>();
                (s.sprite, s.color, s.flipX, s.flipY, s.drawMode) = (sprite.sprite, sprite.color, sprite.flipX, sprite.flipY, sprite.drawMode);
                if (s.drawMode != SpriteDrawMode.Simple) s.size = sprite.size;
                drawn = s;
            } else {
                copy.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                drawn = copy.AddComponent<MeshRenderer>();
            }

            drawn.sharedMaterials = part.sharedMaterials;
            (drawn.sortingLayerID, drawn.sortingOrder) = (part.sortingLayerID, part.sortingOrder);
            var block = new MaterialPropertyBlock();
            part.GetPropertyBlock(block);
            drawn.SetPropertyBlock(block);
        }

        lift.Sprites = picture.GetComponentsInChildren<SpriteRenderer>();
        Debug.Log($"[BossRule] Lift by the room: {lift.Rides[0].Player}'s {lift.Path}, a picture of {lift.Sprites.Length} sprites");
    }
}
