using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Arena;

[Prototype("arenaGame")]
public sealed partial class ADTArenaGamePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public SpriteSpecifier Icon = SpriteSpecifier.Invalid;

    [DataField]
    public Color Color = Color.FromHex("#3f8fd0");

    [DataField]
    public TimeSpan InstallTime = TimeSpan.FromSeconds(8);

    [DataField]
    public ResPath? Map;

    [DataField]
    public Dictionary<ADTArenaTeam, EntProtoId> Avatars = new();

    [DataField]
    public Dictionary<ADTArenaTeam, ProtoId<StartingGearPrototype>> Gear = new();

    [DataField]
    public ComponentRegistry Rules = new();

    [DataField]
    public List<ADTArenaGameMode> Modes = new();

    [DataField]
    public bool Teamplay = true;

    [DataField]
    public int PerSide = 2;

    [DataField]
    public int WinScore = 5;

    [DataField]
    public TimeSpan RoundDelay = TimeSpan.FromSeconds(2);

    [DataField]
    public EntProtoId? DeathEffect;

    [DataField]
    public Vector2i ViewSize = new(21, 13);

    [DataField]
    public Color AmbientLight = Color.FromHex("#D9D9D9");

    [DataField]
    public SoundSpecifier? ScoreSound = new SoundPathSpecifier("/Audio/ADT/Arena/score.ogg");

    [DataField]
    public SoundSpecifier? RoundStartSound = new SoundPathSpecifier("/Audio/ADT/Arena/round_start.ogg");

    [DataField]
    public SoundSpecifier? VictorySound = new SoundPathSpecifier("/Audio/ADT/Arena/victory.ogg");

    public ComponentRegistry GetRules(int mode)
    {
        return mode >= 0 && mode < Modes.Count ? Modes[mode].Rules : Rules;
    }

    public int GetPerSide(int mode)
    {
        return mode >= 0 && mode < Modes.Count ? Modes[mode].PerSide : PerSide;
    }
}

[DataDefinition]
public sealed partial class ADTArenaGameMode
{
    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public int PerSide = 2;

    [DataField(required: true)]
    public ComponentRegistry Rules = new();
}
