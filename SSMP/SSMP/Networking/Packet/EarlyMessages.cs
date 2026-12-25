using System.Runtime.CompilerServices;

namespace SSMP.Networking.Packet;

/// <summary>
/// (coop, 0.7.2) What reaches a game while it joins. Its handlers are registered on the main thread, in the connect
/// event a server's acceptance queues there (ClientManager.OnClientConnect), 0.4 to 1.4 s after it; what arrived
/// between was looked up as it came, found no handler and was dropped: another player's crest, a server setting, a chat
/// line, and the add-on's Silk Heart repair at a second hosting in one game. Now a packet waits its turn in the main
/// thread's queue, behind that connect event, and its handler is looked up then. No list of its own: what waits is what
/// the main thread has not run yet, as with every packet, and it runs once, in the order it came. A refused join takes
/// no packets at all (NetClient passes them on only once connected); one that ends first leaves them no handler.
/// </summary>
internal static class EarlyMessages {
    /// <summary>Whether they wait for their handlers (off: dropped as they arrive, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch (it then reads false)
    public static bool Wait() => true;
}
