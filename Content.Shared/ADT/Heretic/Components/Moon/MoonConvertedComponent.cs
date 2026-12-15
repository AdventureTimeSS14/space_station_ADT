using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent]
public sealed partial class MoonConvertedComponent : BaseMoonReleaseOnDamageComponent
{
    [DataField]
    public EntProtoId MuteStatus = "StatusEffectMuted";
}
