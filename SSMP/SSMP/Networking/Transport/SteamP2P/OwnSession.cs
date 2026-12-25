using System.Collections.Concurrent;
using System.Collections.Generic;

namespace SSMP.Networking.Transport.SteamP2P;

/// <summary>
/// (coop, 0.7.2) A session's end takes its own entry only. Steam's sessions are kept by Steam ID, so a friend who joins
/// again has the new session under the same key before the old one ends (at the new login, or by its 5 s time-out); removed
/// by ID, that end threw the new session out. Free of Steam types so it unit-tests.
/// </summary>
internal static class OwnSession {
    /// <summary>Removes the entry if it is this very session.</summary>
    /// <returns>Whether it was: only then is its connection to be closed.</returns>
    public static bool Remove<TKey, TSession>(
        ConcurrentDictionary<TKey, TSession> sessions, TKey key, TSession session
    ) where TKey : notnull where TSession : class =>
        sessions.TryGetValue(key, out var stored) && ReferenceEquals(stored, session) &&
        // the pair, not the key: a new session may take the place in between
        ((ICollection<KeyValuePair<TKey, TSession>>) sessions).Remove(new KeyValuePair<TKey, TSession>(key, session));
}
