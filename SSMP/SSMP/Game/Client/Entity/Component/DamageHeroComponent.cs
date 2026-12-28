using System.Linq;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the damage that an entity deals to the player.
internal class DamageHeroComponent : EntityComponent {
    /// <summary>
    /// Damage components on the host object, in hierarchy order.
    /// </summary>
    private readonly DamageHero[] _hostDamageHeroes;

    /// <summary>
    /// Damage components on the client clone, in hierarchy order.
    /// </summary>
    private readonly DamageHero[] _clientDamageHeroes;

    /// <summary>
    /// Last replicated damage values, in hierarchy order.
    /// </summary>
    private readonly int[] _lastDamageDealt;

    /// <summary>
    /// Last replicated active states, in hierarchy order.
    /// </summary>
    private readonly bool[] _lastActive;

    /// <summary>
    /// Last replicated enabled states of the damage components themselves, in hierarchy order: an FSM's SetDamageHero
    /// switches the component, not its object (the Ant Trapper turns hers off between her attacks; her copy kept it on,
    /// and the friend was hurt by touching her where the host's game showed her harmless).
    /// </summary>
    private readonly bool[] _lastEnabled;

    /// <summary>(coop, 0.7 hits) The scene host's: whether each box was live at the last poll (ShortBox.Live); its on
    /// count moves when it goes live, whichever of its object, component or parents switched.</summary>
    private readonly bool[] _lastLive;

    /// <summary>(coop, 0.7 hits) Other games: a lost on's box lifted out of a parent that is off in this game, with
    /// that parent and its place under it, until its held off (Lift, Settle).</summary>
    private readonly (Transform Parent, int Index, Vector3 Position, Quaternion Rotation, Vector3 Scale)?[] _lifted;
    private float _lastRefresh;

    /// <summary>(coop, optimization fix F) When the box states last changed, or the component was made: the 0.05 s
    /// refresh runs for DamagePairs.FastFor seconds after it.</summary>
    private float _lastChange = Time.unscaledTime;

    /// <summary>
    /// (coop) A copy's: whether each box was on in the scene host's last data (DeathOrder.WaitsForBox).
    /// </summary>
    private readonly bool[] _sentOn;

    /// <summary>(coop, 0.7 hits) Other games: each box's last applied on, the physics time it went on, and an off
    /// held until a physics step has run with it on (ShortBox).</summary>
    private readonly bool[] _copyOn;

    /// <summary>(coop, 0.7 hits) Other games: whether each box's object is on by the scene host's last applied word, its
    /// own hurt component on or not (ShortBox.HoldsSwitch); and whether ReleaseObjects runs each frame.</summary>
    private readonly bool[] _copyActive;

    private bool _releases;

    private readonly float[] _onAt;

    private readonly (byte Dealt, bool Active, bool Enabled)?[] _heldOff;

    /// <summary>(coop, 0.7.3) Other games: the body's angle and each held box's own pose as its hold began, and whether it
    /// was turned back since (KeepAngle).</summary>
    private readonly (float Angle, Vector3 Position, Quaternion Rotation, bool Turned)?[] _angled;

    /// <summary>(coop, 0.7 hits, NOTES 2068) Other games: each box's switch-on waiting for the replay that carries it,
    /// since when and with what (SwitchOnWait).</summary>
    private readonly (float Since, byte Dealt, bool Enabled)?[] _waitingOn;

    /// <summary>(coop, 0.7 hits) Each box whose first wait was logged: which objects the wait covers, once each.</summary>
    private readonly bool[] _waitLogged;

    /// <summary>(coop, 0.7 hits) Other games: each box shown before its replay, since when its wait began (NaN: none),
    /// until the replay comes (print) or Window passes (the fault line).</summary>
    private readonly float[] _pendingSince;

    /// <summary>(coop, 0.7 hits) Set by the entity: the hooked ActivateGameObject actions whose replay switches this object
    /// (the scene's original) on, as FSM/state, named in the fault line of a marked on whose replay never came.</summary>
    internal System.Func<GameObject, string>? ReplaySources;

    /// <summary>(coop, 0.7 hits, NOTES 2156) The scene host's game: each box a sent replay switched on since the last poll,
    /// and each box's marked on not yet sent; other games: the mark of each box's last taken state (SwitchOnWait).</summary>
    private readonly bool[] _replayed, _markUnsent, _marked;

    /// <summary>(coop, 0.7 hits) The scene host's count of each box's ons, sent with every snapshot; and the other
    /// games' last taken, -1 for none: a lost snapshot's on still shows (ShortBox.LostOn).</summary>
    private readonly byte[] _onCount;

    private readonly int[] _onSeen;

    /// <summary>(coop, 0.7.3) Other games: when each box's count of ons last moved, and until when a box a replay showed is
    /// left to its own timer (ShortBox.OwnUntil).</summary>
    private readonly float[] _countedAt, _ownUntil;

    /// <summary>(coop, 0.7 sounds A) The scene host's count of each box's terrain thunks and the last one's place, and
    /// the count last sent; other games: the count last taken, -1 for none (ThunkCounts).</summary>
    private readonly byte[] _thunks, _thunksSent;
    private readonly Vector2[] _thunkAt;
    private readonly int[] _thunkSeen;

    /// <summary>(coop, 0.7 sounds A) Each followed damager's component and box (GamePatcher's DamageHero hooks), and
    /// whether it is the scene's original (the scene host's game counts those) or the component's clone.</summary>
    private static readonly System.Collections.Generic.Dictionary<DamageHero, (DamageHeroComponent Of, int Box, bool Original)>
        Boxes = new();

    /// <summary>(coop, 0.7 hits) The scene host's boxes that went on since the last snapshot sent (ShortBox.SendsOn).</summary>
    private readonly bool[] _onUnsent;

    /// <summary>(coop, 0.7 hits) When each box's unsent on came (ShortBox.LoseS).</summary>
    private readonly float[] _onUnsentAt;

    /// <summary>
    /// (coop) A copy's: the frame the scene host's data last turned one of its boxes on, or -1; a death in that frame waits
    /// for the next, so the box shows (DeathOrder.WaitsForBox).
    /// </summary>
    internal int BoxOnFrame { get; private set; } = -1;

    /// <summary>(coop, 0.7.1) The scene host's: the frame this last sent its boxes, or -1 (ScaleRefresh.Goes).</summary>
    internal int SentOnFrame { get; private set; } = -1;

    /// <summary>(coop, 0.7 hits) The scene host's epoch and count of snapshots sent, and the other game's last taken
    /// (DamageOrder.IsOld).</summary>
    private uint _epoch;

    private ushort _sent;

    /// <summary>(coop, 0.7.1, print only; TurnLog) Each of the copy's boxes as it last showed, on or off.</summary>
    private bool[]? _turnLogOn;
    private uint _takenEpoch;
    private int _taken = -1;

    /// <summary>
    /// (coop) Print only: this game's DamageHero data sent in all, and of it the sends only the 0.05 s refresh made (no
    /// change), with their bytes; read by a probe's getstatic to size the refresh's network cost.
    /// </summary>
    internal static long Sends, Bytes, RefreshOnlySends, RefreshOnlyBytes;

    public DamageHeroComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        DamageHero[]? hostDamageHeroes,
        DamageHero[]? clientDamageHeroes
    ) : base(netClient, entityId, gameObject) {
        _hostDamageHeroes = hostDamageHeroes ?? [];
        _clientDamageHeroes = clientDamageHeroes ?? [];
        _lastDamageDealt = _hostDamageHeroes.Select(damageHero => damageHero != null ? damageHero.damageDealt : 0)
                                            .ToArray();
        _lastActive = _hostDamageHeroes.Select(damageHero =>
            damageHero != null && damageHero.gameObject != null && damageHero.gameObject.activeSelf
        ).ToArray();
        _lastEnabled = _hostDamageHeroes.Select(damageHero => damageHero != null && damageHero.enabled).ToArray();
        _lastLive = _hostDamageHeroes.Select(damageHero => damageHero != null && damageHero.gameObject != null &&
                                                           damageHero.enabled &&
                                                           damageHero.gameObject.activeInHierarchy).ToArray();
        _sentOn = new bool[_hostDamageHeroes.Length];
        var boxes = System.Math.Max(_hostDamageHeroes.Length, _clientDamageHeroes.Length);
        _copyOn = new bool[boxes];
        _copyActive = new bool[boxes];
        _onAt = new float[boxes];
        _heldOff = new (byte, bool, bool)?[boxes];
        _angled = new (float, Vector3, Quaternion, bool)?[boxes];
        _lifted = new (Transform, int, Vector3, Quaternion, Vector3)?[boxes];
        _waitingOn = new (float, byte, bool)?[boxes];
        _waitLogged = new bool[boxes];
        _pendingSince = new float[boxes];
        for (var i = 0; i < boxes; i++) _pendingSince[i] = float.NaN;
        _replayed = new bool[_hostDamageHeroes.Length];
        _markUnsent = new bool[_hostDamageHeroes.Length];
        _marked = new bool[boxes];
        _onCount = new byte[_hostDamageHeroes.Length];
        _onSeen = Enumerable.Repeat(-1, boxes).ToArray();
        _countedAt = Enumerable.Repeat(float.NegativeInfinity, boxes).ToArray();
        _ownUntil = new float[boxes];
        _onUnsent = new bool[_hostDamageHeroes.Length];
        _onUnsentAt = new float[_hostDamageHeroes.Length];
        _thunks = new byte[_hostDamageHeroes.Length];
        _thunksSent = new byte[_hostDamageHeroes.Length];
        _thunkAt = new Vector2[_hostDamageHeroes.Length];
        _thunkSeen = Enumerable.Repeat(-1, boxes).ToArray();
        for (var i = 0; i < _hostDamageHeroes.Length; i++) {
            if (_hostDamageHeroes[i] != null) Boxes[_hostDamageHeroes[i]] = (this, i, true);
        }

        for (var i = 0; i < _clientDamageHeroes.Length; i++) {
            if (_clientDamageHeroes[i] != null) Boxes[_clientDamageHeroes[i]] = (this, i, false);
        }
    }

    /// <summary>(coop, 0.7 sounds A) GamePatcher: a followed damager's box and whether its game copies it (not the scene
    /// host's: its thunks come from the scene host's game), or null for any other damager.</summary>
    internal static (DamageHeroComponent Of, int Box, bool Original)? BoxOf(DamageHero damager) =>
        Boxes.TryGetValue(damager, out var box) ? box : null;

    /// <summary>(coop, 0.7 sounds A) The scene host's game: the original's box made a terrain thunk at this place.</summary>
    internal void Thunked(int box, Vector2 at) {
        if (box >= _thunks.Length) return;
        _thunks[box]++;
        _thunkAt[box] = at;
    }

    /// <summary>(coop, 0.7 hits, NOTES 2156) The scene host's game: a replayed ActivateGameObject was sent that switches
    /// this object on; a box of it that came on is marked at the next poll.</summary>
    internal void ReplaySent(GameObject? target) {
        if (target == null) return;
        for (var i = 0; i < _hostDamageHeroes.Length; i++) {
            if (_hostDamageHeroes[i] != null && _hostDamageHeroes[i].gameObject == target) _replayed[i] = true;
        }
    }

    /// <summary>(coop, 0.7 hits) Other games: whether target is one of the copy's box objects the damage words switch
    /// (DamagePairs.SkipsDelayedSwitch); never the copy itself.</summary>
    internal bool SwitchesCopyBox(GameObject? target) {
        if (target == null || target == GameObject.Client) return false;
        foreach (var box in _clientDamageHeroes) {
            if (box != null && box.gameObject == target) return true;
        }
        return false;
    }

    /// <summary>(coop, 0.7.1) Other games: whether a child update's off of this copy's object waits, being a box no physics
    /// step has run with yet (ShortBox.HoldsChildOff); the off is then the box's held off, applied as that hold ends.
    /// </summary>
    internal bool HoldsChildOff(GameObject box) {
        var holds = false;
        for (var i = 0; i < _clientDamageHeroes.Length; i++) {
            if (_clientDamageHeroes[i] != null && _clientDamageHeroes[i].gameObject == box &&
                ShortBox.LeavesOff(false, Time.time, _ownUntil[i])) return true;
            if (_clientDamageHeroes[i] == null || _clientDamageHeroes[i].gameObject != box ||
                !ShortBox.HoldsChildOff(_copyOn[i], _onAt[i], Time.fixedTime)) continue;
            HoldOff(i, ShortBox.ChildOff(_heldOff[i], (byte) _clientDamageHeroes[i].damageDealt, _clientDamageHeroes[i].enabled));
            holds = true;
        }
        return holds;
    }

    /// <summary>(coop, 0.7.3) Other games: a replay just showed target, which switches its children on as it comes on: a
    /// copy's box under it with its own very short timer is left to that timer. A pirate Cannon's muzzle flash that came
    /// late had its box put out by the scene host's off before a physics step.</summary>
    internal static void ShownByReplay(GameObject target) {
        foreach (var damager in target.GetComponentsInChildren<DamageHero>()) {
            if (damager.gameObject == target || BoxOf(damager) is not { Original: false } box ||
                !damager.TryGetComponent<DeactivateAfterDelay>(out var timer)) continue;
            box.Of._ownUntil[box.Box] = ShortBox.OwnUntil(Time.time, timer.time, Time.unscaledTime - box.Of._countedAt[box.Box]);
        }
    }

    internal bool OwnsActivation(GameObject? target) {
        if (target == null || target == GameObject.Host) {
            return false;
        }
        for (var i = 0; i < _hostDamageHeroes.Length && i < _clientDamageHeroes.Length; i++) {
            if (_hostDamageHeroes[i] != null && _hostDamageHeroes[i].gameObject == target &&
                _clientDamageHeroes[i] != null && _clientDamageHeroes[i].gameObject != null) {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Callback method to check for damage hero updates.
    /// </summary>
    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled) {
            for (var i = 0; i < _heldOff.Length; i++) {
                if (_heldOff[i] is { } off && !ShortBox.HoldsOff(_onAt[i], Time.fixedTime)) {
                    _heldOff[i] = null;
                    Apply(i, off.Dealt, off.Active, off.Enabled);
                    Settle(i);
                }
            }

            // (coop, 0.7 hits) a waiting switch-on: the replay came (on now), or past the window it falls back
            for (var i = 0; i < _waitingOn.Length; i++) {
                if (_waitingOn[i] is { } waiting && i < _clientDamageHeroes.Length && _clientDamageHeroes[i] != null &&
                    _clientDamageHeroes[i].gameObject != null) {
                    SwitchCopy(i, waiting.Dealt, true, waiting.Enabled);
                }
            }

            // (coop, 0.7 hits) a box shown before its replay: the replay came after all (print), or none by Window (fault)
            for (var i = 0; i < _pendingSince.Length; i++) {
                if (float.IsNaN(_pendingSince[i]) || i >= _clientDamageHeroes.Length || _clientDamageHeroes[i] == null ||
                    _clientDamageHeroes[i].gameObject == null) continue;
                var box = _clientDamageHeroes[i].gameObject;
                var pending = Time.unscaledTime - _pendingSince[i];
                if (SwitchOnWait.TakeArrival(box.GetInstanceID())) {
                    Logger.Info($"(print) marked wait came with its replay after {pending:0.000} s, shown before it: " +
                                $"{box.name} of {Owner()}, frame {Time.frameCount}");
                    SetPending(i, float.NaN);
                } else if (SwitchOnWait.Lost(pending)) {
                    Logger.Info(SwitchOnWait.FaultLine(box.name, Owner(), pending, Sources(i), States(), Time.frameCount));
                    SetPending(i, float.NaN);
                }
            }

            return;
        }

        if (GameObject.Host == null) {
            return;
        }

        var changed = false;
        for (var i = 0; i < _thunks.Length; i++) changed |= _thunks[i] != _thunksSent[i];
        for (var i = 0; i < _hostDamageHeroes.Length; i++) {
            var damageHero = _hostDamageHeroes[i];
            if (damageHero == null || damageHero.gameObject == null) {
                continue;
            }

            var damageDealt = damageHero.damageDealt;
            var active = damageHero.gameObject.activeSelf;
            var enabled = SyncsEnabled() ? damageHero.enabled : _lastEnabled[i];
            // (coop, 0.7 hits, NOTES 2156) an on a sent replay brought: marked, sent once with the next update
            if (SwitchOnWait.Marks(_lastActive[i], active, _replayed[i])) _markUnsent[i] = true;
            _replayed[i] = false;
            var live = ShortBox.Live(active, enabled, ParentsActive(damageHero.transform));
            if (damageDealt == _lastDamageDealt[i] && active == _lastActive[i] && enabled == _lastEnabled[i] &&
                live == _lastLive[i]) {
                continue;
            }

            if (live && !_lastLive[i]) {
                _onCount[i]++;
                _onUnsent[i] = true;
                _onUnsentAt[i] = Time.unscaledTime;
            }
            _lastLive[i] = live;
            _lastDamageDealt[i] = damageDealt;
            _lastActive[i] = active;
            _lastEnabled[i] = enabled;
            changed = true;
        }

        if (changed) _lastChange = Time.unscaledTime;
        var refresh = DamagePairs.RefreshDue(Time.unscaledTime, _lastRefresh, _lastChange);
        if (!changed && !refresh) {
            return;
        }
        if (refresh) _lastRefresh = Time.unscaledTime;
        if (!ShortBox.SendsOn()) {
            for (var i = 0; i < _onUnsent.Length; i++) {
                if (_onUnsent[i] && _lastLive[i] && Time.unscaledTime - _onUnsentAt[i] < ShortBox.LoseS) return;
            }
        }

        var data = new EntityNetworkData {
            Type = EntityComponentType.DamageHero
        };
        data.Packet.Write(_epoch);
        data.Packet.Write(++_sent);
        data.Packet.Write((byte) _hostDamageHeroes.Length);
        for (var i = 0; i < _hostDamageHeroes.Length; i++) {
            var damageHero = _hostDamageHeroes[i];
            // (coop, 0.7 sounds A) the box's thunk count, and the last one's place when it rose since the last send
            var placed = _thunks[i] != _thunksSent[i];
            DamageBoxWire.Write(data.Packet.Write, new DamageBox {
                Dealt = (byte) (damageHero != null ? damageHero.damageDealt : 0),
                Active = damageHero != null && damageHero.gameObject != null && damageHero.gameObject.activeSelf,
                Enabled = damageHero != null && (SyncsEnabled() ? damageHero.enabled : true),
                OnCount = _onCount[i], Thunks = _thunks[i], Placed = placed, ThunkX = _thunkAt[i].x,
                ThunkY = _thunkAt[i].y, Carried = _markUnsent[i]
            });
            if (placed) _thunksSent[i] = _thunks[i];
        }

        Sends++;
        Bytes += data.Packet.Length;
        if (!changed) {
            RefreshOnlySends++;
            RefreshOnlyBytes += data.Packet.Length;
        }

        System.Array.Clear(_onUnsent, 0, _onUnsent.Length);
        System.Array.Clear(_markUnsent, 0, _markUnsent.Length);
        SentOnFrame = Time.frameCount;
        if (TurnLog.Names.Length > 0 && GameObject.Host != null && TurnLog.Logs(GameObject.Host.name)) {
            TurnLog.Add(TurnLog.Now(), $"{GameObject.Host.name} boxes sent #{_sent} (changed {changed}), frame {Time.frameCount}");
        }

        SendData(data);
    }

    /// <inheritdoc />
    protected override void InitializeHost() {
    }

    /// <summary>(coop, 0.7 hits) A new scene host counts from its own start, under its own epoch.</summary>
    public override void InitializeHost(uint sceneHostEpoch) {
        _epoch = sceneHostEpoch;
        _sent = 0;
        base.InitializeHost(sceneHostEpoch);
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var epoch = data.Packet.ReadUInt();
        var count = data.Packet.ReadUShort();
        if (TurnLog.Names.Length > 0 && GameObject.Client != null && TurnLog.Logs(GameObject.Client.name)) {
            var old = DamageOrder.IsOld(epoch, count, _takenEpoch, _taken) ? " (older: dropped)" : "";
            TurnLog.Add(TurnLog.Now(), $"{GameObject.Client.name} boxes got #{count}{old}, frame {Time.frameCount}");
        }
        if (DamageOrder.IsOld(epoch, count, _takenEpoch, _taken)) {
            DamageOrder.Dropped++;
            return;  // an older snapshot resent after a newer one
        }

        if (epoch != _takenEpoch) {
            for (var i = 0; i < _onSeen.Length; i++) _onSeen[i] = -1; // a new scene host counts from its own start
            for (var i = 0; i < _thunkSeen.Length; i++) _thunkSeen[i] = -1;
        }

        _takenEpoch = epoch;
        _taken = count;
        var length = data.Packet.ReadByte();
        for (var i = 0; i < length; i++) {
            var box = DamageBoxWire.Read(data.Packet.ReadByte);
            var (damageDealt, active, enabled, onCount, thunks) = (box.Dealt, box.Active, box.Enabled, box.OnCount, box.Thunks);
            Vector2? thunkAt = box.Placed ? new Vector2(box.ThunkX, box.ThunkY) : null;
            if (i < _marked.Length) _marked[i] = box.Carried;
            if (i < _thunkSeen.Length) {
                var play = ThunkCounts.Sent() ? ThunkCounts.ToPlay(_thunkSeen[i], thunks) : 0;
                _thunkSeen[i] = thunks;
                for (var k = 0; k < play; k++) Thunk(i, thunkAt);
            }

            if (i < _sentOn.Length) {
                if (active && enabled && !_sentOn[i]) BoxOnFrame = Time.frameCount;
                _sentOn[i] = active && enabled;
            }

            if (i < _heldOff.Length) {
                // (coop, 0.7 hits) a lifted box no physics step has seen yet stays lifted; only its held off is renewed
                if (ShortBox.KeepsLift(_lifted[i] != null && _heldOff[i] != null, _onSeen[i], onCount,
                        ShortBox.Live(active, enabled, _lifted[i] is { Parent: var from } && from != null &&
                                                       from.gameObject.activeInHierarchy),
                        _onAt[i], Time.fixedTime)) {
                    _heldOff[i] = (damageDealt, active, enabled);
                    continue;
                }

                _heldOff[i] = null; // a newer state of the box than the held off
                var angled = _angled[i];
                Settle(i);
                var parents = i >= _clientDamageHeroes.Length || _clientDamageHeroes[i] == null ||
                              ParentsActive(_clientDamageHeroes[i].transform);
                var lostOn = !(_copyOn[i] && parents) &&
                             ShortBox.LostOn(_onSeen[i], onCount, ShortBox.Live(active, enabled, parents));
                if (_onSeen[i] != onCount) _countedAt[i] = Time.unscaledTime;
                _onSeen[i] = onCount;
                if (lostOn) {
                    Apply(i, damageDealt, true, true); // shows until a physics step has run with it on
                    if (!parents) Lift(i);
                    _onAt[i] = Time.fixedTime;
                    HoldOff(i, (damageDealt, active, enabled));
                    continue;
                }

                if (ShortBox.LeavesOff(active, Time.time, _ownUntil[i])) {
                    _copyOn[i] = _copyActive[i] = false;  // the scene host's word; the box's own timer puts it out
                    continue;
                }

                if (ShortBox.HoldsSwitch(_copyActive[i], _copyOn[i], active, enabled, _onAt[i], Time.fixedTime)) {
                    _angled[i] = angled; // the scene host's repeat of the off: the angle the hold began with
                    HoldOff(i, (damageDealt, active, enabled));
                    continue;
                }
            }

            Apply(i, damageDealt, active, enabled);
        }
    }

    /// <summary>(coop) Other games: box i's off held until a physics step has run with it, then applied by ReleaseObjects.
    /// </summary>
    private void HoldOff(int i, (byte Dealt, bool Active, bool Enabled) off) {
        _heldOff[i] = off;
        if (_angled[i] == null && GameObject.Client != null && i < _clientDamageHeroes.Length && _clientDamageHeroes[i] != null &&
            _clientDamageHeroes[i].gameObject != GameObject.Client &&
            _clientDamageHeroes[i].transform.IsChildOf(GameObject.Client.transform)) {
            var box = _clientDamageHeroes[i].transform;
            _angled[i] = (GameObject.Client.transform.eulerAngles.z, box.localPosition, box.localRotation, false);
        }

        if (_releases || !ShortBox.ReleasesItself(_copyOn[i])) return;
        _releases = true;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += ReleaseObjects;
    }

    /// <summary>(coop, 0.7 hits) Other games: an object held on whose own box is off (the Phantom's Dragoon Down, its child
    /// hurts) goes off in the first frame with a physics step behind it, with no wait for the scene host's next word;
    /// since 0.7.2 a box that is on too (ShortBox.ReleasesItself).</summary>
    private void ReleaseObjects() {
        var waits = false;
        for (var i = 0; IsControlled && i < _heldOff.Length; i++) {
            if (_heldOff[i] is not { } off || !ShortBox.ReleasesItself(_copyOn[i])) continue;
            if (ShortBox.HoldsOff(_onAt[i], Time.fixedTime)) {
                KeepAngle(i);
                waits = true;
                continue;
            }

            _heldOff[i] = null;
            Apply(i, off.Dealt, off.Active, off.Enabled);
            Settle(i);
            waits |= _heldOff[i] != null; // held anew: a marked wait this off ended (SwitchCopy)
        }

        if (waits) return;
        for (var i = 0; !IsControlled && i < _angled.Length; i++) DropAngle(i); // this game runs the enemy now
        StopReleases();
    }

    /// <summary>(coop, 0.7.3, a Bay Prawn's slash, NOTES 3700) Other games: a box held on for its physics step keeps the
    /// angle it had about its body, when the body's turn comes in that step: in the scene host's game the box was off
    /// before the turn. Before the physics step, as this runs in LateUpdate.</summary>
    private void KeepAngle(int i) {
        if (_angled[i] is not { } kept || _clientDamageHeroes[i] == null || GameObject.Client == null) return;
        var (box, body) = (_clientDamageHeroes[i].transform, GameObject.Client.transform);
        var turn = ShortBox.TurnBack(kept.Angle, body.eulerAngles.z, false);
        if (turn == 0f && !kept.Turned) return;
        box.localPosition = kept.Position;
        box.localRotation = kept.Rotation;
        box.position = body.position + Quaternion.Euler(0f, 0f, turn) * (box.position - body.position);
        var scale = box.parent.lossyScale;
        box.localRotation = Quaternion.Euler(0f, 0f, ShortBox.TurnBack(kept.Angle, body.eulerAngles.z, scale.x * scale.y < 0f)) *
                            kept.Rotation;
        _angled[i] = kept with { Turned = true };
    }

    /// <summary>(coop, 0.7.3) A box turned back in its hold gets its own pose on the body again.</summary>
    private void DropAngle(int i) {
        if (_angled[i] is not { } kept) return;
        _angled[i] = null;
        if (!kept.Turned || i >= _clientDamageHeroes.Length || _clientDamageHeroes[i] == null) return;
        _clientDamageHeroes[i].transform.localPosition = kept.Position;
        _clientDamageHeroes[i].transform.localRotation = kept.Rotation;
    }

    private void StopReleases() {
        if (_releases) MonoBehaviourUtil.Instance.OnLateUpdateEvent -= ReleaseObjects;
        _releases = false;
    }

    /// <summary>(coop, 0.7 sounds A) Other games: one of the scene host's thunks, at its place (or, its snapshot lost,
    /// at this game's box), as the game spawns it (TerrainThunkUtils.GenerateTerrainThunk).</summary>
    private void Thunk(int i, Vector2? at) {
        var box = i < _clientDamageHeroes.Length && _clientDamageHeroes[i] != null && _clientDamageHeroes[i].gameObject.activeInHierarchy
            ? _clientDamageHeroes[i]
            : i < _hostDamageHeroes.Length ? _hostDamageHeroes[i] : null;
        Vector2? place = at ?? (box != null ? (Vector2) box.transform.position : null);
        var prefab = GlobalSettings.Effects.EnemyNailTerrainThunk;
        if (place is not { } p || !prefab) return;
        prefab.Spawn(p, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
    }

    /// <summary>(coop, 0.7 hits) Whether every parent of a box is active (a box at the root has none off).</summary>
    private static bool ParentsActive(Transform box) => box.parent == null || box.parent.gameObject.activeInHierarchy;

    /// <summary>(coop, 0.7 hits, the Phantom's Dragoon Down Damager) Other games: a lost on's box whose parent is off
    /// here, moved as it is to the scene's top for its shown step, so the box alone comes on: not its parent's sprite,
    /// FSMs or other boxes, which switching the parent on would start. At its world place: under the copy's root it moved
    /// with her body's placement, 0.2 to 0.8 units within one show, while the host's stayed still (NOTES 2666).</summary>
    private void Lift(int i) {
        var root = GameObject.Client;
        if (_lifted[i] != null || i >= _clientDamageHeroes.Length || _clientDamageHeroes[i] == null || root == null ||
            !root.activeInHierarchy) return;
        var box = _clientDamageHeroes[i].transform;
        _lifted[i] = (box.parent, box.GetSiblingIndex(), box.localPosition, box.localRotation, box.localScale);
        box.SetParent(null, true);
    }

    /// <summary>(coop, 0.7 hits) A lifted box back under its parent, at its place there.</summary>
    private void Settle(int i) {
        DropAngle(i);
        if (_lifted[i] is not { } lifted) return;
        _lifted[i] = null;
        if (i >= _clientDamageHeroes.Length || _clientDamageHeroes[i] == null || lifted.Parent == null) return;
        var box = _clientDamageHeroes[i].transform;
        box.SetParent(lifted.Parent, false);
        box.SetSiblingIndex(lifted.Index);
        box.localPosition = lifted.Position;
        box.localRotation = lifted.Rotation;
        box.localScale = lifted.Scale;
    }

    /// <summary>(coop, 0.7.1, print only) Each of the copy's boxes that came on or went off since the last look, whatever
    /// switched it (the boxes' message, a replayed action, its own clip), with the frame.</summary>
    internal void LogBoxes() {
        _turnLogOn ??= new bool[_clientDamageHeroes.Length];
        for (var i = 0; i < _clientDamageHeroes.Length; i++) {
            var box = _clientDamageHeroes[i];
            var on = box != null && box.gameObject != null && box.gameObject.activeInHierarchy && box.enabled;
            if (on == _turnLogOn[i]) continue;
            _turnLogOn[i] = on;
            TurnLog.Add(TurnLog.Now(),
                $"{GameObject.Client.name} box {(box != null ? box.gameObject.name : "?")} {(on ? "on" : "off")} at its frame {Time.frameCount}");
        }
    }

    /// <summary>Other games: one box's state from the scene host, put on the copy's boxes.</summary>
    private void Apply(int i, byte damageDealt, bool active, bool enabled) {
        {
            if (i < _copyOn.Length) {
                if (ShortBox.ComesOn(_copyActive[i], _copyOn[i], active, enabled)) _onAt[i] = Time.fixedTime;
                _copyOn[i] = active && enabled;
                _copyActive[i] = active;
            }

            if (i < _hostDamageHeroes.Length && _hostDamageHeroes[i] != null &&
                _hostDamageHeroes[i].gameObject != null) {
                _hostDamageHeroes[i].damageDealt = damageDealt;
                if (DamagePairs.CopiesActivation(_hostDamageHeroes[i].gameObject == GameObject.Host)) {
                    _hostDamageHeroes[i].gameObject.SetActive(active);
                }
                if (SyncsEnabled()) _hostDamageHeroes[i].enabled = enabled;
            }

            if (i < _clientDamageHeroes.Length && _clientDamageHeroes[i] != null &&
                _clientDamageHeroes[i].gameObject != null) {
                _clientDamageHeroes[i].damageDealt = damageDealt;
                if (DamagePairs.CopiesActivation(_clientDamageHeroes[i].gameObject == GameObject.Client)) {
                    SwitchCopy(i, damageDealt, active, enabled);
                }
                if (SyncsEnabled()) _clientDamageHeroes[i].enabled = enabled;
            }
        }
    }

    /// <summary>(coop, 0.7 hits, NOTES 2068, 2156) The copy's box object to the scene host's active state; a switch-on the
    /// scene host marked (a replay it sent brought it) waits for that replay (SwitchOnWait), past the window it comes on
    /// with a fault line; any other switch-on at once.</summary>
    private void SwitchCopy(int i, byte damageDealt, bool active, bool enabled) {
        var gameObject = _clientDamageHeroes[i].gameObject;
        var waited = _waitingOn[i] is { } waiting ? Time.unscaledTime - waiting.Since : 0f;
        // (sweep A) only a replay this game can apply is waited for (SwitchOnWait.MarkHolds)
        var marked = _waitingOn[i] != null || i < _marked.Length && _marked[i] && SwitchOnWait.MarkHolds(true, HasSource(i));
        switch (SwitchOnWait.DecideFor(active, marked, gameObject.activeSelf, waited)) {
            case SwitchOnWait.Act.Wait:
                if (!_waitLogged[i]) {
                    _waitLogged[i] = true;
                    Logger.Info($"(coop) damager on waits for its replay: {gameObject.name} of " +
                                $"{(GameObject.Client != null ? GameObject.Client.name : "null")}, frame {Time.frameCount}");
                }

                // a wait starting: an arrival noted before it is stale
                if (_waitingOn[i] == null) SwitchOnWait.TakeArrival(gameObject.GetInstanceID());
                _waitingOn[i] = (_waitingOn[i]?.Since ?? Time.unscaledTime, damageDealt, enabled);
                return;
            case SwitchOnWait.Act.Fallback:
                // its replay late (a lost datagram's resend lands about 0.26 s on): shown now, at the size it has
                Logger.Info($"(print) marked on shown before its replay after {waited:0.000} s: {gameObject.name} of " +
                            $"{Owner()}, frame {Time.frameCount}");
                SetPending(i, _waitingOn[i]?.Since ?? Time.unscaledTime);
                break;
        }

        // an off ends the watch for a late replay
        if (!active) SetPending(i, float.NaN);

        // (coop, 0.7 hits) how each marked wait ended: its replay (print only, NOTES 2180) or an off, the box never shown
        if (_waitingOn[i] != null && waited < SwitchOnWait.HoldS) {
            var owner = GameObject.Client != null ? GameObject.Client.name : "null";
            var path = (gameObject.transform.parent != null ? gameObject.transform.parent.name + "/" : "") + gameObject.name;
            if (active) {
                Logger.Info($"(print) marked wait came with its replay after {waited:0.000} s: {gameObject.name} of " +
                            $"{owner}, frame {Time.frameCount}");
            } else if (ShortBox.ShowsCutWait(true, active)) {
                // (0.7 hits) its replay lost and the scene host's off already here: shown until a physics step has
                // run with it, its off held as a lost on's (ShortBox)
                Logger.Info($"(coop) damager on shown for a physics step, its wait ended by an off after " +
                            $"{waited:0.000} s: {path} of {owner}, replayed by {Sources(i)}, frame {Time.frameCount}");
                _waitingOn[i] = null;
                gameObject.SetActive(true);
                if (i < _copyOn.Length) {
                    _copyOn[i] = true;
                    // (0.7.1) its object too: the scene host's repeat of its off in the same frame put the box out unseen
                    _copyActive[i] = true;
                    _onAt[i] = Time.fixedTime;
                }
                if (i < _heldOff.Length) HoldOff(i, (damageDealt, active, enabled));
                return;
            } else {
                Logger.Info(SwitchOnWait.NeverShownLine(path, owner, waited, Sources(i), Time.frameCount));
            }
        }

        _waitingOn[i] = null;
        // (coop, 0.7 sounds A) a stage object no replay put out here: the follow puts it out, at the scene host's place
        if (active && !gameObject.activeSelf && ThrownComponent.WaitsForWord(gameObject)) {
            Logger.Info($"(print) damager on waits for the host's word: {gameObject.name} of {Owner()}, frame {Time.frameCount}");
            return;
        }

        gameObject.SetActive(active);
    }

    /// <summary>(coop, 0.7 sounds B) Each copy box whose shown state is held apart from the scene host's last: a
    /// switch-on waiting for its replay (the scene host's on) or ShortBox's held off (the scene host's off), for the
    /// takeover (TakeoverStates.CopyShows), which otherwise drops the hold.</summary>
    internal System.Collections.Generic.IEnumerable<(GameObject Box, bool LeadActive)> HeldBoxes() {
        for (var i = 0; i < _clientDamageHeroes.Length; i++) {
            if (_clientDamageHeroes[i] == null || _clientDamageHeroes[i].gameObject == null) continue;
            if (i < _waitingOn.Length && _waitingOn[i] != null) {
                yield return (_clientDamageHeroes[i].gameObject, true);
            } else if (i < _heldOff.Length && _heldOff[i] is { } off) {
                yield return (_clientDamageHeroes[i].gameObject, off.Active && off.Enabled);
            }
        }
    }

    /// <summary>Box i's watch for its late replay (NaN: none), kept in step with SwitchOnWait's count.</summary>
    private void SetPending(int i, float since) {
        if (float.IsNaN(_pendingSince[i]) != float.IsNaN(since)) SwitchOnWait.Watch(!float.IsNaN(since));
        _pendingSince[i] = since;
    }

    private string Owner() => GameObject.Client != null ? GameObject.Client.name : "null";

    /// <summary>(sweep A) Whether one of this game's hooked switch-ons resolves to box i's object.</summary>
    private bool HasSource(int i) => ReplaySources != null && i < _hostDamageHeroes.Length && _hostDamageHeroes[i] != null &&
                                     _hostDamageHeroes[i].gameObject != null &&
                                     ReplaySources(_hostDamageHeroes[i].gameObject).Length > 0;

    private string Sources(int i) => i < _hostDamageHeroes.Length && _hostDamageHeroes[i] != null &&
                                     _hostDamageHeroes[i].gameObject != null
        ? ReplaySources?.Invoke(_hostDamageHeroes[i].gameObject) ?? "none"
        : "none";

    private string States() => GameObject.Client == null
        ? "none"
        : string.Join(", ", GameObject.Client.GetComponents<PlayMakerFSM>().Select(f => $"{f.FsmName}/{f.ActiveStateName}"));

    /// <summary>
    /// Whether the components' enabled states are synced. Not inlined: the hitbox_damage check's twin skips it, which
    /// gives false, as before this was synced.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool SyncsEnabled() => true;

    /// <inheritdoc />
    public override void Destroy() {
        StopReleases();
        for (var i = 0; i < _lifted.Length; i++) Settle(i);
        // (coop, 0.7 hits) its boxes stop watching for late replays
        for (var i = 0; i < _pendingSince.Length; i++) SetPending(i, float.NaN);
        // (coop, 0.7 sounds A, NOTES 2393) by reference: once its room unloads, Unity's `!= null` is false for the
        // destroyed damager, so every room's entries stayed in this static map with their whole component, and the
        // room's clips stayed loaded (the round's short memory run: +120 MB and 223 clips against 0.6.0's +25 and 7)
        var released = ReleasesBoxes();
        foreach (var damager in _hostDamageHeroes.Concat(_clientDamageHeroes)) {
            if ((released ? damager is not null : damager != null) && Boxes.TryGetValue(damager!, out var box) &&
                box.Of == this) Boxes.Remove(damager!);
        }
    }

    /// <summary>(coop, 0.7 sounds A) EntityManager, at each scene change once every entity is destroyed: no box of the
    /// old room stays (NOTES 2393).</summary>
    internal static void ClearBoxes() {
        if (ReleasesBoxes()) Boxes.Clear();
    }

    /// <summary>(coop, 0.7) Whether a destroyed room's boxes leave the static map. Not inlined: its twin skips it
    /// (false), and they stay, as before this fix.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool ReleasesBoxes() => true;
}
