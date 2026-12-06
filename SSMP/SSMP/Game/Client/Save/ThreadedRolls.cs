using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.6) A Black Thread World enemy's thread roll, shared. In an Act 3 save BlackThreadState.SetupThreaded rolls
/// whether a not-forced enemy is threaded and saves the roll as a semi-persistent scene bool "&lt;name&gt;_BlackThread";
/// each game rolled its own (0.6 enemies A, Bone_18's Pilgrim 05: threaded at 120 health in the host's game, 30 in the
/// friend's). Now the room's scene host rolls and sends it as a save value (save-data.json's blackThreadRolls); another
/// game holds its setup until the roll arrives, and reads it as the game reads a saved roll. Unity-free, so it is tested
/// without the game.
/// </summary>
internal static partial class ThreadedRolls {
    /// <summary>What a game does with a roll that is due (the enemy not forced, its setup started).</summary>
    internal enum Step {
        /// <summary>Wait: no roll saved here yet, and this game is not the room's scene host (or does not know).</summary>
        Hold,
        /// <summary>Set up now from the saved roll (the scene host's, arrived or saved earlier).</summary>
        Read,
        /// <summary>Roll now as the room's scene host, and share the roll.</summary>
        Roll,
        /// <summary>Roll now by itself, as the game alone does: no roll came in <see cref="HoldSeconds"/>.</summary>
        Alone
    }

    /// <summary>
    /// How long a game holds a setup for the scene host's roll. Past it the game rolls its own (the room's scene host
    /// has its roll saved from before it joined, so sends none), as before.
    /// </summary>
    public const float HoldSeconds = 5f;

    /// <summary>The step for a due roll: whether a roll is saved here, the game's scene role, how long it has held.</summary>
    public static Step Of(bool saved, bool roleKnown, bool sceneHost, float heldFor) {
        if (!Shares()) return Step.Alone;
        if (saved) return Step.Read;
        if (roleKnown && sceneHost) return Step.Roll;
        return heldFor >= HoldSeconds ? Step.Alone : Step.Hold;
    }

    /// <summary>
    /// The enemy's own name for its roll's key: an SSMP copy ("Pilgrim 05(Clone)") rolls under its original's, so the
    /// copy a following game shows reads the scene host's roll.
    /// </summary>
    public static string KeyName(string objectName) =>
        objectName.EndsWith("(Clone)") ? objectName.Substring(0, objectName.Length - "(Clone)".Length) : objectName;

    /// <summary>
    /// (coop, 0.6 enemies A, Task 8 step 1g) The value a roll key is watched at after a setup; null means due to send at
    /// the next watch (the scene host sends a watched key whose value changed). A roll made here is due; so is one a
    /// second enemy of the same name reads while the first's roll is still unsent: Dust_02 has two Roachfeeder Tall (2)
    /// BlackThreadStates, the second read the roll and set it watched, so the scene host never sent it, and the other
    /// game rolled its own after its hold (threaded at 90 health in one game, 45 in the other).
    /// </summary>
    public static bool? WatchedAt(bool rolledHere, bool unsent, bool? now) =>
        rolledHere || (unsent && KeepsUnsent()) ? null : now;

    /// <summary>Not inlined: the 1g twin skips it, which gives false (a second enemy's read drops the unsent roll).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsUnsent() => true;

    /// <summary>Not inlined: the check's twin skips it, which gives false (each game rolls by itself, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
