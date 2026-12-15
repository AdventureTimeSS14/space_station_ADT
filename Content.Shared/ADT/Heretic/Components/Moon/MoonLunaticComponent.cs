using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MoonLunaticComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Master;

    [DataField]
    public EntProtoId ConvertStatus = "MoonConvertedStatusEffect";

    [DataField]
    public TimeSpan ConvertTime = TimeSpan.FromHours(1);

    [DataField]
    public List<EntProtoId> Actions = new()
    {
        "ActionHereticMoonlightEcho",
        "ActionHereticTouchOfMadness",
    };

    [DataField]
    public EntProtoId? Gift = "HereticMoonAmulet";

    [DataField]
    public int Hallucinations = 3;

    [DataField]
    public float HallucinationTime = 20f;
}
