using SSMP.Game.Client;
using Xunit;

public class RangeShapeTests {
    [Theory]
    [InlineData(true, 0f, true)]
    [InlineData(true, 90f, true)]
    [InlineData(true, -90f, true)]
    [InlineData(true, 359.995f, true)]
    [InlineData(true, 30f, false)]        // a turned box: its bounds are larger than it
    [InlineData(false, 0f, false)]        // Moorwing's Escape Range: two PolygonCollider2Ds (Greymoor_05)
    public void Only_a_box_on_the_axes_is_its_own_bounds(bool isBox, float angleZ, bool expected) =>
        Assert.Equal(expected, RangeShape.IsPlainBox(isBox, angleZ));
}
