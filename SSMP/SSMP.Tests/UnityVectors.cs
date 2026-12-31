// Unity's two vectors as SSMP.Math converts to and from them, so the packet files compile here without the game.
namespace UnityEngine;

public record struct Vector2(float x, float y);

public record struct Vector3(float x, float y, float z);

public class GameObject;
