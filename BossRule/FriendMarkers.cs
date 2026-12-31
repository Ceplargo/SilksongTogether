using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using GlobalEnums;
using HarmonyLib;
using SSMP.Api.Client;
using UnityEngine;
using UnityEngine.UI;

namespace BossRule;

/// <summary>
/// (0.7.2) Finding friends: an arrow with the friend's name at the screen's edge toward a friend in this room who is out
/// of view, and toward the exit that leads to one in another room (FriendWay), with how many rooms away. Shown while the
/// game's own HUD is; a key turns it off and on, and the config file keeps that.
/// </summary>
internal class FriendMarkers : MonoBehaviour {
    private const float Margin = 0.07f, LookS = 0.5f;
    private static ConfigEntry<bool>? _show;
    private static ConfigEntry<KeyboardShortcut>? _key;
    private static FriendMarkers? _instance;
    private static readonly Dictionary<ushort, string> Rooms = new();

    private readonly Dictionary<ushort, Marker> _markers = new();
    private readonly List<(float, float)> _placed = new();  // this frame's
    private IClientApi _api = null!;
    private Func<bool> _connected = null!;
    private Dictionary<string, string[]> _doors = null!;
    private GameObject _canvas = null!;
    private Font? _font;
    private Sprite _arrow = null!;

    private sealed class Marker {
        public GameObject Object = null!;
        public RectTransform Arrow = null!;
        public Text Label = null!;
        public string Room = "";
        public TransitionPoint? Exit;
        public int Away;
        public float NextLook;
    }

    /// <summary>For checks, read from the drawn objects: "name|words|x|y|the arrow's angle" each, x and y in parts of the screen.</summary>
    public string Drawn => !_canvas.activeInHierarchy ? "" : string.Join("\n", _markers.Values.Where(m => m.Object.activeSelf).Select(m =>
        $"{m.Object.name}|{m.Label.text.Replace("\n", ", ")}|{m.Object.transform.position.x / Screen.width:F3}|{m.Object.transform.position.y / Screen.height:F3}|{m.Arrow.eulerAngles.z:F0}"));

    public static void Init(ConfigFile config) {
        _show = config.Bind("Friend markers", "Show", true,
            "Shows an arrow at the screen's edge toward each friend out of view, or toward the exit that leads to them");
        _key = config.Bind("Friend markers", "Key", new KeyboardShortcut(KeyCode.F8), "Turns the arrows off and on");
    }

    public static void Make(IClientApi api, Func<bool> connected) {
        if (_instance != null) return;
        var go = new GameObject("BossRule Friend Markers");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<FriendMarkers>();
        (_instance._api, _instance._connected) = (api, connected);
        using var stream = typeof(FriendMarkers).Assembly.GetManifestResourceStream("doors.txt")!;
        _instance._doors = FriendWay.Parse(new StreamReader(stream).ReadToEnd());
        var canvas = _instance._canvas = new GameObject("Canvas");
        canvas.transform.SetParent(go.transform);
        canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        _instance._arrow = ArrowSprite();
        api.ClientManager.DisconnectEvent += Rooms.Clear;
    }

    /// <summary>The server's word: the room a player is in.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin skips it
    public static void Told(ushort player, string room) => Rooms[player] = room;

    private void LateUpdate() {
        if (_connected() && _key!.Value.IsDown()) {
            _show!.Value = !_show.Value;
            _api.UiManager.ChatBox.AddMessage($"Friend markers {(_show.Value ? "on" : "off")}");
        }

        var game = GameManager.SilentInstance;
        var on = _connected() && _show!.Value && game != null && game.GameState == GameState.PLAYING && HudCanvas.IsVisible;
        if (_canvas.activeSelf != on) _canvas.SetActive(on);
        if (!on) return;
        var players = _api.ClientManager.Players;
        if (_markers.Count > players.Count) {  // one left
            foreach (var id in _markers.Keys.Where(id => players.All(p => p.Id != id)).ToList()) {
                Destroy(_markers[id].Object);
                _markers.Remove(id);
            }
        }

        _placed.Clear();
        foreach (var player in players) {
            if (!_markers.TryGetValue(player.Id, out var marker)) marker = _markers[player.Id] = NewMarker(player.Username);
            var at = GhostSights.Unseen(player.Id) || GhostSights.OnCamera(player.Id) ? null : Toward(player, marker, game!.sceneName);
            if (at == null) marker.Object.SetActive(false);
            else Point(marker, player.Username, at.Value, _placed);
        }
    }

    /// <summary>Where the marker points: the friend here, or the exit toward their room; null for no marker.</summary>
    private Vector3? Toward(IClientPlayer player, Marker marker, string here) {
        if (player.IsInLocalScene) {
            marker.Away = 0;
            marker.NextLook = 0f;
            return player.PlayerObject != null ? player.PlayerObject.transform.position : null;
        }

        if (!Rooms.TryGetValue(player.Id, out var room) || string.Equals(room, here, StringComparison.OrdinalIgnoreCase)) return null;
        if (Time.unscaledTime >= marker.NextLook || marker.Room != room) {
            (marker.NextLook, marker.Room) = (Time.unscaledTime + LookS, room);
            var exits = TransitionPoint.TransitionPoints.Where(t => t != null && t.isActiveAndEnabled && !t.isInactive).ToList();
            var way = FriendWay.Next(_doors, here, exits.Select(t => t.targetScene).Where(t => !string.IsNullOrEmpty(t)).Distinct().ToList(),
                room, PlayerData.instance.scenesVisited);
            var hero = HeroController.SilentInstance;
            marker.Exit = way == null || hero == null ? null : exits.Where(t => t.targetScene == way.Value.Exit)
                .OrderBy(t => Vector2.Distance(t.transform.position, hero.transform.position)).First();
            marker.Away = way?.Rooms ?? 0;
        }

        return marker.Exit != null ? marker.Exit.transform.position : null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin skips it
    private static void Point(Marker marker, string name, Vector3 at, List<(float, float)> placed) {
        var camera = GameCameras.instance.mainCamera;
        var seen = camera.WorldToViewportPoint(at);
        var (x, y, inView) = FriendWay.Edge(seen.x, seen.y, Margin);
        var shown = marker.Away > 0 || !inView;  // a friend in view has their name over them
        marker.Object.SetActive(shown);
        if (!shown) return;
        (x, y) = FriendWay.Clear(x, y, placed);
        placed.Add((x, y));
        marker.Object.transform.position = camera.ViewportToScreenPoint(new Vector3(x, y, 0f));
        var way = new Vector2((seen.x - 0.5f) * camera.pixelWidth, (seen.y - 0.5f) * camera.pixelHeight);
        marker.Arrow.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
        var words = marker.Away == 0 ? name : $"{name}\n{(marker.Away == 1 ? "next room" : $"{marker.Away} rooms away")}";
        if (marker.Label.text != words) marker.Label.text = words;
        // the words on the arrow's inner side, so neither leaves the screen
        marker.Label.rectTransform.anchoredPosition = new Vector2(x > 0.8f ? -50f : x < 0.2f ? 50f : 0f, y > 0.5f ? -55f : 55f);
    }

    private Marker NewMarker(string name) {
        if (_font == null) _font = Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f => f.name == "Perpetua"); // SSMP's own
        var marker = new Marker { Object = new GameObject(name, typeof(RectTransform)) };
        marker.Object.transform.SetParent(_canvas.transform, false);
        var arrow = new GameObject("Arrow").AddComponent<Image>();
        (arrow.sprite, arrow.raycastTarget) = (_arrow, false);
        marker.Arrow = arrow.rectTransform;
        marker.Arrow.SetParent(marker.Object.transform, false);
        marker.Arrow.sizeDelta = new Vector2(44f, 44f);
        marker.Label = new GameObject("Name").AddComponent<Text>();
        (marker.Label.font, marker.Label.fontSize, marker.Label.alignment) = (_font, 32, TextAnchor.MiddleCenter);
        (marker.Label.horizontalOverflow, marker.Label.verticalOverflow) = (HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
        marker.Label.raycastTarget = false;
        marker.Label.gameObject.AddComponent<Outline>().effectColor = Color.black;
        marker.Label.rectTransform.SetParent(marker.Object.transform, false);
        return marker;
    }

    /// <summary>A white arrowhead pointing right, with a dark rim so it shows on bright rooms.</summary>
    private static Sprite ArrowSprite() {
        const int n = 64;
        var picture = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (var x = 0; x < n; x++) {
            for (var y = 0; y < n; y++) {
                var inside = (n - 1 - x) * 0.45f - Mathf.Abs(y - (n - 1) / 2f);          // the two long sides
                inside = Mathf.Min(inside, x - (n - 1 - 2f * Mathf.Abs(y - (n - 1) / 2f)) * 0.3f);  // the notch behind
                picture.SetPixel(x, y, inside < 0f ? Color.clear : inside < 3.5f ? new Color(0f, 0f, 0f, 0.8f) : Color.white);
            }
        }

        picture.Apply();
        return Sprite.Create(picture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
