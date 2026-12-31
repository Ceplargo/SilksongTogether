using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4160) A room's scripts that go round by themselves (somebody who walks to and fro, a sack that drifts)
/// begin in each game as it loads the room, so with the same picks (SharedPicks) they still did the same thing seconds
/// apart. The game that runs the room tells a player who comes in where each of them stands, and that player's game puts
/// its own there, once, in the first seconds after its room loaded. Only between the calm states StartRule names; a
/// script that is anywhere else in either game is left alone.
/// </summary>
internal static class SharedStarts {
    /// <summary>The switch its twin turns off: each script keeps the start its own game gave it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StartsAlike() => true;

    /// <summary>A word later than this after the room loaded is dropped: the player has seen the script by then.</summary>
    private const float Within = 3f;

    /// <summary>A longer way than this is a word held up on the network, not its time.</summary>
    private const float LongestWay = 0.25f;

    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    private static readonly string[] Targets = ["gameObject", "ObjectA", "objectA", "GameObject", "target"];
    private static readonly Dictionary<Type, FieldInfo[]> Running = [];
    private static readonly HashSet<int> Done = [];
    private static readonly Dictionary<int, Script> Scripts = [];
    private static readonly HashSet<PlayMakerFSM> Seen = [];
    private static Queue<PlayMakerFSM>? _ahead;
    private static bool _all;
    private static float _loaded;

    /// <summary>The room has set itself up by then: what its scripts name is there to be read.</summary>
    private const float SetUp = 1f;

    /// <summary>What reading ahead takes of a frame, in seconds.</summary>
    private const float AFrame = 0.001f;

    private sealed record Script(PlayMakerFSM On, HashSet<string> Ring, List<string> Sent, List<string> Own, List<Transform> Parts,
        List<InteractableBase> Talks);

    public static void NewRoom() {
        Done.Clear();
        Scripts.Clear();
        Seen.Clear();
        (_ahead, _all) = (null, false);
        _loaded = Time.unscaledTime;
    }

    /// <summary>
    /// Once per frame in the game that runs the room: its scripts read a few at a time after the room loaded. Read as a
    /// friend walked in, they took up to 47 ms of one frame of the player who may be fighting there.
    /// </summary>
    public static void ReadAhead() {
        if (!Ahead() || _ahead is { Count: 0 } || Time.unscaledTime - _loaded < SetUp || !StartsAlike()) return;
        _ahead ??= new Queue<PlayMakerFSM>(RoomScan.All<PlayMakerFSM>());
        var until = Time.realtimeSinceStartup + AFrame;
        while (_ahead.Count > 0 && Time.realtimeSinceStartup < until) Take(_ahead.Dequeue());
    }

    /// <summary>Not inlined: probe_start_frames reads them all at the first word again, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Ahead() => true;

    /// <summary>In the game that runs the room: where each script stands, for a player who came in.</summary>
    public static IEnumerable<string> Tell(string asker) {
        if (!StartsAlike()) yield break;
        foreach (var (id, script) in Find()) {
            var fsm = script.On.Fsm;
            if (!Stands(script)) continue;
            var word = new StartWord(asker, id, fsm.ActiveStateName);
            Write(word, script);
            var text = word.Text();
            if (text.Length <= StartWord.Longest) yield return text;
            else Debug.Log($"[BossRule] (coop) Start of {script.On.name} not sent: {text.Length} characters");
        }
    }

    /// <summary>Such a word, in a game that came in; false for any other text.</summary>
    public static bool Heard(string text, string? me, float asked) {
        if (!text.StartsWith(StartWord.Tell)) return false;
        if (!StartsAlike() || StartWord.Read(text) is not { } word || word.Asker != me || Time.unscaledTime - _loaded > Within ||
            !(_all ? Scripts : Find()).TryGetValue(word.Script, out var script) || !Done.Add(word.Script)) return true;
        var other = script.Own.Find(v => !word.Values.TryGetValue("o:" + v, out var theirs) || !StartWord.Alike(theirs, Own(script, v)));
        var inHand = script.Talks.Any(t => t != null && StartRule.InHand(t.IsQueued, InteractManager.BlockingInteractable == t, t.isShowingInteraction));
        if (inHand || other != null || !Stands(script) || !script.Ring.Contains(word.State)) {
            Debug.Log($"[BossRule] (coop) Start of {script.On.name} left alone: {script.On.Fsm.ActiveStateName} here, {word.State} there" +
                      (other != null ? $", {other} {Own(script, other)} here, {(word.Values.TryGetValue("o:" + other, out var told) ? told : "untold")} there" : "") + (inHand ? ", a player is at it" : ""));
            return true;
        }

        Set(word, script, Mathf.Clamp((Time.unscaledTime - asked) / 2, 0f, LongestWay));
        return true;
    }

    private static string Own(Script script, string name) => Value(script.On.Fsm.Variables.GetVariable(name)) ?? "";

    private static bool Stands(Script script) => script.On != null && script.On.isActiveAndEnabled && script.On.Fsm.ActiveStateName is { } state &&
        script.Ring.Contains(state) && !SharedPicks.Copied(script.On.transform);

    // every script of the room, those not read yet read now (one that came up since)
    private static Dictionary<int, Script> Find() {
        foreach (var on in RoomScan.All<PlayMakerFSM>()) Take(on);
        _all = true;
        return Scripts;
    }

    private static void Take(PlayMakerFSM on) {
        if (on == null || !Seen.Add(on)) return;
        // the cheap question first: most scripts pick nothing
        var picks = on.FsmStates.SelectMany(s => s.Actions).FirstOrDefault(SharedPicks.Is);
        if (picks == null || OwnClocks.KindOf(on.gameObject.name, on.FsmName) != OwnClocks.Kind.None ||
            SharedPicks.ScriptKey(on) is not { } id || Attack(on.transform)) return;
        var states = on.FsmStates.Select(s => Read(on, s)).ToList();
        var ring = StartRule.Ring(states);
        if (ring.Count == 0) return;
        var (sent, own) = StartRule.Variables(states, ring);
        var parts = on.FsmStates.Where(s => ring.Contains(s.Name)).SelectMany(s => s.Actions)
            .Where(a => a.Enabled && StartRule.Moves.Contains(a.GetType().Name)).Select(a => Target(on, a)!.transform)
            .Prepend(on.transform).Distinct().ToList();
        var talks = on.FsmStates.Where(s => ring.Contains(s.Name)).SelectMany(s => s.Actions).OfType<ActivateInteractible>()
            .Where(a => a.Enabled).SelectMany(a => Talks(on, a)!).Distinct().ToList();
        Scripts[id] = new Script(on, ring, sent, own, parts, talks);
    }

    // a boss's or a fight's own hazard (Grand Mother Silk's spike floors)
    private static bool Attack(Transform on) => on.GetComponentsInParent<Transform>(true).Any(t => t.name.StartsWith("Boss Scene") ||
        t.name.StartsWith("Battle Scene")) && on.GetComponentInChildren<DamageHero>(true) != null;

    private static StartState Read(PlayMakerFSM on, FsmState state) {
        var actions = state.Actions.Where(a => a.Enabled).ToList();
        // an action's reads before its writes: it may name one variable for both (SetFloatValue)
        var (writes, reads) = StartRule.InOrder(actions.SelectMany(action => Variables(on, action)
            .Select(v => (v.Name, StartRule.Uses(action.GetType().Name, v.Field, v.Variable)))
            .Select(u => (u.Name, u.Item2.Writes, u.Item2.Reads)).OrderBy(u => u.Writes && !u.Reads)));
        return new StartState(state.Name, [.. actions.Select(a => a.GetType().Name)], [.. state.Transitions.Select(t => t.ToState)], writes, reads,
            // != null too: an object the room destroyed meanwhile is still a reference (Hang_04, NOTES 4378)
            actions.Where(a => StartRule.Moves.Contains(a.GetType().Name)).All(a =>
                Target(on, a) is { } it && it != null && it.transform.IsChildOf(on.transform) && it.GetComponent<HeroController>() == null) &&
            actions.OfType<ActivateInteractible>().All(a =>
                Talks(on, a) is { } all && StartRule.OwnTalk(on.transform, [.. all.Select(t => t.transform)], t => t.parent)));
    }

    // what a switch for talk reaches, or null when its object isn't there (yet)
    private static InteractableBase[]? Talks(PlayMakerFSM on, ActivateInteractible action) => on.Fsm.GetOwnerDefaultTarget(action.Target) is not { } it || it == null
        ? null : action.UseChildren.Value ? it.GetComponentsInChildren<InteractableBase>() : it.GetComponents<InteractableBase>().Take(1).ToArray();

    // the script's own variables an action names, by which field, and whether that takes a variable only
    private static IEnumerable<(string Name, string Field, bool Variable)> Variables(PlayMakerFSM on, FsmStateAction action) {
        foreach (var field in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public)) {
            var variable = field.GetCustomAttributes<UIHintAttribute>().Any(h => h.Hint == UIHint.Variable);
            var named = field.GetValue(action) switch {
                FsmVar v => [v.NamedVar],
                NamedVariable v => [v],
                NamedVariable[] all => all,
                _ => (NamedVariable?[]) [],
            };
            foreach (var one in named) {
                if (one is { UseVariable: true, Name: { Length: > 0 } name } && ReferenceEquals(on.Fsm.Variables.GetVariable(name), one)) yield return (name, field.Name, variable);
            }
        }
    }

    private static GameObject? Target(PlayMakerFSM on, FsmStateAction action) => Targets
        .Select(name => action.GetType().GetField(name)?.GetValue(action)).OfType<FsmOwnerDefault>().Select(on.Fsm.GetOwnerDefaultTarget)
        .FirstOrDefault();

    private static void Write(StartWord word, Script script) {
        var fsm = script.On.Fsm;
        foreach (var name in script.Sent) {
            if (Value(fsm.Variables.GetVariable(name)) is { } value) word.Values["v:" + name] = value;
        }

        foreach (var name in script.Own) word.Values["o:" + name] = Value(fsm.Variables.GetVariable(name)) ?? "";
        foreach (var (key, times) in SharedPicks.Made(script.On)) word.Values[$"c:{key:x}"] = times.ToString();
        for (var i = 0; i < script.Parts.Count; i++) {
            var (at, turned, size) = (script.Parts[i].localPosition, script.Parts[i].localEulerAngles, script.Parts[i].localScale);
            word.Values["t:" + i] = StartWord.Numbers(at.x, at.y, at.z, turned.z, size.x, size.y);
        }

        for (var i = 0; i < script.Talks.Count; i++) word.Values["k:" + i] = Talk(script.Talks[i]);
        if (script.On.GetComponent<Rigidbody2D>() is { } body) {
            word.Values["b"] = StartWord.Numbers(body.linearVelocity.x, body.linearVelocity.y, body.angularVelocity);
        }

        if (script.On.GetComponent<tk2dSpriteAnimator>() is { CurrentClip: { } clip } animator) word.Values["a:" + clip.name] = animator.CurrentFrame.ToString();
        foreach (var (key, action) in Kept(script)) {
            if (action.State != fsm.ActiveState ? !Remembers(action) : !action.Enabled || action.Finished && !Remembers(action)) continue;
            foreach (var field in RunningOf(action.GetType())) {
                if (Raw(field, action) is { } value) word.Values[key + field.Name] = value;
            }
        }
    }

    private static void Set(StartWord word, Script script, float way) {
        var fsm = script.On.Fsm;
        var state = fsm.GetState(word.State);
        var before = fsm.ActiveStateName;
        var made = word.Values.Where(v => v.Key.StartsWith("c:")).ToDictionary(v => Convert.ToInt32(v.Key.Substring(2), 16), v => int.Parse(v.Value));
        // entered as it was there: its picks draw what they drew there, and its sounds were heard there
        SharedPicks.SetMade(made, state);
        Place(word, script, 0f);
        var sounds = state.Actions.Where(a => a.Enabled && StartRule.Sounds.Contains(a.GetType().Name) && !Loops(script.On, a)).ToList();
        foreach (var sound in sounds) sound.Enabled = false;
        try {
            fsm.SetState(word.State);
        } finally {
            foreach (var sound in sounds) sound.Enabled = true;
        }

        var stays = fsm.ActiveStateName == word.State;
        if (stays) {
            // over at once (told in the frame it had come to its end): the next state's picks and numbers are its own by now
            SharedPicks.SetMade(made, null);
            Place(word, script, way);
            Show(word, script);
        }

        for (var i = 0; i < script.Talks.Count; i++) {
            // an earlier state may have switched it (she walks with talk held back, and Start Walk did that)
            var talk = script.Talks[i];
            if (talk == null || !word.Values.TryGetValue("k:" + i, out var told) || told == Talk(talk)) continue;
            if (told == On) talk.Activate();
            else talk.Deactivate(told == Held);
        }

        foreach (var (key, action) in stays ? Kept(script) : []) {
            foreach (var field in RunningOf(action.GetType())) {
                if (word.Values.TryGetValue(key + field.Name, out var value)) SetRaw(field, action, value, way);
            }
        }

        Debug.Log($"[BossRule] (coop) Start of {script.On.name} lined up: {before} to {word.State}{(stays ? "" : ", over at once")}, {way:0.000} s on the way");
    }

    // a loop goes on through the state (her singing bell), so it isn't over by now as a sound played once is
    private static bool Loops(PlayMakerFSM on, FsmStateAction action) => action is AudioPlaySimple { oneShotClip.Value: null } play &&
        on.Fsm.GetOwnerDefaultTarget(play.gameObject) is { } it && it != null && it.GetComponent<AudioSource>() is { loop: true };

    // each action of the ring's states, by the state's place and its own
    private static IEnumerable<(string Key, FsmStateAction Action)> Kept(Script script) => script.On.FsmStates
        .SelectMany((state, s) => script.Ring.Contains(state.Name) ? state.Actions.Select((action, i) => ($"p:{s}.{i}.", action)) : []);

    // chooses by what it chose before, whichever state it is in now
    private static bool Remembers(FsmStateAction action) => action.GetType().Name is "SendRandomEventV4" or "RandomInt";

    private const string On = "on", Held = "held", Off = "off";  // held: a press waits for the talk to be switched on

    private static string Talk(InteractableBase talk) => talk == null || talk.IsDisabled ? Off : talk.isQueueing ? Held : On;

    private static void Place(StartWord word, Script script, float way) {
        var variables = script.On.Fsm.Variables;
        foreach (var name in script.Sent) {
            if (word.Values.TryGetValue("v:" + name, out var value)) SetValue(variables.GetVariable(name), value);
        }

        var body = script.On.GetComponent<Rigidbody2D>();
        var speed = word.Values.TryGetValue("b", out var b) && StartWord.Floats(b) is { Length: 3 } s ? s : [0f, 0f, 0f];
        for (var i = 0; i < script.Parts.Count; i++) {
            if (!word.Values.TryGetValue("t:" + i, out var text) || StartWord.Floats(text) is not { Length: 6 } at) continue;
            var part = script.Parts[i];
            part.localPosition = new Vector3(at[0], at[1], at[2]);
            part.localEulerAngles = new Vector3(part.localEulerAngles.x, part.localEulerAngles.y, at[3]);
            part.localScale = new Vector3(at[4], at[5], part.localScale.z);
            if (i == 0 && body != null) part.position += new Vector3(speed[0], speed[1]) * way;
        }

        if (body != null && body.bodyType != RigidbodyType2D.Static) (body.linearVelocity, body.angularVelocity) = (new Vector2(speed[0], speed[1]), speed[2]);
    }

    private static void Show(StartWord word, Script script) {
        if (script.On.GetComponent<tk2dSpriteAnimator>() is not { } animator) return;
        var clip = word.Values.FirstOrDefault(v => v.Key.StartsWith("a:"));
        if (clip.Key != null && animator.GetClipByName(clip.Key.Substring(2)) is { } shown && int.TryParse(clip.Value, out var frame) &&
            frame >= 0 && frame < shown.frames.Length) animator.PlayFromFrame(shown, frame);
    }

    private static string? Value(NamedVariable? variable) => variable switch {
        FsmFloat f => StartWord.Number(f.Value),
        FsmInt i => i.Value.ToString(),
        FsmBool b => b.Value ? "1" : "0",
        FsmVector3 v => StartWord.Numbers(v.Value.x, v.Value.y, v.Value.z),
        FsmString s => s.Value?.Replace('\t', ' ').Replace('=', ' '),
        FsmArray { ElementType: VariableType.Float } a => StartWord.Numbers(a.floatValues ?? []),
        _ => null,  // an object is each game's own
    };

    private static void SetValue(NamedVariable? variable, string text) {
        switch (variable) {
            case FsmFloat f when StartWord.Floats(text) is { Length: 1 } one: f.Value = one[0]; break;
            case FsmInt i when int.TryParse(text, out var number): i.Value = number; break;
            case FsmBool b: b.Value = text == "1"; break;
            case FsmVector3 v when StartWord.Floats(text) is { Length: 3 } at: v.Value = new Vector3(at[0], at[1], at[2]); break;
            case FsmString s: s.Value = text; break;
            case FsmArray { ElementType: VariableType.Float } a when StartWord.Floats(text) is { } all: a.floatValues = all; break;
        }
    }

    // what an action keeps of how far it has run (a wait's timer, an ease's percentage): its own fields and its base
    // classes', the settings (PlayMaker's own types) left out
    private static FieldInfo[] RunningOf(Type type) {
        if (Running.TryGetValue(type, out var found)) return found;
        var all = new List<FieldInfo>();
        for (var t = type; t != null && t != typeof(FsmStateAction); t = t.BaseType) {
            all.AddRange(t.GetFields(Fields).Where(f => !f.IsPublic && !f.IsLiteral && !f.IsInitOnly && (f.FieldType == typeof(float) ||
                f.FieldType == typeof(bool) || f.FieldType == typeof(float[]) || f.FieldType == typeof(int[]) || f.Name == "lastIndex" || f.FieldType == typeof(Vector2) || f.FieldType == typeof(Vector3))));
        }

        return Running[type] = [.. all];
    }

    private static string? Raw(FieldInfo field, FsmStateAction action) => field.GetValue(action) switch {
        float f => StartWord.Number(field.Name == "startTime" ? FsmTime.RealtimeSinceStartup - f : f),  // when, on this PC's clock: how long ago
        bool b => b ? "1" : "0",
        float[] all => StartWord.Numbers(all),
        int[] all => StartWord.Numbers([.. all.Select(n => (float) n)]),
        int n => StartWord.Number(n),
        Vector2 v => StartWord.Numbers(v.x, v.y),
        Vector3 v => StartWord.Numbers(v.x, v.y, v.z),
        _ => null,
    };

    private static void SetRaw(FieldInfo field, FsmStateAction action, string text, float way) {
        if (StartWord.Floats(text) is not { } at) return;
        if (field.FieldType == typeof(float) && at.Length == 1) {
            field.SetValue(action, field.Name switch {
                "startTime" => FsmTime.RealtimeSinceStartup - at[0] - way,
                "timer" or "runningTime" or "lastTime" => at[0] + way,
                _ => at[0],
            });
        } else if (field.FieldType == typeof(bool)) field.SetValue(action, text == "1");
        else if (field.FieldType == typeof(float[])) field.SetValue(action, at);
        else if (field.FieldType == typeof(int[])) field.SetValue(action, at.Select(n => (int) n).ToArray());
        else if (field.FieldType == typeof(int) && at.Length == 1) field.SetValue(action, (int) at[0]);
        else if (field.FieldType == typeof(Vector2) && at.Length == 2) field.SetValue(action, new Vector2(at[0], at[1]));
        else if (field.FieldType == typeof(Vector3) && at.Length == 3) field.SetValue(action, new Vector3(at[0], at[1], at[2]));
    }
}
