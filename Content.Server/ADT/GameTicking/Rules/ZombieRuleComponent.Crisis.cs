using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.AlertLevel;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server.GameTicking.Rules.Components;

public sealed partial class ZombieRuleComponent
{
    [DataField]
    public ProtoId<ADTDiseasePrototype> Disease = "ADTDiseaseZombie";

    [DataField]
    public List<ADTZombieCrisisStage> CrisisStages = new();

    [DataField]
    public LocId CrisisSender = "adt-disease-alert-sender";

    [DataField]
    public LocId ContainedMessage = "adt-zombie-crisis-contained";

    [DataField]
    public LocId SerumReleasedMessage = "adt-zombie-crisis-serum-released";

    [DataField]
    public ProtoId<AlertLevelPrototype> UnlockedAlertLevel = "Violet";

    [DataField]
    public LocId QuarantineReason = "adt-zombie-crisis-shuttle-blocked";

    [DataField]
    public LocId QuarantineLiftedMessage = "adt-zombie-crisis-quarantine-lifted";

    [DataField]
    public float QuarantineLiftFraction = 0.1f;

    [DataField]
    public TimeSpan QuarantineDuration = TimeSpan.FromMinutes(20);

    [ViewVariables]
    public TimeSpan QuarantineEnd;

    [ViewVariables]
    public int CrisisStage;

    [ViewVariables]
    public bool Quarantine;

    [ViewVariables]
    public bool SerumReleased;
}

[DataDefinition]
public sealed partial class ADTZombieCrisisStage
{
    [DataField(required: true)]
    public float Fraction;

    [DataField(required: true)]
    public LocId Message;

    [DataField]
    public ProtoId<AlertLevelPrototype>? AlertLevel;

    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public bool Quarantine;

    [DataField]
    public int RevealComponents;
}
