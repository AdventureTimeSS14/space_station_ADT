using Content.Shared.Body;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.HWAnomCoreLootbox;

[RegisterComponent, Access(typeof(HWAnomCoreLootboxSystem))]
public sealed partial class HWAnomCoreLootboxComponent : Component
{
    [DataField]
    public TimeSpan ReadTime = TimeSpan.FromSeconds(3);

    [DataField]
    public SoundSpecifier ReadSound = new SoundPathSpecifier("/Audio/ADT/Entities/paper_drop.ogg");

    [DataField]
    public LocId NothingPopup = "hw-anom-book-nothing";

    [DataField(required: true)]
    public List<HWAnomCoreLootboxOutcome> Outcomes = new();
}

[DataDefinition]
public sealed partial class HWAnomCoreLootboxOutcome
{
    [DataField]
    public float Weight = 1f;

    [DataField(required: true)]
    public LocId Popup;

    [DataField]
    public LocId? OthersPopup;

    [DataField]
    public EntityWhitelist? Blacklist;

    [DataField]
    public ComponentRegistry Components = new();

    [DataField]
    public EntProtoId? StatusEffect;

    [DataField]
    public TimeSpan? Duration;

    [DataField]
    public HashSet<ProtoId<OrganCategoryPrototype>> LostOrgans = new();
}
