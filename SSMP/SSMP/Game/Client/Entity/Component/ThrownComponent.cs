using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker.Actions;
using SSMP.Fsm;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component makes what an enemy spawns from the pool (its thrown attacks, and the visible effects that go with
/// them) fly, and end, as the scene host's do. SSMP copies the spawn, so each game spawns its own at the scene host's
/// place, but each then ran its own: a random spread, a direction or aim picked in the scene host's game alone, or a
/// random fuse came out differently (Trobbio's bombs and tornadoes, the Vampire Gnat's sickle). The scene host numbers
/// each such object and, about 15 times a second (and at once when one would be off or changes state), sends where the
/// live ones are, how fast they move, and the state and float variables of their FSMs; the other games move their copy
/// there, predicted to now, each frame after the copy's own FSM and physics have run, and give its FSMs the host's
/// values and each new state the host's enters.
internal class ThrownComponent : EntityComponent {
    /// <summary>
    /// Seconds between the scene host's regular updates.
    /// </summary>
    private const float SendInterval = 1f / 15f;

    /// <summary>
    /// Seconds past the last update a copy is still moved; after that (a lost update, or the scene host gone) the
    /// copy goes on by itself.
    /// </summary>
    private const float MaxPrediction = 0.25f;

    /// <summary>
    /// Units the other games' copy may be off the scene host's (by what they predict from the last update) before an
    /// update goes out at once: a sickle turning back or a bomb bouncing would otherwise be up to 3 units off until the
    /// next regular update.
    /// </summary>
    private const float MaxError = 0.5f;

    /// <summary>
    /// Least seconds between two updates.
    /// </summary>
    private const float MinInterval = 1f / 60f;

    /// <summary>
    /// The most FSMs of an object, and float variables of an FSM, an update carries.
    /// </summary>
    private const int MaxFsms = 4;

    private const int MaxFloats = 32;

    /// <summary>
    /// (coop) The ground's layer, which a solid copy's predicted move must not cross.
    /// </summary>
    private static readonly int TerrainMask = LayerMask.GetMask("Terrain");

    /// <summary>
    /// A state index for an FSM with no known state.
    /// </summary>
    private const byte NoState = byte.MaxValue;

    /// <summary>
    /// Numbers from here up are the stage objects below; spawns take 1 up to here.
    /// </summary>
    private const byte FirstStageNumber = 200;

    /// <summary>
    /// Stage objects an enemy's fight sets off whose own FSMs pick at random, which every game ran on its own: by the
    /// enemy's name, the objects under the enemy's parent whose children the scene host's game follows for the others,
    /// each child with the parts of it whose place is followed too. Trobbio's fireworks: the stage shuffles them, puts
    /// each low or high and each shifts its burst at random, so the friend's came in another order and at other heights.
    /// His trapdoor bursts: the stage picks a side, a pattern and a delay for each, so the friend's came from other
    /// trapdoors. (coop) An entry with a rest state counts an object whose first FSM is in that state as not out: the
    /// scene host's game sends only those in action, and the other games switch off theirs at rest, so their own room
    /// FSM's picks never show (each game dropped the Skull King's boulders nearest its own hero, by the room's own Drop
    /// FSM). (coop) The Ant Trapper's barb traps: each barb's own FSM throws it to its rest place moved at random
    /// (TranslateRandom), so the friend's lay 1.1 to 3.2 units from the host's, hurting, for its whole life (NOTES 339).
    /// (coop) The Beastfly's summon cages: each picks where it drops at random (RandomFloat, SetPosition), so the
    /// friend's fell up to 5.8 units from the host's, hurting (NOTES 342). (coop, 0.4.1) The Ant Trapper's ground spikes
    /// (Spike Traps: three spikes rising after her leaps, each FSM resting in Idle): each game put them on its own places
    /// of a 3-unit grid, about 3 units from the host's for about 0.7 s, hurting (NOTES 618).
    /// </summary>
    private static readonly Dictionary<string, (string Container, string[] Parts, string? AtRest)[]> StageFollowed = new() {
        ["Trobbio"] = [("Flare Glitter", ["Explosion", "Pt Antic"], null), ("Trapdoor Bursts/Bursts", [], null)],
        ["Tormented Trobbio"] = [("Flare Glitter", ["Explosion", "Pt Antic"], null), ("Trapdoor Bursts/Bursts", [], null)],
        ["Skull King"] = [("Boulders Battle", [], "Dormant")],
        ["Bone Hunter Trapper"] = [
            ("Barb Traps", [], "Dormant"), ("Barb Traps - Add After Intro", [], "Dormant"), ("Spike Traps", [], "Idle")
        ],
        ["Bone Flyer Giant"] = [("Summon Cages", [], "Dormant")],
        // (coop, 0.7.3) the Blue Angel's beams (random places and turns) and the floor she drops, lifts and sinks: each
        // Drop Plat moves one of its two platforms
        ["Blue Angel"] = [
            ("RapidShot Control/Set 3", [], "Idle"), ("RapidShot Control/Set 4", [], "Idle"),
            ("Drop Plat Control", ["Platform A", "Platform B"], null)
        ],
        // (coop, 0.7.3) the Blue Whale's nine vines: placed at random on both sides of her
        ["Blue Whale Boss"] = [("Vine Sets", [], null)],
        // (coop, 0.7.3) Grand Mother Silk's floor spikes, each with its spikes (SilkSpikes)
        ["Silk Boss"] = [(SilkSpikes.Holder, ["Art"], "Idle")],
        // (coop, 0.7 hits) the Fourth Chorus's lava rocks: his Punch's rocks fell in the scene host's game alone
        [SongGolemRocks.Enemy] = System.Array.ConvertAll(SongGolemRocks.Pools,
            p => (p, System.Array.Empty<string>(), (string?) SongGolemRocks.AtRest)),
        // (coop, 0.7.1 hits) the Cogwork Dancers' dives
        [DanceDives.Dancer] = System.Array.ConvertAll(DanceDives.Patterns,
            p => (p, System.Array.Empty<string>(), (string?) null)),
        [DanceDives.Clover[0].Stage] = System.Array.ConvertAll(DanceDives.Clover[0].Patterns,
            p => (p, System.Array.Empty<string>(), (string?) null)),
        [DanceDives.Clover[1].Stage] = System.Array.ConvertAll(DanceDives.Clover[1].Patterns,
            p => (p, System.Array.Empty<string>(), (string?) null))
    };

    /// <summary>(coop, <see cref="StagePicks.Senders"/>) This room's such FSMs, and the picks of each held off now.</summary>
    private readonly List<(PlayMakerFSM Fsm, bool PicksOnly, List<HutongGames.PlayMaker.FsmStateAction> Held)> _senders = [];

    /// <summary>(coop, 0.7.3, <see cref="StageAims"/>) This room's such FSMs, and what each aims at once it runs.</summary>
    private readonly Dictionary<PlayMakerFSM, HutongGames.PlayMaker.FsmGameObject?> _aims = new();

    /// <summary>
    /// (coop, 0.4 enemies) Stage objects found from a scene root (GameObject.Find of the path), whose children with
    /// names starting with the prefix are followed as StageFollowed's, never at rest: the Beastfly's arena platforms. Her
    /// fight breaks them (PLAT BREAK: Break, the collider off, then Reform at a target place) in the scene host's game
    /// alone: in 90 s of her fight the host's broke 39 times, the friend's twice, both at its start (probe_lava_plats).
    /// Her tar shot copy then landed where the host's platform lay and found no surface under its Splat rays, broke by
    /// itself, and took its burners 0.5 s before the host's (1 copy in 4 to 9, every order). Both sets break in her fight:
    /// her own scene's and the Song Golem's (the same arena). Other rooms of her name have neither: Find gives null.
    /// </summary>
    /// <remarks>(coop, 0.7 sounds B; the project's go, NOTES 1809) The Dock Foremen's room (Dock_09): four barrels
    /// each hold a DF Lava Rock (a FireballProjectile). The slasher's spin breaks them in both games, and each game flung
    /// its own rock (Breakable.FlingDebrisPart: a random angle and speed), so in one game it bounced three times and blew
    /// up and in the other it lay elsewhere or fell in the lava, hurting where the host's was not (3 of 4 forced runs,
    /// NOTES 1745). Followed, the other games' rock shows, flies, warns and blows up as the host's (FireballFollow).
    /// </remarks>
    private static readonly Dictionary<string, (string Path, string Prefix)[]> StageRoot = new() {
        ["Bone Flyer Giant"] = [("/Boss Scene Beastfly/Lava Plats", "Song Golem Floor"), ("/Boss Scene/Lava Plats", "Song Golem Floor")],
        ["Dock Guard Slasher"] = [("/brk_barrel_03", "DF Lava Rock"), ("/brk_barrel_03 (1)", "DF Lava Rock"),
            ("/brk_barrel_04", "DF Lava Rock"), ("/brk_barrel_04 (2)", "DF Lava Rock")]
    };

    /// <summary>
    /// (coop) Stage objects beside the enemy (children of its parent) whose names start with one of these, followed as
    /// StageFollowed's are: the Bell Beast's falling bells each pick where they fall and how they bounce at random and
    /// fall by their own physics, so the friend's were up to 16.4 units from the host's. With a rest state as
    /// StageFollowed's. (coop, 0.7.3) The Blue Angel's three lenses each carry their Grabber Parent after a hero.
    /// </summary>
    private static readonly Dictionary<string, (string[] Prefixes, string[] Parts, string? AtRest)> StageBeside = new() {
        ["Blue Angel"] = (["Angel_Lense_Grab"], ["Grabber Parent"], "Dormant"),
        ["Bone Beast"] = (["BoneBeast DropBell", "BoneBeast AtkBell"], [], "Dormant")
    };

    /// <summary>
    /// (coop) Whether an enemy of this name has stage objects its game follows, so it gets this component even if it
    /// spawns nothing from the pool.
    /// </summary>
    public static bool HasStage(string name) =>
        StageFollowed.ContainsKey(name) || StageBeside.ContainsKey(name) || StageOwn.ContainsKey(name) ||
        RootFollowed.ContainsKey(name) || FlungThrows.Has(name);

    /// <summary>
    /// (coop) A boss's own objects (its descendants of these names, which its start lets go of) followed as stage
    /// objects: its FSM throws and moves them, and SSMP's copy of the boss runs no FSM, so the other games' copies of
    /// them stayed on the copy or flew by their own physics (the Phantom's pin, apart in 138 of 156 samples; the Last
    /// Judge's censer, up to 9.9 units). In the scene host's game the original's are followed, in the others the copy's;
    /// those the boss's start lets go of (LetGo: the pin, the censer) are let go of on the copy too, the others stay on
    /// it (the censer's slam), so each has the same path as the original's.
    /// </summary>
    private static readonly Dictionary<string, (string Name, bool LetGo)[]> StageOwn = new() {
        ["Phantom"] = [("Pin Projectile", true)],
        ["Last Judge"] = [("Censer Throw", true), ("Censer Slam", false), ("Censer Slam Flame", false)]
    };

    /// <summary>
    /// (coop) Objects at the top of an enemy's room that its FSM throws, by the enemy's name: the FSM variables that hold
    /// them, each with the one that holds the hand it is thrown from. Each is followed itself: its place and FSM states, not its being shown, which its own FSM keeps. SSMP's
    /// copy of the enemy holds one of its own (the Dock Foremen's room has two Projectiles), so the scene host's game
    /// sends the one its enemy holds and the others move the one their copy holds. The Dock Guard Slasher throws his
    /// Projectile and catches it on its way back, and each game flew its own from the copied throw: the friend's flew up
    /// to 5.7 units off the scene host's, or still showed 1.7 s after the host's was caught (a gate round).
    /// </summary>
    private static readonly Dictionary<string, (string Thrown, string Hand)[]> RootFollowed = new() {
        ["Dock Guard Slasher"] = [("Projectile", "Throw Point")]
    };

    /// <summary>
    /// A spawned object the scene host's game follows: its FSMs, and where it was at the last send, its velocity
    /// then, when, and its FSMs' states.
    /// </summary>
    /// <summary>
    /// (coop) Every copy's enemy damager in this game: its hits reach props only (StageBreaks, GamePatcher's hook).
    /// </summary>
    internal static readonly HashSet<DamageEnemies> CopyBreakers = [];

    /// <summary>
    /// (coop, 0.7 hits) Every copy's object in this game: a breakable breaker under one passes props by (PropShare), as
    /// the scene host's game sends its original's breaks (Sounds B: the Black Thread Skull King's Abyss
    /// Bullet(Clone)/Impact Effects broke a Bone_15 prop in the follower's game only, run 2026-12-08_131806).
    /// </summary>
    internal static readonly HashSet<GameObject> CopyRoots = [];

    /// <summary>(Hits, NOTES 2395) Each scene change empties both copy sets (EntityManager.OnSceneChanged, as it clears
    /// the room's entities): they were never emptied, so a pooled object once a copy stayed one in every later room.
    /// (0.7.1 sounds A) And CopyFsms: GiveBack can't take out a copy the room's unload has destroyed, and a stage copy is
    /// never given back, so each kept its FSM and parts in memory for the session.
    /// </summary>
    internal static void ForgetsCopies() {
        CopyBreakers.Clear();
        CopyRoots.Clear();
        CopyFsms.Clear();
    }

    /// <summary>(coop, 0.7 hits) Whether that component is under a copy's object (<see cref="CopyRoots"/>).</summary>
    internal static bool UnderCopy(UnityEngine.Component part) {
        if (CopyRoots.Count == 0) return false;
        for (var t = part.transform; t != null; t = t.parent) {
            if (CopyRoots.Contains(t.gameObject)) return true;
        }

        return false;
    }

    /// <summary>(coop, 0.4 enemies) Other games: each followed copy by its FSMs, while it is followed (OwnRays).</summary>
    private static readonly Dictionary<HutongGames.PlayMaker.Fsm, Copy> CopyFsms = new();

    private sealed class Followed {
        /// <summary>(coop, 0.7.3) A stage object's first update since it came out, and the other players' touches it took
        /// since (SilkSpikes).</summary>
        public ushort From;
        public readonly HashSet<int> Counted = [];

        public readonly GameObject GameObject;
        public readonly PlayMakerFSM[] Fsms;
        public readonly byte[] States;
        public readonly Object[] Parts;

        /// <summary>(coop) Its hero damagers, its children's included (StageDamage).</summary>
        public readonly DamageHero[] Damagers;

        /// <summary>(coop) Its enemy damagers, its children's included (StageBreaks).</summary>
        public readonly DamageEnemies[] EnemyDamagers;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Time;

        /// <summary>(coop) The move between the last two sends, against which a new one turns back (SentSpeed).</summary>
        public Vector2 Move;

        /// <summary>(coop, 0.7.4) Whether it is out by ThrownRule (AllLieStill).</summary>
        public bool ByRule;

        /// <summary>(coop, 0.7.4) Whether its last update had its body free (ThrownRule.Lands).</summary>
        public bool ToldFree;
        public byte[] SentHurts = [];

        /// <summary>(coop, 0.7.4) Its name, read once, and what Write fills for each update (Filled).</summary>
        public readonly string Name;
        public readonly bool[] PartsOn;
        public readonly int[] Hurts, Breaks;

        /// <summary>(coop, 0.7.1 looks) Whether its body flew it at the last send (SentSpeed.BodyStops).</summary>
        public bool Flew;

        /// <summary>(coop) A boss's own object it carries (not let go of: the Last Judge's Censer Slam): no speed is sent
        /// for it (SentSpeed).</summary>
        public bool Carried;

        /// <summary>
        /// (coop) The entity's FSM, state and action that spawned it (NoState for a stage object), sent with it so a
        /// game that comes into the room later spawns its own copy from the same action.
        /// </summary>
        public (byte Fsm, byte State, byte Action) Spawner = (NoState, NoState, NoState);

        /// <summary>(coop, 0.7.1 looks) A bomb's bounces so far, and those the last send carried (BombBounces).</summary>
        public byte Bounces, SentBounces;

        /// <summary>(coop, 0.7.3) A corpse's piece, and when it blew up (NaN: not yet; FollowedCorpses.BlownS).</summary>
        public bool Piece;
        public float BlownAt = float.NaN;

        /// <summary>(coop, 0.7.3) A pirate cannon's ball: its FSM with its floor hits left (CannonballBursts), or null.</summary>
        private readonly PlayMakerFSM? _ball;
        private readonly HutongGames.PlayMaker.FsmInt? _hitsLeft;

        /// <summary>(coop, 0.7.1 looks) The parts' bits the last send carried, and whether a switched box goes out at once
        /// (PartSends).</summary>
        public byte[]? SentParts;
        public bool SendsParts;

        /// <summary>(coop, 0.7.3) Whether it, a glob, holds this game's hero (GlobCatches); null for another object.</summary>
        public readonly System.Func<bool>? Caught;

        /// <summary>(coop, 0.7.4) Its FSM a needle's knock is sent to (KnockedFsm), -1: none. Its Bounces count the knocks.</summary>
        public int KnockFsm = -1;

        public Followed(GameObject gameObject) {
            GameObject = gameObject;
            Fsms = FsmsOf(gameObject);
            Parts = PartsOf(gameObject);
            Damagers = gameObject.GetComponentsInChildren<DamageHero>(true);
            EnemyDamagers = gameObject.GetComponentsInChildren<DamageEnemies>(true);
            Name = gameObject.name;
            (PartsOn, Hurts, Breaks) = (new bool[Parts.Length], new int[Damagers.Length], new int[EnemyDamagers.Length]);
            States = new byte[Fsms.Length];
            Position = gameObject.transform.position;
            Time = UnityEngine.Time.time;
            for (var i = 0; i < States.Length; i++) {
                States[i] = NoState;
            }

            (_ball, _hitsLeft) = HitsLeft(gameObject, Fsms);
            Caught = CaughtOf(gameObject, Fsms);
        }

        /// <summary>(coop, 0.7.3) A pirate cannon's ball's floor hits so far, in the byte of a bomb's bounces.</summary>
        public void CountsHits() {
            if (_hitsLeft == null || _ball == null) return;
            Bounces = CannonballBursts.WithHit(Bounces, CannonballBursts.Hits(_ball.ActiveStateName, _hitsLeft.Value,
                CannonballBursts.HitOf(Bounces)));
        }
    }

    /// <summary>(coop, 0.7.3) Whether a glob holds this game's hero (GlobCatches.Holds); null for another object.</summary>
    private static System.Func<bool>? CaughtOf(GameObject gameObject, PlayMakerFSM[] fsms) {
        if (!GlobCatches.Catches(gameObject.name)) return null;
        var fsm = System.Array.Find(fsms, f => f != null && f.FsmName == GlobCatches.Fsm);
        if (fsm == null) return null;
        var caught = fsm.FsmVariables.FindFsmBool(GlobCatches.Caught);
        return () => GlobCatches.Holds(caught?.Value, fsm.ActiveStateName);
    }

    /// <summary>(coop, 0.7.3) A pirate cannon's ball's FSM and its floor hits left (CannonballBursts); none for another object.</summary>
    private static (PlayMakerFSM?, HutongGames.PlayMaker.FsmInt?) HitsLeft(GameObject gameObject, PlayMakerFSM[] fsms) {
        if (!CannonballBursts.IsBall(gameObject.name) || !CannonballBursts.Shares()) return (null, null);
        var ball = System.Array.Find(fsms, f => f != null && f.FsmName == CannonballBursts.Fsm);
        return (ball, ball == null ? null : ball.FsmVariables.FindFsmInt(CannonballBursts.Count));
    }

    /// <summary>
    /// Another game's copy of a followed object: its FSMs and the scene host's state last given to each.
    /// </summary>
    private sealed class Copy {
        public readonly GameObject GameObject;

        /// <summary>(coop, 0.7.4) Its name, read once: Unity builds a new string each time.</summary>
        public readonly string Name;
        public bool Recovered;
        public readonly PlayMakerFSM[] Fsms;
        public readonly byte[] Given;

        /// <summary>(coop, 0.6) Each FSM's state at the last late update (OwnBreak).</summary>
        public readonly byte[] Last;

        /// <summary>(coop, 0.6) Each FSM whose own break was sent to the scene host (OwnBreak): its state stays its own.
        /// </summary>
        public readonly bool[] Held;

        /// <summary>(coop, 0.7.4) Whether it broke here on this game's own player (ThrownBreaks.GivesOn).</summary>
        public bool Broke => System.Array.IndexOf(Held, true) >= 0;
        public readonly Object[] Parts;

        /// <summary>(coop) Its hero damagers, in the scene host's object's order (StageDamage).</summary>
        public readonly DamageHero[] Damagers;

        /// <summary>(coop) Its enemy damagers, in the scene host's object's order (StageBreaks): props only.</summary>
        public readonly DamageEnemies[] EnemyDamagers;

        /// <summary>
        /// (coop) Its body, if it has one with a collider of its own that is not a trigger: while that body is dynamic
        /// it hits the ground in the scene host's game, so its path never goes through it.
        /// </summary>
        public readonly Rigidbody2D? SolidBody;

        /// <summary>(coop, 0.3.21) Its culled Animators set to always animate while it is a copy (Culling).</summary>
        public readonly List<Animator> Animating = [];

        /// <summary>(coop, 0.4 enemies) When this copy was made (game time): one that never gets an update ends.</summary>
        public readonly float Made;

        /// <summary>(coop, 0.4 enemies) HoldsLanded: whether its solid body has flown dynamic since it last rested; where
        /// it rests since its own FSM made that body kinematic, and the update in hand then; whether that rest has ended
        /// (it follows as before until it flies again).</summary>
        public bool Flew;

        /// <summary>(coop, 0.7 hits) Each of its FSMs and another copy's collider that entered that FSM's trigger
        /// (OneContact).</summary>
        public readonly HashSet<(HutongGames.PlayMaker.Fsm, Collider2D)> Met = [];

        /// <summary>(coop, 0.7 sounds B) Whether it flies by itself, past the prediction with no update (ThunkFollow:
        /// its own touch counts again).</summary>
        public bool Released;

        /// <summary>(coop, 0.7.1 world) The update it touched the lava in (LavaWaits): until a newer one it stays at the
        /// scene host's last place.</summary>
        public float LavaAt = -1f;

        /// <summary>(coop, 0.7 sounds B) Its FSM ThunkFollow lists, if any, read once.</summary>
        public readonly HutongGames.PlayMaker.Fsm? ThunkFsm;
        public Vector2? RestsAt;
        public float RestUpdate;
        public bool Unheld;

        /// <summary>(coop, 0.7 sounds B, OwnBounce) The vertical speed the stage follow last gave it, and when its own
        /// FSM last turned its fall up.</summary>
        public float SetY;
        public float BouncedAt = float.NegativeInfinity;

        /// <summary>(coop, 0.7 sounds A, CopyClamps.CarriedAt) How far the copy's clamp listener moved it for drawing
        /// this frame, taken off again before the physics step so it hits where SSMP placed it.</summary>
        public Vector2 DrawShift;

        /// <summary>(coop, 0.7 sounds A, NOTES 2448) Where its copied FSM put it out before the scene host's first update
        /// of it (StageStarts), and the newest place sent for the host's enemy then: both are the host's, of one moment,
        /// so a clamp draws it by them until that update (HostPlaces). NaN: not put out so.</summary>
        public Vector2 StartAt = new(float.NaN, float.NaN), StartBody = new(float.NaN, float.NaN);

        /// <summary>(coop, 0.7 sounds A, PlacedLandings) The bounce the next two count from, and whether the host's
        /// updates since then showed its bell rising, and then falling.</summary>
        public float PhaseFrom = float.NegativeInfinity;
        public bool HostRose, HostFell;

        /// <summary>(coop, 0.7 sounds B, OwnStates.Holds) The FSM with a listed state (-1: none), each FSM's state at the
        /// last late update or Give, the listed state its own FSM last entered, and the horizontal speed the follow last
        /// gave it (SetY its vertical one).</summary>
        public readonly int OwnFsm = -1;
        public readonly string?[] Seen;
        public string? OwnState;
        public float SetX;

        /// <summary>(coop, 0.7 sounds B) Its x where the follow or its own motion last left it at a late update.</summary>
        public float PlacedX = float.NaN;

        /// <summary>(coop, 0.7 looks, OwnAhead) When its own FSM got ahead of the host's update in hand, unscaled (NaN: not
        /// ahead), and whether the hold's cap was said for it.</summary>
        public float AheadAt = float.NaN;
        public bool AheadCapped;

        /// <summary>(coop, 0.7.3) Which parts its own animation alone sets (ThrownCopies.OwnPart), by their place in Parts.</summary>
        public readonly bool[] Own;

        /// <summary>(coop, 0.7.1 looks) The parts that are its burst (OwnAhead.IsBlast), by their place in Parts.</summary>
        public readonly int[] Blasts;

        /// <summary>(coop, 0.7.1 looks) How many of the scene host's bounces this copy has rung (BombBounces).</summary>
        public byte Rung;

        /// <summary>(coop, 0.7.3) A pirate cannon's ball's floor hits left, by the scene host's (CannonballBursts), or null.</summary>
        public readonly HutongGames.PlayMaker.FsmInt? HitsLeft;
        private readonly HutongGames.PlayMaker.Fsm? _ball;
        private readonly HutongGames.PlayMaker.FsmFloat? _fuse;
        private readonly HutongGames.PlayMaker.FsmBool? _struck;

        /// <summary>(coop, 0.7.3) Whether it, a glob, holds this game's hero (GlobCatches); null for another object.</summary>
        private readonly System.Func<bool>? _caught;

        /// <summary>(coop, 0.7.3) Whether it holds this game's hero, and is followed no more (GlobCatches).</summary>
        public bool HoldsHero => _caught != null && GlobCatches.IsOwn(_caught());

        private float _enteredAt = float.NaN, _hitAt = float.NegativeInfinity;

        /// <summary>(coop, 0.7.3) Each late update of a followed ball: its hits left, and whether it touched something since
        /// the last one (its FSM came into a state again).</summary>
        public void TakesHits(byte hostHits, float hostVy) {
            if (HitsLeft == null || _ball?.ActiveState is not { } state) return;
            HitsLeft.Value = CannonballBursts.Left(CannonballBursts.HitOf(hostHits), hostVy);
            if (!Released && _struck?.Value == true && _fuse != null && CannonballBursts.WaitsForWord()) {
                _struck.Value = false;
                _fuse.Value = CannonballBursts.LongFuse;
            }

            if (state.RealStartTime == _enteredAt) return;
            _enteredAt = state.RealStartTime;
            _hitAt = UnityEngine.Time.time;
        }

        /// <summary>(coop, 0.7.3) Whether the log has said that this ball let its last floor hit go, or held its flight.</summary>
        public bool LeftFloor, HeldFlight;

        /// <summary>(coop, 0.7.3) Says once a ball in the debug log what of its own it leaves to the host's word.</summary>
        public void SaysWaits(ref bool said, string what) {
            if (said) return;
            said = true;
            Logger.Debug($"(coop) {GameObject.name} {Number}: its {what} waits for the host's burst");
        }

        /// <summary>(coop, 0.7.3) Whether this FSM is a followed ball's that has just touched something (CannonballBursts).</summary>
        public bool JustHit(HutongGames.PlayMaker.Fsm fsm) =>
            HitsLeft != null && fsm == _ball && !Released && !CannonballBursts.Touches(UnityEngine.Time.time - _hitAt);

        /// <summary>(coop, 0.7 sounds B, WallTurns) The x speed of the scene host's last update given (NaN: none yet).</summary>
        public float GivenVx = float.NaN;

        /// <summary>(coop, 0.7 sounds B, OwnOff) Each part: whether the follow left it on at the last late update; a stage
        /// copy's, when its own FSM switched it off while the host's word still showed it, or on while that word was still
        /// off (OwnOn) (-infinity: not held).</summary>
        public readonly bool[] LeftOn;
        public readonly float[] OwnOffAt;
        public readonly float[] OwnOnAt;

        /// <summary>(coop, 0.7.1 looks) Each part: when its own blast, begun before the host's word, ended by itself with
        /// that word still off (OwnOff.EndedFirst; -infinity: not held).</summary>
        public readonly float[] OwnEndAt;

        /// <summary>(coop, 0.7.1 hits) Its parts are its own animation's alone (DanceDives.OwnParts,
        /// StageStarts.OwnParts, ThrownCopies.OwnParts).</summary>
        public readonly bool OwnParts;

        /// <summary>(coop, 0.7.1 looks) The how-manyth copy made in this game (OwnOff.Drops, pop_ends+missing's twin).</summary>
        public readonly int Number = ++_made;

        /// <summary>(coop, 0.7.4) Its FSM a needle's knock is sent to (-1: none), and this game's own knock the scene host's
        /// word is awaited for: when (NaN: none), the state it was knocked in, and the knocks before it (ThrownRule).</summary>
        public int KnockFsm = -1;
        public float KnockedAt = float.NaN;
        public byte KnockState, KnockSeen;

        /// <summary>(coop, 0.7.4) When that wait ended (NaN: never), and how far ahead of the scene host's the copy was
        /// (ThrownRule.LeadLeft).</summary>
        public float FadesFrom = float.NaN;
        public Vector2? Ahead;

        /// <summary>(coop, 0.7.4) Whether its enemy flung it (IsOwnFling), read once.</summary>
        public bool? Flung;

        /// <summary>(coop, 0.7.4) The body a flung copy flies and lands with: SolidBody, or one whose box is a trigger
        /// (a pin, a javelin), which its own script lands.</summary>
        public Rigidbody2D? FlungBody;
        private static int _made;

        public Copy(GameObject gameObject) {
            GameObject = gameObject;
            Name = gameObject.name;
            Made = UnityEngine.Time.time;
            Fsms = FsmsOf(gameObject);
            // (coop, 0.7 sounds B) its owner, where its own start may never store it (OwnerSlot: the Widow's bell's Self)
            foreach (var fsm in Fsms) {
                if (fsm == null) continue;
                foreach (var variable in fsm.FsmVariables.GameObjectVariables) {
                    if (OwnerSlot.Fills(variable.Name, variable.Value == null)) variable.Value = gameObject;
                }
            }
            Parts = PartsOf(gameObject);
            LeftOn = new bool[Parts.Length];
            OwnOffAt = new float[Parts.Length];
            OwnOnAt = new float[Parts.Length];
            OwnEndAt = new float[Parts.Length];
            OwnParts = DanceDives.OwnParts(gameObject.name) || ThrownCopies.OwnParts(gameObject.name) ||
                       StageStarts.OwnParts(gameObject.name, gameObject.transform.parent != null ? gameObject.transform.parent.name : null);
            for (var i = 0; i < OwnOffAt.Length; i++) {
                OwnOffAt[i] = OwnOnAt[i] = OwnEndAt[i] = float.NegativeInfinity;
                // as made: a part on at its making is not its own start (OwnOn)
                LeftOn[i] = Parts[i] is GameObject part && part != null && part.activeSelf;
            }
            Damagers = gameObject.GetComponentsInChildren<DamageHero>(true);
            EnemyDamagers = gameObject.GetComponentsInChildren<DamageEnemies>(true);
            foreach (var damager in EnemyDamagers) {
                if (damager != null) CopyBreakers.Add(damager);
            }
            CopyRoots.Add(gameObject);

            if (gameObject.TryGetComponent<Rigidbody2D>(out var body) && System.Array.Exists(
                    gameObject.GetComponentsInChildren<Collider2D>(true), c => c.attachedRigidbody == body && !c.isTrigger)) {
                SolidBody = body;
            }
            Own = System.Array.ConvertAll(Parts, p => {
                var at = p is GameObject o && o != null ? o.transform :
                    ThrownCopies.OwnBoxes(gameObject.name) && p is UnityEngine.Component c && c != null ? c.transform : null;
                while (at != null && at != gameObject.transform && !ThrownCopies.OwnPart(gameObject.name, at.name)) at = at.parent;
                return at != null && at != gameObject.transform;
            });
            Blasts = Enumerable.Range(0, Parts.Length).Where(i => Parts[i] is GameObject part &&
                part.transform.parent == gameObject.transform && OwnAhead.IsBlast(gameObject.name, part.name)).ToArray();
            (var ball, HitsLeft) = ThrownComponent.HitsLeft(gameObject, Fsms);
            _ball = ball == null ? null : ball.Fsm;
            _fuse = _ball?.Variables.FindFsmFloat("Timer");
            _struck = _ball?.Variables.FindFsmBool("Rebounded");
            _caught = CaughtOf(gameObject, Fsms);
            Given = new byte[Fsms.Length];
            Seen = new string?[Fsms.Length];
            ThunkFsm = System.Array.Find(Fsms, f => f != null && ThunkFollow.Lists(gameObject.name, f.FsmName))?.Fsm;
            OwnFsm = System.Array.FindIndex(Fsms, f => f != null && System.Array.Exists(f.FsmStates,
                st => OwnStates.Lists(gameObject.name, f.FsmName, st.Name)));
            Last = new byte[Fsms.Length];
            Held = new bool[Fsms.Length];
            for (var i = 0; i < Given.Length; i++) {
                Given[i] = NoState;
                Last[i] = NoState;
            }

            foreach (var fsm in Fsms) {
                if (fsm != null) CopyFsms[fsm.Fsm] = this;
            }
        }
    }

    /// <summary>
    /// The scene host's last update for a number: place, velocity, when it arrived, and its FSMs' states and floats.
    /// </summary>
    private sealed class Target {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Angle;

        /// <summary>(coop, 0.7 hits) Its gravity scale in the scene host's game; NaN when not a dynamic body
        /// (ThrownPrediction.CopyGravity).</summary>
        public float GravityScale = float.NaN;
        public float Time;

        /// <summary>(coop, 0.7 sounds B) The scene host's half round trip its update carried, ms (GivenTimers.Age).
        /// </summary>
        public byte Leg;

        /// <summary>(coop, 0.7 sounds A) The scene host's enemy's place when its update was sent (CopyClamps.CarriedAt).
        /// </summary>
        public Vector2 HostBody;

        /// <summary>(coop) The number of the last update that named it (CountsByUpdate).</summary>
        public uint Stamp;
        public readonly byte[] States = new byte[MaxFsms];
        public readonly float[][] Floats = new float[MaxFsms][];
        public int FsmCount;
        public byte[] Parts = [];

        /// <summary>(coop) Each hero damager's amount (StageDamage).</summary>
        public byte[] Damages = [];

        /// <summary>(coop) Its enemy damagers' amounts (StageBreaks).</summary>
        public byte[] EnemyDamages = [];
        public (byte Fsm, byte State, byte Action) Spawner = (NoState, NoState, NoState);

        /// <summary>(coop, 0.7.1 looks) The scene host's bomb's bounces so far (BombBounces).</summary>
        public byte Bounces;
        public GameObject? Prefab;
        public Vector2 Scale = Vector2.one;
        /// <summary>(0.7 sounds B) Whether a stage object is flipped, its x scale under 0 (StageFlips).</summary>
        public bool Flipped;
        /// <summary>(0.7.1 looks) A stage object's picture: its place among its FSM's options (StageSprites).</summary>
        public byte Sprite = StageSprites.None;
        /// <summary>(0.7 looks) Its turn about x and y (a late copy's, ThrownCopies.LateTurn).</summary>
        public Vector2 Turn;
    }

    private readonly NetClient _netClient;

    /// <summary>
    /// Scene host: the followed spawns still out, by number.
    /// </summary>
    private readonly Dictionary<byte, Followed> _followed = new();

    /// <summary>
    /// (coop, 0.7.3) A corpse's pieces that have not come out yet, by number (FollowedCorpses.PieceOf): numbered as the
    /// enemy dies, followed from when its corpse lands and lets them fly.
    /// </summary>
    private readonly Dictionary<byte, GameObject> _pieces = new();

    /// <summary>
    /// Other games: each copy by the scene host's number for it.
    /// </summary>
    private readonly Dictionary<byte, Copy> _copies = new();

    /// <summary>
    /// (coop, 0.3.21) Other games: every copy's Animators held to always animate, with their own modes (one ledger:
    /// the pool hands the same object to any enemy's copy).
    /// </summary>
    private static readonly CopyCulling<Animator, AnimatorCullingMode> Culling = new();

    /// <summary>
    /// Other games: the scene host's last update for each number.
    /// </summary>
    private readonly Dictionary<byte, Target> _targets = new();

    /// <summary>
    /// Numbers to drop, gathered while going through a dictionary.
    /// </summary>
    private readonly List<byte> _ended = [];

    /// <summary>
    /// The followed stage objects, by number, in this game: whether each is shown or hidden as the scene host's is (a
    /// firework) or only follows its place (its burst), and in the other games whether the scene host's is out.
    /// </summary>
    private readonly Dictionary<byte, (GameObject GameObject, bool Shown, string? AtRest)> _stage = new();

    /// <summary>
    /// (coop) Other games: the object SSMP's copy of the enemy holds that shows a number's stage object, which the other
    /// games move instead: a boss's own (StageOwn), let go of as the original's is or kept on the copy; or one at the top
    /// of its room that the enemy holds (<see cref="RootFollowed"/>), which Waits: it keeps its own place while its FSM
    /// is ahead of the scene host's last update.
    /// </summary>
    private readonly Dictionary<byte, (GameObject GameObject, bool LetGo, bool Waits)> _copySide = new();

    /// <summary>
    /// (coop, 0.4 enemies Task 5) A boss's own object put away by the state whose clip this is: here it goes as SSMP's
    /// copy of the boss plays the clip (<see cref="ThrownCopies.EndsOnCatch"/>), not a frame or more later with the
    /// scene host's update.
    /// </summary>
    private static readonly Dictionary<string, (string Name, string Clip)> CaughtBy = new() {
        ["Last Judge"] = ("Censer Throw", "Catch")
    };

    /// <summary>(coop, CaughtBy) Each such object's number: the copy of the boss's animator, and the clip.</summary>
    private readonly Dictionary<byte, (tk2dSpriteAnimator Animator, string Clip)> _caught = new();

    /// <summary>
    /// (coop) Other games: a boss's other objects of an own object's name, kept off (HidesStrays).
    /// </summary>
    private readonly Dictionary<byte, GameObject[]> _strays = new();

    /// <summary>
    /// (coop) Other games: for an object its enemy holds, the hand of SSMP's copy of the enemy it is thrown from.
    /// </summary>
    private readonly Dictionary<byte, GameObject> _hands = new();

    /// <summary>
    /// (coop) Other games: the body type of an object its enemy holds while it is held still (<see cref="Still"/>), to
    /// give back once it moves again.
    /// </summary>
    private readonly Dictionary<byte, RigidbodyType2D> _stillBodies = new();

    private readonly Dictionary<byte, Followed> _stageFollowed = new();
    private readonly Dictionary<byte, Copy> _stageCopies = new();
    private readonly Dictionary<byte, bool> _stageOut = new();
    private readonly Dictionary<byte, bool> _stageSentOut = new();

    /// <summary>(coop, 0.5 enemies A) Other games: whether each stage object was on after the last frame's follow, and
    /// when one its own FSM switched off while the host's word had it out ended here (<see cref="StageEnds"/>).</summary>
    private readonly Dictionary<byte, bool> _stageWasOn = new();

    private readonly Dictionary<byte, float> _stageEndedAt = new();

    /// <summary>(coop, 0.7 looks) Per stage object, when its copied FSM put it out here as the host's word still had it in
    /// (StageStarts).</summary>
    private readonly Dictionary<byte, float> _stageStartedAt = new();

    /// <summary>(coop, 0.7 looks) Per stage object left on by StageStarts, its damagers' own amounts (hero, then enemy),
    /// given back when it is no longer left on.</summary>
    private readonly Dictionary<byte, (int[] Hero, int[] Enemy)> _heldDamage = new();

    /// <summary>
    /// (coop) Other games: the stage objects with a rest state this game's follow switched off (WakesResting).
    /// </summary>
    private readonly HashSet<byte> _rested = [];

    /// <summary>
    /// (coop, 0.6 world A, 6d A) Each stage object with a rest state: its parent and place as the room loaded (at rest),
    /// where WakesAtRest puts it back before it is switched on again.
    /// </summary>
    private readonly Dictionary<byte, (Transform? Parent, Vector3 Position, Quaternion Rotation)> _restPoses = new();

    /// <summary>
    /// (coop) Other games: each copy's body given the scene host's speed, with the game time it was placed then; a
    /// physics step <see cref="RunOn.Limit"/> past that stops it (<see cref="OnFixedUpdate"/>).
    /// </summary>
    private readonly Dictionary<Rigidbody2D, float> _carried = new();

    private readonly List<Rigidbody2D> _stopped = [];

    /// <summary>
    /// (coop, 0.4 enemies) The bodies of copies waiting at their prediction's end this frame: stopped at each physics step
    /// too, or a copy's own FSM, setting its speed each frame, carried it a frame's flight off its place between them
    /// (the Phantom's pin, 0.9 units back and forth in a 1 s freeze of the host's game; throw_freeze).
    /// </summary>
    private readonly HashSet<Rigidbody2D> _waiting = [];

    /// <summary>
    /// (coop) Other games: the game time of the latest placement (<see cref="OnLateUpdate"/>); a carried body placed
    /// before it is no longer placed and goes on by itself.
    /// </summary>
    private float _lastPlacing;

    private byte _lastNumber;
    private float _lastSend;

    /// <summary>
    /// (coop) Scene host: the number of its next update (from the clock, so a new scene host's numbers are unrelated
    /// to the last one's). Other games: the number of the last update applied, -1 for none since the scene host came.
    /// </summary>
    private ushort _order = (ushort) System.Environment.TickCount;
    private int _lastOrder = -1;

    /// <summary>
    /// (coop) Other games: a number for each update handled, so an update knows which targets it named (CountsByUpdate).
    /// </summary>
    private uint _stamp;
    private bool _changed;

    /// <summary>(coop) The live components whose enemy's throws fling something followed (FlungThrows).</summary>
    private static readonly List<ThrownComponent> Flinging = [];

    /// <summary>(coop) Other games: their own death pickups and the scene host's, paired (SkipsPickupFling).</summary>
    private readonly PickupPairs<GameObject> _pickups = new();

    /// <summary>(coop) Other games: until when each followed fireball copy's own fuse is held, by its instance
    /// (FireballFollow).</summary>
    private static readonly Dictionary<int, (float Until, Copy Copy)> FireballHeld = new();

    private static MonoMod.RuntimeDetour.Hook? _fireballUpdateHook;

    private static MonoMod.RuntimeDetour.Hook? _ownRollHook;

    private static MonoMod.RuntimeDetour.Hook? _ownHitHook;

    /// <summary>(coop, 0.7 sounds B) A fireball's terrain touch, its bounce sound the scene host's (RockBounces).</summary>
    private static MonoMod.RuntimeDetour.Hook? _ownBounceHook;

    /// <summary>(coop, 0.7.3) A needle's clang on a followed ball (StruckClangs).</summary>
    private static MonoMod.RuntimeDetour.Hook? _clangHook;

    private delegate bool Clang(TinkEffect self, GameObject obj, bool shakes, bool sounds, bool nail, out Vector2 at);

    private delegate bool ClangHook(Clang orig, TinkEffect self, GameObject obj, bool shakes, bool sounds, bool nail,
        out Vector2 at);
    private static MonoMod.RuntimeDetour.Hook? _lavaWaitHook;

    private static MonoMod.RuntimeDetour.Hook? _noneTrueHook;

    /// <summary>(coop, 0.7.1 looks) A one-shot action's play, for a bomb's bounce (BombBounces).</summary>
    private static MonoMod.RuntimeDetour.Hook? _bombBounceHook;

    /// <summary>(coop, 0.7.3) A random sound's play, for a pirate cannon's ball's bounce (CannonballBursts).</summary>
    private static MonoMod.RuntimeDetour.Hook? _ballBounceHook;

    private static readonly MethodInfo? PlaysOneShot =
        typeof(AudioPlayerOneShotSingle).GetMethod("DoPlayRandomClip", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>(coop, 0.7.1 looks) Whether a copy is ringing the scene host's bounce now (RingsBounces).</summary>
    private static bool _ringing;

    /// <summary>(coop, 0.7.1 looks) The last bomb that rang in this game, and the frame (BombBounces.CountsThrow).</summary>
    private static (GameObject? Bomb, int Frame) _thrownRing;

    /// <summary>(coop, 0.6 enemies A, Task 4) Every thrown component, for a copy's touch (OwnTouch).</summary>
    private static readonly List<ThrownComponent> All = [];

    private static MonoMod.RuntimeDetour.Hook? _touchHook;

    /// <summary>(coop, 0.7 hits) PlayMaker's trigger entry of every FSM, for a contact between copies (OneContact).
    /// </summary>
    private static MonoMod.RuntimeDetour.Hook? _contactHook;

    /// <summary>(coop, 0.7.4) Two hooks on DamageHero: this game's hero knocked it away (OwnKnock), or was hurt by it (OwnHurt).</summary>
    private static MonoMod.RuntimeDetour.Hook? _knockHook, _hurtHook;

    /// <summary>(coop, 0.7 sounds B) The touch checks of Moorwing's sickle, for a copy's own touch (OwnSideTouch).
    /// </summary>
    private static MonoMod.RuntimeDetour.Hook? _sideHook, _sideEnterHook, _spikesHook, _pustuleHook;

    private static readonly System.Reflection.FieldInfo? FireballActive =
        typeof(FireballProjectile).GetField("isActive", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    private static readonly System.Reflection.FieldInfo? FireballWarning =
        typeof(FireballProjectile).GetField("isInExplodeAntic", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    private static readonly System.Reflection.FieldInfo? FireballFuse =
        typeof(FireballProjectile).GetField("idleTimeLeft", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    /// <summary>(coop) The pool prefab of each flung name, found once.</summary>
    private static readonly Dictionary<string, GameObject> FlungPrefabs = new();

    /// <summary>(coop) The enemy's name, if its throws fling something followed.</summary>
    private string? _flinger;

    /// <summary>(coop) Other games: the flung throws this game has made its copy of, until the scene host's ends.</summary>
    private readonly HashSet<byte> _flungCopied = [];

    /// <summary>(coop) The throws whose copy here ended itself (switched off, not taken away by its parent).</summary>
    private readonly HashSet<byte> _endedItself = [];

    /// <summary>(coop, 0.7.1 hits) Other games: the throws made here by CopiesLate, whose replay may still come.</summary>
    private readonly LateCopies _lateCopies = new();

    /// <summary>(coop, 0.4 enemies) Scene host: the numbers it pruned, each with the updates left that name it
    /// (ThrownSends.Say).</summary>
    private readonly Dictionary<byte, int> _pruned = new();

    private readonly List<byte> _saying = [];

    /// <summary>(coop, 0.4 enemies) Other games: the copies let go (left out of an update while still out), each with
    /// its number and when; each ends by itself (ThrownPrediction.EndsLetGo).</summary>
    private readonly List<(byte Number, GameObject GameObject, float Since)> _letGo = [];

    public ThrownComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject
    ) : base(netClient, entityId, gameObject) {
        _netClient = netClient;
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += OnLateUpdate;
        MonoBehaviourUtil.Instance.OnFixedUpdateEvent += OnFixedUpdate;
        // (coop, 0.7 sounds A) the game's ConstrainPosition on the copy says when it moved it: its carried stage objects
        // are drawn at the scene host's offset then (CopyClamps.CarriedAt)
        _clamps = gameObject.Client != null ? gameObject.Client.GetComponents<ConstrainPosition>() : [];
        foreach (var clamp in _clamps) {
            clamp.OnConstrained ??= new UnityEngine.Events.UnityEvent();
            clamp.OnConstrained.AddListener(CopyClamped);
        }
        if (_fireballUpdateHook == null && typeof(FireballProjectile).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) is { } update) {
            _fireballUpdateHook = new MonoMod.RuntimeDetour.Hook(update, FireballUpdate);
        }

        if (_ownRollHook == null && typeof(DeactivateRandomly).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic) is { } roll) {
            _ownRollHook = new MonoMod.RuntimeDetour.Hook(roll, OwnRoll);
        }

        if (_ownHitHook == null && typeof(FireballProjectile).GetMethod("Hit", BindingFlags.Instance | BindingFlags.Public) is { } hit) {
            _ownHitHook = new MonoMod.RuntimeDetour.Hook(hit, OwnHit);
        }

        if (_ownBounceHook == null && typeof(FireballProjectile).GetMethod("OnCollisionEnter2D", BindingFlags.Instance | BindingFlags.NonPublic) is { } bounce) {
            _ownBounceHook = new MonoMod.RuntimeDetour.Hook(bounce, SharedBounce);
        }

        if (_clangHook == null && typeof(TinkEffect).GetMethod("TryDoTinkReactionNoDamager", BindingFlags.Instance | BindingFlags.Public) is { } clang) {
            _clangHook = new MonoMod.RuntimeDetour.Hook(clang, (ClangHook) SharedClang);
        }

        if (_lavaWaitHook == null && typeof(FireballProjectile).GetMethod("OnTriggerEnter2D", BindingFlags.Instance | BindingFlags.NonPublic) is { } touch) {
            _lavaWaitHook = new MonoMod.RuntimeDetour.Hook(touch, LavaWaits);
        }

        if (_bombBounceHook == null && PlaysOneShot != null) {
            _bombBounceHook = new MonoMod.RuntimeDetour.Hook(PlaysOneShot, BombBounce);
        }

        if (_ballBounceHook == null && typeof(PlayRandomAudioClipTable).GetMethod("OnEnter") is { } plays) {
            _ballBounceHook = new MonoMod.RuntimeDetour.Hook(plays, BallBounce);
        }

        if (_noneTrueHook == null && typeof(BoolNoneTrue).GetMethod("DoNoneTrue", BindingFlags.Instance | BindingFlags.NonPublic) is { } none) {
            _noneTrueHook = new MonoMod.RuntimeDetour.Hook(none, OwnRays);
        }

        BulletVolleys.Hooks();
        if (_touchHook == null && typeof(Trigger2dEventLayer).GetMethod("DoTriggerEnter2D",
                BindingFlags.Instance | BindingFlags.Public, null, [typeof(Collider2D)], null) is { } enter) {
            _touchHook = new MonoMod.RuntimeDetour.Hook(enter, OwnTouch);
        }

        if (_contactHook == null && typeof(HutongGames.PlayMaker.Fsm).GetMethod("OnTriggerEnter2D",
                BindingFlags.Instance | BindingFlags.Public, null, [typeof(Collider2D)], null) is { } contact) {
            _contactHook = new MonoMod.RuntimeDetour.Hook(contact, OneContact);
        }

        if (_knockHook == null && typeof(DamageHero).GetMethod("NailClash", BindingFlags.Instance | BindingFlags.NonPublic) is { } clash) {
            _knockHook = new MonoMod.RuntimeDetour.Hook(clash, OwnKnock);
        }

        if (_hurtHook == null && typeof(DamageHero).GetMethod("SendHeroDamagedEvent") is { } hurt) {
            _hurtHook = new MonoMod.RuntimeDetour.Hook(hurt, OwnHurt);
        }

        if (_sideHook == null && typeof(CheckCollisionSide).GetMethod("CheckTouching",
                BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(int)], null) is { } side) {
            _sideHook = new MonoMod.RuntimeDetour.Hook(side, OwnSideTouch);
        }

        if (_sideEnterHook == null && typeof(CheckCollisionSideEnter).GetMethod("CheckTouching",
                BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(int)], null) is { } sideEnter) {
            _sideEnterHook = new MonoMod.RuntimeDetour.Hook(sideEnter, OwnSideEnterTouch);
        }

        All.Add(this);

        var original = gameObject.Host;
        // (coop, 0.6 enemies B) its Black Thread attack children's spawns (ThreadAttack.SpawnMarker)
        if (original != null && ThreadAttack.ThrowsByChildren(original.GetComponent<BlackThreadState>() != null, original.name)) {
            Action.FsmActionHooks.RegisterFsmStateActionType(typeof(SpawnObjectFromGlobalPool), OnThreadSpawn);
        }

        if (original != null && (FlungThrows.Has(original.name) || FlungThrows.DropsFollowed(original.name))) {
            _flinger = original.name;
            Flinging.Add(this);
        }

        var number = FirstStageNumber;
        if (original != null && RootFollowed.TryGetValue(original.name, out var variables) && FollowsRootObjects()) {
            foreach (var (variable, hand) in variables) {
                if (Held(original, variable) is { } thrown && number < NoState - 1) {
                    if (Held(gameObject.Client, variable) is { } held) {
                        _copySide[number] = (held, false, true);
                    }

                    if (Held(gameObject.Client, hand) is { } point) {
                        _hands[number] = point;
                    }

                    _stage[number++] = (thrown, false, null);
                }
            }
        }

        if (original == null || original.transform.parent == null) return;
        var stageOf = DanceDives.StageOf(original.name, original.scene.name);
        if (!DanceDives.Follows(stageOf, original.scene.name)) return;

        foreach (var (container, name, picksOnly) in StagePicks.Senders.TryGetValue(stageOf, out var senders) ? senders : []) {
            if (container == "" && !DanceDives.RingsIn(original.scene.name)) continue; // the arena: its ring, where followed
            if ((container == "" ? original.transform.parent : original.transform.parent.Find(container)) is { } senderObject &&
                System.Array.Find(senderObject.GetComponents<PlayMakerFSM>(), f => f.FsmName == name) is { } sender) {
                _senders.Add((sender, picksOnly, []));
            }
        }

        foreach (var (container, parts, rest) in StageFollowed.TryGetValue(stageOf, out var stageObjects) ? stageObjects : []) {
            if (container.StartsWith("Barb Traps") && !FollowsBarbTraps()) continue;
            if (container == "Summon Cages" && !FollowsSummonCages()) continue;
            if (container == "Spike Traps" && !FollowsSpikeTraps()) continue;
            if (container == SilkSpikes.Holder && !SilkSpikes.Follows()) continue;
            var stage = original.transform.parent.Find(container) ?? RoomStage(original.transform.parent, container);
            if (stage == null) {
                continue;
            }

            if (container == SilkSpikes.Holder && _spikesHook == null &&
                typeof(PlayMakerFSM).GetMethod("SendEvent", [typeof(string)]) is { } sendEvent) {
                _spikesHook = new MonoMod.RuntimeDetour.Hook(sendEvent, OwnSpikesTouch);
            }

            foreach (Transform child in stage) {
                if (!SongGolemRocks.Follows(container, child.name)) continue;
                if (!AddStage(child, parts, rest, ref number)) {
                    return;
                }
            }
        }

        foreach (var (path, prefix) in StageRoot.TryGetValue(original.name, out var rooted) && FollowsRoot(original.name) ? rooted : []) {
            if (UnityEngine.GameObject.Find(path) is not { } stage) {
                continue;
            }

            foreach (Transform child in stage.transform) {
                if (child.name.StartsWith(prefix) && !AddStage(child, [], null, ref number)) {
                    return;
                }
            }
        }

        foreach (var (name, letGo) in StageOwn.TryGetValue(original.name, out var own) ? own : []) {
            if (OwnObject(original, name) is not { } hostOwn) {
                Logger.Info($"No own object '{name}' of '{original.name}' to follow");
                continue;
            }

            var key = number;
            if (!AddStage(hostOwn.transform, [], null, ref number)) {
                return;
            }

            if (gameObject.Client != null && OwnObject(gameObject.Client, name) is { } copyOwn) {
                _copySide[key] = (copyOwn, letGo, false);
                if (CaughtBy.TryGetValue(original.name, out var caughtBy) && caughtBy.Name == name &&
                    gameObject.Client.GetComponent<tk2dSpriteAnimator>() is { } animator) {
                    _caught[key] = (animator, caughtBy.Clip);
                }

                _strays[key] = System.Array.FindAll(
                    [hostOwn, .. Named(original, name), .. Named(gameObject.Client, name)],
                    other => other != copyOwn);
            }
        }

        if (!StageBeside.TryGetValue(original.name, out var beside)) {
            return;
        }

        foreach (Transform child in original.transform.parent) {
            if (System.Array.Exists(beside.Prefixes, prefix => child.name.StartsWith(prefix)) &&
                !AddStage(child, beside.Parts, beside.AtRest, ref number)) {
                return;
            }
        }
    }

    /// <summary>
    /// (coop) A boss's own object of that name: what a GameObject variable of that name on one of its FSMs holds (its
    /// start may have let it go already: SSMP's set-up runs the start's actions as it registers the boss), else its
    /// first descendant of that name; or null.
    /// </summary>
    private static GameObject? OwnObject(GameObject root, string name) {
        if (Held(root, name) is { } held && held != null) {
            return held;
        }

        return System.Array.Find(root.GetComponentsInChildren<Transform>(true), t => t != root.transform && t.name == name)
            ?.gameObject;
    }

    /// <summary>
    /// (coop) An object's descendants of that name (not itself).
    /// </summary>
    private static GameObject[] Named(GameObject root, string name) => System.Array.ConvertAll(
        System.Array.FindAll(root.GetComponentsInChildren<Transform>(true), t => t != root.transform && t.name == name),
        t => t.gameObject);

    /// <summary>
    /// (coop, 0.7 hits) The Fourth Chorus's rock pools, from the room scene's root of his parent's name: he sits in his own
    /// boss scene (Bone_East_08_boss_golem), whose Boss Scene holds him alone, and his rocks in Bone_East_08's Boss Scene,
    /// so his parent's Find gave none and no rock was followed (the print, 2026-12-11_005830). Only his pools.
    /// </summary>
    private static Transform? RoomStage(Transform parent, string container) {
        if (System.Array.IndexOf(SongGolemRocks.Pools, container) < 0) return null;
        for (var i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++) {
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).GetRootGameObjects()) {
                if (root.name == parent.name && root.transform != parent && root.transform.Find(container) is { } found) {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Number a stage object and the parts of it whose place is followed too; false once the numbers run out.
    /// </summary>
    private bool AddStage(Transform child, string[] parts, string? rest, ref byte number) {
        if (number > NoState - 1 - parts.Length) {
            return false;
        }

        if (rest != null) {
            _restPoses[number] = (child.parent, child.position, child.rotation);
        }

        if (VinePustules.IsVine(child.name) && ControlOf(child) is { } vine) {
            _vines[number] = (vine, child.GetComponentsInChildren<LifebloodVinePustule>(true));
            if (_pustuleHook == null && typeof(LifebloodVinePustule).GetMethod("Hit") is { } hit) {
                _pustuleHook = new MonoMod.RuntimeDetour.Hook(hit, OwnPustuleHit);
            }
        }

        _stage[number++] = (child.gameObject, true, rest);
        if (StageAims.Has(child.name) && ControlOf(child) is { } aiming) _aims[aiming] = null;
        foreach (var part in parts) {
            if (child.Find(part) is { } found) {
                _stage[number++] = (found.gameObject, false, null);
            }
        }

        return true;
    }

    /// <summary>
    /// (coop) Whether an enemy's room objects it throws are followed (<see cref="RootFollowed"/>). Not inlined: the
    /// projectile checks' twins skip it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsRootObjects() => true;

    /// <summary>(coop, 0.7 hits) Copies the placement alone moves, with no speed of their own: each frame's placement
    /// already carries them, and their speed moved them on in the physics step in between. The Last Judge's Stomp
    /// Wave, the Black Thread Abyss Bullet, the Phantom's pin, the Beastfly's summon cages and the Dock Foremen's
    /// Projectile: each stepped back against its travel in 16 to 60% of the friend's samples, by its speed times
    /// 0.02 s, 1.07 to 4.0 units at top speed (the recorded hit logs, ruling NOTES 1662).</summary>
    private static readonly string[] PlacedOnlyNames =
        ["Last Judge Stomp Wave", "Abyss Bullet", "Pin Projectile", "Enemy Summon Cage", "Projectile"];

    /// <summary>(coop, 0.7 hits) Whether a copy of this name keeps no speed of its own (<see cref="PlacedOnlyNames"/>).
    /// Not inlined: copy_pace's twin skips it, which gives false.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool PlacedOnly(string name) {
        // each frame, for each copy: nothing is built here (565 bytes a call before 0.7.4, NOTES 4083)
        foreach (var n in PlacedOnlyNames) {
            if (name.StartsWith(n, System.StringComparison.Ordinal) &&
                (name.Length == n.Length || name[n.Length] == '(' || // its pool's (Clone), or (1)
                 name.Length > n.Length + 1 && name[n.Length] == ' ' && name[n.Length + 1] == '(')) return true;
        }

        return false;
    }

    /// <summary>
    /// (coop) Whether the Ant Trapper's barb traps are followed (StageFollowed). Not inlined: trapper_barbs' twin skips
    /// it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsBarbTraps() => true;

    /// <summary>
    /// (coop, 0.4.1) Whether the Ant Trapper's ground spikes are followed (StageFollowed). Not inlined: trapper_barbs'
    /// twin skips it with FollowsBarbTraps, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsSpikeTraps() => true;

    /// <summary>
    /// (coop) Whether the Beastfly's summon cages are followed (StageFollowed). Not inlined: beastfly_cages' twin skips
    /// it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsSummonCages() => true;

    /// <summary>
    /// (coop, 0.4 enemies) Whether the Beastfly's arena platforms are followed (StageRoot). Not inlined: lava_plats'
    /// twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsLavaPlats() => true;

    /// <summary>(coop, 0.7 sounds B) Whether an enemy's StageRoot objects are followed: each row's own twin switch.</summary>
    private static bool FollowsRoot(string name) => name == "Dock Guard Slasher" ? FollowsBarrelRocks() : FollowsLavaPlats();

    /// <summary>
    /// (coop, 0.7 sounds B) Whether the Dock Foremen's barrel rocks are followed (StageRoot). Not inlined: its twin skips
    /// it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsBarrelRocks() => true;

    /// <summary>
    /// (coop, 0.7 sounds B) Whether a stage object of this name, predicted into the ground, stops at the scene host's last
    /// place (the barrel rocks). Not inlined: its twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool StopsAtGround(string name) => name == "DF Lava Rock";

    /// <summary>
    /// (coop, 0.7 sounds B) A barrel rock that blew up and went out here stays out till the scene host's word says its
    /// rock is out, with no grace: its blast here ended a moment before the host's, the grace ran out, and the host's
    /// word, still on, switched it on again into the host's blast, so it blew up a second time 1.4 s after the first
    /// (throw-hf-l50, host first, lag 50, 2026-12-09). The twin skips it (a skipped bool method returns false).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool StaysEnded(string name) => name == "DF Lava Rock";

    /// <summary>
    /// (coop, 0.4 enemies) Whether a copy that its own FSM has landed rests where it landed (Rests). Not inlined:
    /// tar_rest's twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool HoldsLanded() => true;

    /// <summary>
    /// (coop) Whether an object its enemy holds is kept from being predicted past the copy that catches it
    /// (<see cref="CatchPoint"/>). Not inlined: projectile_catch's twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool StopsAtCatcher() => true;

    /// <summary>
    /// (coop) Whether an object its enemy holds waits at the hand of SSMP's copy of the enemy while its FSM is ahead of the
    /// scene host's last update. Not inlined: projectile_throw's twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool WaitsAtHand() => true;

    /// <summary>(coop) The object a GameObject variable of that name holds in one of an object's FSMs, if any.</summary>
    private static GameObject? Held(GameObject? owner, string variable) {
        if (owner == null) {
            return null;
        }

        foreach (var fsm in owner.GetComponents<PlayMakerFSM>()) {
            if (fsm.FsmVariables.FindFsmGameObject(variable)?.Value is { } held) {
                return held;
            }
        }

        return null;
    }

    /// <summary>
    /// The FSMs on an object itself (not its children), at most MaxFsms; the same prefab has them in the same order.
    /// </summary>
    private static PlayMakerFSM[] FsmsOf(GameObject gameObject) {
        var fsms = gameObject.GetComponents<PlayMakerFSM>();
        if (fsms.Length > MaxFsms) {
            System.Array.Resize(ref fsms, MaxFsms);
        }

        return fsms;
    }

    /// <summary>
    /// (coop) The parts of an object whose on/off follows the scene host's (PartBits): its children, then its colliders,
    /// then its renderers, its children's included; the same prefab has them in the same order. Last, its fireballs:
    /// on once one has started its warning or blown up (FireballFollow), then its bullets: on once one has burst
    /// (BulletFollow). Trobbio's sparks last: on while they emit (StageSparks). (0.7.4) Without what only one game has
    /// under it (PartBits.OwnLook).
    /// </summary>
    private static Object[] PartsOf(GameObject gameObject) {
        var root = gameObject.transform;
        return [
            .. System.Array.ConvertAll(Shared(gameObject.GetComponentsInChildren<Transform>(true)[1..]), t => t.gameObject),
            .. Shared(gameObject.GetComponentsInChildren<Collider2D>(true)), .. Shared(gameObject.GetComponentsInChildren<Renderer>(true)),
            .. gameObject.GetComponentsInChildren<FireballProjectile>(true),
            .. gameObject.GetComponentsInChildren<EnemyBullet>(true),
            .. CarriesSparks(gameObject) ? gameObject.GetComponents<ParticleSystem>() : []
        ];

        T[] Shared<T>(T[] parts) where T : UnityEngine.Component => System.Array.FindAll(parts, p => {
            for (var at = p.transform; at != null && at != root; at = at.parent) {
                if (PartBits.OwnLook(at.name)) return false;
            }

            return true;
        });
    }

    /// <summary>(coop, 0.7.1 looks) Whether an object is the sparks behind Trobbio's fireworks (StageSparks).</summary>
    private static bool CarriesSparks(GameObject gameObject) => StageSparks.Carries(gameObject.name,
        gameObject.transform.parent != null ? gameObject.transform.parent.name : null);

    /// <summary>
    /// (coop) Other games: a copy's damagers deal what the scene host's do, after its own FSM has run (StageDamage).
    /// </summary>
    private static void FollowsDamage(Copy copy, byte[] damages, byte[] breaks) {
        if (StageDamage.Pairs(breaks.Length, copy.EnemyDamagers.Length)) {
            for (var i = 0; i < copy.EnemyDamagers.Length; i++) {
                if (copy.EnemyDamagers[i] != null && StageDamage.Of(breaks, i) is { } amount &&
                    copy.EnemyDamagers[i].damageDealt != amount) {
                    copy.EnemyDamagers[i].damageDealt = amount;
                }
            }
        }

        if (!StageDamage.Pairs(damages.Length, copy.Damagers.Length)) {
            return;
        }

        for (var i = 0; i < copy.Damagers.Length; i++) {
            if (copy.Damagers[i] == null || StageDamage.Of(damages, i) is not { } sent) continue;
            var (damage, on) = copy.KnockFsm >= 0 ? ThrownRule.Hurt((byte) sent) : (sent, copy.Damagers[i].enabled);
            if (!ThrownBreaks.GivesOn(damage > 0, copy.Damagers[i].damageDealt > 0, true, copy.Broke)) damage = 0;
            on = ThrownBreaks.GivesOn(on, copy.Damagers[i].enabled, true, copy.Broke);
            if (copy.Damagers[i].damageDealt != damage) copy.Damagers[i].damageDealt = damage;
            if (copy.Damagers[i].enabled != on) copy.Damagers[i].enabled = on;
        }
    }

    /// <summary>(coop, 0.7.4) Whether the scene host's word has this part of a copy on (ThrownBreaks.GivesOn).</summary>
    private static bool GivenOn(Copy copy, Object part, bool hostOn) =>
        !copy.Broke ? hostOn : ThrownBreaks.GivesOn(hostOn, IsOn(part), IsHurtBox(part), true);

    /// <summary>
    /// Whether a part is on.
    /// </summary>
    private static bool IsOn(Object part) => part != null && part switch {
        GameObject child => child.activeSelf,
        Collider2D collider => collider.enabled,
        Renderer renderer => renderer.enabled,
        FireballProjectile fireball => FireballStarted(fireball),
        EnemyBullet bullet => BulletActive?.GetValue(bullet) is false,
        ParticleSystem sparks => sparks.isEmitting,
        _ => false
    };

    /// <summary>(coop, 0.7 sounds B) An EnemyBullet's own "active": false once its Collision has begun (BulletFollow).
    /// </summary>
    private static readonly System.Reflection.FieldInfo? BulletActive =
        typeof(EnemyBullet).GetField("active", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    /// <summary>
    /// (coop, 0.7 sounds B) Other games, at each placement: a live bullet copy bursts once the scene host's has (its own
    /// Collision: its sound, its impact, its hurt box off, its body stopped), as the game's own water surface breaks one.
    /// </summary>
    private static void FollowsBullet(Copy copy, EnemyBullet bullet, bool hostBurst) {
        // a coroutine starts only on a live object
        if (BulletActive == null || !bullet.isActiveAndEnabled || !BulletFollow.BurstsNow(hostBurst, BulletActive.GetValue(bullet) is true)) return;
        BulletActive.SetValue(bullet, false);
        bullet.Break();
        // no landing of its own (Rests): that word has its place and turn. Held for the next, it burst up to 2.5 units aside
        copy.Unheld = true;
    }

    /// <summary>(coop) Whether a fireball has started its warning or blown up.</summary>
    private static bool FireballStarted(FireballProjectile fireball) =>
        FireballWarning?.GetValue(fireball) is true || FireballActive?.GetValue(fireball) is false;

    /// <summary>
    /// (coop) Other games, at each placement: a fireball copy's own fuse is held while the scene host's has not
    /// started (the hold runs out FireballFollow.HoldS after the last placement), and cut to its warning once it has.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void FollowsFireball(FireballProjectile fireball, bool hostStarted, Copy copy) {
        if (!FollowsFireballs() || FireballFuse == null) {
            return;
        }

        var id = fireball.GetInstanceID();
        if (!hostStarted) {
            FireballHeld[id] = (FireballFollow.Until(Time.time), copy);
            return;
        }

        FireballHeld.Remove(id);
        // its blast child is the host's here: FollowsParts sets the children before this, the last part
        var blastOn = fireball.ExplosionChild != null && fireball.ExplosionChild.activeSelf;
        var active = FireballActive?.GetValue(fireball) is true;
        if (FireballFollow.BlowsNow(true, blastOn, active)) {
            fireball.Break();
        } else if (FireballFollow.StartsWarning(true, active, FireballWarning?.GetValue(fireball) is true, blastOn) &&
                   FireballFuse.GetValue(fireball) is > 0f) {
            FireballFuse.SetValue(fireball, 0f);
        }
    }

    /// <summary>(coop, 0.3.21) Whether a copy is still followed: a game that runs another's room still has it.</summary>
    private static bool StillFollowed(Copy copy) {
        foreach (var component in Flinging) {
            if (component.IsControlled && component._copies.ContainsValue(copy)) return true;
        }

        return false;
    }

    /// <summary>
    /// (coop, 0.6 enemies A, Task 4) Other games: an object's trigger entered by this game's own player (its hero box, its
    /// swing: anything under its HeroController; another player's copy has none), with the frame (OwnBreak).
    /// </summary>
    private static void OwnTouch(System.Action<Trigger2dEventLayer, Collider2D> orig, Trigger2dEventLayer self,
        Collider2D other) {
        if (other != null && self.Fsm?.GameObject is { } owner && other.GetComponentInParent<HeroController>() != null) {
            TouchedOwn[owner] = Time.frameCount;
        }

        if (other != null && self.Fsm?.GameObject is { } stage && CopyPassesStage(stage, other)) {
            return;
        }

        orig(self, other);
    }

    /// <summary>
    /// (coop, 0.7 hits) Other games: an enemy copy's collider passes a stage object this game follows by (its trigger
    /// takes no word from it), as the scene host's game's original sets the object off and the follow brings that: the
    /// Skull King's copy, about 0.05 s behind him, met a falling boulder's Boss-tag trigger in the friend's game, whose
    /// boulder broke 0.21 s early 5.9 units up (sound, shake and its Impact Damager), where his cleared it by 0.15 units
    /// (Bone_15 friend first, Jump Antic, run 2026-12-08_153216-sweep). Not inlined: stage_touch's twin skips it.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool CopyPassesStage(GameObject stage, Collider2D other) {
        if (other.GetComponentInParent<SSMP.Fsm.PredictiveInterpolation>() is not { EnemyCopy: true }) return false;
        foreach (var component in All) {
            if (!component.IsControlled) continue; // only a game that follows (IsControlled: the scene host's word leads)
            foreach (var (gameObject, _, _) in component._stage.Values) {
                if (gameObject != null && stage.transform.IsChildOf(gameObject.transform)) return true;
            }
        }

        return false;
    }

    /// <summary>
    /// (coop, 0.7 hits) Other games: an FSM on a copy (its root's or a child's) takes another copy's collider entering its
    /// trigger only the first time while the copy lives (ThrownContacts): the scene host's crossing sickles clash once
    /// and end, where the copies' triggers came apart and met again and the Clasher ran twice.
    /// </summary>
    private static void OneContact(System.Action<HutongGames.PlayMaker.Fsm, Collider2D> orig,
        HutongGames.PlayMaker.Fsm self, Collider2D other) {
        if (CopyFsms.Count > 0 && other != null && self.GameObject is { } owner && CopyOf(owner.transform) is { } mine &&
            CopyOf(other.transform) is { } theirs && theirs != mine && !ThrownContacts.Takes(mine.Met.Add((self, other)))) {
            return;
        }

        orig(self, other);
    }

    /// <summary>
    /// (coop, 0.7 sounds B) Other games: a followed copy of Moorwing's sickle does not run its own touch check
    /// (ThunkFollow): it thunks when the scene host's does (Give), not at its own touch 0.5 to 2 s apart.
    /// </summary>
    private static void OwnSideTouch(System.Action<CheckCollisionSide, int> orig, CheckCollisionSide self, int layerMask) {
        if (SkipsOwnTouch(self.Fsm) || BallJustHit(self.Fsm)) return;
        var floor = self.bottomHitEvent;
        var ball = BallLeavingFloor(self.Fsm);
        if (ball != null) self.bottomHitEvent = null;
        try {
            orig(self, layerMask);
        } finally {
            self.bottomHitEvent = floor;
        }

        if (ball != null && self.bottomHit.Value) ball.SaysWaits(ref ball.LeftFloor, "last floor hit");
    }

    /// <summary>(coop, 0.7.3) The followed cannon ball whose FSM this is, when its next floor hit would burst it
    /// (CannonballBursts.LeavesFloor), or null.</summary>
    private static Copy? BallLeavingFloor(HutongGames.PlayMaker.Fsm? fsm) =>
        fsm != null && CopyFsms.Count > 0 && CopyFsms.TryGetValue(fsm, out var copy) && copy.HitsLeft is { } left &&
        fsm.Name == CannonballBursts.Fsm && CannonballBursts.LeavesFloor(copy.Released, left.Value) ? copy : null;

    /// <summary>(coop, 0.7.3) Whether an FSM is a followed cannon ball's that has just touched something (Copy.JustHit), or
    /// a gull's glob's that has just bounced (GlobLandings).</summary>
    private static bool BallJustHit(HutongGames.PlayMaker.Fsm? fsm) =>
        fsm != null && CopyFsms.Count > 0 && CopyFsms.TryGetValue(fsm, out var copy) &&
        (copy.JustHit(fsm) || !copy.Released && GlobLandings.SkipsTouch(copy.Name, fsm.Name, fsm.ActiveStateName,
            fsm.PreviousActiveState?.Name, fsm.ActiveState?.StateRealTime ?? 0f));

    /// <summary>(coop, 0.7 sounds B) The same for its CheckCollisionSideEnter (OwnSideTouch).</summary>
    private static void OwnSideEnterTouch(System.Action<CheckCollisionSideEnter, int> orig, CheckCollisionSideEnter self,
        int layerMask) {
        if (SkipsOwnTouch(self.Fsm) || BallJustHit(self.Fsm)) return;
        var floor = self.bottomHitEvent;
        var ball = BallLeavingFloor(self.Fsm);
        if (ball != null) self.bottomHitEvent = null;
        try {
            orig(self, layerMask);
        } finally {
            self.bottomHitEvent = floor;
        }

        if (ball != null && self.bottomHit.Value) ball.SaysWaits(ref ball.LeftFloor, "last floor hit");
    }

    /// <summary>(coop, 0.7 sounds B) Whether an FSM is a followed copy's that ThunkFollow lists, while it is
    /// followed (GamePatcher's Collision2dEventLayer hook asks too).</summary>
    internal static bool SkipsOwnTouch(HutongGames.PlayMaker.Fsm? fsm) =>
        fsm != null && CopyFsms.Count > 0 && CopyFsms.TryGetValue(fsm, out var copy) &&
        ThunkFollow.Skips(copy.ThunkFsm == fsm, copy.Released);

    /// <summary>(coop, 0.7.3) A follower's own nail or hurt hero on one of Silk's floors goes to the scene host, whose
    /// floor takes it for every game (<see cref="SilkSpikes"/>).</summary>
    private static void OwnSpikesTouch(System.Action<PlayMakerFSM, string> orig, PlayMakerFSM self, string sent) {
        if (SilkSpikes.IsPlayers(sent) && self != null && SilkSpikes.IsFloor(self.gameObject.name)) {
            foreach (var thrown in All) {
                if (!thrown.IsControlled) continue;
                foreach (var (number, (stage, _, _)) in thrown._stage) {
                    if (stage != self.gameObject) continue;
                    if (thrown._lastOrder >= 0) PropHits.SendSpikes(number, self, sent, (ushort) thrown._lastOrder, thrown.SendData);
                    return;
                }
            }
        }

        orig(self!, sent);
    }

    /// <summary>(coop, 0.7.3) The Blue Whale's vines by their stage number, each with its pustules, and the scene host's
    /// update each one's growth began with (<see cref="VinePustules"/>).</summary>
    private readonly Dictionary<byte, (PlayMakerFSM Fsm, LifebloodVinePustule[] Pustules)> _vines = new();
    private readonly Dictionary<byte, ushort> _vinesGrew = new();

    private static readonly System.Reflection.FieldInfo? PustuleBroken =
        typeof(LifebloodVinePustule).GetField("isBroken", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    /// <summary>(coop, 0.7.3) Notes the vines that grow now, each from the update its growth began with.</summary>
    private void NotesGrowths(ushort order) {
        foreach (var (number, (fsm, _)) in _vines) {
            if (fsm == null || !VinePustules.Grows(fsm.ActiveStateName)) _vinesGrew.Remove(number);
            else if (!_vinesGrew.ContainsKey(number)) _vinesGrew[number] = order;
        }
    }

    /// <summary>(coop, 0.7.3) A pustule this game's own player broke is told to the other games (another player's replayed
    /// attack is NonLethal, and breaks none).</summary>
    private static IHitResponder.HitResponse OwnPustuleHit(System.Func<LifebloodVinePustule, HitInstance, IHitResponder.HitResponse> orig,
        LifebloodVinePustule self, HitInstance hit) {
        var before = PustuleBroken?.GetValue(self) is true;
        var response = orig(self, hit);
        if (before || PustuleBroken?.GetValue(self) is not true || !VinePustules.Shares()) return response;
        foreach (var thrown in All) {
            foreach (var (number, (_, pustules)) in thrown._vines) {
                var index = System.Array.IndexOf(pustules, self);
                if (index < 0) continue;
                if (!thrown.IsControlled || thrown._lastOrder >= 0) {
                    PropHits.SendPustule(number, self, (byte) index, thrown.IsControlled ? (ushort) thrown._lastOrder : thrown._order,
                        thrown.SendData);
                }

                return response;
            }
        }

        return response;
    }

    /// <summary>(coop, 0.7.3) Another player broke a pustule of this vine: this game's breaks too, while it is out in the
    /// same growth.</summary>
    internal void TakesPustule(byte number, byte index, ushort seen) {
        if (!VinePustules.Shares() || !_vines.TryGetValue(number, out var vine) || index >= vine.Pustules.Length ||
            vine.Pustules[index] is not { } pustule || pustule == null) return;
        ushort? grew = _vinesGrew.TryGetValue(number, out var began) ? began : null;
        var state = pustule.GetComponent<PlayMakerFSM>() is { } fsm ? fsm.ActiveStateName : null;
        var takes = VinePustules.Takes(state, seen, grew);
        Logger.Info($"(coop) vine {number}'s pustule {index} broken by another player: {(takes ? "broken here" : "passed by")}, " +
                    $"here in {state}, seen {seen}, grew {grew}");
        if (!takes) return;
        RemoteShakes.Begin();
        try {
            pustule.ForceBreak();
        } finally {
            RemoteShakes.End();
        }
    }

    private static readonly List<PlayMakerFSM> FsmsHere = [];

    /// <summary>(coop, 0.7 hits) The followed copy an object is part of: the nearest of it and its parents whose FSM is a
    /// copy's (CopyFsms), or null.</summary>
    private static Copy? CopyOf(Transform? transform) {
        for (; transform != null; transform = transform.parent) {
            transform.GetComponents(FsmsHere);
            foreach (var fsm in FsmsHere) {
                if (fsm != null && CopyFsms.TryGetValue(fsm.Fsm, out var copy)) return copy;
            }
        }

        return null;
    }

    /// <summary>(coop, 0.6) Frames after a touch by this game's player in which a copy's own change of state is sent.
    /// </summary>
    private const int TouchFrames = 2;

    /// <summary>(coop, 0.6) The objects this game's own player last touched, by the frame.</summary>
    private static readonly Dictionary<GameObject, int> TouchedOwn = new();

    /// <summary>
    /// (coop, 0.6) Other games, each late update: a copy whose FSM went by itself (not to the scene host's state, given)
    /// to another state within TouchFrames of this game's player touching it sends that change to the scene host
    /// (ThrownBreaks) and is held (Give gives it no more of the scene host's states); its states are then noted for the
    /// next frame. Also looked for just before an update of the scene host's is given: one made before the break gave
    /// the copy its Air back in the same frame, and the break was never seen (globe_breaks, run 2026-12-03_133039).
    /// </summary>
    private void OwnBreak(byte number, Copy copy) {
        var touched = TouchedOwn.TryGetValue(copy.GameObject, out var frame) && Time.frameCount - frame <= TouchFrames;
        for (var i = 0; i < copy.Fsms.Length; i++) {
            if (copy.Fsms[i] == null) continue;
            var now = StateIndex(copy.Fsms[i]);
            // a copy made on this game's player breaks in its first frame: it left the state the scene host gave it
            // (a guard, 53fa604: no run showed it alone; kept on the project's ruling, 2026-12-03)
            var was = copy.Last[i] != NoState ? copy.Last[i] : copy.Given[i];
            copy.Last[i] = now;
            if (!ThrownBreaks.Sends(now != was && now != copy.Given[i] && was != NoState,
                    touched || GlobCatches.Refused(copy.Name, copy.Fsms[i].ActiveStateName), i < MaxFsms)) continue;
            copy.Given[i] = now; // the scene host's same state, when its update brings it, is not entered again here
            copy.Held[i] = true;
            var data = new EntityNetworkData {
                Type = EntityComponentType.ThrownBreak
            };
            data.Packet.Write(number);
            data.Packet.Write((byte) i);
            data.Packet.Write(was);
            data.Packet.Write(now);
            SendData(data);
            Logger.Info($"(coop) Thrown {number} ({copy.Name}) went from state {was} to " +
                        $"{copy.Fsms[i].ActiveStateName} on this game's player; sent to the scene host");
        }
    }

    /// <summary>
    /// (coop, 0.6) The scene host: another game's copy broke on that game's player; this game's object, if still in the
    /// state the copy left, goes to the copy's new one (ThrownBreaks), and the next update carries it to every game.
    /// </summary>
    private void TakesBreak(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var number = data.Packet.ReadByte();
        var index = data.Packet.ReadByte();
        var from = data.Packet.ReadByte();
        var to = data.Packet.ReadByte();
        if (index == ThrownRule.SpikeBroke) {
            if (!alreadyInSceneUpdate) TakesSpikeBroke(number);
            return;
        }

        if (IsControlled || alreadyInSceneUpdate || !_followed.TryGetValue(number, out var followed)) return;
        if (index == GlobCatches.Took) {
            // (coop, 0.7.3) it holds another game's player: used up here too, unless it caught this game's as well
            if (followed.Caught == null || followed.Caught() || followed.GameObject == null) return;
            Logger.Info($"(coop) Thrown {number} ({followed.GameObject.name}) caught another game's player: gone here");
            if (ThrownSends.SaysPruned()) _pruned[number] = ThrownSends.PrunedSends; // and in a third game
            ObjectPool.Recycle(followed.GameObject);
            return;
        }

        if (index == ThrownRule.Knock) {
            TakesKnock(number, followed, from, to, new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat()),
                new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat()));
            return;
        }

        if (index >= followed.Fsms.Length || followed.Fsms[index] == null) return;
        var fsm = followed.Fsms[index];
        if (!ThrownBreaks.Applies(StateIndex(fsm), from, to, fsm.FsmStates.Length) && !(to < fsm.FsmStates.Length &&
                GlobCatches.TakesRefusal(followed.GameObject.name, fsm.ActiveStateName, fsm.FsmStates[to].Name))) {
            Logger.Info($"(coop) Thrown {number}: another game's break to state {to} not taken, here in {fsm.ActiveStateName}");
            return;
        }

        fsm.SetState(fsm.FsmStates[to].Name);
        _changed = true;
        Logger.Info($"(coop) Thrown {number} ({followed.GameObject.name}) broke on another game's player: {fsm.ActiveStateName}");
    }

    /// <summary>(coop, 0.7.4) A thrown thing's FSM that answers a needle's knock, by its place; -1: none that is sent.</summary>
    private static int KnockedFsm(PlayMakerFSM[] fsms) {
        if (!ThrownRule.On()) return -1;
        var index = System.Array.FindIndex(fsms, f => f != null &&
            System.Array.Exists(f.FsmStates, s => System.Array.Exists(s.Transitions, t => t.EventName == ThrownRule.Knocked)));
        return index < MaxFsms ? index : -1;
    }

    /// <summary>(coop, 0.7.4) This game's own hero knocks something away (a copied swing never does): a followed throw's
    /// knock is counted (the scene host) or told to the scene host (ThrownRule).</summary>
    private static System.Collections.IEnumerator OwnKnock(
        System.Func<DamageHero, float, string, Vector3, System.Collections.IEnumerator> orig, DamageHero self, float direction,
        string colliderTag, Vector3 clasherPos) => Knocks(self.transform, orig(self, direction, colliderTag, clasherPos));

    /// <summary>The game's own steps: the first sends the event, and the thing has its new way when that returns.</summary>
    private static System.Collections.IEnumerator Knocks(Transform struck, System.Collections.IEnumerator steps) {
        var copy = CopyOf(struck);
        var state = copy is { KnockFsm: >= 0 } ? StateIndex(copy.Fsms[copy.KnockFsm]) : NoState;
        var more = steps.MoveNext();
        if (ThrownRule.On()) {
            foreach (var component in All) {
                if (component.IsControlled ? copy != null && component.SendsKnock(copy, state) : component.CountsKnock(struck)) break;
            }
        }

        for (; more; more = steps.MoveNext()) yield return steps.Current;
    }

    private bool CountsKnock(Transform struck) {
        foreach (var followed in _followed.Values) {
            if (followed.KnockFsm < 0 || followed.GameObject == null || !struck.IsChildOf(followed.GameObject.transform)) continue;
            followed.Bounces++;
            return _changed = true;
        }

        return false;
    }

    private bool SendsKnock(Copy copy, byte state) {
        if (copy.KnockFsm < 0 || !copy.GameObject.TryGetComponent<Rigidbody2D>(out var body)) return false;
        foreach (var (number, own) in _copies) {
            if (own != copy) continue;
            // a second knock before the first one's word: the first is taken to count
            var seen = !float.IsNaN(copy.KnockedAt) ? (byte) (copy.KnockSeen + 1)
                : _targets.TryGetValue(number, out var target) ? target.Bounces : (byte) 0;
            (copy.KnockedAt, copy.KnockState, copy.KnockSeen) = (Time.unscaledTime, state, seen);
            _carried.Remove(body); // it flies by itself till the word comes
            Vector2 at = copy.GameObject.transform.position;
            var data = new EntityNetworkData { Type = EntityComponentType.ThrownBreak };
            data.Packet.Write(number);
            data.Packet.Write(ThrownRule.Knock);
            data.Packet.Write(state);
            data.Packet.Write(seen);
            data.Packet.Write(at.x);
            data.Packet.Write(at.y);
            data.Packet.Write(body.linearVelocity.x);
            data.Packet.Write(body.linearVelocity.y);
            SendData(data);
            Logger.Info($"(coop) Thrown {number} ({copy.Name}) knocked away here: sent to the scene host");
            return true;
        }

        return false;
    }

    /// <summary>(coop, 0.7.4) The scene host: another player's knock, on from where the striker's went off half a round trip
    /// ago. The thing's own FSM takes the event (its hurt, its sounds), then goes the striker's way, not its own pick.</summary>
    private void TakesKnock(byte number, Followed followed, byte state, byte seen, Vector2 at, Vector2 velocity) {
        var fsm = followed.KnockFsm >= 0 ? followed.Fsms[followed.KnockFsm] : null;
        if (fsm == null || !ThrownRule.TakesKnock(StateIndex(fsm), state, followed.Bounces, seen)) {
            Logger.Info($"(coop) Thrown {number}: another player's knock not taken, here in {fsm?.ActiveStateName}, " +
                        $"{followed.Bounces} knocks to its {seen}");
            return;
        }

        followed.Bounces++;
        fsm.SendEvent(ThrownRule.Knocked);
        var age = _netClient.UpdateManager.AverageRtt / 2000f;
        var place = Predicted(followed.GameObject, at, velocity, age);
        if (Physics2D.Linecast(at, place, TerrainMask).collider != null) place = at;
        var transform = followed.GameObject.transform;
        transform.position = new Vector3(place.x, place.y, transform.position.z);
        if (followed.GameObject.TryGetComponent<Rigidbody2D>(out var body)) {
            body.position = place;
            body.linearVelocity = PredictedSpeed(followed.GameObject, velocity, age);
        }

        _changed = true;
        Logger.Info($"(coop) Thrown {number} ({followed.GameObject.name}) knocked away by another player");
    }

    /// <summary>(coop, 0.7.4) The striker's game: whether its knocked copy still waits for the scene host's word. After it,
    /// the host's state is given afresh: a knock that was not taken left the copy in its own.</summary>
    private bool AwaitsKnock(Copy copy, Target target) {
        if (float.IsNaN(copy.KnockedAt)) return false;
        if (ThrownRule.AwaitsWord(target.Bounces, copy.KnockSeen, target.States[copy.KnockFsm] == copy.KnockState,
                Time.unscaledTime - copy.KnockedAt, _netClient.UpdateManager.AverageRtt / 1000f)) return true;
        copy.KnockedAt = float.NaN;
        (copy.FadesFrom, copy.Ahead) = (Time.time, null);
        if (ThrownRule.GivesAgain(target.Bounces, copy.KnockSeen)) copy.Given[copy.KnockFsm] = NoState;
        return false;
    }

    /// <summary>(coop, 0.7.4) A followed throw that hurt this game's own hero touched it (OwnBreak): one that breaks on it by
    /// its DAMAGED HERO breaks in every game.</summary>
    private static void OwnHurt(System.Action<DamageHero> orig, DamageHero self) {
        if (ThrownRule.On() && CopyOf(self.transform) is { KnockFsm: >= 0 } copy) TouchedOwn[copy.GameObject] = Time.frameCount;
        orig(self);
        if (ThrownRule.On()) SaysSpikeBroke(self.transform);
    }

    /// <summary>(coop, 0.7.4) This enemy's last burst of spikes (SpawnRandomObjectsRadialV2), in the order every game makes
    /// them, and its frame.</summary>
    private readonly List<GameObject?> _burst = [];
    private int _burstFrame = -1;

    /// <summary>(coop, 0.7.4) A burst has made a spike, in the scene host's game or from its word (ThrownRule.Broke).</summary>
    internal static void Burst(GameObject? thrower, GameObject spike) {
        if (thrower == null || !ThrownRule.On()) return;
        foreach (var component in All) {
            var old = component._burst.IndexOf(spike); // the pool gives it out again
            if (old >= 0) component._burst[old] = null;
        }

        if (All.Find(c => c.Owns(thrower)) is not { } own) return;
        if (own._burstFrame != Time.frameCount) own._burst.Clear();
        own._burstFrame = Time.frameCount;
        own._burst.Add(spike);
    }

    /// <summary>(coop, 0.7.4) It hurt this game's hero: told if it broke on it.</summary>
    private static void SaysSpikeBroke(Transform hurt) {
        foreach (var component in All) {
            var index = component._burst.FindIndex(s => s != null && hurt.IsChildOf(s.transform));
            if (index < 0) continue;
            var spike = component._burst[index]!;
            if (!ThrownRule.Broke(spike.activeInHierarchy, spike.GetComponent<PlayMakerFSM>()?.ActiveStateName)) return;
            var data = new EntityNetworkData { Type = EntityComponentType.ThrownBreak };
            data.Packet.Write((byte) index);
            data.Packet.Write(ThrownRule.SpikeBroke);
            data.Packet.Write(NoState);
            data.Packet.Write(NoState);
            component.SendData(data);
            Logger.Info($"(coop) Spike {index} of {spike.name} broke on this game's player: sent");
            return;
        }
    }

    /// <summary>(coop, 0.7.4) A spike broke on another game's player: the same one of the burst breaks here.</summary>
    private void TakesSpikeBroke(byte index) {
        if (index >= _burst.Count || _burst[index] is not { } spike || spike == null) return;
        var fsm = spike.GetComponent<PlayMakerFSM>();
        if (fsm == null || ThrownRule.Broke(spike.activeInHierarchy, fsm.ActiveStateName)) return;
        fsm.SetState("Break");
        Logger.Info($"(coop) Spike {index} of {spike.name} broke on another game's player: broken here");
    }

    /// <summary>(coop) The switch a twin skips: each fireball copy runs its own fuse again.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsFireballs() => true;

    /// <summary>
    /// (coop, 0.7 sounds B) A DeactivateRandomly's roll at its first frame (the game switches the object off by a chance),
    /// not run in the other games on a followed stage object: the scene host's game rolls, and its word says whether the
    /// object is out. Each game rolled its own for each Dock_09 barrel rock (half its rocks gone at once); one the
    /// friend's roll switched off while the host's stayed was switched on again by the follow a frame later, and its
    /// loop sound started a second time ("sounds extra: small_fireball_projectile_loop 1", 3 of 4 fix runs, the
    /// disablelog of rocks3-fix-hf-l50, 2026-12-09).
    /// </summary>
    private static void OwnRoll(System.Action<DeactivateRandomly> orig, DeactivateRandomly self) {
        if (self != null && SkipsOwnRoll() && FollowedStage(self.gameObject)) return;
        orig(self);
    }

    /// <summary>
    /// (coop, 0.7 sounds B) A fireball's Hit (a nail hit knocks it back, or blows it up in its warning), passed by in the
    /// other games on a followed stage object: the scene host's rock is not hit by another player's slash there, so in
    /// the friend's game its own slash blew the copied barrel rock up in its warning, 0.3 s early and 4 units from where
    /// the host's blew up, and the copy blew up again with the host's (2 of 7 runs with the friend's hero swinging beside
    /// the rock, rocks5's fix-ff-l50 and gfix2-hf-l200, 2026-12-09).
    /// </summary>
    private static IHitResponder.HitResponse OwnHit(System.Func<FireballProjectile, HitInstance, IHitResponder.HitResponse> orig,
        FireballProjectile self, HitInstance hit) =>
        self != null && PassesOwnHits() && FollowedStage(self.gameObject) ? IHitResponder.Response.None : orig(self, hit);

    private static readonly HarmonyLib.AccessTools.FieldRef<FireballProjectile, int> BouncesLeft =
        HarmonyLib.AccessTools.FieldRefAccess<FireballProjectile, int>("terrainBouncesLeft");

    private static readonly HarmonyLib.AccessTools.FieldRef<FireballProjectile, float> IdleLeft =
        HarmonyLib.AccessTools.FieldRefAccess<FireballProjectile, float>("idleTimeLeft");

    private static readonly HarmonyLib.AccessTools.FieldRef<FireballProjectile, bool> BounceActive =
        HarmonyLib.AccessTools.FieldRefAccess<FireballProjectile, bool>("isActive");

    private static readonly HarmonyLib.AccessTools.FieldRef<FireballProjectile, bool> InExplodeAntic =
        HarmonyLib.AccessTools.FieldRefAccess<FireballProjectile, bool>("isInExplodeAntic");

    private static readonly HarmonyLib.AccessTools.FieldRef<FireballProjectile, AudioEvent> BounceSound =
        HarmonyLib.AccessTools.FieldRefAccess<FireballProjectile, AudioEvent>("bounceSound");

    /// <summary>
    /// (coop, 0.7 sounds B) A fireball's terrain touch (RockBounces). A followed rock's copy in the other games keeps the
    /// game's count and timer (FireballProjectile.OnCollisionEnter2D's own lines) without its bounce sound; the scene
    /// host's original runs as the game does and sends each bounce (PropHits, kind 4).
    /// </summary>
    private static void SharedBounce(System.Action<FireballProjectile, Collision2D> orig, FireballProjectile self,
        Collision2D collision) {
        if (self == null) {
            orig(self!, collision);
            return;
        }

        if (RockBounces.CopyMutes(UnderCopy(self))) {
            if (BounceActive(self) && !InExplodeAntic(self) && collision.gameObject.layer == 8) {
                IdleLeft(self) = BouncesLeft(self) <= 0 ? 0f : self.IdleLifeTime;
                BouncesLeft(self)--;
            }

            return;
        }

        var before = BouncesLeft(self);
        orig(self, collision);
        if (RockBounces.Bounced(before, BouncesLeft(self)) && PropHits.HasSender(self)) PropHits.SendBounce(self);
    }

    /// <summary>(coop, 0.7.1 world) A fireball's trigger touch: a followed rock's copy in the other games leaves the lava's
    /// own Break to the scene host's word (RockBounces.CopyWaitsInLava), and waits at the host's last place until the
    /// next update, not predicted on (the Dock Foremen's Attack Jump Antic: the lead's rock broke in the lava, its copy
    /// flew on 1.2 units past it in the 0.09 s before the blast came, 2026-12-21_003122-sweep); every other touch runs
    /// as the game's.</summary>
    private static void LavaWaits(System.Action<FireballProjectile, Collider2D> orig, FireballProjectile self,
        Collider2D collision) {
        var followed = self != null && collision != null ? FollowedCopy(self.gameObject) : null;
        if (RockBounces.CopyWaitsInLava(followed != null, collision != null && collision.gameObject.CompareTag("Lava"))) {
            followed!.Value.Copy.LavaAt = followed.Value.Time;
            Logger.Info($"(coop) LavaWaits: {self!.name} in {collision!.name}, waits for the host's word");
            return;
        }

        orig(self!, collision!);
    }

    /// <summary>(coop, 0.7.1 world) Whether that object is a copy this game follows now (not let go).</summary>
    private static (Copy Copy, float Time, ThrownComponent By, byte Number)? FollowedCopy(GameObject gameObject) {
        foreach (var component in All) {
            if (!component.IsControlled) continue;
            foreach (var (number, copy) in component._copies) {
                if (copy.GameObject != gameObject) continue;
                if (copy.Released) return null;
                // one with no update yet (just thrown) waits too, held by none
                return (copy, component._targets.TryGetValue(number, out var target) ? target.Time : -1f, component, number);
            }
        }

        return null;
    }

    /// <summary>(coop, 0.7 sounds B) Other games: the scene host's rock bounced; its copy plays the game's bounce sound
    /// where it is (RockBounces).</summary>
    internal static void PlayBounce(GameObject rock) {
        if (rock.TryGetComponent<FireballProjectile>(out var fireball)) {
            BounceSound(fireball).SpawnAndPlayOneShot(fireball.transform.position);
        }
    }

    /// <summary>(coop, 0.7.3) A ball's last clang in this game (StruckClangs): its own, and one another game told of.</summary>
    private sealed class Rung {
        public float Own = float.NegativeInfinity, Told = float.NegativeInfinity;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameObject, Rung> Clangs = new();

    /// <summary>
    /// (coop, 0.7.3) A needle's clang on a pirate Cannon's ball (StruckClangs): the scene host's game tells of its
    /// original's, another game of its followed copy's, and none shows its own right after another's word has shown it.
    /// The strike itself (its FSM event, its shake) runs as before in each.
    /// </summary>
    private static bool SharedClang(Clang orig, TinkEffect self, GameObject obj, bool shakes, bool sounds, bool nail,
        out Vector2 at) {
        if (self == null || !CannonballBursts.IsBall(self.gameObject.name) || !StruckClangs.Shares()) {
            return orig(self!, obj, shakes, sounds, nail, out at);
        }

        var rung = Clangs.GetOrCreateValue(self.gameObject);
        var muted = StruckClangs.Mutes(Time.time - rung.Told);
        var effect = self.blockEffect;
        var ball = self.transform.position;
        void Shown(Vector3 place, Quaternion turn) {
            if (muted) return; // the game calls this with no effect to show too
            rung.Own = Time.time;
            if (FollowedCopy(self.gameObject) is { } copy) {
                PropHits.SendCopyClang(copy.Number, self, place - ball, turn.eulerAngles.z, copy.By.SendData);
            } else if (PropHits.HasSender(self)) {
                PropHits.SendClang(self, place - ball, turn.eulerAngles.z);
            }
        }

        if (muted) self.blockEffect = null;
        self.OnSpawnedTink += Shown;
        try {
            return orig(self, obj, shakes, sounds, nail, out at);
        } finally {
            self.OnSpawnedTink -= Shown;
            self.blockEffect = effect;
        }
    }

    /// <summary>(coop, 0.7.3) A needle clanged on this ball in another game: it shows the game's spark and clang here too,
    /// unless its own has just shown (StruckClangs). Looks and sound alone: the ball and its fuse are left as they are.</summary>
    internal static void ShowClang(GameObject ball, Vector2 offset, float angle) {
        if (!CannonballBursts.IsBall(ball.name) || !ball.TryGetComponent<TinkEffect>(out var tink) || tink.blockEffect == null) return;
        var rung = Clangs.GetOrCreateValue(ball);
        if (!StruckClangs.Shows(Time.time - rung.Own)) return;
        rung.Told = Time.time;
        var spark = tink.blockEffect.Spawn(ball.transform.position + (Vector3) offset, Quaternion.Euler(0f, 0f, angle));
        if (spark.TryGetComponent<AudioSource>(out var sound)) {
            sound.pitch = Random.Range(0.85f, 1.15f); // as TinkEffect
            sound.volume = 1f;
        }
    }

    /// <summary>
    /// (coop, 0.7.1 looks) A one-shot action's play: a followed bomb's bounce (BombBounces) is silent on a copy while it
    /// follows, and counted in the scene host's game.
    /// </summary>
    private static void BombBounce(System.Action<AudioPlayerOneShotSingle> orig, AudioPlayerOneShotSingle self) {
        if (_ringing || self.State == null || self.Fsm?.GameObject is not { } bomb ||
            !BombBounces.Lists(self.State.Name, self.Fsm.PreviousActiveState?.Name, self.Fsm.Name, bomb.name) || !BombBounces.Shares()) {
            orig(self);
            return;
        }

        if (CopyFsms.TryGetValue(self.Fsm, out var copy) && !copy.Released) return;
        // its throw's ring, in its spawn and before it is followed (CountsThrow)
        if (copy == null && BombBounces.CountsThrow() && All.Exists(c => c.IsControlled)) return;
        orig(self);
        _thrownRing = (bomb, Time.frameCount);
        foreach (var component in All) {
            if (component.IsControlled) continue;
            foreach (var followed in component._followed.Values) {
                if (followed.GameObject == bomb) followed.Bounces++;
            }
        }
    }

    /// <summary>
    /// (coop, 0.7.3) A random sound's play: a followed pirate cannon's ball's bounce (CannonballBursts) is silent on a copy
    /// while it follows, and counted in the scene host's game.
    /// </summary>
    private static void BallBounce(System.Action<PlayRandomAudioClipTable> orig, PlayRandomAudioClipTable self) {
        if (self.State == null || self.Fsm?.GameObject is not { } ball ||
            !CannonballBursts.IsBounce(self.State.Name, self.Fsm.Name, ball.name) || !CannonballBursts.SharesRings() ||
            !CannonballBursts.Shares()) {
            orig(self);
            return;
        }

        if (CopyFsms.TryGetValue(self.Fsm, out var copy) && !copy.Released) {
            self.Finish();
            return;
        }

        orig(self);
        foreach (var component in All) {
            if (component.IsControlled) continue;
            foreach (var followed in component._followed.Values) {
                if (followed.GameObject == ball) followed.Bounces = CannonballBursts.WithRing(followed.Bounces);
            }
        }
    }

    /// <summary>(coop, 0.7.3) Other games: a ball's copy rings each of the scene host's bounces it has not rung yet, where
    /// it is.</summary>
    private static void RingsBall(Copy copy, Target target) {
        var due = CannonballBursts.Due(copy.Rung, target.Bounces);
        copy.Rung += (byte) (due * 2);
        if (due == 0 || copy.GameObject == null || !copy.GameObject.activeInHierarchy) return;
        foreach (var fsm in copy.Fsms) {
            if (fsm == null || fsm.FsmName != CannonballBursts.Fsm ||
                System.Array.Find(fsm.FsmStates, s => s.Name == CannonballBursts.Rings)?.Actions is not { } actions ||
                System.Array.Find(actions, a => a is PlayRandomAudioClipTable) is not PlayRandomAudioClipTable ring ||
                ring.Table.Value is not RandomAudioClipTable table) continue;
            // the table alone: the action's own OnEnter ends in Finish, on a machine that runs here
            for (var i = 0; i < due; i++) table.SpawnAndPlayOneShot(copy.GameObject.transform.position);
        }
    }

    /// <summary>(coop, 0.7.1 looks) Other games: a bomb's copy rings each of the scene host's bounces it has not rung yet
    /// (BombBounces), where it is.</summary>
    private static void RingsBounces(Copy copy, Target target) {
        if (copy.HitsLeft != null) {
            RingsBall(copy, target);
            return;
        }

        var due = BombBounces.Due(copy.Rung, target.Bounces);
        copy.Rung += (byte) due; // an update older than the last one has none due, and takes none back
        if (due == 0 || !BombBounces.Shares() || copy.GameObject == null || !copy.GameObject.activeInHierarchy) return;
        foreach (var fsm in copy.Fsms) {
            if (fsm == null || !BombBounces.Lists(BombBounces.Rings, null, fsm.FsmName, copy.Name) ||
                System.Array.Find(fsm.FsmStates, s => s.Name == BombBounces.Rings)?.Actions is not { } actions ||
                System.Array.Find(actions, a => a is AudioPlayerOneShotSingle) is not { } ring) continue;
            _ringing = true;
            try {
                for (var i = 0; i < due; i++) PlaysOneShot?.Invoke(ring, null);
            } finally {
                _ringing = false;
            }
        }
    }

    /// <summary>(coop, 0.7 sounds B) The switch a twin skips (a skipped bool method returns false): a player's hit on a
    /// followed rock copy in the other games blows it up again (OwnHit).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool PassesOwnHits() => true;

    /// <summary>(coop, 0.7 sounds B) Whether an object is a stage object a game follows from another's (OwnRoll).</summary>
    private static bool FollowedStage(GameObject gameObject) {
        foreach (var component in All) {
            if (!component.IsControlled) continue;
            foreach (var stage in component._stage.Values) {
                if (stage.GameObject == gameObject) return true;
            }
        }

        return false;
    }

    /// <summary>(coop, 0.7 sounds B) The switch a twin skips (a skipped bool method returns false): each game rolls its
    /// own DeactivateRandomly again (OwnRoll).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool SkipsOwnRoll() => true;

    /// <summary>(coop) A fireball's Update (its fuse, its warning, its blast), not run while its copy is held.</summary>
    private static void FireballUpdate(System.Action<FireballProjectile> orig, FireballProjectile self) {
        if (self != null && FireballHeld.TryGetValue(self.GetInstanceID(), out var held)) {
            // (coop, 0.3.21) a copy still followed stays held however late its updates come (FireballFollow)
            if (FireballFollow.Holds(Time.time, held.Until, StillFollowed(held.Copy))) return;
            FireballHeld.Remove(self.GetInstanceID());
        }

        orig(self);
    }

    /// <summary>
    /// (coop) Whether a stage object with a rest state is at rest (its first FSM in that state), so not out.
    /// </summary>
    private static bool Resting(GameObject gameObject, string? rest) =>
        rest != null && gameObject.TryGetComponent<PlayMakerFSM>(out var fsm) && fsm.ActiveStateName == rest;

    /// <summary>
    /// (coop) Other games: a copy's parts on or off as the scene host's are, after its state is given and each frame
    /// after its own FSM has run, so a copy set straight into the host's state shows and hurts as the host's does.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void FollowsParts(Copy copy, byte[] parts) {
        if (copy.OwnParts) return;
        // (Hits, NOTES 2386) OwnOff's holds for the copies shown to need them alone (the Skull Tyrant's boulder box
        // was held on in the air ahead of the host's word), thrown or stage (0.7 hits: the Dock Foremen's rocks)
        var stage = OwnOff.Named(copy.Name);
        var staysEnded = stage && OwnOff.StaysEnded(copy.Name);
        for (var i = 0; i < copy.Parts.Length && PartBits.Carried(i); i++) {
            if (copy.Parts[i] == null || copy.Own[i]) {
                continue;
            }

            switch (copy.Parts[i]) {
                case GameObject child:
                    var hostOn = GivenOn(copy, child, PartBits.IsOn(parts, i));
                    // (coop, 0.7 sounds B) a stage copy's part switched off by its own FSM before the host's word: not
                    // switched on again until that word is off too (OwnOff; the Fourth Chorus's rocks blew up twice)
                    if (stage && OwnOff.TurnedOff(copy.LeftOn[i], child.activeSelf, hostOn)) {
                        copy.OwnOffAt[i] = UnityEngine.Time.time;
                        // (Hits, NOTES 2386, print only) where OwnOff's hold starts
                        Logger.Info($"(coop) OwnHold: {copy.Name}/{child.name} off by its own FSM, the host's word on, held at {UnityEngine.Time.time:F3}");
                    }
                    if (!hostOn) copy.OwnOffAt[i] = float.NegativeInfinity;
                    // (coop, 0.7.1 looks) its own blast, begun before the host's word, ended by itself before that word
                    // came on: not switched on again when it comes (OwnOff.EndedFirst; the Dock Foremen's rocks)
                    if (stage && OwnOff.EndedFirst(copy.LeftOn[i], child.activeSelf, hostOn, copy.OwnOnAt[i])) {
                        copy.OwnEndAt[i] = UnityEngine.Time.time;
                        // (print only) where EndedFirst's hold starts
                        Logger.Info($"(coop) OwnHold: {copy.Name}/{child.name} ended by its own FSM before the host's word came on, held at {UnityEngine.Time.time:F3}");
                    }
                    if (!hostOn && UnityEngine.Time.time - copy.OwnEndAt[i] > OwnBounce.MaxHold) {
                        copy.OwnEndAt[i] = float.NegativeInfinity;
                    }
                    // (coop, 0.7 sounds B) a stage copy's part switched on by its own FSM before the host's word: not
                    // switched off until that word is on too (OwnOn; the friend's rock blew first, then again)
                    if (stage && OwnOff.TurnedOn(copy.LeftOn[i], child.activeSelf, hostOn)) {
                        copy.OwnOnAt[i] = UnityEngine.Time.time;
                        copy.OwnEndAt[i] = float.NegativeInfinity; // a new start of its own
                        // (coop, 0.7.1 looks) the parts already on under it start with it (OwnOff.SharesStart: the pop's
                        // Hero Damager under its Explosion; the parts come parent first, so later in this loop)
                        for (var k = i + 1; k < copy.Parts.Length; k++) {
                            if (copy.Parts[k] is GameObject under && under != null &&
                                OwnOff.SharesStart(under.transform.IsChildOf(child.transform), under.activeSelf)) {
                                copy.OwnOnAt[k] = UnityEngine.Time.time;
                                copy.OwnEndAt[k] = float.NegativeInfinity;
                            }
                        }
                        // (Hits, NOTES 2386, print only) where OwnOn's hold starts
                        Logger.Info($"(coop) OwnHold: {copy.Name}/{child.name} on by its own FSM, the host's word off, held at {UnityEngine.Time.time:F3}");
                    }
                    // (coop, 0.7.1 looks) the host's on no longer clears its own start (OwnOff.ForgetsStart)
                    if (OwnOff.ForgetsStart(hostOn, copy.OwnOnAt[i], UnityEngine.Time.time)) copy.OwnOnAt[i] = float.NegativeInfinity;
                    if (child.activeSelf != hostOn && !OwnOff.Holds(copy.OwnOffAt[i], UnityEngine.Time.time, hostOn, staysEnded) &&
                        !OwnOff.HoldsOn(copy.OwnOnAt[i], UnityEngine.Time.time, hostOn) &&
                        !OwnOff.HoldsEnded(copy.OwnEndAt[i], UnityEngine.Time.time, hostOn, staysEnded)) {
                        var wasOn = child.activeSelf;
                        child.SetActive(hostOn);
                        // (0.7.1 looks, print only: the pop's one-frame blink) a named row's part set by the host's word
                        if (stage) Logger.Info($"(coop) OwnFollow: {copy.Name}/{child.name} {(hostOn ? "on" : "off")} by the host's word, left on {copy.LeftOn[i]}, own on at {copy.OwnOnAt[i]:F3}, own end at {copy.OwnEndAt[i]:F3}, at {UnityEngine.Time.time:F3}");
                        if (PartStart.Evaluates(wasOn, child.activeSelf)) {
                            // (coop, 0.3.21) its animations' first frame now, not its last pose (PartStart)
                            foreach (var animator in child.GetComponentsInChildren<Animator>()) {
                                if (animator.isActiveAndEnabled) animator.Update(0f);
                            }
                        }
                    }

                    // (coop, 0.7.1 looks) pop_ends+missing's twin alone: every fourth pop's hurt box kept off (OwnOff.Drops)
                    if (staysEnded && child.name == "Hero Damager" && OwnOff.Drops(copy.Number)) child.SetActive(false);

                    copy.LeftOn[i] = child.activeSelf;
                    break;
                case Collider2D collider:
                    collider.enabled = GivenOn(copy, collider, PartBits.IsOn(parts, i));
                    break;
                case Renderer renderer:
                    renderer.enabled = PartBits.IsOn(parts, i);
                    break;
                case FireballProjectile fireball:
                    FollowsFireball(fireball, PartBits.IsOn(parts, i), copy);
                    break;
                case EnemyBullet bullet:
                    FollowsBullet(copy, bullet, PartBits.IsOn(parts, i));
                    break;
                case ParticleSystem sparks:
                    var emits = PartBits.IsOn(parts, i);
                    if (StageSparks.Starts(copy.LeftOn[i], emits)) {
                        if (sparks.isPlaying) sparks.Stop(); // as the game's own PlayParticleEmitter
                        sparks.Play();
                    }

                    copy.LeftOn[i] = emits;
                    break;
            }
        }
    }

    /// <summary>
    /// The index of an FSM's active state, NoState if none.
    /// </summary>
    private static byte StateIndex(PlayMakerFSM fsm) {
        var states = fsm.FsmStates;
        var active = fsm.Fsm.ActiveState;
        for (var i = 0; i < states.Length && i < NoState; i++) {
            if (states[i] == active) {
                return (byte) i;
            }
        }

        return NoState;
    }

    /// <summary>
    /// Scene host: number an object this enemy spawned, if it is one to follow (anything visible, or anything that
    /// can hurt the hero; sounds are not).
    /// </summary>
    /// <param name="spawned">The spawned object.</param>
    /// <param name="fsm">(coop) The index of the entity's FSM whose action spawned it.</param>
    /// <param name="state">(coop) The index of that action's state.</param>
    /// <param name="action">(coop) The index of that action in its state.</param>
    /// <returns>Its number, or 0 if it is not followed.</returns>
    public byte Track(GameObject? spawned, byte fsm = NoState, byte state = NoState, byte action = NoState) {
        if (spawned == null ||
            spawned.GetComponentInChildren<Renderer>(true) == null &&
            spawned.GetComponentInChildren<DamageHero>(true) == null) {
            return 0;
        }

        // A pooled object spawned again is a new throw
        foreach (var (number, followed) in _followed) {
            if (followed.GameObject == spawned) {
                _ended.Add(number);
            }
        }

        foreach (var number in _ended) {
            _followed.Remove(number);
        }

        _ended.Clear();

        // Numbers 1 up to the stage's in turn; 0 is not followed
        _lastNumber = (byte) (_lastNumber % (FirstStageNumber - 1) + 1);
        _pruned.Remove(_lastNumber); // (coop, 0.4 enemies) its new object is not the pruned one
        if (!spawned.activeInHierarchy && FollowedCorpses.IsPiece(spawned.name)) {
            _pieces[_lastNumber] = spawned;
            return _lastNumber;
        }

        _followed[_lastNumber] = new Followed(spawned) {
            Spawner = (fsm, state, action),
            Piece = FollowedCorpses.IsPiece(spawned.name), // (coop, 0.7.3) one out as its enemy dies
            ByRule = ThrownRule.FlungAfter(spawned.name),
            Bounces = (byte) (_thrownRing == (spawned, Time.frameCount) && BombBounces.CountsThrow() ? 1 : 0)
        };
        _followed[_lastNumber].KnockFsm = KnockedFsm(_followed[_lastNumber].Fsms);
        PropHits.Listen(spawned, SendPropHit, _lastNumber); // (coop, 0.7 hits) its prop hits go as its thrower's
        _changed = true;
        return _lastNumber;
    }

    /// <summary>
    /// Other games: the copy of what the scene host's enemy spawned with that number.
    /// </summary>
    /// <param name="number">The scene host's number for it, 0 if it is not followed.</param>
    /// <param name="copy">This game's copy.</param>
    public void Follow(byte number, GameObject? copy) {
        if (number == 0 || copy == null) {
            return;
        }

        if (!copy.activeInHierarchy && FollowedCorpses.IsPiece(copy.name)) {
            _pieces[number] = copy;
            return;
        }

        _endedItself.Remove(number); // a new copy of that number: its last one's end is not this one's (the review)

        foreach (var (other, otherCopy) in _copies) {
            if (otherCopy.GameObject == copy) {
                _ended.Add(other);
            }
        }

        foreach (var other in _ended) {
            GiveBack(_copies[other]);
            _copies.Remove(other);
        }

        _ended.Clear();
        if (_copies.TryGetValue(number, out var before)) GiveBack(before);
        var followed = new Copy(copy);
        followed.KnockFsm = KnockedFsm(followed.Fsms);
        Animate(followed);
        _copies[number] = followed;
        if (_targets.TryGetValue(number, out var target)) {
            Give(followed, target, Time.time - target.Time + GivenTimers.Age(_netClient.UpdateManager.AverageRtt, target.Leg));
        }
    }

    /// <summary>(coop, 0.7.3) The corpse pieces that have come out since the last look, each once; one whose corpse is
    /// gone is forgotten.</summary>
    private List<(byte Number, GameObject Piece)> PiecesOut() {
        _piecesOut.Clear();
        if (_pieces.Count == 0) return _piecesOut;
        foreach (var (number, piece) in _pieces) {
            if (piece == null || piece.activeInHierarchy) _piecesOut.Add((number, piece!));
        }

        foreach (var (number, _) in _piecesOut) _pieces.Remove(number);
        _piecesOut.RemoveAll(p => p.Piece == null);
        return _piecesOut;
    }

    private readonly List<(byte Number, GameObject Piece)> _piecesOut = [];

    /// <summary>(coop, 0.7.3) Scene host: whether a corpse's piece blew up FollowedCorpses.BlownS ago.</summary>
    private static bool Blown(Followed piece) {
        if (float.IsNaN(piece.BlownAt)) {
            if (piece.Fsms.Length > 0 && piece.Fsms[0] != null && piece.Fsms[0].ActiveStateName == FollowedCorpses.Blown) {
                piece.BlownAt = Time.time;
            }

            return false;
        }

        return Time.time - piece.BlownAt > FollowedCorpses.BlownS;
    }

    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled) {
            return;
        }

        if (_callsIn) CallsIn();
        if (_aims.Count > 0) AimsStage();
        if (_vines.Count > 0) NotesGrowths(_order);
        foreach (var (number, piece) in PiecesOut()) {
            _followed[number] = new Followed(piece) { Piece = true };
            _changed = true;
        }

        // (coop, 0.4 enemies Task 3 Step 5) one fallen far below its room, or flown far past a side, ends too
        var prunes = ThrownSends.Prunes();
        var width = prunes && global::GameManager.instance != null ? global::GameManager.instance.sceneWidth : 0f;
        foreach (var (number, followed) in _followed) {
            if (followed.GameObject == null || !followed.GameObject.activeInHierarchy) {
                _ended.Add(number);
            } else if (followed.Piece && Blown(followed)) {
                _ended.Add(number);
            } else if (GlobCatches.GoesElsewhere(followed.Caught?.Invoke() == true)) {
                // (coop, 0.7.3) it holds this game's hero: used up, so the other games' copies go
                _ended.Add(number);
                if (ThrownSends.SaysPruned()) _pruned[number] = ThrownSends.PrunedSends;
            } else if (prunes && width > 0f) {
                var at = followed.GameObject.transform.position;
                if (!ThrownSends.Matters(at.x, at.y, width) && !ThrownSends.RunsOn(followed.GameObject.name, at.y)) {
                    _ended.Add(number);
                    if (ThrownSends.SaysPruned()) _pruned[number] = ThrownSends.PrunedSends;
                }
            }
        }

        foreach (var number in _ended) {
            _followed.Remove(number);
            _changed = true;
        }

        _ended.Clear();

        // A stage object is sent while it is out; one coming out or going away goes out at once
        foreach (var (number, (gameObject, _, rest)) in _stage) {
            var isOut = gameObject != null && gameObject.activeInHierarchy && !Resting(gameObject, rest);
            if (isOut && !_stageFollowed.ContainsKey(number)) {
                _stageFollowed[number] = new Followed(gameObject!) {
                    SendsParts = PartSends.Lists(gameObject!.name) || CarriesSparks(gameObject),
                    Carried = _copySide.TryGetValue(number, out var own) && !own.LetGo && !own.Waits,
                    From = _order
                };
                PropHits.Listen(gameObject!, SendPropHit, number);
            } else if (!isOut) {
                _stageFollowed.Remove(number);
            }

            if (isOut != (_stageSentOut.TryGetValue(number, out var sentOut) && sentOut)) {
                _changed = true;
            }
        }

        var now = Time.time;
        // (coop, 0.7.4) this game's time stands, or goes on: said at once, no clock here runs meanwhile
        var stands = ThrownRule.Stands(AnyByRule(), Time.timeScale);
        if (ThrownRule.SaysStands(stands, _stands, Time.unscaledTime - _saidStands))
            (_stands, _saidStands, _changed) = (stands, Time.unscaledTime, true);

        // What the other games have for each one now, by their prediction from the last update: one off by more than
        // MaxError, or whose FSM has entered another state, goes out at once
        if (!_changed && now - _lastSend >= MinInterval) {
            foreach (var followed in _followed.Values) {
                _changed |= Drifted(followed, now);
            }

            foreach (var followed in _stageFollowed.Values) {
                _changed |= Drifted(followed, now);
            }
        }

        // (0.7 sounds B, ThrownSends.AtOnce) a one-frame state goes out within MinInterval too: by the next frame it is
        // gone (the Widow's bell's End Pause at its spawn). Past MinInterval, Drifted sends on any change of state
        if (!_changed && now - _lastSend < MinInterval) {
            foreach (var followed in _followed.Values) {
                _changed |= EntersAtOnce(followed);
            }
        }

        // An update leaves out what has ended, so one goes out at once after a spawn or an end
        if (!_changed && (_followed.Count + _stageFollowed.Count + _pruned.Count == 0 ||
                now - _lastSend < ThrownRule.SendEvery(AllByRule(), AllLieStill() ? _stillSends : 0, now - _cameIn, SendInterval))) {
            return;
        }

        _stillSends = !_changed && AllLieStill() ? _stillSends + 1 : 0;
        var data = Written;
        data.Packet.Clear();
        data.Packet.Write(_order++);
        // (coop, 0.7 sounds B) this game's half round trip: the leg the update's age adds in the other games (GivenTimers)
        data.Packet.Write(GivenTimers.SentLeg(_netClient.UpdateManager.AverageRtt));
        // (coop, 0.7 sounds A) the enemy's own place in the same frame as its objects' (CopyClamps.CarriedAt)
        // NaN with no enemy here: none to offset from (CarriedAt leaves the copy's objects as they are)
        Vector2 hostBody = GameObject.Host != null ? GameObject.Host.transform.position : new Vector2(float.NaN, float.NaN);
        data.Packet.Write(hostBody.x);
        data.Packet.Write(hostBody.y);
        // (coop, ThrownSends.MaxSent) at most a byte's count: the spawned first, then the stage's
        var sent = System.Math.Min(_followed.Count + _stageFollowed.Count, ThrownSends.MaxSent);
        data.Packet.Write((byte) sent);
        foreach (var (number, followed) in _followed) {
            if (sent-- <= 0) break;
            Write(data, number, followed, now);
        }

        foreach (var (number, followed) in _stageFollowed) {
            if (sent-- <= 0) break;
            Write(data, number, followed, now);
        }

        // (coop, 0.4 enemies) the numbers it pruned, so the other games end their copies (ThrownSends.SaysPruned)
        ThrownSends.Say(_pruned, _saying);
        data.Packet.Write((byte) _saying.Count);
        foreach (var number in _saying) data.Packet.Write(number);

        foreach (var number in _stage.Keys) {
            _stageSentOut[number] = _stageFollowed.ContainsKey(number);
        }

        // copied once at its size: a packet that grew as it was written left four times its bytes behind (NOTES 4083)
        var sends = new EntityNetworkData { Type = EntityComponentType.Thrown };
        sends.Packet.Write(data.Packet.ToArray());
        SendData(sends);
        _lastSend = now;
        _changed = false;
    }

    /// <summary>
    /// (coop, 0.4 enemies) Where the other games show a copy <paramref name="age"/> s past an update, and where the
    /// scene host's game reckons they do (<see cref="ThrownPrediction"/>): with a dynamic body, falling as its body
    /// does; otherwise on its last speed no further than MaxError past the update.
    /// </summary>
    private static Vector2 Predicted(GameObject gameObject, Vector2 position, Vector2 velocity, float age) {
        if (!ThrownPrediction.FollowsFlight()) {
            return position + velocity * age;
        }

        if (Falls(gameObject, out var gravityScale)) {
            var (x, y) = ThrownPrediction.Predict(position.x, position.y, velocity.x, velocity.y, gravityScale,
                Physics2D.gravity.y, age);
            return new Vector2(x, y);
        }

        var (hx, hy) = ThrownPrediction.Held(position.x, position.y, velocity.x, velocity.y, age, MaxError);
        return new Vector2(hx, hy);
    }

    /// <summary>
    /// (coop, 0.4 enemies) The speed a copy's body gets <paramref name="age"/> s past an update: falling as its body
    /// does, so it flies on from there as the scene host's did once the prediction ends.
    /// </summary>
    private static Vector2 PredictedSpeed(GameObject gameObject, Vector2 velocity, float age) {
        if (!ThrownPrediction.FollowsFlight() || !Falls(gameObject, out var gravityScale)) {
            return velocity;
        }

        var (vx, vy) = ThrownPrediction.Speed(velocity.x, velocity.y, gravityScale, Physics2D.gravity.y, age);
        return new Vector2(vx, vy);
    }

    /// <summary>
    /// (coop, 0.7 hits) Other games: a copy with a dynamic body falls by the scene host's gravity scale, in its
    /// prediction and its own flight (ThrownPrediction.CopyGravity).
    /// </summary>
    private static void TakesGravity(GameObject gameObject, Target target) {
        if (gameObject.TryGetComponent<Rigidbody2D>(out var body) && body.bodyType == RigidbodyType2D.Dynamic) {
            body.gravityScale = ThrownPrediction.CopyGravity(target.GravityScale, body.gravityScale);
        }
    }

    /// <summary>
    /// (coop, 0.4 enemies) Whether an object has a dynamic body, and its gravity scale.
    /// </summary>
    private static bool Falls(GameObject gameObject, out float gravityScale) {
        gravityScale = 0f;
        if (gameObject == null || !gameObject.TryGetComponent<Rigidbody2D>(out var body) ||
            body.bodyType != RigidbodyType2D.Dynamic) {
            return false;
        }

        gravityScale = body.gravityScale;
        return true;
    }

    /// <summary>
    /// Whether the other games' prediction for a followed object is more than MaxError off now, or one of its FSMs
    /// has entered another state since the last send.
    /// </summary>
    private static bool Drifted(Followed followed, float now) {
        var predicted = Predicted(followed.GameObject, followed.Position, followed.Velocity,
            Mathf.Min(now - followed.Time, MaxPrediction));
        if (Vector2.Distance(predicted, followed.GameObject.transform.position) >
            (followed.ByRule ? ThrownRule.MayBeOff(MaxError, followed.Velocity.magnitude, Time.fixedDeltaTime) : MaxError)) {
            return true;
        }

        if (ThrownRule.Lands(followed.ByRule, followed.ToldFree, Falls(followed.GameObject, out _))) return true;
        followed.CountsHits();
        if (followed.Bounces != followed.SentBounces) return true; // (coop, 0.7.1 looks) BombBounces

        // (coop, 0.7.1 looks) a hurt box's object or collider switched since (PartSends); a renderer alone waits
        if ((followed.SendsParts || followed.ByRule) && PartSends.AtOnce()) {
            for (var i = 0; i < followed.Parts.Length; i++) {
                if (followed.Parts[i] is UnityEngine.GameObject or Collider2D or ParticleSystem &&
                    PartSends.Switched(followed.SentParts, i, IsOn(followed.Parts[i])) &&
                    PartSends.GoesNow(followed.SendsParts, followed.ByRule, IsHurtBox(followed.Parts[i]))) return true;
            }

            for (var i = 0; followed.ByRule && i < followed.SentHurts.Length; i++) {
                if (HurtOf(followed, followed.Damagers[i]) != followed.SentHurts[i]) return true;
            }
        }

        for (var i = 0; i < followed.Fsms.Length; i++) {
            if (followed.Fsms[i] != null && StateIndex(followed.Fsms[i]) != followed.States[i]) {
                return true;
            }
        }

        return false;
    }

    /// <summary>(coop, 0.7.4) How many updates in a row said that all lies still, and when a player last came into the
    /// room (ThrownRule.SendEvery).</summary>
    private int _stillSends;

    /// <summary>(coop, 0.7.4) Whether the last update said they stand (ThrownRule.Stands).</summary>
    private bool _stands;
    private float _saidStands;

    /// <summary>(coop, 0.7.4) What an update is written in before it is sent.</summary>
    private static readonly EntityNetworkData Written = new();
    private static float _cameIn;

    /// <summary>(coop, 0.7.4) Another player and this one came together in a room (GamePatcher.ThrownTools).</summary>
    public static void CameIn() => _cameIn = Time.time;

    /// <summary>(coop, 0.7.4) Whether all this enemy has out is what ThrownRule follows.</summary>
    private bool AllByRule() {
        if (_followed.Count == 0 || _stageFollowed.Count + _pruned.Count > 0) return false;
        foreach (var followed in _followed.Values) {
            if (!followed.ByRule) return false;
        }

        return true;
    }

    /// <summary>(coop, 0.7.4) Whether this enemy has any such thing out. The freeze of a needle's clash was not told while
    /// it had anything else out or an ended one still to name: the copy flew on 3 to 4 units (NOTES 4091).</summary>
    private bool AnyByRule() {
        foreach (var followed in _followed.Values) {
            if (followed.ByRule) return true;
        }

        return false;
    }

    /// <summary>(coop, 0.7.4) Whether all of it (<see cref="AllByRule"/>) lies still (ThrownRule.SendEvery).
    /// One whose hurt box or part has switched since is no longer still: that goes at the usual pace.</summary>
    private bool AllLieStill() {
        if (!AllByRule()) return false;
        foreach (var followed in _followed.Values) {
            if (!ThrownRule.Still(
                    Vector2.Distance(followed.Position, followed.GameObject.transform.position), followed.Velocity.magnitude)) return false;
            for (var i = 0; i < followed.SentHurts.Length; i++) {
                if (HurtOf(followed, followed.Damagers[i]) != followed.SentHurts[i]) return false;
            }

            for (var i = 0; i < followed.Parts.Length; i++) {
                if (PartSends.Switched(followed.SentParts, i, IsOn(followed.Parts[i]))) return false;
            }
        }

        return true;
    }

    /// <summary>(coop, 0.7.4) Whether a part is a hurt box or holds one (PartSends.GoesNow).</summary>
    private static bool IsHurtBox(Object part) => part switch {
        GameObject child => child.GetComponentInChildren<DamageHero>(true) != null,
        Collider2D collider => collider.TryGetComponent<DamageHero>(out _),
        _ => false
    };

    private static int HurtOf(Followed followed, DamageHero? damager) => damager == null ? 0
        : followed.KnockFsm >= 0 ? ThrownRule.PackHurt(damager.damageDealt, damager.enabled) : damager.damageDealt;

    /// <summary>(0.7 sounds B) Whether one of a followed object's FSMs is in a state ThrownSends.AtOnce lists that the last
    /// send did not carry.</summary>
    private static bool EntersAtOnce(Followed followed) {
        for (var i = 0; i < followed.Fsms.Length; i++) {
            var fsm = followed.Fsms[i];
            if (fsm != null && StateIndex(fsm) != followed.States[i] &&
                ThrownSends.AtOnce(followed.GameObject.name, fsm.FsmName, fsm.ActiveStateName)) {
                return true;
            }
        }

        return false;
    }

    /// <summary>(coop, 0.7.4) The same array filled again: an update of each thing goes out 15 times a second, and each new
    /// array is garbage (NOTES 4083).</summary>
    private static T[] Filled<T>(T[] values, Followed followed, System.Func<Followed, int, T> of) {
        for (var i = 0; i < values.Length; i++) values[i] = of(followed, i);
        return values;
    }

    /// <summary>
    /// Write a followed object's number, place, velocity and FSMs to an update, and note them as sent.
    /// </summary>
    private static void Write(EntityNetworkData data, byte number, Followed followed, float now) {
        Vector2 position = followed.GameObject.transform.position;
        var elapsed = now - followed.Time;
        // An object moved by its rigidbody reports its velocity; one moved by its FSM or animation, the speed it went
        // at since the last send, (coop) only when that move goes on the way the one before went (SentSpeed)
        var move = position - followed.Position;
        var (speedX, speedY) = SentSpeed.Of(followed.Move.x, followed.Move.y, move.x, move.y, elapsed, followed.Carried);
        var flies = followed.GameObject.TryGetComponent<Rigidbody2D>(out var body) && body.linearVelocity != Vector2.zero;
        var velocity = flies ? body.linearVelocity
            : SentSpeed.BodyStops(followed.Flew, flies) ? Vector2.zero : new Vector2(speedX, speedY);
        if (ThrownRule.Stands(followed.ByRule, Time.timeScale)) velocity = Vector2.zero;
        if (flies && body!.interpolation == RigidbodyInterpolation2D.None) {
            position += velocity * ThrownRule.PastStep(followed.ByRule, now, Time.fixedTime, Time.fixedDeltaTime);
        }

        followed.Flew = flies;
        followed.ToldFree = body != null && body.bodyType == RigidbodyType2D.Dynamic;
        followed.Move = move;
        followed.Position = position;
        followed.Velocity = velocity;
        followed.Time = now;

        data.Packet.Write(number);
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        data.Packet.Write(velocity.x);
        data.Packet.Write(velocity.y);
        // (coop) its turn: a pin thrown at an angle faces along its flight
        data.Packet.Write(followed.GameObject.transform.eulerAngles.z);
        // (coop, 0.7 hits) and how it falls: a copy's own FSM can leave its body another gravity scale
        data.Packet.Write(ThrownPrediction.SentGravity(body != null && body.bodyType == RigidbodyType2D.Dynamic,
            body != null ? body.gravityScale : 0f));

        data.Packet.Write((byte) followed.Fsms.Length);
        for (var i = 0; i < followed.Fsms.Length; i++) {
            var fsm = followed.Fsms[i];
            var state = fsm != null ? StateIndex(fsm) : NoState;
            followed.States[i] = state;
            data.Packet.Write(state);

            var floats = fsm != null ? fsm.FsmVariables.FloatVariables : [];
            var count = Mathf.Min(floats.Length, MaxFloats);
            data.Packet.Write((byte) count);
            for (var j = 0; j < count; j++) {
                data.Packet.Write(floats[j].Value);
            }
        }

        var parts = PartBits.Pack(Filled(followed.PartsOn, followed, static (f, i) => IsOn(f.Parts[i])));
        followed.SentParts = parts;
        data.Packet.Write((byte) parts.Length);
        foreach (var part in parts) {
            data.Packet.Write(part);
        }

        // (coop) how much each of its damagers deals: an FSM can set it on a part it picked at random
        var damages = StageDamage.Pack(Filled(followed.Hurts, followed, static (f, i) => HurtOf(f, f.Damagers[i])));
        followed.SentHurts = damages;
        data.Packet.Write((byte) damages.Length);
        foreach (var damage in damages) {
            data.Packet.Write(damage);
        }

        // (coop) and how much each of its enemy damagers deals: a falling boulder breaks the props it falls through
        var breaks = StageBreaks.Pack(Filled(followed.Breaks, followed,
            static (f, i) => f.EnemyDamagers[i] != null ? f.EnemyDamagers[i].damageDealt : 0));
        data.Packet.Write((byte) breaks.Length);
        foreach (var amount in breaks) {
            data.Packet.Write(amount);
        }

        if (number < FirstStageNumber) {
            data.Packet.Write(followed.Spawner.Fsm);
            data.Packet.Write(followed.Spawner.State);
            data.Packet.Write(followed.Spawner.Action);
            // (coop) its scale: a flung bell picks its own size (FlungThrows)
            var scale = followed.GameObject.transform.localScale;
            data.Packet.Write(scale.x);
            data.Packet.Write(scale.y);
            // (0.7 looks) its turn about x and y: a late copy's (the Last Judge's Flame Wave faces by its y)
            var turn = followed.GameObject.transform.eulerAngles;
            data.Packet.Write(turn.x);
            data.Packet.Write(turn.y);
            // (coop, 0.7.1 looks) its bounces so far (BombBounces)
            data.Packet.Write(followed.SentBounces = followed.Bounces);
        } else {
            // (0.7 sounds B) which way round a stage object is (StageFlips: the Ant Trapper's barbs, flipped at random)
            // (coop, 0.7.1 looks) in one flags byte with whether the picture it shows follows (StageSprites: a Bell
            // Beast's falling bell, picked at random); only a picked one's update is a byte longer
            var pick = SpritePick(followed.GameObject);
            data.Packet.Write(StageSprites.Flags(followed.GameObject.transform.localScale.x < 0f, pick));
            if (pick != StageSprites.None) data.Packet.Write(pick);
        }
    }

    /// <summary>(coop, 0.7.1 looks) The options a stage object's FSM picks its picture from (StageSprites), or null.</summary>
    private static object[]? SpriteOptions(GameObject gameObject) =>
        PlayMakerFSM.FindFsmOnGameObject(gameObject, StageSprites.Fsm) is { } fsm
            ? fsm.FsmVariables.GetFsmArray(StageSprites.Array)?.Values
            : null;

    /// <summary>(coop, 0.7.1 looks) The place of this game's picture among its options, or StageSprites.None.</summary>
    private static byte SpritePick(GameObject gameObject) {
        if (!StageSprites.Picks(gameObject.name) || !gameObject.TryGetComponent<SpriteRenderer>(out var renderer) ||
            renderer.sprite == null || SpriteOptions(gameObject) is not { } options) {
            return StageSprites.None;
        }

        return StageSprites.Sent(gameObject.name, System.Array.ConvertAll(options, o => o is Sprite s ? s.name : null),
            renderer.sprite.name);
    }

    /// <summary>(coop, 0.7.1 looks) A copy shows the scene host's picture (StageSprites); its own pick until it comes.</summary>
    private static void ShowsPick(GameObject gameObject, byte sent) {
        if (sent == StageSprites.None || !gameObject.TryGetComponent<SpriteRenderer>(out var renderer) ||
            SpriteOptions(gameObject) is not { } options ||
            StageSprites.Shown(gameObject.name, sent, options.Length) is not { } index) {
            return;
        }

        if (options[index] is Sprite sprite && renderer.sprite != sprite) renderer.sprite = sprite;
    }

    /// <summary>(coop, 0.7.1 looks) A copy's warning does not run out before the host's (OwnPauses.Timer).</summary>
    private static void WaitsToBlow(Copy copy, Target target) {
        for (var i = 0; i < copy.Fsms.Length && i < target.FsmCount; i++) {
            var fsm = copy.Fsms[i];
            if (fsm == null || target.States[i] >= fsm.FsmStates.Length) continue;
            if ((fsm.ActiveStateName == OwnPauses.Antic ||
                 copy.HitsLeft != null && fsm.ActiveStateName == CannonballBursts.Flight) &&
                fsm.Fsm.ActiveState.Actions.OfType<Wait>().FirstOrDefault() is { } wait) {
                var ran = WaitTimer(wait);
                WaitTimer(wait) = OwnPauses.Timer(fsm.ActiveStateName, copy.Name, fsm.FsmName,
                    fsm.FsmStates[target.States[i]].Name, ran, wait.time.Value);
                if (copy.HitsLeft != null && WaitTimer(wait) < ran) copy.SaysWaits(ref copy.HeldFlight, "flight's end");
            } else if (fsm.ActiveStateName is OwnPauses.FollowHero or OwnPauses.Init &&
                       fsm.Fsm.ActiveState.Actions.OfType<WaitRandom>().FirstOrDefault() is { } random) {
                RandomTimer(random) = OwnPauses.Timer(fsm.ActiveStateName, copy.Name, fsm.FsmName,
                    fsm.FsmStates[target.States[i]].Name, RandomTimer(random), RandomTime(random));
            }
        }
    }

    /// <summary>
    /// Other games, each frame after every update: each copy goes where the scene host's is now.
    /// </summary>
    private void SaysTook(byte number) {
        var took = new EntityNetworkData { Type = EntityComponentType.ThrownBreak };
        took.Packet.Write(number);
        took.Packet.Write(GlobCatches.Took);
        took.Packet.Write(NoState);
        took.Packet.Write(NoState);
        SendData(took);
    }

    /// <summary>(coop, 0.7.4) When a glob of this enemy's last caught this game's hero (NaN: never).</summary>
    private float _caughtAt = float.NaN;

    /// <summary>(coop, 0.7.4) A glob that ended as another holds this game's hero, in the same frame perhaps (GlobCatches.UsedUp).</summary>
    private bool HitsOwnHero(Copy copy) {
        if (!GlobCatches.Catches(copy.Name)) return false;
        foreach (var other in _copies.Values) {
            if (other.GameObject != null && other.GameObject.activeInHierarchy && other.HoldsHero) _caughtAt = Time.time;
        }

        return GlobCatches.UsedUp(copy.Name, Time.time - _caughtAt);
    }

    private void OnLateUpdate() {
        if (!IsControlled) {
            return;
        }

        _lastPlacing = Time.time;
        // (coop, 0.7.1 looks) again here for a picker that started since, or a game told of no scene host (Entity.HoldFsms)
        if (_senders.Exists(s => s.PicksOnly && s.Held.Count == 0)) HoldsStageSender(true);
        StageFollow();
        EndLetGo();
        foreach (var (number, piece) in PiecesOut()) Follow(number, piece);
        if (_copies.Count == 0) {
            return;
        }

        // The scene host's places are about half a round trip old when they arrive
        var lead = _netClient.UpdateManager.AverageRtt / 2000f;
        _waiting.Clear();
        foreach (var (number, copy) in _copies) {
            if (copy.GameObject == null || !copy.GameObject.activeInHierarchy) {
                if (copy.GameObject != null && !copy.GameObject.activeSelf) {
                    _endedItself.Add(number);
                    if (ThrownRule.On() && HitsOwnHero(copy)) SaysTook(number);
                }

                _ended.Add(number);
                continue;
            }

            // (coop, 0.7.3) it caught this game's hero: forgotten as it is, it ends by itself and lets the hero go
            if (copy.HoldsHero) {
                Logger.Info($"(coop) {copy.Name} caught this game's hero: followed no more");
                _caughtAt = Time.time;
                if (GlobCatches.GoesElsewhere(true)) SaysTook(number);
                _endedItself.Add(number);
                _ended.Add(number);
                continue;
            }

            // (coop, 0.7.4) landed: the rest is this game's own, for its own player (FollowedCorpses.GoesAlone)
            if (System.Array.Exists(copy.Fsms, f => f != null && FollowedCorpses.GoesAlone(copy.GameObject.name, f.ActiveStateName))) {
                _endedItself.Add(number);
                _ended.Add(number);
                continue;
            }

            OwnBreak(number, copy);
            if (!_targets.TryGetValue(number, out var target)) {
                // (coop, 0.4 enemies) a copy made by the scene host's spawn action whose object never came in an update
                // (pruned before it was sent) is skipped each frame, and no update leaves it out: it ends as one let go
                if (ThrownPrediction.EndsLetGo(Time.time - copy.Made - ThrownPrediction.MaxWait, InRoom(copy.GameObject))) {
                    copy.GameObject.SetActive(false);
                    _ended.Add(number);
                }

                continue;
            }

            if (AwaitsKnock(copy, target)) continue;

            // (coop, 0.7 sounds B) turned by its own FSM at a wall, on the ground or under it while the host's update in
            // hand is from before the host's own turn: its own motion until the host's shows it (OwnStates.Holds), not put
            // back across the line for its own position checks to ring it again (the Widow's bells)
            if (copy.OwnFsm >= 0 && OwnTurn(copy, target)) {
                FollowsParts(copy, target.Parts);
                FollowsDamage(copy, target.Damages, target.EnemyDamages);
                continue;
            }

            // (coop, 0.7.3) a cannon's ball bursts at the host's last floor hit, not by its own count (CannonballBursts)
            copy.TakesHits(target.Bounces, target.Velocity.y);

            // (coop, 0.7.1 looks) burst by its own touch, the host's word in hand still from its flight: left as it is
            if (KeepsOwnBlast(copy, target)) continue;

            var age = Time.time - target.Time + lead;
            // (coop, 0.4 enemies) past the prediction a copy waits at its end for the next update, as the scene host's
            // waits through a long frame: let fly on by its own body, the Widow's bell fell 29 units below hers in a
            // 1 s freeze of the host's game, whose catch-up frame ran about 0.35 s of her fall (throw_freeze). Past
            // ThrownPrediction.MaxWait it flies on by its own body again: one whose updates had stopped waited for good
            var held = false;
            if (age > MaxPrediction) {
                if (!ThrownPrediction.FollowsFlight() || ThrownPrediction.Releases(age - MaxPrediction)) {
                    copy.Released = true;
                    // (coop, 0.4 enemies) one released ends by itself too; an update for it again makes a new copy
                    if (ThrownPrediction.EndsLetGo(age - MaxPrediction - ThrownPrediction.MaxWait, InRoom(copy.GameObject))) {
                        copy.GameObject.SetActive(false);
                        _ended.Add(number);
                    }

                    continue;
                }

                age = MaxPrediction;
                held = true;
            }

            // (coop, 0.7.4) a body the host's game has lying still lies still here too (FollowedCorpses.LiesStill)
            if (FollowedCorpses.LiesStill(copy.GameObject.name, target.Velocity.x, target.Velocity.y)) {
                age = 0f;
                held = true;
            }

            copy.Released = false;
            WaitsToBlow(copy, target);
            FollowsParts(copy, target.Parts);
            FollowsDamage(copy, target.Damages, target.EnemyDamages);
            var flung = ThrownRule.On() && (copy.Flung ??= IsOwnFling(target));
            if (flung && copy.FlungBody == null) copy.FlungBody = copy.GameObject.GetComponent<Rigidbody2D>();
            if (Rests(copy, target)) {
                var landed = (copy.FlungBody ?? copy.SolidBody)!;
                landed.linearVelocity = Vector2.zero;
                _waiting.Add(landed);
                continue;
            }

            if (flung && copy.FlungBody is { } solid &&
                ThrownRule.LetsFly(solid.bodyType == RigidbodyType2D.Kinematic, copy.Flew, target.GravityScale)) {
                solid.bodyType = RigidbodyType2D.Dynamic;
            }

            TakesGravity(copy.GameObject, target);
            var position = Predicted(copy.GameObject, target.Position, target.Velocity, age);
            var transform = copy.GameObject.transform;
            // (coop) a prediction into the ground stops at the scene host's own last place: checked from the copy's place
            // instead, a sickle past the corner of the Vampire Gnat's right wall was refused every frame and flew on by
            // itself, 4 to 7 units off (a gate round, and a probe)
            // (coop, 0.7.4) a flung one stops at the ground it meets: it was there already, ahead of the host's word
            var own = (Vector2) transform.position;
            var ground = default(RaycastHit2D);
            if (CrossesGround(copy, target.Position, position, flung) || RockBounces.CopyHoldsInLava(copy.LavaAt, target.Time)) {
                if (flung) ground = Physics2D.Linecast(target.Position, position, TerrainMask);
                // its middle on the wall's face, the next physics step took it through: 2 units past, once in 23 darts
                position = ground.collider != null ? ground.point + ground.normal * HalfSize(copy) : target.Position;
            }

            if (!float.IsNaN(copy.FadesFrom)) {
                copy.Ahead ??= own - position;
                var ahead = position + copy.Ahead.Value * ThrownRule.LeadLeft(Time.time - copy.FadesFrom, target.Velocity.magnitude);
                if (!CrossesGround(copy, position, ahead, flung)) position = ahead;
            }

            if (flung) {
                var eased = position + (own - position) * ThrownRule.OffLeft(Vector2.Distance(own, position), Time.deltaTime,
                    !PlacedOnly(copy.Name));
                if (!CrossesGround(copy, position, eased, flung)) position = eased;
            }

            transform.position = new Vector3(position.x, position.y, transform.position.z);
            copy.PlacedX = position.x;
            FollowsTurn(transform, target.Angle);
            if (FlungThrows.IsFlung(target.Spawner.Fsm) || BombBounces.TakesSize(copy.Name)) {
                transform.localScale = new Vector3(target.Scale.x, target.Scale.y, transform.localScale.z);
            }
            if (copy.GameObject.TryGetComponent<Rigidbody2D>(out var body)) {
                // (coop, 0.7 hits) a listed copy keeps no speed: at 120 frames a second the physics step between two placements
                // carried the Last Judge's Stomp Wave its speed times 0.02 s past its place, 2 units at 100 units/s, every
                // other frame, where its box hit and was sampled (NOTES 1657's "apart up to 2.5")
                body.linearVelocity = held || PlacedOnly(copy.Name) ? Vector2.zero
                    : PredictedSpeed(copy.GameObject, target.Velocity, age);
                // it waits there for the host's word: a dart stays in the ground, and slides down a wall
                if (ground.collider != null) body.linearVelocity = Vector2.zero;

                copy.SetX = body.linearVelocity.x;
                copy.SetY = body.linearVelocity.y;
                if (held) {
                    _waiting.Add(body);
                }

                _carried[body] = Time.time;
            }
        }

        foreach (var number in _ended) {
            GiveBack(_copies[number]);
            _copies.Remove(number);
        }

        _ended.Clear();
    }

    /// <summary>
    /// (coop, 0.3.21) A new copy's culled Animators that key no events always animate while it is a copy: culled off
    /// camera, its explosion held the frame with its hero damager on and wrote it once in view, after the parts
    /// follow had turned it off (the friend's one-frame late Rock Roller blast).
    /// </summary>
    private static void Animate(Copy copy) {
        foreach (var animator in copy.GameObject.GetComponentsInChildren<Animator>(true)) {
            if (!ThrownCopies.Animates(animator.cullingMode != AnimatorCullingMode.AlwaysAnimate, HasEvents(animator)) ||
                !Culling.Hold(animator, animator.cullingMode)) continue;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            copy.Animating.Add(animator);
        }
    }

    /// <summary>(coop, 0.3.21) A copy that ends gives its Animators their own modes back (the pool's next use of
    /// them may be this game's own).</summary>
    private static void GiveBack(Copy copy) {
        foreach (var fsm in copy.Fsms) {
            if (fsm != null && CopyFsms.TryGetValue(fsm.Fsm, out var held) && held == copy) CopyFsms.Remove(fsm.Fsm);
        }

        CorpseFuse.Release(copy.GameObject, hostsWent: false); // (coop, 0.3.23) a held corpse keeps its own fuse again
        foreach (var animator in copy.Animating) {
            if (Culling.Release(animator, out var mode) && animator != null) animator.cullingMode = mode;
        }

        copy.Animating.Clear();
    }

    private static bool HasEvents(Animator animator) => animator.runtimeAnimatorController != null &&
        System.Array.Exists(animator.runtimeAnimatorController.animationClips, c => c != null && c.events.Length > 0);

    /// <summary>
    /// (coop) Other games, each physics step: a copy whose body has carried it <see cref="RunOn.Limit"/> past its last
    /// placement stops where it is until the next placement (a long frame runs all its physics steps first). One the
    /// latest placement left out is forgotten as it is (<see cref="RunOn.Forgets"/>). A game that is no longer a room's
    /// client forgets them all: its copies are its own objects then.
    /// </summary>
    private void OnFixedUpdate() {
        if (!IsControlled) {
            _carried.Clear();
            _waiting.Clear();
            return;
        }

        // (coop, 0.7 sounds A) a carried stage object drawn at the host's offset from the clamped copy goes back by that
        // shift before the physics step, where the copy's body goes back to its placed spot (CopyClamps.PlacesForPhysics)
        foreach (var copy in _stageCopies.Values) {
            if (copy.DrawShift == Vector2.zero) continue;
            if (copy.GameObject != null) {
                var at = copy.GameObject.transform.position;
                copy.GameObject.transform.position = new Vector3(at.x - copy.DrawShift.x, at.y - copy.DrawShift.y, at.z);
            }

            copy.DrawShift = Vector2.zero;
        }

        foreach (var body in _waiting) {
            if (body != null) {
                body.linearVelocity = Vector2.zero;
            }
        }

        foreach (var (body, placedAt) in _carried) {
            if (body == null || RunOn.Forgets(placedAt, _lastPlacing)) {
                _stopped.Add(body!);
            } else if (RunOn.Stops(Time.fixedTime, placedAt, Time.fixedDeltaTime, IntoGround(body))) {
                body.linearVelocity = Vector2.zero;
                _stopped.Add(body);
            }
        }

        foreach (var body in _stopped) {
            _carried.Remove(body);
        }

        _stopped.Clear();
    }

    /// <summary>
    /// (coop, 0.4 enemies) Whether a landed copy's own surface check is the scene host's (OwnRays). Not inlined:
    /// tar_rays' twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool HostsLandedRays() => true;

    /// <summary>
    /// (coop, 0.4 enemies) Other games: a followed copy that its own FSM has landed does not run its own BoolNoneTrue
    /// (ThrownPrediction.RaysHeld): the Beastfly's tar shot in Splat breaks when its four rays find no surface, and the
    /// copy, landed a little apart from the scene host's, broke at once where the host's rested 1.75 s (the boss
    /// sweep's forced attacks: 2 of about 110 landings in the friend's game, its fire then about half a second short;
    /// 2 others in the host's game alone, which the copy follows as its state). Its Break comes from the scene host.
    /// </summary>
    private static void OwnRays(System.Action<BoolNoneTrue> orig, BoolNoneTrue self) {
        if (self.Fsm != null && CopyFsms.TryGetValue(self.Fsm, out var copy) && HostsLandedRays() &&
            copy.SolidBody is { } body && ThrownPrediction.RaysHeld(body.bodyType == RigidbodyType2D.Kinematic, copy.Flew)) {
            return;
        }

        orig(self);
    }

    /// <summary>
    /// (coop, 0.4 enemies) Whether a landed copy rests where it landed this frame. A solid copy whose body flew dynamic
    /// and that its own FSM has made kinematic has landed (the Beastfly's tar shot in Splat). Followed on, the scene
    /// host's update in hand still carried its fall: the follow took it up to 0.75 units into the floor, where its Splat
    /// rays found no surface and it broke at once, 9 of 14 copies, while every host tar shot rested 1.75 s
    /// (probe_tarshot_air). It rests, still, until an update newer than its landing ends that
    /// (ThrownPrediction.HoldEnds), then follows as before until it flies again.
    /// </summary>
    private static bool Rests(Copy copy, Target target) {
        if ((copy.FlungBody ?? copy.SolidBody) is not { } body || !HoldsLanded()) {
            return false;
        }

        if (body.bodyType == RigidbodyType2D.Dynamic) {
            copy.Flew = true;
            copy.RestsAt = null;
            copy.Unheld = false;
            return false;
        }

        if (!copy.Flew || copy.Unheld) {
            return false;
        }

        if (copy.RestsAt is not { } at) {
            copy.RestsAt = copy.GameObject.transform.position;
            copy.RestUpdate = ThrownRule.WaitsForWord(copy.FlungBody != null, target.Velocity.magnitude)
                ? target.Time : float.NegativeInfinity;
            return true;
        }

        var away = target.Position - at;
        if (ThrownPrediction.HoldEnds(target.Time > copy.RestUpdate, away.x, away.y, target.Velocity.x, target.Velocity.y)) {
            copy.Unheld = true;
            return false;
        }

        return true;
    }

    /// <summary>(coop, 0.5 enemies A) A carried copy's colliders, read each physics step (IntoGround).</summary>
    private static readonly List<Collider2D> Attached = [];

    /// <summary>
    /// (coop, 0.5 enemies A) Whether this physics step takes a carried body's box's leading edge into the ground, or it
    /// is in already: its centre's step missed the wall when the pin's tip was in it (RunOn.Stops).
    /// </summary>
    private static bool IntoGround(Rigidbody2D body) {
        var velocity = body.linearVelocity;
        if (velocity == Vector2.zero || body.GetAttachedColliders(Attached) == 0) {
            return false;
        }

        var box = Attached[0].bounds;
        for (var i = 1; i < Attached.Count; i++) {
            box.Encapsulate(Attached[i].bounds);
        }

        var (x, y) = RunOn.Lead(velocity.x, velocity.y, box.extents.x, box.extents.y);
        var lead = (Vector2) box.center + new Vector2(x, y);
        return Physics2D.OverlapPoint(lead, TerrainMask) != null ||
               Physics2D.Linecast(lead, lead + velocity * Time.fixedDeltaTime, TerrainMask).collider != null;
    }

    /// <summary>
    /// (coop) Whether a solid copy's move would cross the ground: the scene host's places are half a round trip old, and a
    /// falling bomb was predicted on into the floor until the host's bounce arrived (4.6 units down at a 100 ms round
    /// trip).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool CrossesGround(Copy copy, Vector2 from, Vector2 to, bool flung = false) =>
        copy.SolidBody != null && copy.SolidBody.bodyType == RigidbodyType2D.Dynamic &&
        Physics2D.Linecast(from, to, TerrainMask) is { collider: not null } hit &&
        (!flung || ThrownRule.Meets(true, hit.fraction));

    /// <summary>(coop, 0.7.4) How far a flung copy's middle stays off the ground it meets.</summary>
    private static float HalfSize(Copy copy) => copy.GameObject.TryGetComponent<Collider2D>(out var box)
        ? Mathf.Max(0.1f, Mathf.Min(box.bounds.extents.x, box.bounds.extents.y)) : 0.1f;

    /// <summary>
    /// Other games, each frame after every update: the stage objects show as the scene host's do (a firework the
    /// stage's own FSM set off here is hidden again before it is drawn), and those out go where the host's are.
    /// </summary>
    private void StageFollow() {
        var lead = _netClient.UpdateManager.AverageRtt / 2000f;
        foreach (var (number, (room, shown, _)) in _stage) {
            // (coop) what SSMP's copy of the enemy holds shows it: a boss's own object, let go of as the original's is
            var gameObject = _copySide.TryGetValue(number, out var own) ? own.GameObject : room;
            if (gameObject == null || !_stageOut.TryGetValue(number, out var hostOut)) {
                continue;
            }

            if (!_stageCopies.TryGetValue(number, out var copy)) {
                copy = _stageCopies[number] = new Copy(gameObject);
                if (own.LetGo) {
                    gameObject.transform.SetParent(null, true);
                }
            }

            HidesStrays(number);

            // (coop, CaughtBy) caught here by the copy of the boss before the scene host's word that it went
            var atCatch = _caught.TryGetValue(number, out var catcher) && catcher.Animator != null &&
                          ThrownCopies.EndsOnCatch(catcher.Animator.CurrentClip?.name, catcher.Clip);
            if (atCatch) hostOut = false;

            // (coop, 0.5 enemies A) one that ended here as the host's is ending stays off till the host's word says so
            var endedAt = _stageEndedAt.TryGetValue(number, out var ended) ? ended : StageEnds.None;
            var leavesOff = shown && StageEnds.LeavesOff(hostOut, _stageWasOn.TryGetValue(number, out var wasOn) && wasOn,
                gameObject.activeSelf, ref endedAt, Time.unscaledTime,
                StaysEnded(gameObject.name) || StageEnds.StaysOut(gameObject.name) || DanceDives.DivesOnce(gameObject.name) ? float.PositiveInfinity : StageEnds.Grace(lead * 2f, SendInterval));
            _stageEndedAt[number] = StageEnds.AfterCatch(atCatch, endedAt, Time.unscaledTime);
            // (coop, 0.7 looks) one its copied FSM put out here as the host's word still has it in stays on (StageStarts)
            var startedAt = _stageStartedAt.TryGetValue(number, out var started) ? started : StageStarts.None;
            var wasOnBefore = _stageWasOn.TryGetValue(number, out var lastOn) && lastOn;
            var leavesOn = shown && !StageStarts.CatchEnds(atCatch) && StageStarts.LeavesOn(hostOut, wasOnBefore,
                gameObject.activeSelf, ref startedAt, Time.unscaledTime, StageEnds.Grace(lead * 2f, SendInterval));
            _stageStartedAt[number] = startedAt;
            if (leavesOn && !wasOnBefore) {
                // its FSM started over as it came on here: the host's state is given afresh, as at the follow's switch-on
                for (var i = 0; i < copy.Given.Length; i++) {
                    copy.Given[i] = NoState;
                }

                copy.DrawShift = Vector2.zero;
                copy.StartAt = gameObject.transform.position;
                copy.StartBody = GameObject.Client != null &&
                                 GameObject.Client.TryGetComponent<PredictiveInterpolation>(out var smoothing) &&
                                 smoothing.LastSent is { } sent ? sent : new Vector2(float.NaN, float.NaN);
            }

            if (!leavesOn) copy.StartBody = new Vector2(float.NaN, float.NaN);
            // (coop, 0.7 sounds A) out before the host's first update of it: drawn as the host's clamp draws it, as below
            if (leavesOn && HostOutsideClamp(number, copy)) DrawCarried(number, copy);
            HoldsDamage(number, copy, leavesOn);

            if (shown && !leavesOff && !leavesOn && gameObject.activeSelf != hostOut) {
                gameObject.SetActive(hostOut);
                if (!hostOut && _stage[number].AtRest != null) {
                    _rested.Add(number);
                } else {
                    _rested.Remove(number);
                }

                // its FSM starts over: the host's state is given afresh
                for (var i = 0; i < copy.Given.Length; i++) {
                    copy.Given[i] = NoState;
                }
            }

            _stageWasOn[number] = gameObject.activeSelf;
            if (!hostOut || !gameObject.activeInHierarchy || !_targets.TryGetValue(number, out var target)) {
                continue;
            }

            // (coop) one its enemy holds, while its FSM is ahead of the scene host's last update (thrown here by the copied
            // throw before the host's word on it came), waits at the copy's hand, still: put where the host's lay, it
            // showed out of place for a frame, and left to fly on its own it went from where it lay through the thrower,
            // 5.3 units behind him in a stall of the host's game (a gate round)
            if (own.Waits && !SameStates(copy, target)) {
                if (_hands.TryGetValue(number, out var hand) && hand != null && WaitsAtHand()) {
                    var at = hand.transform.position;
                    gameObject.transform.position = new Vector3(at.x, at.y, gameObject.transform.position.z);
                    Still(number, gameObject, true);
                }

                continue;
            }

            // (coop, 0.7 sounds B) bounced here by its own FSM while the host's update in hand still falls: its own motion
            // until the host's rises (OwnBounce), not put back under the ground to land and ring again
            if (gameObject.TryGetComponent<Rigidbody2D>(out var fall)) {
                if (OwnBounce.Turned(copy.SetY, fall.linearVelocity.y)) copy.BouncedAt = Time.time;
                if (OwnBounce.Holds(copy.BouncedAt, Time.time, target.Velocity.y)) {
                    copy.SetY = fall.linearVelocity.y;
                    FollowsParts(copy, target.Parts);
                    FollowsDamage(copy, target.Damages, target.EnemyDamages);
                    continue;
                }

                // (coop, 0.7 sounds A) about to be placed rising past the host's landing its own FSM never reached (a
                // stall at the bell's peak): the bounce entered first, so it rings (PlacedLandings)
                LandsPlaced(copy, target, fall);
            }

            // (coop, 0.7 looks) broken here by its own landing while the host's update in hand still falls: its own place,
            // parts and damage until the host's word breaks it too (OwnAhead), not shown again and broken a second time
            if (KeepsOwnAhead(copy, target)) {
                continue;
            }

            // (coop, 0.7 sounds B) it waits for the host's word, not its own random time (OwnPauses: her ground spikes)
            for (var i = 0; i < copy.Fsms.Length; i++) {
                var fsm = copy.Fsms[i];
                if (fsm != null && OwnPauses.IsPause(fsm.ActiveStateName) &&
                    OwnPauses.Waits(fsm.ActiveStateName, gameObject.name, fsm.FsmName) is { } waits) {
                    fsm.SetState(waits);
                }

            }

            WaitsToBlow(copy, target);

            var age = Mathf.Min(Time.time - target.Time + lead, MaxPrediction);
            TakesGravity(gameObject, target);
            var position = Predicted(gameObject, target.Position, target.Velocity, age);
            // (coop, 0.7 hits) one the host's update has at rest (the Skull King's boulder broken on his body) is placed
            // where the host's is, not on down its fall (OwnAhead.AtRest)
            var rests = HostRests(copy, target);
            if (rests) position = target.Position;
            // (coop, 0.7 hits) one predicted through a solid (the Skull King's boulder through his copy) stops on it, as the
            // scene host's landed on him (OwnAhead.StopsAtSolids)
            // (coop, 0.7 hits) its way is cast one frame further, its speed times this frame's time: a solid in that part
            // stops it where it is placed, its speed none, till the host's update brings the host's landing (or the
            // host's own end of it) and it is placed by that; the copy kept its fall speed and the physics step after the
            // placing carried it 1.14 units into the floor before its own LAND (Bone_15, 2026-12-12_020944-sweep-pair4)
            var placed = (position - target.Position).magnitude;
            var ahead = PredictedSpeed(gameObject, target.Velocity, age) * Time.deltaTime;
            Vector2 stop = default;
            var nearest = 0f;
            var stopped = !rests && StopsAtSolid(gameObject, target.Position, position + ahead, out stop, out nearest);
            if (stopped && !OwnAhead.WaitsAhead(nearest, placed)) position = stop;
            // (coop, 0.7 sounds B) a barrel rock predicted into the ground stops at the scene host's last place, as a thrown
            // copy does: at lag 50 the friend's, predicted on down at a bounce, sank 1 unit below the host's into the lava's
            // trigger and blew up there 0.9 s early (rocks-fix-hf-l50, 2026-12-09)
            if (StopsAtGround(gameObject.name) && CrossesGround(copy, target.Position, position)) {
                position = target.Position;
            }

            var caught = false;
            if (own.Waits && GameObject.Client != null && StopsAtCatcher()) {
                var x = CatchPoint.Shown(target.Position.x, position.x, GameObject.Client.transform.position.x);
                caught = x != position.x;
                position.x = x;
            }

            var transform = gameObject.transform;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            copy.DrawShift = Vector2.zero;
            // (coop, 0.7 sounds A) the host's clamp acted on its enemy where the copy's, smoothed inside its limits, will not
            if (HostOutsideClamp(number, copy)) DrawCarried(number, copy);
            // (coop) not one its enemy holds: its own FSM turns it, and given the host's turn the Slasher's Projectile,
            // launched by the copied throw in a long frame, went up to 2.8 units off his hand before it was put back
            if (!own.Waits) {
                FollowsTurn(transform, target.Angle);
            }

            // (coop, 0.7 sounds B) and the way round the host's is (StageFlips); its name is read only when they differ
            var size = transform.localScale;
            if (size.x < 0f != target.Flipped) {
                transform.localScale = new Vector3(StageFlips.ScaleX(gameObject.name, size.x, target.Flipped), size.y, size.z);
            }

            // (coop, 0.7.1 looks) and the picture the host's shows (StageSprites: a falling bell's colour)
            ShowsPick(gameObject, target.Sprite);

            // (coop) one its enemy holds is held still while stopped at its catcher, its body kinematic so its own pull
            // does not carry it off in a long frame (round three's gate rounds: 0.9 units a physics step, 2.4 in a frame of
            // 300 ms), and gets its own body type back once it moves
            if (own.Waits) {
                Still(number, gameObject, caught);
            }

            // (coop) its body moves on as the host's between frames: a bell's own bounce moved its collider off
            if (!caught && gameObject.TryGetComponent<Rigidbody2D>(out var body)) {
                body.linearVelocity = rests || stopped || PlacedOnly(gameObject.name) ? Vector2.zero
                    : PredictedSpeed(gameObject, target.Velocity, age);
                copy.SetY = body.linearVelocity.y;
                _carried[body] = Time.time;
            }

            FollowsParts(copy, target.Parts);
            FollowsDamage(copy, target.Damages, target.EnemyDamages);
        }
    }

    private static readonly RaycastHit2D[] SolidHits = new RaycastHit2D[8];
    private static readonly List<Collider2D> OwnColliders = [];

    /// <summary>(coop, 0.7.1 looks) How long a Wait has run, s (OwnPauses.Timer).</summary>
    private static readonly HarmonyLib.AccessTools.FieldRef<Wait, float> WaitTimer =
        HarmonyLib.AccessTools.FieldRefAccess<Wait, float>("timer");

    /// <summary>(coop, 0.7.1 sounds B) How long a WaitRandom has run and the wait it drew, s (OwnPauses.Timer).</summary>
    private static readonly HarmonyLib.AccessTools.FieldRef<WaitRandom, float> RandomTimer =
        HarmonyLib.AccessTools.FieldRefAccess<WaitRandom, float>("timer");
    private static readonly HarmonyLib.AccessTools.FieldRef<WaitRandom, float> RandomTime =
        HarmonyLib.AccessTools.FieldRefAccess<WaitRandom, float>("time");

    /// <summary>
    /// (coop, 0.7 hits) Where a predicted stage copy stops on its way from the host's last place to the predicted one: its
    /// own solid collider's box (a child's: the boulder's Terrain Detector; its root has none) cast along that way against
    /// the solid colliders that collider's layer collides with (triggers aside, its
    /// own colliders and heroes aside), stopped at the first; false when nothing is in its way or the rule does not take it.
    /// </summary>
    private static bool StopsAtSolid(GameObject gameObject, Vector2 from, Vector2 to, out Vector2 stop,
        out float nearest) {
        stop = to;
        nearest = float.MaxValue;
        if (!OwnAhead.StopsAtSolids(gameObject.name)) return false;
        gameObject.GetComponentsInChildren(OwnColliders);
        var own = OwnColliders.Find(c => c.enabled && !c.isTrigger);
        if (own == null) return false;
        var move = to - from;
        var distance = move.magnitude;
        if (distance < 0.0001f) return false;
        // every layer: one outside its own (the Skull King's copy, layer 11) may still be one it stops on (OwnAhead.StopsOn)
        var mask = Physics2D.GetLayerCollisionMask(own.gameObject.layer);
        var filter = new ContactFilter2D { useTriggers = false };
        var bounds = own.bounds;
        var offset = (Vector2) bounds.center - (Vector2) gameObject.transform.position;
        var count = Physics2D.BoxCast(from + offset, bounds.size, 0f, move / distance, filter, SolidHits, distance);
        for (var i = 0; i < count; i++) {
            var hit = SolidHits[i].collider;
            // heroes aside: the friend's own hero is solid only in its own game (the host's boulder falls past its copy)
            if (hit == null || hit.transform.IsChildOf(gameObject.transform) ||
                hit.GetComponentInParent<HeroController>() != null ||
                !OwnAhead.StopsOn((mask & (1 << hit.gameObject.layer)) != 0, hit.tag)) continue;
            nearest = Mathf.Min(nearest, SolidHits[i].distance);
        }

        if (nearest == float.MaxValue) return false;
        stop = from + move / distance * nearest;
        return true;
    }

    /// <summary>(coop, 0.7 hits) Whether the host's update has a stage copy in a state it rests in (OwnAhead.AtRest).</summary>
    private static bool HostRests(Copy copy, Target target) {
        for (var i = 0; i < copy.Fsms.Length && i < target.FsmCount; i++) {
            var fsm = copy.Fsms[i];
            if (fsm == null || target.States[i] >= fsm.FsmStates.Length) continue;
            if (OwnAhead.AtRest(copy.Name, fsm.FsmName, fsm.FsmStates[target.States[i]].Name)) return true;
        }

        return false;
    }

    /// <summary>(coop, 0.7.1 looks) Other games: whether a thrown copy that burst by itself keeps its own place, parts and
    /// damage this frame, the host's word not yet showing the burst, for at most OwnAhead.MaxHoldS.</summary>
    private static bool KeepsOwnBlast(Copy copy, Target target) {
        foreach (var i in copy.Blasts) {
            if (copy.Parts[i] is not GameObject blast || blast == null ||
                !OwnAhead.Blew(blast.activeSelf, PartBits.IsOn(target.Parts, i))) continue;
            if (float.IsNaN(copy.AheadAt)) copy.AheadAt = Time.unscaledTime;
            return OwnAhead.Keeps(Time.unscaledTime - copy.AheadAt);
        }

        copy.AheadAt = float.NaN;
        return false;
    }

    /// <summary>
    /// (coop, 0.7 looks) Other games: whether a stage copy keeps its own place, parts and damage this frame, its own FSM
    /// in a state OwnAhead lists as ahead of the host's state in its update, for at most OwnAhead.MaxHoldS; past that
    /// the follow takes over again, with a line.
    /// </summary>
    private static bool KeepsOwnAhead(Copy copy, Target target) {
        for (var i = 0; i < copy.Fsms.Length && i < target.FsmCount; i++) {
            var fsm = copy.Fsms[i];
            if (fsm == null || target.States[i] >= fsm.FsmStates.Length) continue;
            var own = fsm.ActiveStateName;
            var host = fsm.FsmStates[target.States[i]].Name;
            if (!OwnAhead.Listed(copy.Name, fsm.FsmName, own, host)) continue;
            if (float.IsNaN(copy.AheadAt)) {
                copy.AheadAt = Time.unscaledTime;
                copy.AheadCapped = false;
            }

            if (OwnAhead.Keeps(Time.unscaledTime - copy.AheadAt)) return true;
            if (!copy.AheadCapped) {
                copy.AheadCapped = true;
                Logger.Info($"(coop) {copy.Name}'s own {own} held {OwnAhead.MaxHoldS} s with the host's word still " +
                            $"{host}: followed again");
            }

            return false;
        }

        copy.AheadAt = float.NaN;
        return false;
    }

    /// <summary>(coop, 0.7 sounds A) Whether this copy's box is a stage object the scene host's last word still has in:
    /// its follow switches it on, at its place, when the word comes (StageStarts.BoxWaits).</summary>
    internal static bool WaitsForWord(GameObject box) {
        foreach (var thrown in All) {
            if (!thrown.IsControlled) continue;
            foreach (var (number, (room, shown, _)) in thrown._stage) {
                if (!shown || (thrown._copySide.TryGetValue(number, out var own) ? own.GameObject : room) != box) continue;
                return StageStarts.BoxWaits(thrown._stageOut.TryGetValue(number, out var hostOut), hostOut);
            }
        }

        return false;
    }

    /// <summary>
    /// (coop, 0.7 looks) Other games: a stage object StageStarts leaves on deals no damage, as it dealt none switched off
    /// before (its own FSM's amounts are held back each frame); once it is no longer left on, its damagers get back the
    /// amounts they had, and the host's word (FollowsDamage) sets them from there.
    /// </summary>
    private void HoldsDamage(byte number, Copy copy, bool leftOn) {
        if (leftOn) {
            if (!_heldDamage.ContainsKey(number)) {
                _heldDamage[number] = (System.Array.ConvertAll(copy.Damagers, d => d != null ? d.damageDealt : 0),
                    System.Array.ConvertAll(copy.EnemyDamagers, d => d != null ? d.damageDealt : 0));
            }

            foreach (var damager in copy.Damagers) {
                if (damager != null) damager.damageDealt = StageStarts.Dealt(true, damager.damageDealt);
            }

            foreach (var damager in copy.EnemyDamagers) {
                if (damager != null) damager.damageDealt = StageStarts.Dealt(true, damager.damageDealt);
            }

            return;
        }

        if (!_heldDamage.Remove(number, out var held)) {
            return;
        }

        for (var i = 0; i < copy.Damagers.Length && i < held.Hero.Length; i++) {
            if (copy.Damagers[i] != null) copy.Damagers[i].damageDealt = held.Hero[i];
        }

        for (var i = 0; i < copy.EnemyDamagers.Length && i < held.Enemy.Length; i++) {
            if (copy.EnemyDamagers[i] != null) copy.EnemyDamagers[i].damageDealt = held.Enemy[i];
        }
    }

    /// <summary>
    /// (coop) Other games: a copy turned as the scene host's is (a pin thrown at an angle: the copy flew level, so its box
    /// was 2 units off in size where its place matched).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void FollowsTurn(Transform transform, float angle) {
        var euler = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(euler.x, euler.y, angle);
    }

    /// <summary>
    /// (coop) Other games: a boss's other objects of a followed own object's name stay off (the original's, which SSMP's
    /// set-up let go of, and any on the copy), so only the followed one shows and hurts (a second censer showed in the
    /// friend's game, off the host's).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void HidesStrays(byte number) {
        if (!_strays.TryGetValue(number, out var strays)) {
            return;
        }

        foreach (var stray in strays) {
            if (stray != null && stray.activeSelf) {
                stray.SetActive(false);
            }
        }
    }

    /// <summary>
    /// (coop) An object its enemy holds, held still: its body kinematic and at rest, so its own pull does not carry it off
    /// before the next placing (2.4 units in a frame of 300 ms); or, moving again, with its own body type back.
    /// </summary>
    private void Still(byte number, GameObject held, bool still) {
        if (!held.TryGetComponent<Rigidbody2D>(out var body)) {
            return;
        }

        if (still) {
            if (!_stillBodies.ContainsKey(number)) {
                _stillBodies[number] = body.bodyType;
                body.bodyType = RigidbodyType2D.Kinematic;
            }

            body.linearVelocity = Vector2.zero;
        } else if (_stillBodies.TryGetValue(number, out var type)) {
            body.bodyType = type;
            _stillBodies.Remove(number);
        }
    }

    /// <summary>
    /// (coop) Whether a copy's FSMs are each in the state the scene host's last update has for them (one it has no state
    /// for counts as the same).
    /// </summary>
    private static bool SameStates(Copy copy, Target target) {
        for (var i = 0; i < copy.Fsms.Length && i < target.FsmCount; i++) {
            if (copy.Fsms[i] != null && target.States[i] != NoState && StateIndex(copy.Fsms[i]) != target.States[i]) {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Other games: give a copy's FSMs the scene host's float variables, and the scene host's state where it entered
    /// another since the last one given (a bomb's fuse runs out with the host's, not its own random one).
    /// </summary>
    /// <summary>
    /// (coop, 0.7 sounds B) Notes a turn the copy's own FSM made since the last late update, then whether it keeps its own
    /// motion (OwnStates.Holds). A wall turn and a bounce last one frame (Wall L, Wall R, Bounce: FINISHED to Air), so
    /// they are read from its speed, as OwnBounce does: its x speed the other way from the one the follow gave it is its
    /// own wall turn, its fall turned up its own bounce; a listed state it stays in (End Pause) is read from the state,
    /// unless Give set it.
    /// </summary>
    /// <summary>(0.7 sounds B) The FSM's float variable of that name, or NaN when it has none.</summary>
    private static float FloatOf(PlayMakerFSM fsm, string name) {
        foreach (var f in fsm.FsmVariables.FloatVariables) {
            if (f.Name == name) return f.Value;
        }

        return float.NaN;
    }

    private static bool OwnTurn(Copy copy, Target target) {
        var fsm = copy.Fsms[copy.OwnFsm];
        if (fsm == null || copy.OwnFsm >= target.FsmCount || !copy.GameObject.TryGetComponent<Rigidbody2D>(out var body)) {
            return false;
        }

        var name = copy.Name;
        var speed = body.linearVelocity;
        // its own wall turn: its x speed the other way from the one the follow gave it, or its x moved against that speed
        // (Wall L and Wall R set it on the wall line; a physics step's stop left its speed 0, so the speed alone missed it)
        var x = copy.GameObject.transform.position.x;
        var jump = float.IsNaN(copy.PlacedX) ? 0f : x - copy.PlacedX;
        var turn = copy.SetX != 0f && speed.x != 0f && System.Math.Sign(speed.x) != System.Math.Sign(copy.SetX)
            ? speed.x > 0f ? "Wall L" : "Wall R"
            : OwnStates.JumpedBack(jump, copy.SetX) ? jump > 0f ? "Wall L" : "Wall R"
            : OwnBounce.Turned(copy.SetY, speed.y) ? "Bounce" : null;
        // (0.7 sounds B, 133951) a wall turn only at that wall's line (its own Wall L X / Wall R X)
        if (turn is "Wall L" or "Wall R" && !OwnStates.AtLine(turn, x, FloatOf(fsm, "Wall L X"), FloatOf(fsm, "Wall R X"))) {
            turn = null;
        }

        if (fsm.ActiveStateName != copy.Seen[copy.OwnFsm]) {
            copy.Seen[copy.OwnFsm] = fsm.ActiveStateName;
            if (turn == null && OwnStates.Lists(name, fsm.FsmName, fsm.ActiveStateName)) turn = fsm.ActiveStateName;
        }

        if (turn != null && OwnStates.Lists(name, fsm.FsmName, turn)) {
            copy.OwnState = turn;
            copy.BouncedAt = Time.time;
        }

        // its own speed and place from here on are the ones to read the next turn against
        copy.SetX = speed.x;
        copy.PlacedX = x;
        copy.SetY = speed.y;
        if (copy.OwnState == null) {
            return false;
        }

        var index = target.States[copy.OwnFsm];
        var hostState = index < fsm.FsmStates.Length ? fsm.FsmStates[index].Name : "";
        return OwnStates.Holds(copy.OwnState, Time.time - copy.BouncedAt, hostState, target.Velocity.x,
            target.Velocity.y, speed.x, copy.GameObject.transform.position.y < FloatOf(fsm, "Ground Y") - 0.1f);
    }

    /// <summary>
    /// (coop, 0.7 sounds A) A copy the follow is about to place rising past the scene host's landing, which its own FSM
    /// never reached, enters that landing's state first (PlacedLandings): it rings, and OwnTurn reads it as its own bounce.
    /// </summary>
    private static void LandsPlaced(Copy copy, Target target, Rigidbody2D body) {
        var i = copy.OwnFsm;
        if (i < 0 || i >= target.FsmCount || copy.Fsms[i] is not { } fsm) return;
        var index = target.States[i];
        var hostState = index < fsm.FsmStates.Length ? fsm.FsmStates[index].Name : "";
        if (copy.PhaseFrom != copy.BouncedAt) {
            copy.PhaseFrom = copy.BouncedAt;
            copy.HostRose = copy.HostFell = false;
        }

        if (target.Velocity.y > 0f) copy.HostRose = true;
        else if (copy.HostRose && target.Velocity.y < 0f) copy.HostFell = true;
        var landing = PlacedLandings.Lands(copy.Name, fsm.FsmName, fsm.ActiveStateName, hostState,
            body.linearVelocity.y, target.Velocity.y, Time.time - copy.BouncedAt, copy.HostFell);
        if (landing == null) return;
        SSMP.Logging.Logger.Info($"A copy of {copy.Name} placed past the host's landing entered {landing} " +
                                 $"(PlacedLandings: its speed {body.linearVelocity.y:F2}, the host's {target.Velocity.y:F2})");
        fsm.SetState(landing);
        copy.OwnState = landing;
        copy.BouncedAt = Time.time;
        copy.Seen[i] = fsm.ActiveStateName;
    }

    /// <summary>
    /// (coop, 0.7.1 hits) An FSM enters a state as in its own step (Fsm.Start does the same): an event its first actions
    /// send then waits until they stop, not run at once inside them with the rest after it (GivenStates.EntersInside).
    /// </summary>
    private static void EntersInside(HutongGames.PlayMaker.Fsm fsm, string state) {
        if (GivenStates.StartsFirst(fsm.Started)) fsm.Start(); // a new object's: else its first event starts it
        HutongGames.PlayMaker.FsmExecutionStack.PushFsm(fsm);
        try {
            fsm.SetState(state);
            fsm.UpdateStateChanges();
        } finally {
            HutongGames.PlayMaker.FsmExecutionStack.PopFsm();
        }
    }

    /// <summary>
    /// (coop, 0.7.1 sounds B) Whether the host's update shows its object's child of that name on, or null when it carries none.
    /// </summary>
    private static bool? HostPart(Copy copy, Target target, string child) {
        var i = System.Array.FindIndex(copy.Parts, part => part is GameObject o && o != null && o.name == child);
        return i < 0 || i / 8 >= target.Parts.Length ? null : PartBits.IsOn(target.Parts, i);
    }

    /// <summary>(coop, 0.7.3) Whether the sea's surface is at a place (ThroughStates.AtSeaOnly).</summary>
    private static bool AtSea(Vector2 place) =>
        System.Array.Exists(Physics2D.OverlapCircleAll(place, ThroughStates.SeaReach), c => c.CompareTag(ThroughStates.Sea));

    /// <param name="age">(coop, 0.7 sounds B) How old the update's values are (GivenTimers).</param>
    private static void Give(Copy copy, Target target, float age = 0f) {
        if (copy.GameObject == null || !copy.GameObject.activeInHierarchy || copy.HoldsHero) {
            return;
        }

        for (var i = 0; i < copy.Fsms.Length && i < target.FsmCount; i++) {
            var fsm = copy.Fsms[i];
            if (fsm == null) {
                continue;
            }

            var floats = fsm.FsmVariables.FloatVariables;
            var given = target.Floats[i];
            for (var j = 0; j < floats.Length && j < given.Length; j++) {
                // (coop, 0.7 sounds B) a timer runs on from where the host's stands now (GivenTimers: an AtkBell's End Timer)
                floats[j].Value = GivenTimers.Given(copy.Name, fsm.FsmName, floats[j].Name, given[j], age);
            }

            var state = target.States[i];
            if (copy.Held[i] || state == copy.Given[i] || state >= fsm.FsmStates.Length) {
                continue;
            }

            copy.Given[i] = state;
            if (fsm.Fsm.ActiveState != fsm.FsmStates[state]) {
                // (coop, 0.7 sounds B) through the one-frame state that plays the moment (ThroughStates: a DropBell's impact)
                var to = OwnPauses.Gives(fsm.FsmStates[state].Name, copy.Name, fsm.FsmName);
                // (coop, 0.7 sounds B) not its bounce again when it just bounced itself (OwnStates: an AtkBell's impact)
                if (OwnStates.Skips(copy.Name, fsm.FsmName, to, Time.time - copy.BouncedAt)) continue;
                // (coop, 0.7.3) not the landing a gull's glob just made itself (GlobLandings)
                if (GlobLandings.SkipsGiven(copy.Name, fsm.FsmName, fsm.ActiveStateName,
                        fsm.Fsm.PreviousActiveState?.Name, fsm.Fsm.ActiveState?.StateRealTime ?? 0f, to)) continue;
                // (coop, 0.7 sounds B) not a one-frame state its own FSM already went through (PassedStates: the Projectile's Launch)
                if (PassedStates.Passed(copy.Name, fsm.FsmName, to, fsm.ActiveStateName)) continue;
                var started = fsm.Fsm.Started;
                var from = fsm.ActiveStateName;
                var through = ThroughStates.Through(copy.Name, fsm.FsmName, from, to);
                // (coop, 0.7.1 sounds B) not where the update shows the host's never went through it (ThroughStates.Proof)
                if (ThroughStates.Proof(copy.Name, through) is { } proof && HostPart(copy, target, proof) == false) through = null;
                // (coop, 0.7.3) nor where the host's is not at the sea (ThroughStates.AtSeaOnly: a cannonball's splash)
                if (ThroughStates.AtSeaOnly(copy.Name, through) && !AtSea(target.Position)) through = null;
                // (coop, 0.7 sounds B) a state sent at once rings once: at the host's place, not again by its Start
                // (GivenStates: the Widow's bell's End Pause); a bounce at the host's place, not again by its own
                // landing check (GivenStates.PlacesBefore: the Bell Beast's AtkBell after a freeze)
                if (GivenStates.PlacesFirst(copy.Name, fsm.FsmName, to) ||
                    GivenStates.PlacesBefore(copy.Name, fsm.FsmName, through ?? to) ||
                    GivenStates.PlacesLeaving(copy.Name, fsm.FsmName, from, through ?? to) ||
                    GivenStates.PlacesDrop(copy.Name, fsm.FsmName, through ?? to)) {
                    var placed = copy.GameObject.transform;
                    placed.position = new Vector3(target.Position.x, target.Position.y, placed.position.z);
                    if (copy.GameObject.TryGetComponent<Rigidbody2D>(out var placedBody)) placedBody.position = target.Position;
                    // (coop, 0.7 hits) the follow's place, not a wall turn of the copy's own (WallTurns.NotesPlace)
                    if (WallTurns.NotesPlace(WallTurns.Row(copy.Name, fsm.FsmName))) copy.PlacedX = target.Position.x;
                }

                // (coop, 0.7.1 sounds B) its own touch left out: stuck where the host's touched (ThunkFollow.Sticks)
                // (coop, 0.7.4) or any that breaks when it finds no wall there (ThunkFollow.LooksForWall)
                if (ThunkFollow.Sticks(copy.Name, fsm.FsmName, to) || LooksForWall(fsm, to)) SticksAt(copy.GameObject, fsm, target);

                // (coop, 0.7 hits) its child back at its rest place before the drop's slide starts (GivenStates.DropChild:
                // a boulder given Drop Antic from Break, past Dormant, slid from where its last drop left it)
                if (GivenStates.DropChild(copy.Name, fsm.FsmName, through ?? to) is { } rest &&
                    copy.GameObject.transform.Find(rest.Child) is { } child) {
                    child.localPosition = new Vector3(rest.X, rest.Y, 0f);
                }

                // (coop, 0.7.3) the platform its skipped step would have picked (DropPlats)
                if (fsm.FsmVariables.FindFsmBool(DropPlats.Next) is { } aNext &&
                    DropPlats.Falling(copy.Name, fsm.FsmName, to, aNext.Value) is { } platform) {
                    fsm.FsmVariables.FindFsmGameObject(DropPlats.Slot).Value = fsm.FsmVariables.FindFsmGameObject(platform).Value;
                }

                // (coop, 0.7 sounds B) its next update gives the host's state again (ThroughStates.Again: the AtkBell's
                // Bounce after the First Bounce it went through)
                if (through != null && ThroughStates.Again(copy.Name, fsm.FsmName, from, to)) {
                    copy.Given[i] = NoState;
                }

                // (coop, 0.7.1 hits) as its own step would where the state's first actions can turn it on (GivenStates)
                if (GivenStates.EntersInside(copy.Name, fsm.FsmName, through ?? to)) {
                    EntersInside(fsm.Fsm, through ?? to);
                } else {
                    fsm.SetState(through ?? to);
                }

                if (GivenStates.MarksStarted(copy.Name, fsm.FsmName, to, started)) fsm.Fsm.Started = true;
                copy.Seen[i] = fsm.ActiveStateName; // the host's state, not its own turn (OwnTurn)
                // (coop, 0.7 hits) but a wall turn it ran on into from there is its own (WallTurns.Ran)
                if (WallTurns.Ran(WallTurns.Row(copy.Name, fsm.FsmName), fsm.Fsm.PreviousActiveState?.Name) is { } ran) {
                    copy.OwnState = ran;
                    copy.BouncedAt = Time.time;
                }
            }
        }

        // (coop, 0.7 sounds B) the wall turn the host's update shows, made once if its own FSM missed it (WallTurns)
        GiveWallTurn(copy, target);
        copy.GivenVx = target.Velocity.x;
    }

    /// <summary>
    /// (coop, 0.7.1 sounds B) Puts a copy at the scene host's place and turn, with the nearest terrain around it as the
    /// contact its own touch would have stored (ThunkFollow.Sticks). None within reach: the place itself, facing up. Turned
    /// or carried on (by the update's flying speed) after it stuck, its picture, a child, left the wall and broke 2 s
    /// before the host's.
    /// </summary>
    private static void SticksAt(GameObject gameObject, PlayMakerFSM fsm, Target target) {
        var place = target.Position;
        var transform = gameObject.transform;
        transform.position = new Vector3(place.x, place.y, transform.position.z);
        FollowsTurn(transform, target.Angle);
        target.Velocity = Vector2.zero; // the update still has its flying speed
        var (point, normal, nearest) = (place, Vector2.up, StickReach);
        for (var i = 0; i < 16; i++) {
            var turn = i * Mathf.PI / 8f;
            var hit = Physics2D.Raycast(place, new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)), nearest, TerrainMask);
            if (hit.collider != null) (point, normal, nearest) = (hit.point, hit.normal, hit.distance);
        }

        if (fsm.FsmVariables.FindFsmVector3("Contact Point") is { } at) at.Value = point;
        if (fsm.FsmVariables.FindFsmVector3("Contact Normal") is { } facing) facing.Value = normal;
    }

    /// <summary>(coop, 0.7.4) Whether this state stops the thing for good and sends it on when its ray finds no terrain.</summary>
    private static bool LooksForWall(PlayMakerFSM fsm, string state) {
        var actions = System.Array.Find(fsm.FsmStates, s => s.Name == state)?.Actions ?? [];
        return ThunkFollow.LooksForWall(System.Array.Exists(actions, a => a is RayCast2dV2 { Enabled: true, noHitEvent: not null }),
            System.Array.Exists(actions, a => a is SetIsKinematic2d { Enabled: true, isKinematic.Value: true }));
    }

    /// <summary>(coop, 0.7.1 sounds B) How far from its middle a sickle's touched terrain is looked for (SticksAt).</summary>
    private const float StickReach = 3f;

    /// <summary>
    /// (coop, 0.7 sounds B) A copy whose own FSM missed the wall turn the scene host's update shows enters that wall's
    /// state (WallTurns): it rings, and turns as the host's did, so OwnTurn reads it as its own and does not turn it again.
    /// </summary>
    private static void GiveWallTurn(Copy copy, Target target) {
        var i = copy.OwnFsm;
        if (i < 0 || i >= target.FsmCount || copy.Fsms[i] is not { } fsm) return;
        var row = WallTurns.Row(copy.Name, fsm.FsmName);
        if (row < 0) return;
        var (leftName, rightName, groundName) = WallTurns.Lines(row);
        // the host's own lines, from its update (a copy's variables are its own between updates)
        var floats = fsm.FsmVariables.FloatVariables;
        float left = float.NaN, right = float.NaN, ground = float.NaN;
        for (var j = 0; j < floats.Length && j < target.Floats[i].Length; j++) {
            if (floats[j].Name == leftName) left = target.Floats[i][j];
            else if (floats[j].Name == rightName) right = target.Floats[i][j];
            else if (floats[j].Name == groundName) ground = target.Floats[i][j];
        }

        if (float.IsNaN(left) || float.IsNaN(right) || float.IsNaN(ground)) return;
        var index = target.States[i];
        var hostState = index < fsm.FsmStates.Length ? fsm.FsmStates[index].Name : "";
        var wall = WallTurns.Turn(row, fsm.ActiveStateName, hostState, copy.GivenVx, target.Velocity.x, target.Position.x,
            target.Position.y, copy.GameObject.transform.position.y, left, right, ground, copy.OwnState,
            Time.time - copy.BouncedAt);
        if (wall == null) {
            // (coop, 0.7 sounds B, NOTES 2362) a copy that landed by itself before the turn's update came: its rings only
            var rung = WallTurns.Rung(row, fsm.ActiveStateName, hostState, copy.GivenVx, target.Velocity.x,
                target.Position.x, target.Position.y, left, right, ground, copy.OwnState, Time.time - copy.BouncedAt);
            if (rung != null) {
                RingsOf(fsm, rung);
                SSMP.Logging.Logger.Info($"A landed copy of {copy.Name} rang the host's {rung} (WallTurns.Rung)");
            }

            return;
        }
        fsm.SetState(wall);
        copy.OwnState = wall;
        copy.BouncedAt = Time.time;
        copy.Seen[i] = fsm.ActiveStateName;
    }

    /// <summary>
    /// (coop, 0.7 sounds B, NOTES 2362) Plays a state's AudioPlayRandom actions as each plays (a random weighted clip,
    /// a random pitch, one shot on its object's AudioSource) without entering the state: a landed bell's wall rings
    /// (Wall L has two, Wall R one; nothing else in them sounds).
    /// </summary>
    private static void RingsOf(PlayMakerFSM fsm, string state) {
        var found = System.Array.Find(fsm.FsmStates, s => s.Name == state);
        if (found == null) return;
        foreach (var action in found.Actions) {
            if (action is not AudioPlayRandom ring || ring.audioClips.Length == 0) continue;
            var go = ring.gameObject?.Value != null ? ring.gameObject.Value : fsm.gameObject;
            var audio = go.GetComponent<AudioSource>();
            var pick = HutongGames.PlayMaker.ActionHelpers.GetRandomWeightedIndex(ring.weights);
            if (audio == null || pick < 0 || ring.audioClips[pick] == null) continue;
            audio.pitch = Random.Range(ring.pitchMin.Value, ring.pitchMax.Value);
            audio.PlayOneShot(ring.audioClips[pick]);
        }
    }

    /// <summary>
    /// (coop) Other games, on the first update since this game came into the room: its own copy of a thrown object
    /// already out in the scene host's game, spawned from the copy's same pool action where the scene host's is, then
    /// followed: the Spine Floaters spawn their spines as the room loads in the first player's game, so a player who
    /// came in after saw none on any floater and was never hurt by them.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void CopiesLate(byte number, Target target, bool cameIn) {
        if (target.Prefab == null) return;
        Follow(number, target.Prefab.Spawn(target.Position));
        if (!_copies.TryGetValue(number, out var copy)) return;
        Action.EntityFsmActions.ThreadsThrow(GameObject.Client, copy.GameObject);
        copy.Recovered = true;
        copy.Rung = BombBounces.RungAtStart(cameIn, target.Bounces); // (coop, 0.7.1 looks)
        _lateCopies.Made(number, Time.unscaledTime); // the network's time: a hit freeze does not hold a resend
        // (0.7 looks) its facing from the scene host's (ThrownCopies.LateTurn): the Flame Wave's turn came from her FSM
        if (copy.GameObject == null) return;
        var euler = copy.GameObject.transform.eulerAngles;
        var (x, y) = ThrownCopies.LateTurn(target.Turn.x, target.Turn.y, euler.x, euler.y);
        copy.GameObject.transform.rotation = Quaternion.Euler(x, y, euler.z);
    }

    /// <summary>(coop, 0.6 enemies B) Whether this game made its own copy of that throw from the scene host's update
    /// (CopiesLate) before the throw's replayed spawn came: the replay is then left out (ThrownCopies.SkipsReplay).
    /// (0.7.1 hits) Also one that has ended since (LateCopies).</summary>
    internal bool CopiedFirst(byte number) =>
        _lateCopies.Takes(number, Time.unscaledTime) || _copies.TryGetValue(number, out var copy) && copy.Recovered;

    /// <summary>
    /// (coop, 0.6 enemies B) A pool spawn of one of this enemy's Black Thread attack children (ThreadAttack). The attack
    /// child's FSM is not the entity's, so each game threw its own at its own random speed (World A's Song_02 rows: the
    /// Abyss Vomit Globs 13.4 units apart after 1 s). The scene host's game follows its own, marked by the spawn's state
    /// and action in the attack child's FSM; the other games put theirs back in the pool, and the scene host's shows
    /// there instead (ThreadSpawnPrefab).
    /// </summary>
    private void OnThreadSpawn(HutongGames.PlayMaker.FsmStateAction self) {
        if (self is not SpawnObjectFromGlobalPool spawn || spawn.storeObject.Value is not { } spawned ||
            self.Fsm?.GameObject == null || self.Fsm.GameObject.transform.parent is not { } parent ||
            !ThreadAttack.FollowsThreadSpawns()) return;
        var role = ThreadAttack.RoleOf(GameObject.Host != null && parent.gameObject == GameObject.Host,
            GameObject.Client != null && parent.gameObject == GameObject.Client, IsControlled);
        if (role == ThreadAttack.SpawnRole.Track) {
            var state = System.Array.IndexOf(self.Fsm.States, self.State);
            var action = self.State != null ? System.Array.IndexOf(self.State.Actions, self) : -1;
            if (state is < 0 or >= NoState || action is < 0 or >= NoState) return;
            Track(spawned, ThreadAttack.SpawnMarker, (byte) state, (byte) action);
        } else if (role == ThreadAttack.SpawnRole.PutBack) {
            ObjectPool.Recycle(spawned);
        }
    }

    /// <summary>
    /// (coop, 0.6 enemies B) The prefab the copy's own attack child spawns at that state and action: the scene host's
    /// spawn of the same attack. The attack children are the copy's direct children (BlackThreadState spawns them
    /// under the enemy).
    /// </summary>
    private GameObject? ThreadSpawnPrefab(byte state, byte action) {
        if (GameObject.Client == null) return null;
        foreach (var fsm in GameObject.Client.GetComponentsInChildren<PlayMakerFSM>(true)) {
            if (fsm.transform.parent != GameObject.Client.transform) continue;
            var states = fsm.FsmStates;
            if (state < states.Length && action < states[state].Actions.Length &&
                states[state].Actions[action] is SpawnObjectFromGlobalPool spawn && spawn.gameObject?.Value is { } prefab) {
                return prefab;
            }
        }

        return null;
    }

    /// <summary>
    /// (coop) Called by the FlingObjectsFromGlobalPool hook for every object flung from the pool, with the object whose FSM
    /// flung it. One of an enemy's throws' (FlungThrows): the scene host's game follows it; the other games put their
    /// own back in the pool at once, since the scene host's shows there instead (CopiesFlung).
    /// </summary>
    internal static void Flung(GameObject? thrower, GameObject? spawned) {
        if (thrower == null || spawned == null) return;
        // (0.6 enemies B) the thrower's own component first (FlungThrows.Owner): a room can have two of one enemy
        FlingMatches.Clear();
        foreach (var each in Flinging) {
            FlingMatches.Add((each._flinger != null && FlungThrows.ThrownBy(each._flinger, thrower.name) &&
                              FlungThrows.IsFlungObject(each._flinger, spawned.name), each.Owns(thrower)));
        }

        var index = FlungThrows.Owner(FlingMatches);
        if (index < 0) return;
        var component = Flinging[index];
        if (!component.IsControlled) {
            component.Track(spawned, FlungThrows.Marker, 0, 0);
        } else if (FollowsFlung()) {
            if (RecyclesFlung()) {
                ObjectPool.Recycle(spawned);
            } else {
                spawned.SetActive(false);
            }
        }
    }

    /// <summary>(coop, 0.7.4) What the fling that runs now has flung so far (NumbersFlung).</summary>
    private static readonly List<GameObject> FlungNow = [];
    private static FlingObjectsFromGlobalPool? _flinging;
    private static int _flungFrame;

    /// <summary>(coop, 0.7.4) Called by the FlingObjectsFromGlobalPool hook with each object it flings.</summary>
    internal static void NotesFlung(FlingObjectsFromGlobalPool action, GameObject flung) {
        if (_flinging != action || _flungFrame != Time.frameCount) FlungNow.Clear();
        (_flinging, _flungFrame) = (action, Time.frameCount);
        FlungNow.Add(flung);
    }

    /// <summary>(coop, 0.7.4) The scene host: the number of each object an enemy's own fling has just flung, 0 for one that is
    /// not followed (ThrownRule) or that FlungThrows' table follows. They go with the fling's own data, and the other
    /// games' replay is their copy.</summary>
    internal static byte[] NumbersFlung(FlingObjectsFromGlobalPool action, int count) {
        var numbers = new byte[count];
        if (_flinging != action || _flungFrame != Time.frameCount || FlungNow.Count != count) return numbers;
        if (!ThrownRule.Numbers(LeaveWindow.Leaving)) return numbers;
        var thrower = action.Fsm.GameObject;
        var component = All.Find(c => !c.IsControlled && c.GameObject.Host == thrower);
        if (component == null) return numbers;
        var fsm = System.Array.FindIndex(thrower.GetComponents<PlayMakerFSM>(), f => f.Fsm == action.Fsm);
        var state = System.Array.IndexOf(action.Fsm.States, action.State);
        var index = System.Array.IndexOf(action.State.Actions, action);
        if (fsm is < 0 or >= FlungThrows.Marker || state is < 0 or >= NoState || index is < 0 or >= NoState) return numbers;
        for (var i = 0; i < count; i++) {
            var flung = FlungNow[i];
            if (component._flinger is { } listed && FlungThrows.ThrownBy(listed, thrower.name) &&
                FlungThrows.IsFlungObject(listed, flung.name)) continue;
            if (ThrownRule.Follows(flung.name, true, flung.TryGetComponent<Rigidbody2D>(out _),
                    flung.GetComponentInChildren<DamageHero>(true) != null)) {
                numbers[i] = component.Track(flung, (byte) fsm, (byte) state, (byte) index);
                if (component._followed.TryGetValue(numbers[i], out var followed)) followed.ByRule = true;
            }
        }

        return numbers;
    }

    /// <summary>(coop, 0.7.4) Other games: the replay of a numbered fling is the scene host's copy; put back when an update
    /// came first and made one (ThrownCopies.SkipsReplay).</summary>
    internal static void FollowsFling(GameObject? thrower, byte number, GameObject copy) {
        if (number == 0 || All.Find(c => c.IsControlled && c.GameObject.Client == thrower) is not { } component) return;
        if (ThrownCopies.SkipsReplay(component.CopiedFirst(number))) {
            ObjectPool.Recycle(copy);
        } else {
            component.Follow(number, copy);
        }
    }

    /// <summary>(0.6 enemies B) Flung's matches, kept to spare a list per fling.</summary>
    private static readonly List<(bool Matches, bool Owns)> FlingMatches = [];

    /// <summary>(0.6 enemies B) Whether this entity's own object (this game's original or its copy), or a child of it,
    /// is that thrower.</summary>
    private bool Owns(GameObject thrower) =>
        GameObject.Host != null && thrower.transform.IsChildOf(GameObject.Host.transform) ||
        GameObject.Client != null && thrower.transform.IsChildOf(GameObject.Client.transform);

    /// <summary>
    /// (coop, 0.3.21) Followed item drops out in this game (the scene host's own and the other games' made ones): an
    /// arrived take of their item hides one (HidesTakenDrops). The game keeps no saved flag for a dropped item
    /// (CollectableItemPickup.SetItem drops its persistence), so SSMP's saved-object sync never hid one.
    /// </summary>
    private static readonly List<GameObject> Drops = [];

    private static readonly FieldInfo? DropGroupsField =
        typeof(HealthManager).GetField("itemDropGroups", BindingFlags.NonPublic | BindingFlags.Instance);

    /// <summary>(coop) An enemy's drop table: its groups' drops, each its item and custom pickup (both games' alike).</summary>
    private static List<List<(SavedItem? Item, CollectableItemPickup? Prefab)>> DropTable(HealthManager enemy) {
        var table = new List<List<(SavedItem?, CollectableItemPickup?)>>();
        if (DropGroupsField?.GetValue(enemy) is not System.Collections.IEnumerable groups) return table;
        foreach (var group in groups) {
            var drops = group?.GetType().GetField("Drops")?.GetValue(group) as System.Collections.IEnumerable;
            table.Add(drops == null ? [] : drops.Cast<object>().Select(d => (
                d.GetType().GetProperty("Item")?.GetValue(d) as SavedItem,
                d.GetType().GetField("CustomPickupPrefab")?.GetValue(d) as CollectableItemPickup)).ToList());
        }

        return table;
    }

    /// <summary>(coop) The component that follows this enemy's item drops, or null; null too for one already destroyed (a
    /// stunned corpse drops 1 s after the death; no enemy whose drops are followed leaves one, NOTES 4261).</summary>
    private static ThrownComponent? DropperOf(HealthManager enemy) {
        if (enemy == null) return null;
        foreach (var component in Flinging) {
            if (component._flinger != null && FlungThrows.DropsFollowed(component._flinger) &&
                (component.GameObject.Host == enemy.gameObject || component.GameObject.Client == enemy.gameObject)) {
                return component;
            }
        }

        return null;
    }

    /// <summary>
    /// (coop, 0.3.21) Called by the SpawnItemDrop hook: whether this game leaves its own roll's drop out, as another
    /// game runs this enemy and the scene host's drop comes (rag_drop: the scene host's roll decides).
    /// </summary>
    internal static bool SkipsOwnDrop(HealthManager enemy) => FollowsDrops() && DropperOf(enemy) is { IsControlled: true };

    /// <summary>(coop, 0.3.21) Scene host: its enemy's item drop, just flung, followed as a drop of that table index.</summary>
    internal static void DropFlung(HealthManager? enemy, SavedItem? item, GameObject flung) {
        var dropIndex = enemy != null && item != null ? FlungThrows.DropIndex(DropTable(enemy), d => d.Item == item) : null;
        if (!FlungThrows.SendsFling(enemy != null && item != null, dropIndex) || !FollowsDrops() ||
            DropperOf(enemy!) is not { IsControlled: false } component || dropIndex is not { } index) return;
        component.Track(flung, FlungThrows.Marker, FlungThrows.DropKind, index);
        Drops.Add(flung);
        Logger.Info($"(coop) Drop {item.name} of {enemy.name} followed (index {index})");
    }

    /// <summary>(coop, 0.3.21) Other games: the scene host's drop made here from this enemy's own drop table.</summary>
    private GameObject? SpawnsDrop(byte index) {
        var holder = GameObject.Host != null ? GameObject.Host : GameObject.Client;
        if (holder == null || !holder.TryGetComponent<HealthManager>(out var enemy)) return null;
        var (item, prefab) = FlungThrows.DropAt(DropTable(enemy), index);
        if (item == null) return null;
        var made = Object.Instantiate(prefab != null ? prefab : GlobalSettings.Gameplay.CollectableItemPickupInstantPrefab);
        made.SetItem(item);
        Drops.Add(made.gameObject);
        Logger.Info($"(coop) Drop {item.name} of {holder.name} made from the scene host's (index {index})");
        return made.gameObject;
    }

    /// <summary>
    /// (coop, 0.3.21) Another player's take of an item arrived (its amount up): that many of this game's followed drops of
    /// it go, as the taker's went (rag_drop: one rag, one count). shortcut: a take of that item in another room hides one
    /// here too; tie a take to its drop if a room shows that.
    /// </summary>
    internal static void HidesTakenDrops(string item, int taken) {
        Drops.RemoveAll(drop => drop == null);
        foreach (var drop in Drops.ToList()) {
            if (taken <= 0) break;
            if (!drop.activeSelf || !drop.TryGetComponent<CollectableItemPickup>(out var pickup) ||
                pickup.Item == null || pickup.Item.name != item) continue;
            drop.SetActive(false);
            Drops.Remove(drop);
            taken--;
            Logger.Info($"(coop) Drop {item} hidden: another player took theirs");
        }
    }

    /// <summary>
    /// (coop) Whether the other games' item drops are the scene host's. Not inlined: rag_drop's twin skips it, which
    /// gives false: each game rolls its own again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsDrops() => true;

    /// <summary>
    /// (coop, 0.3.21) Called by the FlingObject hook before an enemy's death flings its pickup (FlungThrows.IsPickup: the
    /// Rock Roller's wish item). In the other games their own pickup is held back unflung and hidden, then follows the
    /// scene host's through its flight and rest (PickupPairs): whether the fling is left out here.
    /// </summary>
    internal static bool SkipsPickupFling(GameObject? thrower, GameObject? flung) {
        if (thrower == null || flung == null || !FollowsPickups()) return false;
        foreach (var component in Flinging) {
            if (component._flinger == null || !component.IsControlled ||
                !FlungThrows.IsPickup(component._flinger, thrower.name, flung.name)) continue;
            flung.SetActive(false);
            if (component._pickups.Own(flung) is { } number) component.FollowPickup(number, flung);
            return true;
        }

        return false;
    }

    /// <summary>(coop, 0.3.21) Scene host: its enemy's death pickup, just flung, followed as a flung throw.</summary>
    internal static void PickupFlung(GameObject? thrower, GameObject? flung) {
        if (thrower == null || flung == null) return;
        foreach (var component in Flinging) {
            if (component._flinger == null || component.IsControlled ||
                !FlungThrows.IsPickup(component._flinger, thrower.name, flung.name)) continue;
            component.Track(flung, FlungThrows.Marker, FlungThrows.PickupKind, 0);
            return;
        }
    }

    /// <summary>(coop) Other games: this game's own pickup, shown again, follows the scene host's of that number.</summary>
    private void FollowPickup(byte number, GameObject own) {
        own.SetActive(true);
        Follow(number, own);
    }

    /// <summary>
    /// (coop) Whether the other games' death pickups follow the scene host's. Not inlined: wish_message's pickup twin
    /// skips it, which gives false: each game flings its own again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsPickups() => true;

    /// <summary>
    /// (coop) Whether the other games put their own flung object back in the game's pool rather than only hiding it: the
    /// pool's Spawn had unparented it from the GlobalPool, so a hidden one stayed a root in DontDestroyOnLoad that no room
    /// change removes (14 of the Widow's bells after one fight in the friend's game, none in the game alone:
    /// probe_bell_rest). Not inlined: offworld_bells' twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool RecyclesFlung() => true;

    /// <summary>
    /// (coop) Other games: whether a replayed spawn of this prefab by this object is left out, as the scene host's
    /// spawned ones show here instead (CopiesFlung): the Last Judge's charge bombs.
    /// </summary>
    internal static bool SuppressesFlung(GameObject? thrower, GameObject? prefab) {
        if (thrower == null || prefab == null || !FollowsFlung()) return false;
        foreach (var component in Flinging) {
            if (component._flinger != null && component.IsControlled &&
                FlungThrows.ThrownBy(component._flinger, thrower.name) &&
                FlungThrows.IsFlungObject(component._flinger, prefab.name)) return true;
        }

        return false;
    }

    /// <summary>
    /// (coop) Other games: whether their own FSM's spawn of a followed throw is left out before it spawns anything:
    /// spawned and put back in the pool in its frame (Flung), each Rock Roller Bomb's OnEnable had still started its
    /// flight loop, a second start beside the scene host's copy (the friend's game, Bone_06, 2026-11-10).
    /// </summary>
    internal static bool SkipsOwnFling(GameObject? thrower, GameObject? prefab) =>
        SkipsOwnFlings() && SuppressesFlung(thrower, prefab);

    /// <summary>(coop) The switch a twin skips: the other games spawn their own throw again (then put it back).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool SkipsOwnFlings() => true;

    /// <summary>
    /// (coop) Other games: a copy of what the scene host's throw flung, from this game's pool, then followed.
    /// </summary>
    private void CopiesFlung(byte number, Target target) {
        if (_flinger == null || FlungThrows.Flung(_flinger) is not { } name) return;
        if (!FlungPrefabs.TryGetValue(name, out var prefab) || prefab == null) {
            prefab = null!;
            foreach (var pooled in ObjectPool.instance.pooledObjects.Keys) {
                if (pooled != null && pooled.name == name) {
                    prefab = pooled;
                    break;
                }
            }

            if (prefab == null) return;
            FlungPrefabs[name] = prefab;
        }

        var flung = prefab.Spawn(target.Position);
        Follow(number, flung);
        Action.EntityFsmActions.ThreadsThrow(GameObject.Client, flung);
    }

    /// <summary>
    /// (coop) Whether the other games show the scene host's flung objects in place of their own. Not inlined:
    /// widow_bells' twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool FollowsFlung() => true;

    private GameObject? SpawnPrefab(Target target) {
        var (fsm, state, action) = target.Spawner;
        if (GameObject.Client == null || fsm == NoState) return null;

        var fsms = GameObject.Client.GetComponents<PlayMakerFSM>();
        if (fsm >= fsms.Length || state >= fsms[fsm].FsmStates.Length ||
            action >= fsms[fsm].FsmStates[state].Actions.Length) return null;

        return fsms[fsm].FsmStates[state].Actions[action] switch {
            SpawnObjectFromGlobalPool spawn => spawn.gameObject?.Value,
            FlingObjectsFromGlobalPool fling => fling.gameObject?.Value, // (coop, 0.7.4) ThrownRule
            _ => null
        };
    }

    /// <inheritdoc />
    public override void InitializeHost(uint sceneHostEpoch) {
        // at every start too, where it finds no dancer out: a game in the room late is never told it follows (NOTES 2838)
        _callsIn = GameObject.Host != null && GameObject.Host.name == DanceDives.Dancer &&
                   DanceDives.CallsIn(GameObject.Host.scene.name) && _senders.Count > 0;
        HoldsStageSender(false);
        WakesResting();
        LetsPickupsFall();
        foreach (var copy in _copies.Values) GiveBack(copy);
        TakesOverFlung();
        _copies.Clear();
        _pieces.Clear();
        _targets.Clear();
        _endedItself.Clear();
        _lateCopies.Clear();
        _stageCopies.Clear();
        _stageOut.Clear();
        _stageWasOn.Clear();
        _stageEndedAt.Clear();
        _stageStartedAt.Clear();
        _heldDamage.Clear();
    }

    /// <summary>(coop, 0.7.4) As this game takes the room over, the flung things in the air are its own to run, by the same
    /// numbers, so a third game's copies follow on (ThrownRule).</summary>
    private void TakesOverFlung() {
        if (!ThrownRule.On()) return;
        foreach (var (number, copy) in _copies) {
            // one that waited for a next word, the leaving game's last being older than its going, flies on as it did
            if (copy.GameObject != null && copy.GameObject.TryGetComponent<Rigidbody2D>(out var body) && _waiting.Remove(body) &&
                _targets.TryGetValue(number, out var last) && !Rests(copy, last)) {
                body.linearVelocity = PredictedSpeed(copy.GameObject, last.Velocity, MaxPrediction);
            }

            if (copy.GameObject == null || !copy.GameObject.activeInHierarchy || copy.HoldsHero ||
                !_targets.TryGetValue(number, out var target) || !IsOwnFling(target)) continue;
            _followed[number] = new Followed(copy.GameObject) { Spawner = target.Spawner, Bounces = target.Bounces, KnockFsm = copy.KnockFsm };
            _lastNumber = System.Math.Max(_lastNumber, number);
            Logger.Info($"(coop) Thrown {number} ({copy.Name}) in the air at the take-over: run here now");
        }

        _changed = true;
    }

    /// <summary>(coop, 0.7.4) Whether an enemy's own FlingObjectsFromGlobalPool flung it (NumbersFlung), or a spawn that
    /// counts as one (ThrownRule.FlungAfter).</summary>
    private bool IsOwnFling(Target target) {
        var (fsm, state, action) = target.Spawner;
        if (GameObject.Host == null) return false;
        var fsms = GameObject.Host.GetComponents<PlayMakerFSM>();
        return fsm < fsms.Length && state < fsms[fsm].FsmStates.Length && action < fsms[fsm].FsmStates[state].Actions.Length &&
               fsms[fsm].FsmStates[state].Actions[action] switch {
                   FlingObjectsFromGlobalPool => true,
                   SpawnObjectFromGlobalPool { gameObject.Value: { } spawned } => ThrownRule.FlungAfter(spawned.name),
                   _ => false
               };
    }

    /// <summary>
    /// (coop, 0.3.21) As this game takes the room over, its death pickups are its own again (LetsPickupGo). One held
    /// back that no host's came for shows where it lies (it is never flung here).
    /// </summary>
    private void LetsPickupsFall() {
        foreach (var own in _pickups.Clear()) {
            if (own != null) own.SetActive(true);
        }

        foreach (var (number, copy) in _copies) {
            if (_targets.TryGetValue(number, out var target)) LetsPickupGo(copy, target);
        }
    }

    /// <summary>
    /// (coop, 0.3.21) A death pickup no longer followed (the scene host's update no longer names it, or this game takes
    /// the room over) goes back to the host's last place and velocity, so its own physics lands it: left at its
    /// predicted place it fell out of the room (Bone_07, the host gone 0.4 to 1.9 s into its flight: y -1760,
    /// 2026-11-10_203706-pair2 and 205701-pair2).
    /// </summary>
    private static void LetsPickupGo(Copy copy, Target target) {
        if (copy.GameObject == null || !FlungThrows.IsFlung(target.Spawner.Fsm) ||
            !(FlungThrows.IsPickupKind(target.Spawner.State) || FlungThrows.IsDropKind(target.Spawner.State))) return;
        var transform = copy.GameObject.transform;
        // (coop) its parts on again, as its own game has them: the host's last update, as its room unloaded, may have them
        // off (let go even at rest, it fell out of Bone_07 and could not be taken: 212111 and 213028-pair2)
        var off = new List<string>();
        foreach (var part in copy.Parts) {
            switch (part) {
                case Collider2D { enabled: false } collider:
                    off.Add(collider.name + " " + collider.GetType().Name);
                    collider.enabled = true;
                    break;
                case Renderer { enabled: false } renderer:
                    off.Add(renderer.name + " " + renderer.GetType().Name);
                    renderer.enabled = true;
                    break;
            }
        }

        Logger.Info($"(coop) Pickup {copy.Name} let go at the scene host's {target.Position}, velocity " +
                    $"{target.Velocity} (it was at {transform.position}); parts it had off: [{string.Join(", ", off)}]");
        transform.position = new Vector3(target.Position.x, target.Position.y, transform.position.z);
        if (copy.GameObject.TryGetComponent<Rigidbody2D>(out var body)) {
            body.position = target.Position;
            body.linearVelocity = target.Velocity;
        }
    }

    /// <summary>
    /// (coop) As this game takes the room over, the stage objects its follow switched off at rest as the old scene
    /// host's were come back, so its own room FSM can set them off: a boulder switched off stayed off and never dropped
    /// again. Only those: one off for another reason (a used one, or off as the room loads) stays as it is.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void WakesResting() {
        foreach (var number in _rested) {
            if (_stage.TryGetValue(number, out var stage) && stage.GameObject != null && !stage.GameObject.activeSelf) {
                if (!WakesAtRest(number, stage.GameObject, stage.AtRest)) {
                    stage.GameObject.SetActive(true);
                }
            }
        }

        _rested.Clear();
    }

    /// <summary>
    /// (coop, 0.6 world A, 6d A) A woken rest object starts from its rest, not where and as it last lay: put back under
    /// its parent at its place as the room loaded, its speed zeroed, then switched on, and its first FSM set back by its
    /// own states if it is not at rest (<see cref="StageEnds.WakeState"/>). Its place first: switched on, a boulder's FSM
    /// starts over, and its Init takes its rest (Start Pos) from where it lies (it was woken on the floor, 8 of 20
    /// boulder_drops runs on the first fix). False if it has no rest place (the caller switches it on as before). Not
    /// inlined: a twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private bool WakesAtRest(byte number, GameObject gameObject, string? rest) {
        if (rest == null || !_restPoses.TryGetValue(number, out var pose)) return false;
        var transform = gameObject.transform;
        var lay = transform.position;
        if (pose.Parent != null && transform.parent != pose.Parent) transform.SetParent(pose.Parent, true);
        transform.SetPositionAndRotation(pose.Position, pose.Rotation);
        if (gameObject.TryGetComponent<Rigidbody2D>(out var body)) {
            body.linearVelocity = Vector2.zero;
            body.position = pose.Position;
        }

        gameObject.SetActive(true);
        string? state = null, woke = null;
        if (gameObject.TryGetComponent<PlayMakerFSM>(out var fsm)) {
            woke = fsm.ActiveStateName;
            var reset = System.Array.Find(fsm.FsmStates, s => s.Name == "Reset");
            var leads = reset != null && System.Array.Exists(reset.Transitions, t => t.ToState == rest);
            state = StageEnds.WakeState(woke, rest, leads);
            if (state != null) fsm.SetState(state);
        }

        Logger.Info($"(coop) Stage object {gameObject.name} woken at its rest {pose.Position} (it lay at {lay}) in " +
                    $"{woke ?? "no FSM"}, set to {state ?? "nothing"}");
        return true;
    }

    /// <summary>
    /// (coop) As this game takes the room over, each object SSMP's copy of the enemy held to show the scene host's one
    /// gives what it showed to the room's own, the one the enemy's FSM holds, and takes the room's own rest: the Dock
    /// Guard Slasher's Projectile, out as the host left, flew on forever in the friend's game, never caught, while his
    /// FSM waited for the room's other one; the Last Judge's censer mid-throw hung where the last update had it. A boss's
    /// own object its start lets go of is let go of here, as that start never ran in this game.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal void HandsOver() {
        // (coop) an object its enemy holds that the follow held still gets its own body type back first
        foreach (var (number, type) in _stillBodies) {
            if (_copySide.TryGetValue(number, out var held) && held.GameObject != null &&
                held.GameObject.TryGetComponent<Rigidbody2D>(out var body)) {
                body.bodyType = type;
            }
        }

        _stillBodies.Clear();

        foreach (var number in _stageCopies.Keys) {
            if (!_stage.TryGetValue(number, out var stage) || !_copySide.TryGetValue(number, out var own) ||
                stage.GameObject == null || own.GameObject == null || own.GameObject == stage.GameObject) {
                continue;
            }

            var room = stage.GameObject;
            if (own.LetGo && room.transform.parent != null) {
                room.transform.SetParent(null, true);
            }

            var shown = Look.Of(own.GameObject);
            var rest = Look.Of(room);
            shown.ShowOn(room);
            rest.ShowOn(own.GameObject);
        }
    }

    /// <summary>
    /// (coop) What an object shows, handed over at a take-over (HandsOver): whether it is out, its FSMs' states and
    /// floats, its parts, its place, turn, facing (a Projectile's scale, which its thrower's FSM matches to his) and
    /// speed.
    /// </summary>
    private sealed class Look {
        private bool _out;
        private string[] _states = [];
        private float[][] _floats = [];
        private byte[] _parts = [];
        private Vector3 _position;
        private Quaternion _rotation;
        private Vector3 _scale;
        private Vector2 _velocity;

        public static Look Of(GameObject gameObject) {
            var fsms = FsmsOf(gameObject);
            return new Look {
                _out = gameObject.activeSelf,
                _states = System.Array.ConvertAll(fsms, fsm => fsm.ActiveStateName),
                _floats = System.Array.ConvertAll(fsms,
                    fsm => System.Array.ConvertAll(fsm.FsmVariables.FloatVariables, f => f.Value)),
                _parts = PartBits.Pack(System.Array.ConvertAll(PartsOf(gameObject), IsOn)),
                _position = gameObject.transform.position,
                _rotation = gameObject.transform.rotation,
                _scale = gameObject.transform.localScale,
                _velocity = gameObject.TryGetComponent<Rigidbody2D>(out var body) ? body.linearVelocity : Vector2.zero
            };
        }

        /// <summary>
        /// This look on another object of the same prefab: its states entered after its floats are given, its parts
        /// and speed set after its states' own actions ran.
        /// </summary>
        public void ShowOn(GameObject gameObject) {
            if (gameObject.activeSelf != _out) {
                gameObject.SetActive(_out);
            }

            var copy = new Copy(gameObject);
            for (var i = 0; i < copy.Fsms.Length && i < _states.Length; i++) {
                var floats = copy.Fsms[i].FsmVariables.FloatVariables;
                for (var j = 0; j < floats.Length && j < _floats[i].Length; j++) {
                    floats[j].Value = _floats[i][j];
                }

                if (gameObject.activeInHierarchy && _states[i] is { Length: > 0 } state &&
                    copy.Fsms[i].ActiveStateName != state) {
                    copy.Fsms[i].SetState(state);
                }
            }

            FollowsParts(copy, _parts);
            gameObject.transform.SetPositionAndRotation(_position, _rotation);
            gameObject.transform.localScale = _scale;
            if (gameObject.TryGetComponent<Rigidbody2D>(out var body)) {
                body.linearVelocity = _velocity;
            }
        }
    }

    /// <summary>(coop, 0.7 hits) A prop a followed throw hit in this game, while it is the scene host's (PropHits).
    /// </summary>
    private void SendPropHit(EntityNetworkData data) {
        if (!IsControlled) SendData(data);
    }

    /// <summary>(coop, 0.7 hits) Other games: the copy of a followed throw's enemy damager at that index (PropHits): its
    /// own object when the index is out of its damagers, null with no copy.</summary>
    internal GameObject? CopyDamager(byte number, byte index) {
        if (!_copies.TryGetValue(number, out var copy) && !_stageCopies.TryGetValue(number, out copy)) return null;
        return index < copy.EnemyDamagers.Length && copy.EnemyDamagers[index] != null
            ? copy.EnemyDamagers[index].gameObject
            : copy.GameObject;
    }

    /// <summary>(coop, 0.7.3) The scene host: its followed throw of that number, or null (PropHits.ApplyToOriginal).</summary>
    internal GameObject? Original(byte number) => _followed.TryGetValue(number, out var followed) ? followed.GameObject : null;

    /// <summary>(coop, 0.7.3) The scene host: another player's touch on Silk's floor of that number (SilkSpikes); anything
    /// else that came is dropped.</summary>
    internal void TakesSpikes(byte number, byte sent, ushort seen, int hit) {
        if (SilkSpikes.EventOf(sent) is { } name && _stageFollowed.TryGetValue(number, out var floor) && floor.GameObject != null &&
            SilkSpikes.IsFloor(floor.GameObject.name) && floor.GameObject.GetComponent<PlayMakerFSM>() is { } fsm &&
            SilkSpikes.Counts(fsm.ActiveStateName, seen, floor.From, hit, floor.Counted)) fsm.SendEvent(name);
    }

    /// <inheritdoc />
    public override void InitializeClient(uint sceneHostEpoch) {
        _endedItself.Clear(); // a host change: the numbers start over (the short review, 2026-11-05)
        _lateCopies.Clear();
        _followed.Clear();
        _pieces.Clear();
        _stageFollowed.Clear();
        _stageSentOut.Clear();
        _vinesGrew.Clear();
        _lastOrder = -1;
        RestsUntilTold();
        HoldsStageSender(true);
    }

    /// <summary>(coop, <see cref="DanceDives"/>) Whether this game, now leading the fight, still watches for a dancer left
    /// off screen.</summary>
    private bool _callsIn;

    /// <summary>(coop, 0.7.1 hits) Calls in a dancer the last scene host's dive left off screen (<see cref="DanceDives.BackOf"/>),
    /// and sets an arena standing still going (<see cref="DanceDives.GoesOn"/>). Not inlined: a twin skips it.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void CallsIn() {
        _callsIn = false;
        if (GameObject.Host == null || GameObject.Host.transform.parent is not { } arena) return;
        var arenaControl = ControlOf(arena);
        var arenaState = arenaControl?.ActiveStateName ?? "";
        string? told = null;
        foreach (var name in new[] { "Dancer A", "Dancer B" }) {
            if (arena.Find(name) is not { } dancer || ControlOf(dancer) is not { } control) continue;
            var back = DanceDives.BackOf(control.ActiveStateName, arenaState);
            if (back == DanceDives.Back.Wait) _callsIn = true;
            if (dancer.gameObject.activeInHierarchy) told ??= DanceDives.GoesOn(arenaState, control.ActiveStateName);
            if (back != DanceDives.Back.CallIn) continue;
            Logger.Info($"(coop) {name} was left off screen at the takeover, this game's arena in '{arenaState}': called in");
            control.SendEvent("TELE IN");
        }

        if (told == null) {
            if (DanceDives.MayStand(arenaState)) _callsIn = true;
            return;
        }

        Logger.Info($"(coop) this game's arena stood still in '{arenaState}' at the takeover: told {told}");
        arenaControl!.SendEvent(told);
    }

    private static PlayMakerFSM? ControlOf(Transform of) =>
        System.Array.Find(of.GetComponents<PlayMakerFSM>(), f => f.FsmName == "Control");

    /// <summary>(coop, 0.7.3) Scene host: its enemy's lenses and beams go for the player that enemy goes for
    /// (<see cref="StageAims"/>).</summary>
    private void AimsStage() {
        foreach (var fsm in _aims.Keys.ToArray()) {
            if (fsm == null || !fsm.Fsm.Initialized) continue; // one that has not started yet loads its actions anew
            var aim = _aims[fsm] ??= TakesAim(fsm);
            if (!StageAims.Picks(fsm.ActiveStateName) && aim.Value != null && aim.Value.activeInHierarchy &&
                PlayerTargetRegistry.IsTargetable(aim.Value)) continue;
            var target = StageAims.GoesForNearest() && GameObject.Host != null ? GamePatcher.TargetOf(GameObject.Host) : null;
            aim.Value = target != null ? target : HeroController.instance != null ? HeroController.instance.gameObject : null;
        }
    }

    /// <summary>(coop, 0.7.3) One target for all of an FSM's aiming actions, in place of its Hero variable.</summary>
    private static HutongGames.PlayMaker.FsmGameObject TakesAim(PlayMakerFSM fsm) {
        var aim = new HutongGames.PlayMaker.FsmGameObject();
        foreach (var state in fsm.FsmStates) {
            if (!StageAims.Aims(state.Name)) continue;
            foreach (var action in state.Actions) {
                foreach (var field in action.GetType().GetFields()) {
                    switch (field.GetValue(action)) {
                        case HutongGames.PlayMaker.FsmGameObject { Name: StageAims.Variable }:
                            field.SetValue(action, aim);
                            break;
                        case HutongGames.PlayMaker.FsmOwnerDefault { GameObject.Name: StageAims.Variable } owner:
                            owner.GameObject = aim;
                            break;
                    }
                }
            }
        }

        return aim;
    }

    /// <summary>
    /// (coop, 0.6 world A, 6d A) The stage's own pickers (<see cref="StagePicks"/>) off in the other games, on again as
    /// this game takes the room over (InitializeHost, the one way IsControlled goes false with the room still here), so its
    /// own stomps drop its own boulders there, and its own fireworks go up. Not inlined: boulder_drops' own-pick red and
    /// the Trobbio sweep rows' skip it (the pickers left on, as before).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void HoldsStageSender(bool held) {
        foreach (var (fsm, picksOnly, off) in _senders) {
            if (fsm == null) continue;
            if (picksOnly) {
                if (off.Count > 0 == held) continue;
                // one that has not started yet loads its actions anew as it does: held from the next frame (OnLateUpdate)
                if (held && !fsm.Fsm.Initialized) continue;
                if (held) {
                    foreach (var state in fsm.FsmStates) {
                        off.AddRange(System.Array.FindAll(state.Actions,
                            a => a.Enabled && (StagePicks.Holds(state.Name, a.GetType().Name, fsm.gameObject.name) ||
                                               a is SendEventByName word && StagePicks.Mutes(fsm.gameObject.name, word.sendEvent.Value))));
                    }
                }

                foreach (var pick in off) {
                    // (coop, 0.7.3) a muted word still goes out, with its delay, to nobody (StagePicks.Mutes)
                    if (pick is SendEventByName send) {
                        send.sendEvent.Value = held ? StagePicks.Muted + send.sendEvent.Value : send.sendEvent.Value[StagePicks.Muted.Length..];
                    } else {
                        pick.Enabled = !held;
                    }
                }
                if (!held) off.Clear();
            } else {
                if (fsm.enabled != held) continue;
                fsm.enabled = !held;
            }

            Logger.Info($"(coop) {fsm.gameObject.name}'s {fsm.FsmName}{(picksOnly ? " picks" : "")} " +
                        $"{(held ? "held off: the scene host's follow leads" : "on again: this game leads")}");
        }
    }

    /// <summary>
    /// (coop) Other games: until the scene host's first update says which stage objects are out, each with a rest state
    /// counts as at rest there, so the follow switches this game's own off from its first frame (and wakes them at a
    /// takeover, WakesResting). The Skull King's copy stomped before the host's first update came: the friend's own
    /// Boulders Battle shook a boulder of its own pick, switched off a frame later but heard (62 of 80 boulder_drops
    /// runs). Not inlined: boulder_drops' twin skips it.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void RestsUntilTold() {
        foreach (var (number, (_, _, rest)) in _stage) {
            if (rest != null && !_stageOut.ContainsKey(number)) {
                _stageOut[number] = false;
            }
        }
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (data.Type == EntityComponentType.ThrownBreak) {
            TakesBreak(data, alreadyInSceneUpdate);
            return;
        }

        // The server's stored update for a player entering the room is an old one; the next comes within a frame
        if (!IsControlled || alreadyInSceneUpdate) {
            return;
        }

        // A resend of an update already overtaken would put the copies back where they were, in their older states
        var order = data.Packet.ReadUShort();
        if (UpdateOrder.IsStale(order, _lastOrder)) {
            return;
        }

        var leg = data.Packet.ReadByte();
        var hostBody = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());

        // (coop) the first update since this game came into the room: what is already out has no copy here yet
        var first = _lastOrder == -1;
        _lastOrder = order;

        var now = Time.time;
        var stamp = ++_stamp;
        var count = data.Packet.ReadByte();
        for (var i = 0; i < count; i++) {
            var number = data.Packet.ReadByte();
            if (!_targets.TryGetValue(number, out var target)) {
                target = new Target();
                _targets[number] = target;
            }

            target.Position = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
            target.Velocity = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
            target.Angle = data.Packet.ReadFloat();
            target.GravityScale = data.Packet.ReadFloat();
            target.Time = now;
            target.Leg = leg;
            target.HostBody = hostBody;
            target.Stamp = stamp;

            var fsmCount = data.Packet.ReadByte();
            target.FsmCount = Mathf.Min(fsmCount, MaxFsms);
            for (var f = 0; f < fsmCount; f++) {
                var state = data.Packet.ReadByte();
                var floatCount = data.Packet.ReadByte();
                var floats = f < MaxFsms ? target.Floats[f] : null;
                if (f < MaxFsms && (floats == null || floats.Length != floatCount)) {
                    floats = target.Floats[f] = new float[floatCount];
                }

                for (var j = 0; j < floatCount; j++) {
                    var value = data.Packet.ReadFloat();
                    if (floats != null) {
                        floats[j] = value;
                    }
                }

                if (f < MaxFsms) {
                    target.States[f] = state;
                }
            }

            var partBytes = data.Packet.ReadByte();
            if (target.Parts.Length != partBytes) {
                target.Parts = new byte[partBytes];
            }

            for (var j = 0; j < partBytes; j++) {
                target.Parts[j] = data.Packet.ReadByte();
            }

            var damageBytes = data.Packet.ReadByte();
            if (target.Damages.Length != damageBytes) {
                target.Damages = new byte[damageBytes];
            }

            for (var j = 0; j < damageBytes; j++) {
                target.Damages[j] = data.Packet.ReadByte();
            }

            var breakBytes = data.Packet.ReadByte();
            if (target.EnemyDamages.Length != breakBytes) {
                target.EnemyDamages = new byte[breakBytes];
            }

            for (var j = 0; j < breakBytes; j++) {
                target.EnemyDamages[j] = data.Packet.ReadByte();
            }

            if (number < FirstStageNumber) {
                target.Spawner = (data.Packet.ReadByte(), data.Packet.ReadByte(), data.Packet.ReadByte());
                target.Scale = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
                target.Turn = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
                target.Bounces = data.Packet.ReadByte();
                if (ThreadAttack.IsThreadSpawn(target.Spawner.Fsm)) {
                    // (coop, 0.6 enemies B) a Black Thread attack child's spawn: this game's own went back to the pool
                    // (OnThreadSpawn), and a copy of the scene host's follows it
                    if (FlungThrows.NeedsCopy(_copies.ContainsKey(number), _flungCopied.Contains(number)) &&
                        ThreadAttack.FollowsThreadSpawns()) {
                        if (ThreadSpawnPrefab(target.Spawner.State, target.Spawner.Action) is { } prefab) {
                            Follow(number, prefab.Spawn(target.Position));
                        }

                        _flungCopied.Add(number);
                    }
                } else if (FlungThrows.IsFlung(target.Spawner.Fsm) && FlungThrows.IsDropKind(target.Spawner.State)) {
                    // (coop) an enemy's item drop: made here from the same drop table, it follows the scene host's
                    if (FlungThrows.NeedsCopy(_copies.ContainsKey(number), _flungCopied.Contains(number)) && FollowsDrops()) {
                        if (SpawnsDrop(target.Spawner.Action) is { } made) Follow(number, made);
                        _flungCopied.Add(number);
                    }
                } else if (FlungThrows.IsFlung(target.Spawner.Fsm) && FlungThrows.IsPickupKind(target.Spawner.State)) {
                    // (coop) a death pickup: this game's own, held back, follows it (SkipsPickupFling)
                    if (FlungThrows.NeedsCopy(_copies.ContainsKey(number), _flungCopied.Contains(number)) && FollowsPickups()) {
                        if (_pickups.Host(number) is { } own) FollowPickup(number, own);
                        _flungCopied.Add(number);
                    }
                } else if (FlungThrows.IsFlung(target.Spawner.Fsm)) {
                    if (FlungThrows.NeedsCopy(_copies.ContainsKey(number), _flungCopied.Contains(number)) && FollowsFlung()) {
                        CopiesFlung(number, target);
                        _flungCopied.Add(number);
                    }
                } else {
                // Keep the source while the parent exists; its final death can destroy it before the throw arrives.
                target.Prefab = SpawnPrefab(target) ?? target.Prefab;
                // A dying parent can hide its child throw before the release update arrives.
                if (ThrownCopies.NeedsCopy(first, _copies.ContainsKey(number), _endedItself.Contains(number))) {
                    CopiesLate(number, target, first);
                }
                }
            } else {
                var flags = data.Packet.ReadByte();
                target.Flipped = StageSprites.IsFlipped(flags);
                target.Sprite = StageSprites.HasPick(flags) ? data.Packet.ReadByte() : StageSprites.None;
            }

            if (_copies.TryGetValue(number, out var copy)) {
                // looked for again before the scene host's update is given, and a sent break Held (a guard, 9f95576: no run
                // showed it alone; kept on the project's ruling, 2026-12-03)
                if (copy.GameObject != null && copy.GameObject.activeInHierarchy) OwnBreak(number, copy);
                if (AwaitsKnock(copy, target)) continue;
                Give(copy, target, GivenTimers.Age(_netClient.UpdateManager.AverageRtt, leg));
                RingsBounces(copy, target);
            } else if (_stageCopies.TryGetValue(number, out var stageCopy)) {
                Give(stageCopy, target, GivenTimers.Age(_netClient.UpdateManager.AverageRtt, leg));
            }
        }

        if (_vines.Count > 0) NotesGrowths(order);

        // (coop, 0.4 enemies) the copies of the objects the scene host pruned end here (ThrownSends.SaysPruned)
        var pruned = data.Packet.ReadByte();
        for (var i = 0; i < pruned; i++) {
            EndPruned(data.Packet.ReadByte());
        }

        // Every update says which stage objects are out in the scene host's game
        foreach (var number in _stage.Keys) {
            _stageOut[number] = _targets.TryGetValue(number, out var stageTarget) && InUpdate(stageTarget, stamp, now);
        }

        // Each update lists all live throws. A recovered copy's restarted timer must not outlive its native;
        // ordinary copies keep finishing locally.
        foreach (var (number, target) in _targets) {
            if (!InUpdate(target, stamp, now)) {
                _ended.Add(number);
            }
        }

        foreach (var number in _ended) {
            // (coop, 0.7.3, NOTES 3808) one that holds this game's hero is neither switched off nor put on the let-go list
            var alone = _copies.TryGetValue(number, out var copy) && copy.GameObject != null &&
                        GlobCatches.EndsByItself(copy.HoldsHero);
            if (!alone && copy != null && ThrownCopies.StopsAtNativeEnd(copy.Recovered) && copy.GameObject != null) {
                copy.GameObject.SetActive(false);
            }

            if (copy != null && _targets.TryGetValue(number, out var last)) LetsPickupGo(copy, last);
            if (alone) Logger.Info($"(coop) {copy!.GameObject.name} holds this game's hero as the scene host's ends: left alone");
            else if (copy?.GameObject != null && copy.GameObject.activeInHierarchy) _letGo.Add((number, copy.GameObject, now));
            _targets.Remove(number);
            if (_copies.TryGetValue(number, out var ending)) {
                CorpseFuse.Release(ending.GameObject, hostsWent: true); // (coop, 0.3.23) the host's corpse went off
                GiveBack(ending);
            }
            _copies.Remove(number);
            _flungCopied.Remove(number);
            _endedItself.Remove(number);
        }

        _ended.Clear();
    }

    /// <summary>
    /// (coop) Whether the update just handled named the target.
    /// </summary>
    private static bool InUpdate(Target target, uint stamp, float now) =>
        CountsByUpdate() ? target.Stamp == stamp : target.Time == now;

    /// <summary>(coop, 0.4 enemies) Other games: the copy of a number the scene host pruned ends now, followed or let go.</summary>
    private void EndPruned(byte number) {
        if (_copies.TryGetValue(number, out var copy) && copy.GameObject != null && !copy.HoldsHero) copy.GameObject.SetActive(false);
        for (var i = _letGo.Count - 1; i >= 0; i--) {
            if (_letGo[i].Number != number) continue;
            if (_letGo[i].GameObject != null) _letGo[i].GameObject.SetActive(false);
            _letGo.RemoveAt(i);
        }
    }

    /// <summary>(coop, 0.4 enemies) Other games: each copy let go that is out of its room or past
    /// ThrownPrediction.LetGoLife ends; one that ended by itself is forgotten.</summary>
    private void EndLetGo() {
        var now = Time.time;
        for (var i = _letGo.Count - 1; i >= 0; i--) {
            var (_, gameObject, since) = _letGo[i];
            if (gameObject == null || !gameObject.activeInHierarchy) {
                _letGo.RemoveAt(i);
            } else if (ThrownPrediction.EndsLetGo(now - since, InRoom(gameObject))) {
                gameObject.SetActive(false);
                _letGo.RemoveAt(i);
            }
        }
    }

    /// <summary>(coop, 0.4 enemies) Whether an object outlives its room (the pool's, in DontDestroyOnLoad).</summary>
    private static bool Pooled(GameObject gameObject) => gameObject.scene.name == "DontDestroyOnLoad";

    /// <summary>(coop, 0.4 enemies) Whether an object is where the scene host still sends its own (ThrownSends.Matters).</summary>
    private static bool InRoom(GameObject gameObject) {
        var width = global::GameManager.instance != null ? global::GameManager.instance.sceneWidth : 0f;
        var at = gameObject.transform.position;
        return width <= 0f || ThrownSends.Matters(at.x, at.y, width) || ThrownSends.RunsOn(gameObject.name, at.y);
    }

    /// <summary>
    /// (coop) Whether an update knows the targets it named by its own number rather than by the frame's time: two
    /// handled in one frame (the scene host's "out" and then "gone") kept the first's out, so the friend's censer, caught
    /// in the host's game, flew on past the Last Judge's hand and stayed there, shown and hurting, until her next throw
    /// (the host sends nothing more once nothing is out). Not inlined: stage_gone's twin skips it, which gives false.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool CountsByUpdate() => true;

    /// <summary>(coop, 0.7.4) Whether a new enemy goes on with what this dead one threw (<see cref="TakesThrown"/>).</summary>
    internal bool HandsThrown;

    /// <summary>
    /// (coop, 0.7.4) This enemy is new under a dead one's number (EntityManager.Renew): what that one threw and is still out
    /// is sent and followed on, by the same numbers. Dropped with the dead one, its loose cannon flew on by itself in each
    /// game and blew up 5.1 to 8.7 units apart (NOTES 4267).
    /// </summary>
    internal void TakesThrown(ThrownComponent dead) {
        _lastNumber = dead._lastNumber; // before a throw of its own
        foreach (var (number, piece) in dead._pieces) _pieces[number] = piece;
        foreach (var (number, followed) in dead._followed) _followed[number] = followed;
        foreach (var (number, copy) in dead._copies) _copies[number] = copy;
        foreach (var (number, target) in dead._targets) {
            if (number < FirstStageNumber) _targets[number] = target; // its stage objects went with it
        }

        _flungCopied.UnionWith(dead._flungCopied);
        _endedItself.UnionWith(dead._endedItself);
        _letGo.AddRange(dead._letGo);
        _changed = true;
        Logger.Info($"(coop) {GameObject.Host?.name} is new: goes on with {_followed.Count + _copies.Count} thrown by the dead one, {_pieces.Count} to come");
    }

    /// <inheritdoc />
    public override void Destroy() {
        if (!HandsThrown) LetsCopiesGo();
        Flinging.Remove(this);
        All.Remove(this);
        if (All.Count == 0) TouchedOwn.Clear(); // its room unloads
        MonoBehaviourUtil.Instance.OnLateUpdateEvent -= OnLateUpdate;
        MonoBehaviourUtil.Instance.OnFixedUpdateEvent -= OnFixedUpdate;
        foreach (var clamp in _clamps) {
            if (clamp != null) clamp.OnConstrained?.RemoveListener(CopyClamped);
        }
    }

    /// <summary>Other games: its copies are followed no more.</summary>
    internal void LetsCopiesGo() {
        foreach (var copy in _copies.Values) GiveBack(copy); // its room unloads
        // (coop, 0.4 enemies) a pooled copy (DontDestroyOnLoad) outlives its room: followed no more, it would fly on by
        // itself through the next rooms, as the Widow's bell copy that rose on did
        if (ThrownPrediction.EndsLetGoCopies()) {
            foreach (var copy in _copies.Values) {
                if (copy.GameObject != null && copy.GameObject.activeSelf && Pooled(copy.GameObject)) copy.GameObject.SetActive(false);
            }

            foreach (var (_, gameObject, _) in _letGo) {
                if (gameObject != null && Pooled(gameObject)) gameObject.SetActive(false);
            }
        }

        _letGo.Clear();
    }

    /// <summary>(coop, 0.7 sounds A) The game's ConstrainPosition components on the copy (CopyClamped).</summary>
    private readonly ConstrainPosition[] _clamps;

    /// <summary>
    /// (coop, 0.7 sounds A) Other games, in a frame the copy's ConstrainPosition moved it (its OnConstrained): each stage
    /// object it carries (its child, as the Last Judge's Censer Slam) is drawn at the copy's place plus the scene host's
    /// offset of it from her body in the same update (CopyClamps.CarriedAt), not where the clamp carried it.
    /// </summary>
    private void CopyClamped() {
        if (!IsControlled || GameObject.Client == null) return;
        foreach (var (number, copy) in _stageCopies) DrawCarried(number, copy);
    }

    /// <summary>(coop, 0.7 sounds A) The scene host's places of a stage object and of its enemy at one moment: its latest
    /// update's, or, before its first, those it was put out with (Copy.StartAt). The Last Judge's slam comes out on the
    /// other screens 1 to 4 frames before that update, and her clamp carried it up to 3 units meanwhile (NOTES 2448).
    /// </summary>
    private (Vector2 At, Vector2 Body) HostPlaces(byte number, Copy copy) =>
        _targets.TryGetValue(number, out var target) ? (target.Position, target.HostBody) : (copy.StartAt, copy.StartBody);

    /// <summary>(coop, 0.7 sounds A) Whether the scene host's enemy place in this object's latest update lies outside a
    /// world-space clamp of the copy's (CopyClamps.OutsideClamp; its red: slam_wall lag 50 run 1, 2026-12-12_162806).</summary>
    private bool HostOutsideClamp(byte number, Copy copy) {
        if (_clamps == null) return false;
        var host = HostPlaces(number, copy).Body;
        foreach (var clamp in _clamps) {
            if (clamp != null && clamp.enabled && !clamp.localSpace &&
                CopyClamps.OutsideClamp(host.x, host.y, clamp.constrainX, clamp.xMin, clamp.xMax,
                    clamp.constrainY, clamp.yMin, clamp.yMax)) {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// (coop, 0.7 sounds A) In a frame the copy's clamp moved it, or the host's moved its enemy (HostOutsideClamp): a stage
    /// object it carries drawn at its clamped place plus the scene host's offset (CopyClamps.CarriedAt), the shift kept to
    /// take off before physics. From the clamp's event, which runs after StageFollow (MonoBehaviourUtil's LateUpdate) in
    /// every recorded run; Unity sets no order between the two (none of either has a DefaultExecutionOrder), and
    /// CopyClamps.PlacesForPhysics assumes the same order (slam_wall with the clamp forced first: 3.0 units off).
    /// </summary>
    private void DrawCarried(byte number, Copy copy) {
        if (GameObject.Client == null) return;
        var root = GameObject.Client.transform;
        var stage = copy.GameObject;
        if (stage == null || !stage.activeInHierarchy || stage.transform == root || !stage.transform.IsChildOf(root)) {
            return;
        }

        var body = root.position;
        var at = stage.transform.position;
        var host = HostPlaces(number, copy);
        if (CopyClamps.CarriedAt(body.x, body.y, host.At.x, host.At.y, host.Body.x, host.Body.y) is not { } drawn) {
            return;
        }

        stage.transform.position = new Vector3(drawn.X, drawn.Y, at.z);
        copy.DrawShift += new Vector2(drawn.X - at.x, drawn.Y - at.y);
    }
}
