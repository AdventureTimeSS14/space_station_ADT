using Content.Shared.Body;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Surgery.Components;

[RegisterComponent]
public sealed partial class ADTSurgicalAnatomyComponent : Component
{
    [DataField]
    public bool Boneless;

    [DataField]
    public Dictionary<ProtoId<OrganCategoryPrototype>, ADTOrganCavity> Cavities = new();

    [DataField]
    public Dictionary<ProtoId<OrganCategoryPrototype>, LocId> OrganNames = new();

    [DataField]
    public Dictionary<ProtoId<OrganCategoryPrototype>, int> OrganCounts = new();

    [DataField]
    public bool Closed;

    [DataField]
    public HashSet<ProtoId<OrganCategoryPrototype>> AllowedCategories = new();
}

[Serializable, NetSerializable]
public enum ADTOrganCavity : byte
{
    Head,
    Chest,
    Abdomen,
}
