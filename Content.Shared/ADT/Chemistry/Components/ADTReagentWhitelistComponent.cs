using Content.Shared.Chemistry.Reagent;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Chemistry.Components;

[RegisterComponent]
public sealed partial class ADTReagentWhitelistComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<ReagentPrototype>> Reagents = new();

    [DataField]
    public EntityWhitelist? MachineBlacklist;

    [DataField]
    public LocId Popup = "adt-reagent-whitelist-refused";
}
