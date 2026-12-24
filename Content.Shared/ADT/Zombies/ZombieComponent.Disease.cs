using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.ADT.Zombies;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared.Zombies;

public sealed partial class ZombieComponent
{
    [DataField]
    public ProtoId<ADTDiseasePrototype> Disease = "ADTDiseaseZombie";

    [DataField]
    public EntityWhitelist HandWhitelist = new();

    [DataField]
    public EntProtoId ClassAction = "ADTActionZombieSelectClass";

    [DataField]
    public string ClassInterface = "ADTZombieClassBoundUserInterface";

    [DataField]
    public List<string> CureResetComponents = new()
    {
        "ADTDarkStealth",
        "AutoEmote",
        "Barotrauma",
        "BlockCombatModeInteract",
        "EmoteOnDamage",
        "GhostRole",
        "GhostTakeoverAvailable",
        "HTN",
        "LightDetection",
        "MeleeWeapon",
        "MovementSpeedModifier",
        "NpcFactionMember",
        "Prying",
        "ReplacementAccent",
        "Reproductive",
        "ReproductivePartner",
        "Respirator",
        "Satiation",
        "SentienceTarget",
        "SlowOnDamage",
        "StaminaResistance",
        "Stealth",
        "TemperatureDamage",
        "ZombieJump",
    };

    [ViewVariables]
    public List<EntityUid> ClassActionEntities = new();

    [ViewVariables]
    public ProtoId<ADTZombieClassPrototype>? Class;
}

public sealed partial class IncurableZombieComponent
{
    [DataField]
    public ProtoId<ADTDiseasePrototype> Disease = "ADTDiseaseZombie";

    [DataField]
    public TimeSpan TurnDelay = TimeSpan.FromMinutes(25);

    [DataField]
    public TimeSpan ForcedTurnDelay = TimeSpan.FromMinutes(15);

    [ViewVariables]
    public TimeSpan TurnUnlock;

    [ViewVariables]
    public TimeSpan ForcedTurn;
}
