namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.4 enemies) A replayed activation that switches on a hurt box carries the scene host's body place and facing
/// at that moment, and the copy is put exactly there first. The copy eases toward each place sent
/// (PredictiveInterpolation), and the place and facing it gets come in the unreliable update, as the host's game had
/// them at the end of its frame, while the activation comes in the reliable data: the Dock Foremen's Thrower turned its
/// stomp blast (a child it leaves where it came on) on 1.1 units above the host's landing, or with the facing its own
/// FaceObjectV2 gave it later in the same state (1.16 units to the side; Dock_09, dock_blast). An activation that only
/// shows an effect carries nothing (the project). The flag byte goes with every ActivateGameObject replay; the
/// body's x and y follow it when it holds a facing. The body is posed so only for the switch-on (<see cref="PosedFor"/>):
/// the Explosion's DeactivateAfterDelay keeps the world place it had at OnEnable, and turns with the body after.
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class BlastSettle {
    /// <summary>No place follows.</summary>
    public const byte NoPlace = 0;

    /// <summary>The body's x and y follow; its scale x is positive.</summary>
    public const byte FacesRight = 1;

    /// <summary>The body's x and y follow; its scale x is negative.</summary>
    public const byte FacesLeft = 2;

    /// <summary>The scene host's flag for a replayed activation: a facing when it switches on an object with a hurt box
    /// in it (the body's place then follows), else <see cref="NoPlace"/>.</summary>
    public static byte Flag(bool turnsOn, bool damaging, float scaleX) =>
        turnsOn && damaging && SettlesBlasts() ? scaleX < 0 ? FacesLeft : FacesRight : NoPlace;

    /// <summary>(coop, 0.7 hits, NOTES 2049) The scene host's object came on fresh: it was off before this switch-on
    /// (SwitchSkip: a switch-on not fresh found its object already on).</summary>
    public const byte CameOnFresh = 4;

    /// <summary>The flag with the fresh bit set when the host's object came on fresh.</summary>
    public static byte WithFresh(byte flag, bool cameOnFresh) => cameOnFresh ? (byte) (flag | CameOnFresh) : flag;

    /// <summary>Whether the host's object came on fresh.</summary>
    public static bool Fresh(byte flag) => (flag & CameOnFresh) != 0;

    /// <summary>(coop, 0.7.3) The switched-on object has the game's RandomlyFlipScale component, which turns it left or
    /// right at random as it comes on; the scene host's stands right, or left.</summary>
    public const byte RolledRight = 8, RolledLeft = 16;

    /// <summary>The flag with the side the scene host's object came on, when chance picks it.</summary>
    public static byte WithRoll(byte flag, bool rolls, float scaleX) =>
        rolls ? (byte) (flag | (scaleX < 0 ? RolledLeft : RolledRight)) : flag;

    /// <summary>The sign of the object's own scale x in the scene host's game; 0 when chance does not pick it.</summary>
    public static float Roll(byte flag) => (flag & RolledLeft) != 0 ? -1f : (flag & RolledRight) != 0 ? 1f : 0f;

    /// <summary>(coop, 0.7.3) The scene host's switch turned its object off. A switch can take its way from a variable the
    /// same state sets just before (a small gull's Ground Wake flips "Off Plane", then switches Collider Idle by it); the
    /// copy's variable comes a frame later, so its own value turned that hurt box on for up to 0.1 s (NOTES 3708).</summary>
    public const byte SwitchedOff = 32;

    /// <summary>The flag with the way the scene host's switch went.</summary>
    public static byte WithValue(byte flag, bool on) => on ? flag : (byte) (flag | SwitchedOff);

    /// <summary>Whether a copy's replayed switch turns its object on: the scene host's way, not its own action's
    /// value.</summary>
    public static bool On(byte flag, bool own) => TakesHostsWay() ? (flag & SwitchedOff) == 0 : own;

    /// <summary>Not inlined: the small gull's twin skips it, which gives false (the copy's own value, as before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool TakesHostsWay() => true;

    /// <summary>Whether the body's place follows the flag.</summary>
    public static bool HasPlace(byte flag) => (flag & 3) is FacesRight or FacesLeft;

    /// <summary>The copy's body posed at the scene host's place and facing only while the object is switched on, then put
    /// back as its own updates left it: an update that came before the activation (the Thrower's turn by FaceObjectV2
    /// later in the same state) is kept, as no later update repeats it until the body moves or turns again.</summary>
    public static void PosedFor<TPose>(TPose own, TPose sent, System.Action<TPose> pose, System.Action switchOn) {
        pose(sent);
        try {
            switchOn();
        } finally {
            pose(own);
        }
    }

    /// <summary>The sign of the body's scale x the flag gives.</summary>
    public static float Sign(byte flag) => (flag & 3) == FacesLeft ? -1f : 1f;

    /// <summary>Not inlined: dock_blast's twin skips it, which gives false (no place sent; the copy eases on, as
    /// before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SettlesBlasts() => true;
}
