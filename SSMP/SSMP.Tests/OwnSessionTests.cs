using System.Collections.Concurrent;
using SSMP.Networking.Transport.SteamP2P;
using Xunit;

// 0.7.2: a Steam friend who joined again within about 5 s was thrown out by the old session's end (NOTES 3332)
public class OwnSessionTests {
    /// <summary>A record: two sessions of one friend are Equals, and still two sessions.</summary>
    private sealed record Session(ulong Id);

    private const ulong Friend = 76561198000000001;

    private readonly ConcurrentDictionary<ulong, Session> _sessions = new();

    private Session Joins() => _sessions[Friend] = new Session(Friend);

    private bool Ends(Session session) => OwnSession.Remove(_sessions, session.Id, session);

    [Fact]
    public void A_normal_leave_removes_the_session() {
        Assert.True(Ends(Joins()));
        Assert.Empty(_sessions);
    }

    [Fact]
    public void An_old_session_that_ends_after_the_new_one_came_leaves_it_in() {
        var old = Joins();
        var now = Joins();
        Assert.False(Ends(old));
        Assert.Same(now, Assert.Single(_sessions).Value);
        Assert.True(Ends(now));
        Assert.Empty(_sessions);
    }

    [Fact]
    public void A_second_end_of_the_same_session_does_nothing() {
        var session = Joins();
        Assert.True(Ends(session));
        Assert.False(Ends(session));
        var now = Joins();
        Assert.False(Ends(session));
        Assert.Same(now, Assert.Single(_sessions).Value);
    }
}
