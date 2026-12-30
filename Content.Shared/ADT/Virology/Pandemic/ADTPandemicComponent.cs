using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Virology.Pandemic;

[RegisterComponent]
public sealed partial class ADTPandemicComponent : Component
{
    [DataField]
    public string BeakerSlotId = "beakerSlot";

    [DataField]
    public TimeSpan CultureCooldown = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan VaccineCooldown = TimeSpan.FromSeconds(20);

    [DataField]
    public TimeSpan ScanCooldown = TimeSpan.FromSeconds(30);

    [DataField]
    public FixedPoint2 ScanAmount = 5;

    [DataField]
    public TimeSpan SerumCooldown = TimeSpan.FromSeconds(60);

    [DataField]
    public TimeSpan DispersalDelay = TimeSpan.FromSeconds(60);

    [DataField]
    public EntProtoId DispersalSmoke = "ADTAmbuzolSmoke";

    [DataField]
    public LocId DispersalAnnouncement = "adt-pandemic-dispersal-announcement";

    [DataField]
    public LocId DispersalSender = "adt-pandemic-title";

    [DataField]
    public LocId ReleaseMessage = "adt-pandemic-release-felt";

    [DataField]
    public float DispersalDuration = 30f;

    [DataField]
    public int DispersalSpread = 200;

    [DataField]
    public FixedPoint2 DispersalDose = 8;

    [DataField]
    public SoundSpecifier? DispersalSound = new SoundPathSpecifier("/Audio/Effects/smoke.ogg");

    [ViewVariables]
    public TimeSpan BusyUntil;

    [ViewVariables]
    public ADTDisease? PendingCulture;

    [ViewVariables]
    public string? PendingCultureName;

    [ViewVariables]
    public string? PendingVaccine;

    [ViewVariables]
    public string? PendingVaccineName;

    [ViewVariables]
    public string? PendingScan;

    [ViewVariables]
    public string? PendingScanDna;

    [ViewVariables]
    public ADTDiseaseSerum? PendingSerum;

    [ViewVariables]
    public ADTDiseaseSerum? PendingDispersal;

    [DataField]
    public EntProtoId CultureBottle = "ADTVirusCultureBottle";

    [DataField]
    public EntProtoId VaccineBottle = "ADTVaccineBottle";

    [DataField]
    public EntProtoId FormPaper = "Paper";

    [DataField]
    public SoundSpecifier? ReadySound = new SoundPathSpecifier("/Audio/Machines/chime.ogg");

    [DataField]
    public SoundSpecifier? PrintSound = new SoundPathSpecifier("/Audio/Machines/diagnoser_printing.ogg");

    [DataField]
    public SoundSpecifier? WorkingSound = new SoundPathSpecifier("/Audio/Machines/spinning.ogg");

    [ViewVariables]
    public Entity<AudioComponent>? WorkingSoundEntity;

    [DataField]
    public int SymptomChoices = 3;

    [DataField]
    public int MaxSymptomLevel = 4;

    [ViewVariables]
    public List<ProtoId<ADTSymptomPrototype>> Candidates = new();

    [ViewVariables]
    public int CandidatesForDisease = -1;
}
