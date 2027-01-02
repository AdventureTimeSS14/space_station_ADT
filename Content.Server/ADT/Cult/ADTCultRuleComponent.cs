using Content.Server.ADT.Hallucinations;
using Content.Shared.ADT.Cult;
using Content.Shared.ADT.Language;
using Content.Shared.Antag;
using Content.Shared.Maps;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Cult;

[RegisterComponent]
public sealed partial class ADTCultRuleComponent : Component
{
    [DataField]
    public ResPath HeavenMap = new("/Maps/ADT/Cult/heaven.yml");

    [ViewVariables]
    public EntityUid? Heaven;

    [DataField]
    public float Favor = 1000;

    [DataField]
    public float MaxFavor = 10000;

    [DataField]
    public float Piety;

    [DataField]
    public float PietyRatio = 0.1f;

    [ViewVariables]
    public float PassiveGain;

    [ViewVariables]
    public Dictionary<ProtoId<ADTCultAspectPrototype>, int> Aspects = new();

    [ViewVariables]
    public bool SectChosen;

    [ViewVariables]
    public ProtoId<ADTCultSectPrototype>? Sect;

    [ViewVariables]
    public HashSet<ADTCultTech> Techs = new();

    [ViewVariables]
    public HashSet<string> Researching = new();

    [DataField]
    public int MaxRunes = 5;

    [DataField]
    public int MoreRunesBonus = 5;

    [ViewVariables]
    public HashSet<EntityUid> Runes = new();

    [ViewVariables]
    public HashSet<(EntityUid Grid, string Area)> Territory = new();

    [ViewVariables]
    public bool Capturing;

    [ViewVariables]
    public bool ResearchForbidden;

    [ViewVariables]
    public EntityUid? Eminence;

    [ViewVariables]
    public bool Risen;

    [ViewVariables]
    public bool Ascended;

    [ViewVariables]
    public bool NarsieRisen;

    [ViewVariables]
    public HashSet<EntityUid> Minds = new();

    [ViewVariables]
    public HashSet<EntityUid> SacrificedMinds = new();

    [ViewVariables]
    public EntityUid? SacrificeTarget;

    [ViewVariables]
    public Dictionary<ProtoId<ADTCultRitePrototype>, int> RiteCounts = new();

    [ViewVariables]
    public List<EntProtoId> Objectives = new();

    [ViewVariables]
    public bool ObjectivesPicked;

    [ViewVariables]
    public Dictionary<ADTCultObjectiveKind, int> Targets = new();

    [ViewVariables]
    public ProtoId<JobPrototype>? TargetJob;

    [ViewVariables]
    public int AnomaliesDestroyed;

    [DataField]
    public float ObjectiveWeight = 5;

    [DataField]
    public List<EntProtoId> PossibleObjectives = new()
    {
        "ADTCultEscapeObjective",
        "ADTCultConvertObjective",
        "ADTCultSurviveObjective",
        "ADTCultNarsieObjective",
        "ADTCultCaptureObjective",
        "ADTCultJobObjective",
        "ADTCultSacrificeObjective",
    };

    [DataField]
    public EntProtoId NarsieObjective = "ADTCultNarsieObjective";

    [DataField]
    public EntProtoId MindRole = "MindRoleADTCultist";

    [DataField]
    public EntProtoId LeaderMindRole = "MindRoleADTCultLeader";

    [DataField]
    public ProtoId<AntagSpecifierPrototype> Specifier = "ADTCultist";

    [DataField]
    public ProtoId<AntagSpecifierPrototype> LeaderSpecifier = "ADTCultLeader";

    [DataField]
    public ProtoId<LanguagePrototype> Language = "ADTCultCollectiveMind";

    [DataField]
    public ProtoId<NpcFactionPrototype> Faction = "ADTCult";

    [DataField]
    public ProtoId<NpcFactionPrototype> CrewFaction = "NanoTrasen";

    [DataField]
    public List<EntProtoId> StartingItems = new()
    {
        "ADTCultTome",
        "ADTCultStone",
    };

    [DataField]
    public List<EntProtoId> Walls = new()
    {
        "ADTWallCult",
        "ADTWallCultRuned",
        "ADTWallCultRunedAnimated",
    };

    [DataField]
    public List<ProtoId<ContentTileDefinition>> Floors = new()
    {
        "ADTCultFloor",
        "ADTCultFloorLava",
    };

    [DataField]
    public EntProtoId Door = "ADTCultDoor";

    [DataField]
    public List<EntProtoId> Anomalies = new()
    {
        "ADTCultAnomalySpace",
        "ADTCultAnomalyTime",
        "ADTCultAnomalyOrb",
        "ADTCultAnomalyShell",
    };

    [DataField]
    public int MaxAnomalies = 12;

    [DataField]
    public int AnomalyLimit = 120;

    [DataField]
    public TimeSpan TickInterval = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan LeaderGrace = TimeSpan.FromMinutes(1);

    [ViewVariables]
    public TimeSpan? LeaderMissingSince;

    [ViewVariables]
    public float PrayerBonus;

    [DataField]
    public TimeSpan AnomalyDelay = TimeSpan.FromMinutes(10);

    [DataField]
    public TimeSpan SpookDelay = TimeSpan.FromSeconds(20);

    [ViewVariables]
    public TimeSpan NextTick;

    [ViewVariables]
    public TimeSpan NextAnomalies;

    [ViewVariables]
    public TimeSpan NextSpook;

    [DataField]
    public float RisenRatio = 0.25f;

    [DataField]
    public float AscendedRatio = 0.4f;

    [DataField]
    public Color EyeColor = Color.FromHex("#ff0000");

    [DataField]
    public Color MessageColor = Color.FromHex("#a10808");

    [DataField]
    public SoundSpecifier GreetingSound = new SoundPathSpecifier("/Audio/ADT/Cult/cultist_alert.ogg");

    [DataField]
    public SoundSpecifier RisenSound = new SoundPathSpecifier("/Audio/ADT/Cult/bloodcult_eyes.ogg");

    [DataField]
    public SoundSpecifier AscendedSound = new SoundPathSpecifier("/Audio/ADT/Cult/bloodcult_halos.ogg");

    [DataField]
    public EntProtoId SparksEffect = "ADTEffectCultSparks";

    [DataField]
    public EntProtoId BloodOutEffect = "ADTEffectCultBloodOut";

    [DataField]
    public EntProtoId BloodInEffect = "ADTEffectCultBloodIn";

    [DataField]
    public SoundSpecifier TeleportOutSound = new SoundPathSpecifier("/Audio/ADT/Cult/teleport_diss.ogg");

    [DataField]
    public SoundSpecifier TeleportInSound = new SoundPathSpecifier("/Audio/ADT/Cult/teleport_app.ogg");

    [DataField]
    public EntProtoId ScribeAction = "ADTActionCultScribeRune";

    [DataField]
    public string DismantledFloor = "Plating";

    [DataField]
    public float AltarDistance = 70;

    [DataField]
    public int MinAreaTiles = 40;

    [DataField]
    public float SpookDamageScale = 0.5f;

    [DataField]
    public int HumanPhrases = 8;

    [DataField]
    public List<SoundSpecifier> SpookSounds = new()
    {
        new SoundCollectionSpecifier("Explosion"),
        new SoundCollectionSpecifier("sparks"),
        new SoundCollectionSpecifier("FemaleScreams"),
        new SoundCollectionSpecifier("MaleScreams"),
        new SoundCollectionSpecifier("GlassBreak"),
        new SoundCollectionSpecifier("ADTCultHorror"),
    };

    [DataField]
    public SoundSpecifier CaptureAnnouncementSound = new SoundPathSpecifier("/Audio/ADT/Announcements/spanomalies.ogg");

    [DataField]
    public SoundSpecifier NarsieAnnouncementSound = new SoundPathSpecifier("/Audio/ADT/Cult/portal.ogg");

    [DataField]
    public ProtoId<HallucinationsPackPrototype> Hallucinations = "ADTCultHeavenPack";

    [DataField]
    public float HallucinationsTime = 180;

    [DataField]
    public EntProtoId MemorizeAction = "ADTActionCultMemorizeRune";
}

public enum ADTCultObjectiveKind : byte
{
    Escape,
    Convert,
    Survive,
    Narsie,
    Capture,
    Job,
    Sacrifice,
}

[RegisterComponent]
public sealed partial class ADTCultObjectiveComponent : Component
{
    [DataField(required: true)]
    public ADTCultObjectiveKind Kind;

    [DataField]
    public float Weight = 1f;

    [DataField]
    public float PlayerRatio;

    [DataField]
    public int Min;

    [DataField]
    public int Extra;

    [DataField(required: true)]
    public LocId Title;

    [DataField]
    public LocId? Description;
}

[RegisterComponent]
public sealed partial class ADTCultistRoleComponent : BaseMindRoleComponent;

[RegisterComponent]
public sealed partial class ADTCultMemberDataComponent : Component
{
    [ViewVariables]
    public Color? EyeColor;

    [ViewVariables]
    public EntityUid? MemorizeAction;

    [ViewVariables]
    public EntityUid? ScribeAction;

    [ViewVariables]
    public string? MemorizedRune;

    [ViewVariables]
    public bool RemovedCrewFaction;

    [ViewVariables]
    public EntityCoordinates? SummonSource;

    [ViewVariables]
    public float SummonCost;

    [ViewVariables]
    public TimeSpan NextRune;

    [ViewVariables]
    public TimeSpan NextBuild;

    [ViewVariables]
    public TimeSpan NextDismantle;
}
