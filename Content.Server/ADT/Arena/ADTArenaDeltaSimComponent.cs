using Robust.Shared.Player;

namespace Content.Server.ADT.Arena;

[RegisterComponent]
public sealed partial class ADTArenaDeltaSimComponent : Component
{
    [ViewVariables]
    public List<byte> Log = new();

    [ViewVariables]
    public TimeSpan RunStart;

    [ViewVariables]
    public readonly HashSet<ICommonSession> Watchers = new();
}
