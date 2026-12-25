using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.2, NOTES 3460) The pure part of the Flea Festival's games on the other screens: what a player's game tells of
/// the sprites it draws, ten times a second, and which of them another game draws when. Unity-free, so BossRule.Tests
/// compiles it.
/// </summary>
internal static class FleaPicture {
    /// <summary>One drawn sprite: its place in the game's list, its sheet and picture there, where, how large, turned.</summary>
    public readonly record struct Part(int Index, int Sheet, int Id, float X, float Y, float ScaleX, float ScaleY, float Turn);

    /// <summary>No word for this long: the player is out of the game, out of the room, down or gone.</summary>
    public const float GoneS = 1.2f;
    public const float EveryS = 0.1f;
    /// <summary>Drawn this far behind the word, so there are mostly two to go between.</summary>
    public const float BehindS = 0.15f;
    /// <summary>Further than this between two words is a new place, not a flight.</summary>
    public const float JumpU = 5f;

    /// <summary>Whether a game's master control says it is on, from the fade in to the fade out.</summary>
    public static bool Plays(string? master) => master is not (null or "" or "Init" or "Inactive");

    /// <summary>The room word: the game, the teller's clock, the sprites, the player (last: a username may hold "|").</summary>
    public static string Word(string game, int ms, IEnumerable<Part> parts, string player) => string.Join("|", game,
        ms.ToString(CultureInfo.InvariantCulture),
        string.Join(";", parts.Select(p => string.Join(",", new[] {
            p.Index, p.Sheet, p.Id, Cents(p.X), Cents(p.Y), Cents(p.ScaleX), Cents(p.ScaleY), (int) Math.Round(p.Turn)
        }.Select(n => n.ToString(CultureInfo.InvariantCulture))))), player);

    private static int Cents(float value) => (int) Math.Round(value * 100f);

    public static (string Game, int Ms, Part[] Parts, string Player)? Parse(string word) {
        if (word.Split(['|'], 4) is not [var game, var at, var list, var player] || !Int(at, out var ms)) return null;
        var parts = new List<Part>();
        foreach (var text in list.Split([';'], StringSplitOptions.RemoveEmptyEntries)) {
            var n = new List<int>();
            foreach (var field in text.Split(',')) {
                if (!Int(field, out var value)) return null;
                n.Add(value);
            }

            if (n.Count != 8 || n[0] < 0 || n[1] < 0 || n[2] < 0) return null;
            parts.Add(new Part(n[0], n[1], n[2], n[3] / 100f, n[4] / 100f, n[5] / 100f, n[6] / 100f, n[7]));
        }

        return (game, ms, parts.ToArray(), player);
    }

    private static bool Int(string text, out int value) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    /// <summary>One player's words, drawn a little behind them and between them, on the teller's clock.</summary>
    public sealed class Show {
        private readonly List<(float T, Part[] Parts)> _words = [];
        private float _behind = float.PositiveInfinity;  // this game's clock less the teller's, by the quickest word

        /// <summary>Whether the word was taken: one that came after a later one is not.</summary>
        public bool Add(int ms, Part[] parts, float now) {
            var t = ms / 1000f;
            if (_words.Count > 0 && t <= _words[^1].T) return false;
            _behind = Math.Min(_behind, now - t);
            _words.Add((t, parts));
            return true;
        }

        public Part[] At(float now) {
            var t = now - _behind - BehindS;
            while (_words.Count > 1 && _words[1].T <= t) _words.RemoveAt(0);
            if (_words.Count == 0) return [];
            var (from, parts) = _words[0];
            if (_words.Count == 1 || t <= from) return parts;
            var (to, next) = _words[1];
            var share = (t - from) / (to - from);
            return parts.Select(p => {
                foreach (var n in next) {
                    if (n.Index != p.Index) continue;
                    if (Math.Abs(n.X - p.X) > JumpU || Math.Abs(n.Y - p.Y) > JumpU) return p;
                    return p with { X = p.X + (n.X - p.X) * share, Y = p.Y + (n.Y - p.Y) * share };
                }

                return p;
            }).ToArray();
        }
    }
}
