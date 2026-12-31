using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// Class for a generalizable part of an entity that requires networking for a specific feature.
/// </summary>
internal abstract class EntityComponent {
    /// <summary>
    /// The net client for networking.
    /// </summary>
    private readonly NetClient _netClient;

    /// <summary>
    /// The ID of the entity.
    /// </summary>
    private readonly ushort _entityId;

    /// <summary>
    /// Host-client pair of the game objects of the entity.
    /// </summary>
    protected readonly HostClientPair<GameObject> GameObject;

    /// <summary>
    /// Whether the entity is controlled.
    /// </summary>
    public bool IsControlled { get; set; }

    protected EntityComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject
    ) {
        _netClient = netClient;
        _entityId = entityId;

        GameObject = gameObject;

        IsControlled = true;
    }

    /// <summary>
    /// Send the given <see cref="EntityNetworkData"/>.
    /// </summary>
    /// <param name="data">The data to send.</param>
    protected void SendData(EntityNetworkData data) {
        _netClient.UpdateManager.AddEntityData(_entityId, data);
    }

    /// <summary>
    /// Initializes the entity component when the client user is the scene host.
    /// </summary>
    protected virtual void InitializeHost() {
    }

    /// <summary>
    /// Initializes the entity component when the client user is the scene host with an epoch.
    /// </summary>
    public virtual void InitializeHost(uint sceneHostEpoch) {
        InitializeHost();
    }

    /// <summary>
    /// Initializes the entity component when the client user is a scene client.
    /// </summary>
    private static void InitializeClient() {
    }

    /// <summary>
    /// Initializes the entity component when the client user is a scene client with an epoch.
    /// </summary>
    public virtual void InitializeClient(uint sceneHostEpoch) {
        InitializeClient();
    }

    /// <summary>
    /// Performs periodic update polling for host components.
    /// </summary>
    public virtual void OnUpdate() {
    }

    /// <summary>
    /// Update the entity component with the given data.
    /// </summary>
    /// <param name="data">The data to update with.</param>
    /// <param name="alreadyInSceneUpdate">Whether this data is from an already in scene packet.</param>
    public abstract void Update(EntityNetworkData data, bool alreadyInSceneUpdate);

    /// <summary>
    /// Destroy the entity component.
    /// </summary>
    public abstract void Destroy();
}

/// <summary>
/// Enum for data types.
/// </summary>
[JsonConverter(typeof(StringEnumConverter))]
internal enum EntityComponentType : ushort {
    Fsm = 0,
    Death,
    Invincibility,
    Rotation,
    Collider,
    DamageHero,
    MeshRenderer,
    Velocity,
    GravityScale,
    ZPosition,
    Climber,
    EnemySpawner,
    ChildrenActivation,
    SpriteRenderer,
    ChallengePrompt,
    Music,
    DreamPlatform,
    HazardRespawn,
    Health,
    Thrown,
    AudioLoop,
    /// <summary>(coop) An enemy's layer, kept for a take-over (<see cref="LayerComponent"/>).</summary>
    Layer,
    Flock,
    ChildAnimation,
    /// <summary>(coop) An enemy's children's places within it (<see cref="ChildPlacesComponent"/>).</summary>
    ChildPlaces,
    /// <summary>(coop) An enemy's body box (<see cref="BodyBoxComponent"/>).</summary>
    BodyBox,
    /// <summary>(coop) A walking enemy's alert just played in the scene host's game (<see cref="StartleSound"/>).</summary>
    Startle,
    /// <summary>(coop) A walking enemy's walker fired OnWalking or OnRunning in the scene host's game
    /// (<see cref="WalkEvents"/>).</summary>
    WalkEvent,
    /// <summary>(coop) A bone segment an enemy began or stopped touching in the scene host's game (CopyPresses).</summary>
    BonePress,
    /// <summary>(coop) The scene host's enemy showed its block of a world object's hit (<see cref="BlockedHits"/>).</summary>
    BlockedHit,
    /// <summary>(coop, 0.6 enemies B) A Black Thread enemy began or stopped its extra attack in the scene host's game
    /// (<see cref="ThreadAttack"/>).</summary>
    BlackThreadAttack,

    /// <summary>(coop, 0.6) Another game's copy of a thrown object broke on that game's player
    /// (<see cref="ThrownBreaks"/>).</summary>
    ThrownBreak,

    /// <summary>(coop, 0.6 enemies B, Task 9) A Black Thread enemy turned visibly threaded in the scene host's game
    /// (<see cref="ThreadAttack.ShowOf"/>).</summary>
    BlackThreadShown,

    /// <summary>(coop, 0.7 hits) A prop the scene host's enemy or its throw hit there (<see cref="PropHits"/>).
    /// </summary>
    PropHit,

    /// <summary>(coop, 0.7 sounds A) An enemy's body type, kept for a take-over (<see cref="BodyTypeComponent"/>).
    /// </summary>
    BodyType,

    /// <summary>(coop, 0.7.1 hits) A beat of the Cogwork Dancers' arena (<see cref="DanceBeatComponent"/>).</summary>
    DanceBeat,

    /// <summary>(coop, 0.7.3) Another game's copy hurt that game's player (<see cref="HeroHits"/>).</summary>
    HeroHit,

    /// <summary>(coop, 0.7.4) The scene host's enemy is a new one under the number of the one that died (true), or
    /// another game asks for that (false) (<see cref="CrewRebuild"/>).</summary>
    Anew
}
