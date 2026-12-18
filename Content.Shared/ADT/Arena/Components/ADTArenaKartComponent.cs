using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class ADTArenaKartComponent : Component
{
    [DataField]
    public float MaxSpeed = 7f;

    [DataField]
    public float ReverseSpeed = 3f;

    [DataField]
    public float Acceleration = 6f;

    [DataField]
    public float Braking = 14f;

    [DataField]
    public float Drag = 4f;

    [DataField]
    public float TurnSpeed = 200f;

    [DataField]
    public float GripSpeed = 2.5f;

    [DataField]
    public Vector2 HalfExtents = new(0.2f, 0.37f);

    [DataField]
    public float Restitution = 0.6f;

    [DataField]
    public float HitSpin = 120f;

    [DataField]
    public float SpinDecay = 4f;

    [DataField]
    public float BumpDecay = 5f;

    [DataField]
    public float WallSlowdown = 0.65f;

    [DataField]
    public float WallSteer = 90f;

    [DataField]
    public float BoostMultiplier = 1.5f;

    [DataField]
    public List<string> OffroadTiles = new();

    [DataField]
    public float OffroadLimit = 0.55f;

    [DataField]
    public SoundSpecifier BumpSound = new SoundPathSpecifier("/Audio/ADT/Arena/kick.ogg");

    [DataField]
    public TimeSpan BumpCooldown = TimeSpan.FromSeconds(0.3);

    [DataField, AutoNetworkedField]
    public float Speed;

    [DataField, AutoNetworkedField]
    public Vector2 Knockback;

    [DataField, AutoNetworkedField]
    public float Spin;

    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan BoostUntil;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextBump;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTArenaKartObstacleComponent : Component
{
    [DataField]
    public float SpeedFactor = 0.75f;

    [DataField]
    public float Kick = 0.6f;

    [DataField]
    public float KickSpin = 12f;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTArenaKartPadComponent : Component
{
    [DataField]
    public TimeSpan Boost = TimeSpan.Zero;

    [DataField]
    public float Spin;

    [DataField]
    public float SpeedFactor = 1f;
}

[RegisterComponent]
public sealed partial class ADTArenaKartBotComponent : Component
{
    [DataField]
    public float SpeedScale = 0.85f;

    [DataField]
    public float ArriveDistance = 1.6f;

    [DataField]
    public TimeSpan StuckTime = TimeSpan.FromSeconds(1.2);

    [DataField]
    public TimeSpan ReverseTime = TimeSpan.FromSeconds(0.8);

    [ViewVariables]
    public EntityUid? Console;

    [ViewVariables]
    public int Waypoint;

    [ViewVariables]
    public float Throttle;

    [ViewVariables]
    public float Steer;

    [ViewVariables]
    public TimeSpan StuckSince;

    [ViewVariables]
    public TimeSpan ReverseUntil;
}

[RegisterComponent]
public sealed partial class ADTArenaRaceWaypointComponent : Component
{
    [DataField(required: true)]
    public int Index;
}

[RegisterComponent]
public sealed partial class ADTArenaBotSpawnPointComponent : Component;
