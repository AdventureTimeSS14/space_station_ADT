using System.Numerics;

namespace Content.Server.ADT.SpaceWhale;

[RegisterComponent]
public sealed partial class ADTShuttleShoveComponent : Component
{
    [ViewVariables]
    public Vector2 Velocity;

    [ViewVariables]
    public float TimeLeft;
}
