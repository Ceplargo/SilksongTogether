using System.Globalization;
using System.Threading;
using Xunit;

namespace BossRule.Tests;

public class NeedolinHearingTests {
    // a game tells the room when its hero starts or stops playing, and again every half second while it plays
    [Theory]
    [InlineData(true, false, 10f, 9.9f, true)]
    [InlineData(false, true, 10f, 9.9f, true)]
    [InlineData(true, true, 10f, 9.6f, false)]
    [InlineData(true, true, 10f, 9.5f, true)]
    [InlineData(false, false, 10f, 0f, false)]
    public void A_game_tells_the_room_on_a_change_and_while_it_plays(bool playing, bool sent, float now, float last,
        bool sends) => Assert.Equal(sends, NeedolinHearing.Sends(playing, sent, now, last));

    // the message reads back the same, also where the PC writes a decimal comma
    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    public void The_message_reads_back(string culture) {
        var before = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
        try {
            var body = NeedolinHearing.Format("Host", true, 12.5f, -3.25f);
            Assert.StartsWith(NeedolinHearing.Prefix, body);
            Assert.Equal(("Host", true, 12.5f, -3.25f), NeedolinHearing.Parse(body.Substring(NeedolinHearing.Prefix.Length)));
        } finally {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("Host|1|x|2")]
    [InlineData("Host|1|2")]
    public void Not_a_message_reads_as_none(string body) => Assert.Null(NeedolinHearing.Parse(body));

    // AffectedState: 0 None, 1 ActiveInner, 2 ActiveOuter; the other player's Needolin adds, never takes away
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(0, 2, 2)]
    [InlineData(2, 1, 1)]
    [InlineData(1, 2, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(0, 0, 0)]
    public void The_stronger_state_wins(int own, int other, int expected) =>
        Assert.Equal(expected, NeedolinHearing.Stronger(own, other));
}
