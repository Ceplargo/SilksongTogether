namespace BossRule;

/// <summary>
/// (0.7.3) A trip by the boatman's boat or the submersible takes every player in the room along (2026-12-25;
/// cutscenes.json's <c>trip</c>). The rider's game tells the state its trip starts at and the place picked; each friend's
/// own boat or submersible script plays the trip from there on its own timers, to the same place.
/// </summary>
internal static class TripRule {
    /// <summary>The state a friend's script leaves by. The row back moves the boat with that game's hero on it, wherever
    /// the hero stands: a friend's leaves by the other trips' fade.</summary>
    public static string OwnState(string told) => told == "Return Call" ? "Fade Down" : told;

    /// <summary>The door the boat lands at (its script sets it in the talk, which a friend never had).</summary>
    public static string BoatDoor(string scene) => scene == "Bay_01" ? "door_arriveAtBay" : "door_arriveByBoat";
}
