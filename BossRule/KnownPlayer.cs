using System;

namespace BossRule;

/// <summary>
/// (0.7.2) SSMP tells that a player disconnected with no player when it had already dropped them (IClientManager:
/// "could possibly be null"). A handler that reads the player threw then, and every handler after it was left out.
/// </summary>
internal static class KnownPlayer {
    /// <summary>That handler, not called when there is no player.</summary>
    public static Action<T> Only<T>(Action<T> handler) where T : class => player => {
        if (player != null) handler(player);
    };
}
