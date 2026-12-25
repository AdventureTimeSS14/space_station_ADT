using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Inventory;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTRemovedInventorySlotsComponent : Component
{
    [DataField, AutoNetworkedField]
    public HashSet<string> Slots = new();
}
