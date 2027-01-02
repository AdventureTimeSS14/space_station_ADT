using System.Numerics;
using Robust.Shared.Physics.Dynamics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Weapons.Ranged.Prediction;

[RegisterComponent]
public sealed partial class ADTClientProjectileComponent : Component
{
    [ViewVariables]
    public Fixture Fixture = default!;

    [ViewVariables]
    public EntityPrototype Prototype = default!;

    [ViewVariables]
    public EntityUid Gun;

    [ViewVariables]
    public EntityUid Parent;

    [ViewVariables]
    public GameTick Tick;

    [ViewVariables]
    public int Number;

    [ViewVariables]
    public int Index;

    [ViewVariables]
    public TimeSpan StartTime;

    [ViewVariables]
    public GameTick StartRealTick;

    [ViewVariables]
    public Vector2 Origin;

    [ViewVariables]
    public Vector2 Velocity;

    [ViewVariables]
    public Vector2 LastPosition;

    [ViewVariables]
    public Angle AngleOffset;

    [ViewVariables]
    public float Radius;

    [ViewVariables]
    public float Damping;

    [ViewVariables]
    public float FlightTime;

    [ViewVariables]
    public bool Confirmed;

    [ViewVariables]
    public bool Stopped;

    [ViewVariables]
    public float StopDistance;

    [ViewVariables]
    public EntityUid? Server;

    [ViewVariables]
    public Vector2 ServerOrigin;

    [ViewVariables]
    public Vector2 ServerVelocity;

    [ViewVariables]
    public Vector2 ServerMapVelocity;

    [ViewVariables]
    public TimeSpan MatchedAt;

    [ViewVariables]
    public bool ServerSpriteVisible;

    [ViewVariables]
    public bool ServerLightEnabled;
}
