using System.Linq;
using SSMP.Networking;
using Xunit;

namespace SSMP.Tests;

public class InviteCodeTests {
    // a lobby number of the shape Steam gives: public universe, type chat, a matchmaking lobby, then its own 32 bits
    private const ulong Lobby = 0x0186_0000_9ABC_DEF1;

    private static string Code(string secret = "123456789") => InviteCode.Make(Lobby, secret)!;

    [Theory]
    [InlineData(Lobby, "0")]
    [InlineData(Lobby, "268435455")]
    [InlineData(0x0186_0000_0000_0001UL, "1")]
    [InlineData(0x0186_0000_FFFF_FFFFUL, "268435455")]
    public void A_code_gives_back_its_lobby_and_secret(ulong lobby, string secret) {
        Assert.True(InviteCode.TryRead(InviteCode.Make(lobby, secret)!, out var readLobby, out var readSecret));
        Assert.Equal((lobby, secret), (readLobby, readSecret));
    }

    [Fact]
    public void A_code_is_13_letters_and_numbers_without_look_alikes() {
        var code = Code().Replace("-", "");
        Assert.Equal(13, code.Length);
        Assert.All(code, c => Assert.Contains(c, "0123456789ABCDEFGHJKMNPQRSTVWXYZ"));
    }

    [Fact]
    public void Case_spaces_dashes_and_look_alikes_do_not_matter() {
        var code = InviteCode.Make(0x0186_0000_0000_0001UL, "1")!;
        Assert.Contains('0', code);
        Assert.Contains('1', code);
        foreach (var typed in new[] {
                     code.ToLowerInvariant(), code.Replace("-", ""), $"  {code.Replace("-", " ")}\r\n",
                     code.Replace('0', 'O').Replace('1', 'l'), code.Replace('0', 'o').Replace('1', 'I')
                 }) {
            Assert.True(InviteCode.TryRead(typed, out var lobby, out var secret), typed);
            Assert.Equal((0x0186_0000_0000_0001UL, "1"), (lobby, secret));
        }
    }

    [Fact]
    public void Every_single_wrong_character_is_caught() {
        var code = Code().Replace("-", "");
        for (var i = 0; i < code.Length; i++) {
            foreach (var other in "0123456789ABCDEFGHJKMNPQRSTVWXYZ".Where(c => c != code[i])) {
                var typed = code.Substring(0, i) + other + code.Substring(i + 1);
                Assert.False(InviteCode.TryRead(typed, out _, out _), typed);
            }
        }
    }

    [Fact]
    public void Two_neighbours_swapped_are_caught() {
        var code = Code().Replace("-", "");
        var swaps = 0;
        for (var i = 1; i < code.Length; i++) {
            if (code[i] == code[i - 1]) continue;
            swaps++;
            var typed = code.Substring(0, i - 1) + code[i] + code[i - 1] + code.Substring(i + 1);
            Assert.False(InviteCode.TryRead(typed, out _, out _), typed);
        }

        Assert.True(swaps > 6);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("8x92-AC44")]
    [InlineData("127.0.0.1")]
    [InlineData("UUUU-UUUU-UUUUU")]
    public void Anything_else_is_no_code(string typed) => Assert.False(InviteCode.TryRead(typed, out _, out _));

    [Fact]
    public void A_character_too_many_or_too_few_is_no_code() {
        Assert.False(InviteCode.TryRead(Code() + "0", out _, out _));
        Assert.False(InviteCode.TryRead(Code().Substring(1), out _, out _));
    }

    [Fact]
    public void A_lobby_number_of_another_shape_makes_no_code() =>
        Assert.Null(InviteCode.Make(0x0110_0001_9ABC_DEF1, "1"));

    [Fact]
    public void Each_hosting_has_another_secret_that_fits_the_join_message() {
        var secrets = Enumerable.Range(0, 200).Select(_ => InviteCode.NewSecret()).ToList();
        Assert.True(secrets.Distinct().Count() > 195);
        Assert.All(secrets, s => Assert.InRange(s.Length, 1, 10)); // Addon.MaxVersionLength
        Assert.All(secrets, s => {
            Assert.True(InviteCode.TryRead(InviteCode.Make(Lobby, s)!, out _, out var read));
            Assert.Equal(s, read);
        });
    }

    [Fact]
    public void The_host_lets_in_only_its_code_or_a_Steam_friend() {
        Assert.Null(InviteCode.Refusal(null, null, () => true)); // hosted without a code
        Assert.Null(InviteCode.Refusal("5", "5", () => true));
        Assert.Null(InviteCode.Refusal("5", null, () => false)); // a friend by an invite
        Assert.Contains("needs its invite code", InviteCode.Refusal("5", null, () => true));
        Assert.Contains("isn't this game's", InviteCode.Refusal("5", "6", () => true));
    }
}
