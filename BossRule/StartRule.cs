using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BossRule;

/// <summary>One state of a room's script, as StartRule reads it.</summary>
internal sealed record StartState(string Name, IReadOnlyList<string> Actions, IReadOnlyList<string> To, IReadOnlyList<string> Writes,
    IReadOnlyList<string> Reads, bool OwnOnly = true) {
    /// <summary>Whether the line-up may enter it: every action in it is on the list, and what moves, animates or
    /// switches talk does it to the script's own object (OwnOnly).</summary>
    public bool Calm => OwnOnly && Actions.All(StartRule.Allowed.Contains);
}

/// <summary>
/// (0.7.4, NOTES 4160) The pure part of the lined-up starts: which states of a script a player who comes in may be put
/// into, and which of its variables go with them.
/// </summary>
internal static class StartRule {
    private const string Waits = "Wait WaitRandom RandomWait WaitBool NextFrameEvent BoolTestDelayV2";

    /// <summary>What moves or animates an object: only its own, or a part of it.</summary>
    public static readonly HashSet<string> Moves = Names(
        "Tk2dPlayAnimation Tk2dPlayAnimationWithEvents Tk2dPlayAnimationWithEventsV2 Tk2dPlayAnimationWait Tk2dPlayAnimationWaitV2",
        "Tk2dPlayFrame Tk2dWatchAnimationEvents Tk2dWatchAnimationEventsV3 AnimatorPlayStateWait",
        "SetVelocity2d SetVelocityByScale DecelerateV2 Decelerate DecelerateXY AccelerateToX AccelerateToY AddForce2dAsAngle IdleBuzzV3",
        "SetRotation Rotate Translate SetPosition SetPosition2D SetPositionToObject2D ObjectJitterLocal ObjectJitterOnRender",
        "AnimateRotationTo AnimateYPositionTo AnimateXPositionTo AnimatePositionTo AnimatePositionBy",
        "FlipScale FlipScaleOnExit StopWalkerV2 FaceObjectV3 FaceObjectV4 FaceObjectV5");

    /// <summary>What plays a sound once as its state is entered: not played again by a line-up.</summary>
    public static readonly HashSet<string> Sounds = Names(
        "PlayAudioEvent PlayAudioEventRandom PlayAudioEventV2 PlayRandomAudioClipTable PlayRandomAudioClipTableV2",
        "PlayRandomAudioClipTableV3 AudioPlayRandomVoice AudioPlayRandomVoiceFromTable AudioPlayRandomVoiceFromTableV2",
        "AudioPlayerOneShotSingle AudioPlayRandom AudioPlaySimple");

    private static readonly HashSet<string> OnlyReads = Names("BoolTest BoolTestMulti BoolTestDelayV2 FloatCompare FloatSignTest IntCompare IntSwitch");

    /// <summary>What reads, compares or chooses.</summary>
    private static readonly HashSet<string> Tests = Names(
        "FloatCompare FloatSignTest FloatTestToBool FloatSignToBool FloatInRange IntCompare IntCompareToBool IntSwitch IntTestToBool",
        "BoolTest BoolTestMulti BoolTestToObject BoolTestToGameObject BoolAllTrue BoolAnyTrue BoolNoneTrue BoolTestDelayV2",
        "CheckXPosition CheckYPosition CheckTargetDirection CheckPassedTarget CheckTrackTriggerCount CheckTrackTriggerCountV2",
        "CheckHeroPerformanceRegion CheckHeroPerformanceRegionV2 CheckAlertRange CheckAlertRangeByName GetIsInteractionQueued Trigger2dEvent",
        "SendRandomEvent SendRandomEventV2 SendRandomEventV4 SendRandomEventFair");

    /// <summary>Every action a line-up may start. A list of what is allowed: an action not on it (a save value, talk, a
    /// hero, an item, a spawn, the camera, damage, another script, or one nobody has looked at) keeps its state out.</summary>
    public static readonly HashSet<string> Allowed = new(Moves.Concat(Sounds).Concat(Tests).Concat(Names(Waits,
        "RandomFloat RandomInt RandomFloatEither RandomlyFlipFloat FloatAddRandom SelectRandomFloat RandomVector3 SelectRandomString",
        "SetFloatValue SetBoolValue SetIntValue SetStringValue SetVector3XYZ FloatOperator FloatAdd FloatSubtract FloatMultiply",
        "FloatMultiplyV2 FloatClamp FloatSign IntAdd IntAddV2 IntOperator BoolFlip BoolOperator EaseFloat",
        "GetPosition GetPosition2D GetPosition2d GetScale GetRotation GetVelocity2d GetSpeed2d GetOwner GetAngleToTarget2D",
        "AudioPlayInState SetRandomAudioClipFromTable GetRandomAudioClipFromTable",
        "ActivateInteractible")));  // only its own (OwnTalk), and not while a player is at it (InHand)

    /// <summary>The states a line-up may put a script into: those in a ring of calm states with a wait and a pick in it.</summary>
    public static HashSet<string> Ring(IReadOnlyList<StartState> states) {
        var calm = states.Where(s => s.Calm).ToDictionary(s => s.Name);
        var reach = calm.Keys.ToDictionary(name => name, name => {
            var seen = new HashSet<string>();
            var next = new Stack<string>([name]);
            while (next.Count > 0) {
                foreach (var to in calm[next.Pop()].To) {
                    if (calm.ContainsKey(to) && seen.Add(to)) next.Push(to);
                }
            }

            return seen;
        });
        return [.. calm.Keys.Where(name => {
            var ring = reach[name].Where(other => reach[other].Contains(name)).SelectMany(other => calm[other].Actions).ToList();
            return ring.Any(a => a.Contains("Random")) && ring.Any(a => a.Contains("Wait") || a.StartsWith("Ease") ||
                a.StartsWith("Tk2dPlayAnimationWithEvents") || a.StartsWith("Tk2dWatchAnimationEvents"));
        })];
    }

    /// <summary>The variables sent and set: those the ring's states write and no other state does. And those that stay each
    /// game's own though a ring state reads them (a "met" flag): a script is left alone if the games differ in one.</summary>
    public static (List<string> Sent, List<string> Own) Variables(IReadOnlyList<StartState> states, ICollection<string> ring) {
        var inside = states.Where(s => ring.Contains(s.Name)).ToList();
        var outside = states.Where(s => !s.Calm).SelectMany(s => s.Writes).ToHashSet();
        var writes = inside.SelectMany(s => s.Writes).Distinct().ToList();
        return ([.. writes.Where(v => !outside.Contains(v)).OrderBy(v => v, StringComparer.Ordinal)],
            [.. inside.SelectMany(s => s.Reads).Distinct().Where(outside.Contains).OrderBy(v => v, StringComparer.Ordinal)]);
    }

    /// <summary>Whether an action writes a variable, and whether it reads it. variable: PlayMaker marks the field as one that
    /// takes a variable only, which is a result, or something looked at (OnlyReads), or both.</summary>
    public static (bool Writes, bool Reads) Uses(string action, string field, bool variable) {
        if (!variable) return field.StartsWith("store") ? (true, false) : (false, true);
        if (OnlyReads.Contains(action)) return (false, true);
        return (true, !(field.StartsWith("store", StringComparison.OrdinalIgnoreCase) || action.StartsWith("Get") || action == "EaseFloat" ||
            field.EndsWith("Bool") && action.StartsWith("Check")));
    }

    /// <summary>What a state's actions, in order, write and read. What one reads after an earlier one wrote it is the
    /// state's own work, not something it goes by.</summary>
    public static (List<string> Writes, List<string> Reads) InOrder(IEnumerable<(string Name, bool Writes, bool Reads)> uses) {
        List<string> written = [], read = [];
        foreach (var (name, writes, reads) in uses) {
            if (reads && !written.Contains(name)) read.Add(name);
            if (writes && !written.Contains(name)) written.Add(name);
        }

        return (written, read);
    }

    /// <summary>Whether a switch for talk (ActivateInteractible) reaches the script's own only: its object, a part of it or
    /// what it is a part of. up: an object's parent. More than one reached is somebody else's too.</summary>
    public static bool OwnTalk<T>(T on, IReadOnlyCollection<T> reached, Func<T, T?> up) where T : class {
        return reached.Count == 0 || reached.Count == 1 && (Above(on, reached.First()) || Above(reached.First(), on));

        bool Above(T one, T other) {
            for (T? at = one; at != null; at = up(at)) {
                if (at.Equals(other)) return true;
            }

            return false;
        }
    }

    /// <summary>Whether a player is at it: a talk queued (switching talk on would open it), open, or its prompt up.</summary>
    public static bool InHand(bool queued, bool used, bool prompt) => queued || used || prompt;

    private static HashSet<string> Names(params string[] lists) => [.. lists.SelectMany(l => l.Split(' '))];
}

/// <summary>Where one script stands in the game that runs the room, in a room word for a player who came in.</summary>
internal sealed class StartWord(string asker, int script, string state) {
    public const string Tell = "Starts: ";

    /// <summary>A longer word would not fit its packet (1400 bytes): not sent, so that script keeps its own start.</summary>
    public const int Longest = 1200;

    public string Asker => asker;
    public int Script => script;
    public string State => state;

    /// <summary>What stands where, by a short name of a kind and a name: "v:Time" and its value.</summary>
    public readonly Dictionary<string, string> Values = [];

    public string Text() => string.Join("\t", new[] { Tell + asker, script.ToString("x", CultureInfo.InvariantCulture), state }
        .Concat(Values.Select(v => v.Key + "=" + v.Value)));

    /// <summary>Null for any other text.</summary>
    public static StartWord? Read(string text) {
        var parts = text.Split('\t');
        if (parts.Length < 3 || !parts[0].StartsWith(Tell) ||
            !int.TryParse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var script)) return null;
        var word = new StartWord(parts[0].Substring(Tell.Length), script, parts[2]);
        foreach (var part in parts.Skip(3)) {
            var at = part.LastIndexOf('=');
            if (at < 0) return null;
            word.Values[part.Substring(0, at)] = part.Substring(at + 1);
        }

        return word;
    }

    /// <summary>Whether two games' values are the same: a number each game worked out itself may be off by a hair.</summary>
    public static bool Alike(string a, string b) => a == b ||
        Floats(a) is { } mine && Floats(b) is { } theirs && mine.Length == theirs.Length && !mine.Where((n, i) => !(Math.Abs(n - theirs[i]) < 0.01f)).Any();

    public static string Number(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    public static string Numbers(params float[] values) => string.Join(",", values.Select(Number));

    /// <summary>Null when it holds something else than numbers.</summary>
    public static float[]? Floats(string text) {
        if (text == "") return [];
        var parts = text.Split(',');
        var values = new float[parts.Length];
        for (var i = 0; i < parts.Length; i++) {
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])) return null;
        }

        return values;
    }
}
