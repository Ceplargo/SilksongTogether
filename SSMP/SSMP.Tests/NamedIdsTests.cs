using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class NamedIdsTests {
    // the First Sinner's pins (3) to (7) lay 0.05 units apart in the two games (probe_sinner_pin_ids, NOTES 823)
    [Fact]
    public void The_first_sinners_pins_are_hashed_by_names() => Assert.True(NamedIds.Hashes(EntityType.FirstSinnerPin));

    // every other kind keeps the hash of places that told apart same-named copies (PreMadeIds)
    [Theory]
    [InlineData("SilkFingerBlade")]
    [InlineData("FlowerQueenSpike")]
    public void Other_kinds_keep_the_hash_of_places(string type) =>
        Assert.False(NamedIds.Hashes(System.Enum.Parse<EntityType>(type)));
}
