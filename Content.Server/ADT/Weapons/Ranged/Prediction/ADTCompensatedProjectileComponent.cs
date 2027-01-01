using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Physics.Dynamics;

namespace Content.Server.ADT.Weapons.Ranged.Prediction;

[RegisterComponent]
public sealed partial class ADTCompensatedProjectileComponent : Component
{
    [ViewVariables]
    public Fixture Fixture = default!;

    [ViewVariables]
    public EntityUid? Shooter;

    [ViewVariables]
    public int Lag;

    [ViewVariables]
    public float Radius;

    [ViewVariables]
    public EntityCoordinates Origin;

    [ViewVariables]
    public EntityCoordinates LastPosition;

    [ViewVariables]
    public EntityCoordinates Resume;

    [ViewVariables]
    public Vector2 PlacedVelocity;

    [ViewVariables]
    public EntityUid? Placed;

    [ViewVariables]
    public bool Finished;

    [ViewVariables]
    public readonly HashSet<EntityUid> Hit = new();
}
