using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

// (0.5 enemies B, E6) The Blade Spider Hang's Behaviour resizes its root box with SetBoxColliderConfig (2.0 wide as it
// attacks, 1.3 at rest); without the body box follow its copy kept 1.3 by 1.8 while the scene host's was 2.0 by 1.8
// (Library_09, Library_12, Weave_05b and every other room it is in, both orders)
public class BladeSpiderRegistryTests {
    [Fact]
    public void The_hanging_blade_spiders_copy_follows_its_body_box() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var spider = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == "Blade Spider Hang"));
        Assert.Contains("BodyBox", spider.GetProperty("components").EnumerateArray().Select(e => e.GetString()));
    }
}
