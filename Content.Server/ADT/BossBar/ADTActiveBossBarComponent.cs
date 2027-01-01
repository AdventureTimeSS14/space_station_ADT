using Robust.Shared.Player;

namespace Content.Server.ADT.BossBar;

[RegisterComponent, Access(typeof(ADTBossBarSystem))]
public sealed partial class ADTActiveBossBarComponent : Component
{
    [ViewVariables]
    public NetEntity Boss;

    [ViewVariables]
    public HashSet<ICommonSession> Viewers = new();

    [ViewVariables]
    public Dictionary<int, TimeSpan> Marks = new();
}
