using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Components.Moon;

public abstract partial class BaseMoonReleaseOnDamageComponent : Component
{
    [DataField]
    public float DamageSustained;

    [DataField]
    public float ReleaseThreshold = 50f;

    [DataField(required: true)]
    public EntProtoId Status;

    [DataField]
    public LocId? ReleasePopup;
}
