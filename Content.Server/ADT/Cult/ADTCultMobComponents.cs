using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Cult;

[RegisterComponent]
public sealed partial class ADTCultServantComponent : Component;

[RegisterComponent]
public sealed partial class ADTCultConstructComponent : Component
{
    [DataField]
    public string SmokeReagent = "ChloralHydrate";

    [DataField]
    public float SmokeAmount = 10;

    [DataField]
    public EntProtoId Smoke = "Smoke";

    [DataField]
    public float MendAmount;

    [DataField]
    public float SeverChance;

    [DataField]
    public TimeSpan RisenConvertDelay = TimeSpan.FromSeconds(5);
}

[RegisterComponent]
public sealed partial class ADTCultBoundComponent : Component
{
    [ViewVariables]
    public EntityUid Portal;

    [DataField]
    public float Range = 7;

    [ViewVariables]
    public TimeSpan ExtendInterval;

    [ViewVariables]
    public TimeSpan NextExtend;

    [ViewVariables]
    public TimeSpan NextPopup;
}

[RegisterComponent]
public sealed partial class ADTCultSoulstoneComponent : Component
{
    [DataField]
    public EntProtoId Shade = "ADTMobCultShade";

    [DataField]
    public string Container = "soul";

    [ViewVariables]
    public EntityUid? Imprinted;
}

[RegisterComponent]
public sealed partial class ADTCultShellComponent : Component
{
    [DataField]
    public List<EntProtoId> Constructs = new()
    {
        "ADTMobConstructJuggernaut",
        "ADTMobConstructWraith",
        "ADTMobConstructArtificer",
        "ADTMobConstructProteon",
    };

    [ViewVariables]
    public EntityUid? Stone;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/constructform.ogg");
}

[RegisterComponent]
public sealed partial class ADTCultPortalComponent : Component
{
    [DataField]
    public Dictionary<EntProtoId, float> Constructs = new();

    [DataField]
    public Dictionary<EntProtoId, float> HolidayConstructs = new();

    [DataField]
    public string Holiday = "Halloween";

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(30);

    [DataField]
    public int Spawns = -1;

    [DataField]
    public bool NeedPylons = true;

    [DataField]
    public bool Bound = true;

    [DataField]
    public TimeSpan ExtendInterval = TimeSpan.FromMinutes(1);

    [DataField]
    public TimeSpan? ActiveTime;

    [ViewVariables]
    public TimeSpan? DisableAt;

    [DataField]
    public float TouchRange = 10;

    [DataField]
    public EntProtoId Pylon = "ADTCultPylon";

    [DataField]
    public float ChargeChance = 0.3f;

    [ViewVariables]
    public TimeSpan NextSpawn;

    [ViewVariables]
    public TimeSpan NextCheck;
}

[RegisterComponent]
public sealed partial class ADTCultStoneComponent : Component
{
    [ViewVariables]
    public bool Capture;

    [ViewVariables]
    public EntityUid? User;

    [ViewVariables]
    public EntityUid? Statue;

    [DataField]
    public float PainDamage = 10;
}

[RegisterComponent]
public sealed partial class ADTCultBladeComponent : Component
{
    [DataField]
    public EntProtoId Action = "ADTActionCultMirrorShield";

    [DataField]
    public EntityUid? ActionEntity;

    [DataField]
    public EntProtoId Shield = "ADTCultMirrorShield";
}

[RegisterComponent]
public sealed partial class ADTCultMirrorShieldComponent : Component;

[RegisterComponent]
public sealed partial class ADTCultBlindfoldComponent : Component
{
    [DataField]
    public TimeSpan Blur = TimeSpan.FromSeconds(30);

    [DataField]
    public EntProtoId Effect = "ADTStatusEffectBlurryVision";
}

[RegisterComponent]
public sealed partial class ADTCultPurgerComponent : Component
{
    [DataField]
    public TimeSpan PurgeTime = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan PurgeParalyze = TimeSpan.FromSeconds(5);

    [DataField]
    public float MistakeBurn = 50;

    [DataField]
    public TimeSpan CleanCooldown = TimeSpan.FromSeconds(5);

    [DataField]
    public float SenseRange = 6;

    [DataField]
    public bool Glow = true;

    [DataField]
    public TimeSpan SenseInterval = TimeSpan.FromSeconds(6);

    [DataField]
    public float HereticDamage = 10;

    [DataField]
    public EntProtoId FallbackWall = "WallSolid";

    [DataField]
    public string FallbackFloor = "FloorSteel";

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/holy.ogg");

    [ViewVariables]
    public TimeSpan NextClean;

    [ViewVariables]
    public TimeSpan NextSense;

    [ViewVariables]
    public bool Sensing;
}

[RegisterComponent]
public sealed partial class ADTCultEminenceComponent : Component
{
    [DataField]
    public TimeSpan CommandCooldown = TimeSpan.FromMinutes(2);

    [DataField]
    public float CommandRange = 4;

    [DataField]
    public float ConvertRange = 4;

    [DataField]
    public float ConvertChance = 1.66f;

    [DataField]
    public float ConvertFalloff = 0.33f;

    [DataField]
    public TimeSpan GhostedDelay = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan DisconnectedDelay = TimeSpan.FromMinutes(5);

    [DataField]
    public SoundSpecifier JumpSound = new SoundPathSpecifier("/Audio/ADT/Cult/magic_missile.ogg");

    [DataField]
    public SoundSpecifier VoiceSound = new SoundPathSpecifier("/Audio/ADT/Cult/eminence_hit.ogg");

    [ViewVariables]
    public TimeSpan? AbandonedSince;

    [DataField]
    public List<string> RemovedEffects = new();

    [DataField]
    public SoundSpecifier CommandSound = new SoundPathSpecifier("/Audio/ADT/Cult/eminence_command.ogg");

    [ViewVariables]
    public TimeSpan NextCommand;

    [ViewVariables]
    public EntityCoordinates? CommandTarget;
}

[RegisterComponent]
public sealed partial class ADTCultSpireComponent : Component
{
    [DataField]
    public EntProtoId Eminence = "ADTMobCultEminence";

    [DataField]
    public EntProtoId Remains = "Ash";

    [DataField]
    public TimeSpan NominationTime = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan PollTime = TimeSpan.FromSeconds(20);

    [DataField]
    public SoundSpecifier HitSound = new SoundPathSpecifier("/Audio/ADT/Cult/eminence_hit.ogg");

    [DataField]
    public SoundSpecifier ReadySound = new SoundPathSpecifier("/Audio/ADT/Cult/eminence_ready.ogg");

    [DataField]
    public SoundSpecifier StopSound = new SoundPathSpecifier("/Audio/ADT/Cult/eminence_stop.ogg");

    [ViewVariables]
    public EntityUid? Nominee;

    [ViewVariables]
    public bool Ghosts;

    [ViewVariables]
    public bool Polling;

    [ViewVariables]
    public TimeSpan EndTime;
}

[RegisterComponent]
public sealed partial class ADTCultNarsieOmenComponent : Component
{
    [ViewVariables]
    public TimeSpan SummonTime;

    [DataField]
    public EntProtoId Prototype = "ADTCultNarsieSpawn";

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/bloodcult_scribe.ogg");
}

[RegisterComponent]
public sealed partial class ADTCultNarsieComponent : Component
{
    [DataField]
    public float Speed = 0.9f;

    [DataField]
    public float ConsumeRange = 5;

    [DataField]
    public float MesmerizeRange = 8;

    [DataField]
    public float MesmerizeChance = 0.25f;

    [DataField]
    public TimeSpan MesmerizeTime = TimeSpan.FromSeconds(3);

    [DataField]
    public float RetargetChance = 0.05f;

    [DataField]
    public float FloorChance = 0.5f;

    [DataField]
    public float WallChance = 0.2f;

    [DataField]
    public float AnomalyChance = 0.02f;

    [DataField]
    public int Portals = 50;

    [DataField]
    public TimeSpan PortalInterval = TimeSpan.FromSeconds(3);

    [DataField]
    public EntProtoId Portal = "ADTCultPortalMassive";

    [DataField]
    public TimeSpan WakeDelay = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan StepInterval = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan ShuttleDelay = TimeSpan.FromSeconds(7);

    [DataField]
    public TimeSpan ShuttleTime = TimeSpan.FromMinutes(3);

    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("ADTCultNarsieVoice");

    [ViewVariables]
    public EntityUid? Target;

    [ViewVariables]
    public TimeSpan NextStep;

    [ViewVariables]
    public TimeSpan NextPortal;

    [ViewVariables]
    public TimeSpan? ShuttleAt;
}
