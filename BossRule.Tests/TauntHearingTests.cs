using System.Globalization;
using System.Threading;
using Xunit;

namespace BossRule.Tests;

public class TauntHearingTests {
    // detect_taunt's FloatCompare (Range against Distance): equal or greater sends TAUNT RECEIVED, less does not
    [Theory]
    [InlineData(12f, 11.9f, true)]
    [InlineData(12f, 12f, true)]
    [InlineData(12f, 12.1f, false)]
    public void A_cogworker_hears_a_taunt_within_its_range(float range, float distance, bool hears) =>
        Assert.Equal(hears, TauntHearing.Hears(range, distance));

    // the message reads back the same, also where the PC writes a decimal comma
    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    public void The_message_reads_back(string culture) {
        var before = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
        try {
            var body = TauntHearing.Format(58.25f, -19.5f, 0.004f);
            Assert.StartsWith(TauntHearing.Prefix, body);
            Assert.Equal((58.25f, -19.5f, 0.004f), TauntHearing.Parse(body.Substring(TauntHearing.Prefix.Length)));
        } finally {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("1|2")]
    [InlineData("1|x|3")]
    public void Anything_else_is_not_a_taunt(string body) => Assert.Null(TauntHearing.Parse(body));
}
