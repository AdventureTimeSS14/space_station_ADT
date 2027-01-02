using Content.Shared.ADT.Conjurer;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Polymorph;
using Content.Shared.Roles.Components;
using Content.Shared.StatusIcon;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Devil;

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTDevilRoleComponent : BaseMindRoleComponent
{
    [DataField]
    public EntProtoId ContractAction = "ADTActionDevilContract";

    [DataField]
    public EntProtoId DisguiseAction = "ADTActionDevilDisguise";

    [DataField]
    public EntProtoId PhaseAction = "ADTActionDevilPhase";

    [DataField]
    public EntProtoId SightAction = "ADTActionDevilSight";

    [DataField]
    public EntProtoId HearingAction = "ADTActionDevilHearing";

    [DataField]
    public int StartingSouls = 1;

    [DataField]
    public SoundSpecifier BriefingSound = new SoundPathSpecifier("/Audio/Ambience/Antag/traitor_start.ogg", AudioParams.Default.WithVolume(-8f));

    [DataField]
    public ProtoId<PolymorphPrototype> JauntPolymorph = "Jaunt";

    [DataField]
    public EntProtoId JauntEntity = "ADTDevilJaunt";

    [DataField]
    public int PhaseDuration = 3;

    [DataField]
    public TimeSpan PhaseCooldown = TimeSpan.FromSeconds(50);

    [DataField]
    public int RebirthDuration = 10;

    [DataField]
    public EntProtoId RebirthFallback = "MobHuman";

    [DataField]
    public TimeSpan DisguiseCooldown = TimeSpan.FromMinutes(2);

    [DataField]
    public EntProtoId DisguiseIdCard = "ADTDevilImitationId";

    [DataField]
    public EntProtoId DisguisePda = "ADTDevilImitationPda";

    [DataField]
    public float SpiritRange = 2f;

    [DataField]
    public float ContractRange = 2f;

    [DataField]
    public TimeSpan SoulClaimDelay = TimeSpan.FromSeconds(6.66);

    [DataField]
    public EntProtoId ContractPaper = "ADTDevilContractPaper";

    [DataField]
    public EntProtoId ContractPuff = "ADTDevilContractPuff";

    [DataField]
    public EntProtoId ContractFlare = "ADTDevilContractFlare";

    [DataField]
    public SoundSpecifier ContractBurnSound = new SoundPathSpecifier("/Audio/Effects/fire.ogg", AudioParams.Default.WithVolume(-11f));

    [DataField]
    public SoundSpecifier ContractSuddenSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg", AudioParams.Default.WithVolume(-14f));

    [DataField]
    public string TestPreset = "Sandbox";

    [DataField]
    public ProtoId<ConjurerFilterPrototype> ItemSafety = "ADTConjurerSafety";

    [DataField]
    public List<ProtoId<ConjurerFilterPrototype>> ItemFilters = new();

    [DataField]
    public float ItemBaseCost = 0.1f;

    [DataField]
    public float ItemCostPerPrice = 0.002f;

    [DataField]
    public float ItemMaxCost = 50f;

    [DataField]
    public EntProtoId MouseForm = "MobMouse";

    [DataField]
    public EntProtoId LizardForm = "MobLizard";

    [DataField]
    public EntProtoId MuteStatus = "ADTDevilContractMute";

    [DataField]
    public EntProtoId HasteStatus = "ADTDevilContractHaste";

    [DataField]
    public EntProtoId SlowStatus = "ADTDevilContractSlow";

    [DataField]
    public EntProtoId WalkStatus = "ADTDevilContractWalk";

    [DataField]
    public EntProtoId SprintStatus = "ADTDevilContractSprint";
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTDevilStatusComponent : Component
{
    [DataField]
    public ProtoId<FactionIconPrototype> StatusIcon = "ADTDevilFaction";

    [ViewVariables]
    public List<EntityUid> Actions = new();

    [ViewVariables]
    public bool AddedUnholyReaction;

    [ViewVariables]
    public bool AddedUniversalLanguage;

    [ViewVariables]
    public bool AddedAntagVision;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTDevilResourcesComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [DataField]
    public ProtoId<AlertPrototype> SoulsAlert = "ADTDevilSouls";

    [DataField, AutoNetworkedField]
    public int Souls;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTDevilSoulSoldComponent : Component
{
    [DataField]
    public ProtoId<FactionIconPrototype> StatusIcon = "ADTDevilSoldSoul";

    [ViewVariables]
    public EntityUid Contract;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTDevilBodyAdaptationComponent : Component
{
    [DataField, AutoNetworkedField]
    public Dictionary<DevilBodyChangeKind, float> Multipliers = new();

    [ViewVariables]
    public Dictionary<DevilBodyChangeKind, TimeSpan> Expiry = new();
}

public sealed partial class ADTDevilContractActionEvent : EntityTargetActionEvent;

public sealed partial class ADTDevilDisguiseActionEvent : InstantActionEvent;

public sealed partial class ADTDevilPhaseActionEvent : InstantActionEvent;

public sealed partial class ADTDevilSightActionEvent : InstantActionEvent;

public sealed partial class ADTDevilHearingActionEvent : InstantActionEvent;
