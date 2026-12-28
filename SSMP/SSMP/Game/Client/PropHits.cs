using System;
using System.Collections.Generic;
using HarmonyLib;
using SSMP.Fsm;
using SSMP.Game.Client.Entity.Component;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 hits) The scene host's boss and its throws hit the room's props in every game (PropShare's rules). In the
/// scene host's game, GamePatcher's hook on DamageEnemies.ProcessDamageBuffer hands each prop hit an original took to
/// its Entity's send (an enemy's own damagers: its Entity listens here; a throw's: its ThrownComponent, while it follows
/// it); in the other games a copy's damage passes props by, and the Entity gives each sent hit to the same prop, from
/// the copy of the damager that hit it there.
/// </summary>
internal static class PropHits {
    /// <summary>Each original's root (an enemy, a followed throw), the send of the Entity it belongs to, and its throw's
    /// number (0: the enemy itself).</summary>
    private static readonly Dictionary<GameObject, (Action<EntityNetworkData> Send, byte Number)> Senders = new();

    private static readonly AccessTools.FieldRef<DamageEnemies, HashSet<IHitResponder>> HitsResponded =
        AccessTools.FieldRefAccess<DamageEnemies, HashSet<IHitResponder>>("hitsResponded");

    internal static void Listen(GameObject original, Action<EntityNetworkData> send, byte number = 0) {
        if (Senders.Count >= 256) {
            // shortcut: a destroyed root is dropped here, not when it goes; 256 is far above a room's followed objects
            var gone = new List<GameObject>();
            foreach (var root in Senders.Keys) {
                if (root == null) gone.Add(root!);
            }

            foreach (var root in gone) Senders.Remove(root);
        }

        Senders[original] = (send, number);
    }

    internal static void Stop(GameObject original) => Senders.Remove(original);

    /// <summary>(0.7.1 sounds A) Each scene change (EntityManager.OnSceneChanged): a throw or stage object of the room left
    /// is never stopped, and each kept its enemy's ThrownComponent in memory until the map held 256.</summary>
    internal static void Forget() => Senders.Clear();

    /// <summary>A prop: a Breakable, or a hanging body that swings when hit (a silk grub's cocoon left out, as the
    /// copies' StageBreaks rule).</summary>
    internal static bool IsProp(IHitResponder? responder) => responder is Breakable ||
        responder is HitRigidbody2D swung && !swung.GetComponentInParent<SilkGrubCocoon>();

    /// <summary>A copy's damager or breaker: a followed throw's copy damager (ThrownComponent.CopyBreakers), or under an
    /// enemy's copy.</summary>
    internal static bool IsCopy(Component damager) =>
        damager is DamageEnemies thrown && ThrownComponent.CopyBreakers.Contains(thrown) ||
        damager is BreakableBreaker && ThrownComponent.UnderCopy(damager) ||
        damager.GetComponentInParent<PredictiveInterpolation>() is { EnemyCopy: true };

    /// <summary>(coop, 0.7 sounds B) A copy's body part: under an enemy's copy or a followed throw's copy (a collider
    /// that touched a chain link, ChainTouches).</summary>
    internal static bool IsCopyBody(Component part) =>
        ThrownComponent.UnderCopy(part) || part.GetComponentInParent<PredictiveInterpolation>() is { EnemyCopy: true };

    /// <summary>Whether a damager or breaker belongs to an original this game may send for (its root listens here).</summary>
    internal static bool HasSender(Component damager) => Senders.Count > 0 && RootOf(damager) != null;

    private static GameObject? RootOf(Component damager) {
        for (var t = damager.transform; t != null; t = t.parent) {
            if (Senders.ContainsKey(t.gameObject)) return t.gameObject;
        }

        return null;
    }

    /// <summary>The scene host, after ProcessDamageBuffer: each prop the damager's buffer held that took the hit.</summary>
    internal static void Send(DamageEnemies damager, List<DamageEnemies.HitResponse> props) {
        var responded = HitsResponded(damager);
        foreach (var item in props) {
            if (item.Responder is not Component prop || !prop ||
                !PropShare.Sends(true, true, responded.Contains(item.Responder))) continue;
            Write(damager, item.Responder is Breakable ? (byte) 0 : (byte) 1, prop, item.Hit);
        }
    }

    /// <summary>
    /// The scene host: a breaker of its original broke a Breakable (BreakableBreaker's instant break,
    /// Breakable.BreakFromBreaker: the Skull King's Breaker on Bonetown's moss balls), or hit it (HitFromBreaker, as
    /// that builds its hit).
    /// </summary>
    internal static void SendBreaker(BreakableBreaker breaker, Breakable prop, bool broke) {
        if (!PropShare.Sends(true, true, true)) return;
        Write(breaker, broke ? (byte) 2 : (byte) 0, prop, new HitInstance {
            Source = breaker.gameObject,
            AttackType = AttackTypes.Generic,
            DamageDealt = 1,
            Direction = breaker.transform.position.x > prop.transform.position.x ? 180 : 0,
            Multiplier = 1f
        });
    }

    /// <summary>(coop, 0.7 sounds B) Each link's last sent touch (ChainTouches.Key, Time.timeAsDouble).</summary>
    private static readonly Dictionary<int, double> ChainSent = new();

    /// <summary>
    /// (coop, 0.7 sounds B) The scene host: its original's body touched a link of that chain at that point (the game
    /// has played the touch); sent as kind 3, at most one per link every ChainTouches.Gap.
    /// </summary>
    internal static void SendChainTouch(Component toucher, Component link, ChainPushReaction chain, Vector2 at) {
        if (!ChainTouches.Shares()) return;
        var id = ChainTouches.Key(link.GetInstanceID(), chain.GetInstanceID());
        var now = Time.timeAsDouble;
        if (!ChainTouches.Due(now, ChainSent.TryGetValue(id, out var last) ? last : double.NegativeInfinity)) return;
        if (ChainSent.Count >= 1024) ChainSent.Clear(); // shortcut: a room holds far fewer links; ids of gone rooms dropped
        ChainSent[id] = now;
        if (Begin(toucher, 3, chain) is not { } begun) return;
        begun.Data.Packet.Write(at.x);
        begun.Data.Packet.Write(at.y);
        begun.Send(begun.Data);
    }

    /// <summary>(coop, 0.7 sounds B) The scene host: its followed rock bounced on the ground (the game has played the
    /// bounce); sent as kind 4, played on the rock's copy in the other games (RockBounces).</summary>
    internal static void SendBounce(Component rock) {
        if (!RockBounces.Shares()) return;
        if (Begin(rock, 4, rock) is not { } begun) return;
        begun.Send(begun.Data);
    }

    /// <summary>(coop, 0.7.3) The scene host: a needle's clang on its followed ball (the game has shown it), offset from
    /// the ball; sent as kind 6, shown on the ball's copy in the other games (StruckClangs).</summary>
    internal static void SendClang(Component ball, Vector2 offset, float angle) {
        if (Begin(ball, 6, ball) is not { } begun) return;
        begun.Data.Packet.Write(offset.x);
        begun.Data.Packet.Write(offset.y);
        begun.Data.Packet.Write(angle);
        begun.Send(begun.Data);
    }

    /// <summary>(coop, 0.7.3) Another game: a needle's clang on its copy of the scene host's ball of that number, sent as
    /// kind 6 to the scene host and any third player (the server passes it on to the room).</summary>
    internal static void SendCopyClang(byte number, Component ball, Vector2 offset, float angle, Action<EntityNetworkData> send) {
        var at = ball.transform.position;
        var data = new EntityNetworkData { Type = EntityComponentType.PropHit };
        data.Packet.Write(number);
        data.Packet.Write(byte.MaxValue);
        data.Packet.Write((byte) 6);
        data.Packet.Write(ball.gameObject.name);
        data.Packet.Write(at.x);
        data.Packet.Write(at.y);
        data.Packet.Write(offset.x);
        data.Packet.Write(offset.y);
        data.Packet.Write(angle);
        send(data);
    }

    /// <summary>(coop, 0.7.3) Another game: its own player's touch on one of Grand Mother Silk's floors of that number, sent
    /// as kind 7 to the scene host (SilkSpikes), with the last update of the host's this game had (seen) and a number of
    /// its own; a third player's game passes it by.</summary>
    internal static void SendSpikes(byte number, Component floor, string sent, ushort seen, Action<EntityNetworkData> send) {
        if (SilkSpikes.NumberOf(sent) is not { } which) return;
        var at = floor.transform.position;
        var data = new EntityNetworkData { Type = EntityComponentType.PropHit };
        data.Packet.Write(number);
        data.Packet.Write(byte.MaxValue);
        data.Packet.Write((byte) 7);
        data.Packet.Write(floor.gameObject.name);
        data.Packet.Write(at.x);
        data.Packet.Write(at.y);
        data.Packet.Write(which);
        data.Packet.Write(seen);
        data.Packet.Write(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
        send(data);
    }

    /// <summary>(coop, 0.7.3) Any game: its own player broke that pustule of the Blue Whale's vine of that number, sent as
    /// kind 8 to every other game (VinePustules), with the last update of the scene host's this game had, or sends next
    /// (seen).</summary>
    internal static void SendPustule(byte number, Component pustule, byte index, ushort seen, Action<EntityNetworkData> send) {
        var at = pustule.transform.position;
        var data = new EntityNetworkData { Type = EntityComponentType.PropHit };
        data.Packet.Write(number);
        data.Packet.Write(byte.MaxValue);
        data.Packet.Write((byte) 8);
        data.Packet.Write(pustule.gameObject.name);
        data.Packet.Write(at.x);
        data.Packet.Write(at.y);
        data.Packet.Write(index);
        data.Packet.Write(seen);
        send(data);
    }

    /// <summary>(coop, 0.7.3) The scene host: another game's word on one of its own throws, a clang on its ball (kind 6),
    /// a player's touch on Silk's floor (kind 7) or a vine's pustule a player broke (kind 8) alone; a former scene host's late prop hit is passed by.</summary>
    internal static void ApplyToOriginal(EntityNetworkData data, Func<byte, GameObject?> original,
        Action<byte, byte, ushort, int>? spikes, Action<byte, byte, ushort>? pustule) {
        var number = data.Packet.ReadByte();
        if (number == 0) return;
        data.Packet.ReadByte();
        var kind = data.Packet.ReadByte();
        if (kind != 7 && kind != 8 && (kind != 6 || !StruckClangs.Shares())) return;
        data.Packet.ReadString();
        data.Packet.ReadFloat();
        data.Packet.ReadFloat();
        if (kind == 7) {
            spikes?.Invoke(number, data.Packet.ReadByte(), data.Packet.ReadUShort(), data.Packet.ReadInt());
            return;
        }

        if (kind == 8) {
            pustule?.Invoke(number, data.Packet.ReadByte(), data.Packet.ReadUShort());
            return;
        }

        var offset = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var angle = data.Packet.ReadFloat();
        if (original(number) is { } ball && ball != null) ThrownComponent.ShowClang(ball, offset, angle);
    }

    /// <summary>
    /// (coop, 0.7 looks, fix 4(b)) The scene host: a room FSM's collision event moved it out of from (GamePatcher's hooks on
    /// Collision2dEvent and Collision2dEventLayer), the body an original's of this game: sent as kind 5, the FSM's owner
    /// by name and place, its FSM, from and the event (PropShare.SendsCollision).
    /// </summary>
    internal static void SendCollision(Collision2D? collision, HutongGames.PlayMaker.Fsm? fsm, string? from,
        HutongGames.PlayMaker.FsmEvent? sent, string? tag) {
        if (collision == null || collision.collider == null || fsm?.Owner == null || from == null || sent == null) return;
        if (!PropShare.SendsCollision(fsm.ActiveStateName != from, HasSender(collision.collider), tag)) return;
        if (Begin(collision.collider, 5, fsm.Owner) is not { } begun) return;
        begun.Data.Packet.Write(fsm.Name);
        begun.Data.Packet.Write(from);
        begun.Data.Packet.Write(sent.Name);
        begun.Send(begun.Data);
        Logger.Info($"(coop) collision break sent: {fsm.Owner.name} {fsm.Name} {from} -> {fsm.ActiveStateName} by " +
                    $"{collision.collider.name} ({sent.Name}), {When()}");
    }

    /// <summary>(coop, 0.7 looks, fix 4(b)) Other games: the scene host's collision break, given as its event to the FSM
    /// of that name on the object of that name nearest its place, while it is still in from.</summary>
    private static void Collide(string name, float x, float y, string fsmName, string from, string sent) {
        if (!PropShare.CollisionBreaks()) return;
        // shortcut: a scene-wide find per sent break; a room's breakable platforms break once each
        var fsms = new List<PlayMakerFSM>();
        var found = new List<(string, float, float)>();
        foreach (var f in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)) {
            if (f.FsmName != fsmName) continue;
            var p = f.transform.position;
            fsms.Add(f);
            found.Add((f.gameObject.name, p.x, p.y));
        }

        var pick = PropShare.Pick(found, name, x, y);
        if (pick < 0) {
            Logger.Info($"(coop) a collision break from the scene host found no {name} {fsmName} near ({x:F1}, {y:F1})");
            return;
        }

        var fsm = fsms[pick];
        if (!PropShare.TakesCollision(fsm.ActiveStateName, from)) {
            Logger.Info($"(coop) a collision break of {name} came with it in {fsm.ActiveStateName}, not {from}");
            return;
        }

        // its effects' shake is the room's, never a player's: as in the game alone (as Give)
        var remote = ShakeView.Counts(true, false, ShakeView.OnlyPlayers());
        if (remote) RemoteShakes.Begin();
        try {
            fsm.SendEvent(sent);
        } finally {
            if (remote) RemoteShakes.End();
        }

        Logger.Info($"(coop) collision break given: {name} {fsmName} {from} -> {fsm.ActiveStateName} ({sent}), {When()}");
    }

    /// <summary>One prop hit, sent by the Entity its source's root listens for (kind 0: a Breakable's hit, 1: a hanging
    /// body's, 2: a Breakable broken by a breaker).</summary>
    private static void Write(Component source, byte kind, Component prop, HitInstance hit) {
        if (Begin(source, kind, prop) is not { } begun) return;
        var data = begun.Data;
        WriteHit(data, prop, hit);
        begun.Send(data);
        // print-only (0.7 sounds A): the scene host's sent hanging-body hits, against the other game's given ones
        if (kind == 1) Logger.Info($"(coop) prop hit sent for {prop.name} by {source.name}: {When()}");
    }

    /// <summary>A prop message's head (the source, the kind, the prop's name and place), or null when the source's root
    /// listens for no Entity.</summary>
    private static (EntityNetworkData Data, Action<EntityNetworkData> Send)? Begin(Component source, byte kind,
        Component prop) {
        if (RootOf(source) is not { } root || !Senders.TryGetValue(root, out var sender)) return null;
        var at = PlaceOf(prop);
        var data = new EntityNetworkData { Type = EntityComponentType.PropHit };
        data.Packet.Write(sender.Number);
        if (sender.Number == 0) {
            data.Packet.Write(PathUnder(root.transform, source.transform));
        } else {
            // a throw's breaker is no damager: 255 gives the throw's copy itself
            data.Packet.Write(source is DamageEnemies damager
                ? (byte) Array.IndexOf(root.GetComponentsInChildren<DamageEnemies>(true), damager)
                : byte.MaxValue);
        }

        data.Packet.Write(kind);
        data.Packet.Write(prop.gameObject.name);
        data.Packet.Write(at.x);
        data.Packet.Write(at.y);
        return (data, sender.Send);
    }

    private static void WriteHit(EntityNetworkData data, Component prop, HitInstance hit) {
        data.Packet.Write((byte) hit.AttackType);
        // its direction as the prop read it: a circle or move direction reads the source's place or speed
        data.Packet.Write(hit.GetActualDirection(prop.transform, HitInstance.TargetType.Regular));
        data.Packet.Write(hit.MagnitudeMultiplier);
        data.Packet.Write(hit.UseCorpseMagnitudeMult);
        data.Packet.Write(hit.CorpseMagnitudeMultiplier);
        data.Packet.Write(hit.DamageDealt);
        data.Packet.Write(hit.IsFirstHit);
        data.Packet.Write(hit.IsManualTrigger);
    }

    /// <summary>(coop, 0.7 sounds B) Other games: the scene host's touch on a chain, played on the chain of that name
    /// nearest its place (ChainPushReaction.TouchedLink: the game's touch sound and its touch events).</summary>
    private static void TouchChain(string name, float x, float y, float atX, float atY) {
        if (!ChainTouches.Shares()) return;
        // shortcut: a scene-wide find per sent touch; at most one per chain every ChainTouches.Gap
        var chains = Object.FindObjectsByType<ChainPushReaction>(FindObjectsSortMode.None);
        var found = new (string, float, float)[chains.Length];
        for (var i = 0; i < chains.Length; i++) {
            var p = chains[i].transform.position;
            found[i] = (chains[i].gameObject.name, p.x, p.y);
        }

        var pick = PropShare.Pick(found, name, x, y);
        if (pick < 0) {
            Logger.Info($"(coop) a chain touch from the scene host found no {name} near ({x:F1}, {y:F1})");
            return;
        }

        chains[pick].TouchedLink(new Vector3(atX, atY, chains[pick].transform.position.z));
    }

    /// <summary>A transform's path under root ("" for root itself), as Transform.Find takes it.</summary>
    private static string PathUnder(Transform root, Transform t) {
        var path = "";
        for (; t != null && t != root; t = t.parent) {
            path = path.Length == 0 ? t.name : t.name + "/" + path;
        }

        return path;
    }

    /// <summary>
    /// Other games: the sent hit, given to the same prop here from the copy of the damager that hit it (the enemy's copy
    /// client, or a throw's copy from thrownCopy(number, index)).
    /// </summary>
    internal static void Apply(EntityNetworkData data, GameObject? client, Func<byte, byte, GameObject?> thrownCopy,
        Action<byte, byte, ushort>? pustule) {
        var number = data.Packet.ReadByte();
        GameObject? source;
        if (number == 0) {
            var path = data.Packet.ReadString();
            source = client == null ? null : path.Length == 0 ? client : client.transform.Find(path)?.gameObject ?? client;
        } else {
            source = thrownCopy(number, data.Packet.ReadByte()) ?? client;
        }

        var kind = data.Packet.ReadByte();
        var name = data.Packet.ReadString();
        var x = data.Packet.ReadFloat();
        var y = data.Packet.ReadFloat();
        if (kind == 3) {
            TouchChain(name, x, y, data.Packet.ReadFloat(), data.Packet.ReadFloat());
            return;
        }

        if (kind == 5) {
            // (coop, 0.7 looks, fix 4(b)) the scene host's room FSM took a collision break: the same event here
            Collide(name, x, y, data.Packet.ReadString(), data.Packet.ReadString(), data.Packet.ReadString());
            return;
        }

        if (kind == 4) {
            // (coop, 0.7 sounds B) the scene host's rock bounced: its copy here plays the bounce (RockBounces)
            if (RockBounces.Shares() && source != null) ThrownComponent.PlayBounce(source);
            return;
        }

        if (kind == 7) return; // (coop, 0.7.3) a third player's touch on Silk's floor: the scene host's word brings it

        if (kind == 8) {
            // (coop, 0.7.3) a pustule of the Blue Whale's vine, broken by another player (VinePustules)
            pustule?.Invoke(number, data.Packet.ReadByte(), data.Packet.ReadUShort());
            return;
        }

        if (kind == 6) {
            // (coop, 0.7.3) a needle clanged on this ball in another game: its copy here shows it (StruckClangs)
            var offset = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
            var angle = data.Packet.ReadFloat();
            if (StruckClangs.Shares() && source != null) ThrownComponent.ShowClang(source, offset, angle);
            return;
        }

        var hit = new HitInstance {
            Source = source,
            AttackType = (AttackTypes) data.Packet.ReadByte(),
            Direction = data.Packet.ReadFloat(),
            MagnitudeMultiplier = data.Packet.ReadFloat(),
            UseCorpseMagnitudeMult = data.Packet.ReadBool(),
            CorpseMagnitudeMultiplier = data.Packet.ReadFloat(),
            DamageDealt = data.Packet.ReadInt(),
            IsFirstHit = data.Packet.ReadBool(),
            IsManualTrigger = data.Packet.ReadBool(),
            Multiplier = 1f
        };
        // shortcut: a scene-wide find per sent hit; a boss's prop hits are a few a fight. A room with many would want a
        // place index
        Component[] props = kind == 1
            ? Object.FindObjectsByType<HitRigidbody2D>(FindObjectsSortMode.None)
            : Object.FindObjectsByType<Breakable>(FindObjectsSortMode.None);
        var found = new (string, float, float)[props.Length];
        for (var i = 0; i < props.Length; i++) {
            var p = PlaceOf(props[i]);
            found[i] = (props[i].gameObject.name, p.x, p.y);
        }

        var pick = PropShare.Pick(found, name, x, y);
        if (pick < 0 || props[pick] is not IHitResponder responder) {
            var near = float.MaxValue;
            foreach (var (n, px, py) in found) {
                if (n == name) near = Mathf.Min(near, Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y)));
            }

            Logger.Info($"(coop) a prop hit from the scene host found no {name} near ({x:F1}, {y:F1}): the nearest so " +
                        $"named {(near < float.MaxValue ? $"{near:F2}" : "none")} away");
            return;
        }

        // (coop, 0.7 hits, NOTES 2650) the damager's copy not here: struck from the prop itself (PropShare.SourceOf)
        hit.Source = PropShare.SourceOf(hit.Source, props[pick].gameObject);

        // (coop, 0.7 sounds A) a hanging body's hit: one per physics step (PropSteps)
        if (kind == 1 && PropSteps.Spaces()) {
            Swing(responder, hit);
            return;
        }

        Give(responder, kind, hit);
    }

    private static readonly AccessTools.FieldRef<HitRigidbody2D, Transform> GroupRoot =
        AccessTools.FieldRefAccess<HitRigidbody2D, Transform>("groupRoot");

    /// <summary>(coop, 0.7 sounds A) A prop's place as sent and looked up: a hanging body's group root (the pole's still
    /// anchor), as its own place swings by each game's own physics (a first hit's swing put the scene host's second link
    /// 2.5 to 2.8 units from the other game's, past PropShare.Reach: its hit was lost); else its own.</summary>
    private static Vector3 PlaceOf(Component prop) =>
        prop is HitRigidbody2D body && GroupRoot(body) is { } group ? group.position : prop.transform.position;

    /// <summary>(coop, 0.7 sounds A) Sent hanging-body hits waiting for a later physics step (PropSteps).</summary>
    private static readonly StepQueue<(IHitResponder Responder, HitInstance Hit)> Waiting = new();

    private static bool _draining;

    /// <summary>(coop, 0.7 sounds A) A sent hit on a hanging body: given now when no other was given in this physics
    /// step, else in a later frame's step (Drain).</summary>
    private static void Swing(IHitResponder responder, HitInstance hit) {
        if (Waiting.Offer((responder, hit), Time.fixedTimeAsDouble, Time.unscaledTimeAsDouble)) {
            Give(responder, 1, hit);
        } else {
            Logger.Info($"(coop) prop hit on {((Component) responder).name} waits ({Waiting.Count}): {When()}");
        }

        // Drain also ticks the frame after a given hit (StepQueue.Tick)
        if (_draining) return;
        _draining = true;
        MonoBehaviourUtil.Instance.OnUpdateEvent += Drain;
    }

    /// <summary>Each frame: the next waiting hit, once a physics step has run since the last was given (its body's
    /// FixedUpdate has cleared the group's hit).</summary>
    private static void Drain() {
        Waiting.Tick(Time.unscaledTimeAsDouble);
        if (Waiting.Next(Time.fixedTimeAsDouble, Time.unscaledTimeAsDouble, out var next) &&
            next.Responder is Component body && body) {
            Give(next.Responder, 1, next.Hit);
        }

        if (Waiting.Count > 0 || !Waiting.Stamped) return;
        _draining = false;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= Drain;
    }

    private static void Give(IHitResponder responder, byte kind, HitInstance hit) {
        // (coop, 0.7 looks) a sent prop hit is an enemy's or a boss's, never a player's: its shake as in the game alone
        var remote = ShakeView.Counts(true, false, ShakeView.OnlyPlayers());
        if (remote) RemoteShakes.Begin();
        try {
            // a breaker's break: the game's own, with no breaker here (GamePatcher passes a copy's breaker by)
            if (kind == 2) ((Breakable) responder).BreakFromBreaker(null!);
            else {
                var response = responder.Hit(hit);
                // print-only (NOTES 1871's proof: the fix passed 1 of 3): each hanging body's given hit and its answer
                if (kind == 1) {
                    Logger.Info($"(coop) prop hit given to {((Component) responder).name}: " +
                                $"{response.response}, {When()}");
                }
            }
        } finally {
            if (remote) RemoteShakes.End();
        }
    }

    private static string When() =>
        $"frame {Time.frameCount}, step {Time.fixedTimeAsDouble:F3}, at {Time.unscaledTimeAsDouble:F3}";
}
