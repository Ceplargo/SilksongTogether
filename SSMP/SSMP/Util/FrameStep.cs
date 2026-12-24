using System;
using System.Runtime.CompilerServices;

namespace SSMP.Util;

/// <summary>
/// (coop, 0.7.1 world, NOTES 3251) A copy's step run each frame while a state lasts, until its object is gone. A room left
/// in the state never ends it here: the Song Handmaiden's silk drain went on setting the speed of destroyed particles, an
/// error every frame until the game closed (up to 0.98 GB of log in one session).
/// </summary>
internal static class FrameStep {
    /// <summary>The step to add to an update event; it asks <paramref name="takeOff"/> to remove itself once gone.</summary>
    public static Action Until(Func<bool> gone, Action step, Action<Action> takeOff) {
        return Step;

        void Step() {
            if (Ends(gone())) {
                takeOff(Step);
                return;
            }

            step();
        }
    }

    /// <summary>The switch the twin turns off (a skipped bool method returns false): the step goes on, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Ends(bool gone) => gone;
}
