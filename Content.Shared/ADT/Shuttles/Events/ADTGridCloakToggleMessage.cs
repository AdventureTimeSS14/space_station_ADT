using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Shuttles.Events;

[Serializable, NetSerializable]
public sealed class ADTGridCloakToggleMessage(bool enabled) : BoundUserInterfaceMessage
{
    public readonly bool Enabled = enabled;
}
