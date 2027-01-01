//

using Robust.Shared.GameStates;

namespace Content.Shared.Heretic;

[RegisterComponent, NetworkedComponent]
public sealed partial class HereticMagicItemComponent : Component
{
    [DataField]
    public bool BlockNonHereticPickup;
}