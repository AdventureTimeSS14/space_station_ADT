using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Arena.Components;

[Serializable, NetSerializable]
public enum ADTArenaTanksDirection : byte
{
    None,
    Up,
    Down,
    Left,
    Right,
}

[Serializable, NetSerializable]
public enum ADTArenaTanksTile : byte
{
    Empty,
    Brick,
    BrickCracked,
    Steel,
    Water,
    Bush,
    Base,
    BaseDead,
}

[Serializable, NetSerializable]
public enum ADTArenaTanksPhase : byte
{
    Intro,
    Playing,
    StageClear,
    GameOver,
}

[Serializable, NetSerializable]
public record struct ADTArenaTanksTankState(
    int Id,
    int Skin,
    ADTArenaTeam? Team,
    Vector2 Position,
    ADTArenaTanksDirection Facing,
    bool Moving,
    bool Shielded,
    int Sync);

[Serializable, NetSerializable]
public record struct ADTArenaTanksShellState(int Id, int Owner, Vector2 Position, ADTArenaTanksDirection Facing);

[Serializable, NetSerializable]
public record struct ADTArenaTanksBlastState(Vector2 Position, TimeSpan Start, bool Big);

[DataDefinition]
public sealed partial class ADTArenaTanksStage
{
    [DataField(required: true)]
    public List<string> Layout = new();

    [DataField]
    public List<int> Enemies = new();
}

[DataDefinition]
public sealed partial class ADTArenaTanksBot
{
    [DataField]
    public float Speed = 2f;

    [DataField]
    public int Health = 1;

    [DataField]
    public float ShellSpeed = 7f;

    [DataField]
    public TimeSpan FireDelay = TimeSpan.FromSeconds(1.2);

    [DataField]
    public int Points = 100;

    [DataField]
    public Color Color = Color.White;
}

[RegisterComponent]
public sealed partial class ADTArenaTanksRuleComponent : Component
{
    [DataField(required: true)]
    public List<ADTArenaTanksStage> Stages = new();

    [DataField]
    public List<ADTArenaTanksBot> Bots = new();

    [DataField]
    public bool Versus;

    [DataField]
    public int WinRounds = 3;

    [DataField]
    public int Lives = 3;

    [DataField]
    public int MaxEnemiesOnField = 4;

    [DataField]
    public float PlayerSpeed = 3f;

    [DataField]
    public float ShellSpeed = 9f;

    [DataField]
    public TimeSpan PlayerFireDelay = TimeSpan.FromSeconds(0.45);

    [DataField]
    public TimeSpan ThinkDelay = TimeSpan.FromSeconds(0.4);

    [DataField]
    public float HuntBaseChance = 0.4f;

    [DataField]
    public TimeSpan EnemySpawnDelay = TimeSpan.FromSeconds(2.5);

    [DataField]
    public TimeSpan RespawnDelay = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan ShieldTime = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan IntroTime = TimeSpan.FromSeconds(2.5);

    [DataField]
    public TimeSpan StageClearTime = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan GameOverTime = TimeSpan.FromSeconds(5);

    [DataField]
    public SoundSpecifier ShotSound = new SoundPathSpecifier("/Audio/ADT/Arena/tank_shot.ogg");

    [DataField]
    public SoundSpecifier ExplodeSound = new SoundPathSpecifier("/Audio/ADT/Arena/tank_explode.ogg");

    [DataField]
    public SoundSpecifier BrickSound = new SoundPathSpecifier("/Audio/ADT/Arena/brick_hit.ogg");

    [DataField]
    public SoundSpecifier StageSound = new SoundPathSpecifier("/Audio/ADT/Arena/round_start.ogg");

    [DataField]
    public SoundSpecifier GameOverSound = new SoundPathSpecifier("/Audio/ADT/Arena/victory.ogg");
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true, fieldDeltas: true)]
public sealed partial class ADTArenaTanksComponent : Component
{
    [AutoNetworkedField]
    public int Width;

    [AutoNetworkedField]
    public int Height;

    [AutoNetworkedField]
    public List<ADTArenaTanksTile> Tiles = new();

    [AutoNetworkedField]
    public List<ADTArenaTanksTankState> Tanks = new();

    [AutoNetworkedField]
    public List<ADTArenaTanksShellState> Shells = new();

    [AutoNetworkedField]
    public List<ADTArenaTanksBlastState> Blasts = new();

    [AutoNetworkedField]
    public Dictionary<ADTArenaTeam, EntityUid> Players = new();

    [AutoNetworkedField]
    public Dictionary<ADTArenaTeam, int> Lives = new();

    [AutoNetworkedField]
    public Dictionary<ADTArenaTeam, int> Scores = new();

    [AutoNetworkedField]
    public List<Color> BotColors = new();

    [AutoNetworkedField]
    public float PlayerSpeed;

    [AutoNetworkedField]
    public float ShellSpeed;

    [AutoNetworkedField]
    public TimeSpan PlayerFireDelay;

    [AutoNetworkedField]
    public bool Versus;

    [AutoNetworkedField]
    public int WinRounds;

    [AutoNetworkedField]
    public int Stage;

    [AutoNetworkedField]
    public int EnemiesLeft;

    [AutoNetworkedField]
    public ADTArenaTeam? Winner;

    [AutoNetworkedField]
    public ADTArenaTanksPhase Phase;
}
