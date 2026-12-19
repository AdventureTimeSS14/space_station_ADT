using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent]
public sealed partial class ADTArenaDuelRuleComponent : Component
{
    [DataField(required: true)]
    public List<EntProtoId> Weapons = new();

    [ViewVariables]
    public EntProtoId? Weapon;
}

[RegisterComponent]
public sealed partial class ADTArenaRaceRuleComponent : Component
{
    [DataField]
    public int Laps = 3;

    [DataField]
    public int Bots = 2;

    [DataField]
    public EntProtoId BotKart = "ADTArenaKartBot";

    [DataField]
    public SoundSpecifier CheckpointSound = new SoundPathSpecifier("/Audio/ADT/Arena/checkpoint.ogg");

    [DataField]
    public SoundSpecifier LapSound = new SoundPathSpecifier("/Audio/ADT/Arena/lap.ogg");

    [ViewVariables]
    public int Checkpoints;

    [ViewVariables]
    public List<EntityUid> Waypoints = new();

    [ViewVariables]
    public Dictionary<ADTArenaTeam, int> NextCheckpoint = new();

    [ViewVariables]
    public Dictionary<ADTArenaTeam, int> CompletedLaps = new();

    [ViewVariables]
    public Dictionary<ADTArenaTeam, TimeSpan> LapStart = new();

    [ViewVariables]
    public TimeSpan? BestLap;

    [ViewVariables]
    public Dictionary<EntityUid, int> BotNextCheckpoint = new();

    [ViewVariables]
    public Dictionary<EntityUid, int> BotLaps = new();
}
