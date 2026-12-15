using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class SandArmorComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool OldForm;

    [DataField]
    public string Rsi = "ADT/Heretic/HereticRobes/sand_armor.rsi";

    [DataField]
    public string OldRsi = "ADT/Heretic/HereticRobes/sand_armor_old.rsi";

    [DataField]
    public string HoodRsi = "ADT/Heretic/HereticHoods/sand_hood.rsi";

    [DataField]
    public string OldHoodRsi = "ADT/Heretic/HereticHoods/sand_hood_old.rsi";
}
