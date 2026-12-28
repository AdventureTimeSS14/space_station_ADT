using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Cargo.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTCargoOrderConsoleComponent : Component;

[Serializable, NetSerializable]
public enum ADTCargoOrderConsoleUiKey : byte
{
    Key,
}
