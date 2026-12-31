using Content.Shared.Body;
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Body.OrganHealth;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class OrganFunctionsComponent : Component
{
    [ViewVariables]
    public HashSet<ProtoId<OrganCategoryPrototype>> ExpectedCategories = new();

    [ViewVariables, AutoNetworkedField]
    public bool Blind;

    [ViewVariables, AutoNetworkedField]
    public float Blur;

    [ViewVariables, AutoNetworkedField]
    public bool Mute;

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? HeartAttackStart;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan HeartAttackSuppressedUntil;

    [ViewVariables]
    public TimeSpan LiverDamagedTime;

    [DataField]
    public float FailingLiverPoison = 2f;

    [DataField]
    public TimeSpan CirrhosisDelay = TimeSpan.FromSeconds(200);

    [DataField]
    public float CirrhosisPoison = 0.5f;

    [DataField]
    public float CirrhosisLiverDamage = 0.1f;

    [DataField]
    public bool NaturalDetox;

    [DataField]
    public float LiverDetox = 0.2f;

    [DataField]
    public float LiverActiveDetox = 0.4f;

    [DataField]
    public float LiverActiveDetoxThreshold = 40f;

    [DataField]
    public float LiverOverwhelmedThreshold = 80f;

    [DataField]
    public float KidneyPoisonPerReagent = 0.5f;

    [DataField]
    public float KidneyMaxPoison = 2f;

    [DataField]
    public HashSet<ProtoId<ReagentPrototype>> KidneySafeReagents = new()
    {
        "Charcoal",
        "ADTMitocholide",
        "ADTCyclosporine",
        "Omnizine",
        "ADTSalbutamol",
        "ADTPerfluorodecalin",
        "Oculine",
        "Mannitol",
    };

    [ViewVariables]
    public List<TimeSpan> DefibrillatorZaps = new();
}
