using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Shuttles;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTSafeZonesComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public List<ADTSafeZone> Zones = new();
}

[Serializable, NetSerializable]
public readonly record struct ADTSafeZone(Vector2 Position, float Radius);
