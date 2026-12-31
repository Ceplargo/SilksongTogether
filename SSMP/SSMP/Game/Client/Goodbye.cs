using System;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7.4) How this game leaves a server. A quit says goodbye, which in a Steel Soul save counts as a death right
/// after one. A game whose connection timed out says none: the server may still hear it, and takes its silence for the
/// lost connection it is.
/// </summary>
internal static class Goodbye {
    public static void Leave(bool timedOut, Action say, Action leave) {
        if (!timedOut) say();
        leave();
    }
}
