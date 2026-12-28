namespace SSMP.Animation.Effects;

/// <summary>(coop, 0.7.3) Which of a swimming hero's two loops sounds, by the clip she shows (HeroWaterController: a
/// stroke while she swims, a faster one while she sprints on; neither while she floats).</summary>
internal static class SwimStrokes {
    public enum Loop { None, Stroke, Sprint }

    public static Loop Of(string? clip) => clip switch {
        "Surface IdleToSwim" or "Surface TurnToSwim" or "Spa Surface IdleToSwim" or "Spa Surface TurnToSwim" => Loop.Stroke,
        "Swim Dash" or "Swim Dash Turn" => Loop.Sprint,
        _ => Loop.None
    };
}
