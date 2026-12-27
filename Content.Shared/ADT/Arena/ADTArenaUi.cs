using System.Numerics;
using Content.Shared.ADT.Arena.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Arena;

[Serializable, NetSerializable]
public sealed class ADTArenaLaunchMessage : BoundUserInterfaceMessage
{
    public readonly ProtoId<ADTArenaGamePrototype> Game;
    public readonly int Mode;

    public ADTArenaLaunchMessage(ProtoId<ADTArenaGamePrototype> game, int mode)
    {
        Game = game;
        Mode = mode;
    }
}

[Serializable, NetSerializable]
public sealed class ADTArenaStopMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ADTArenaLeaveMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ADTArenaAlertMessage : BoundUserInterfaceMessage
{
    public readonly string Text;

    public ADTArenaAlertMessage(string text)
    {
        Text = text;
    }
}

[Serializable, NetSerializable]
public sealed class ADTArenaTanksInputMessage : BoundUserInterfaceMessage
{
    public readonly Vector2 Position;
    public readonly ADTArenaTanksDirection Facing;
    public readonly bool Moving;
    public readonly bool Fire;
    public readonly int Sync;

    public ADTArenaTanksInputMessage(Vector2 position, ADTArenaTanksDirection facing, bool moving, bool fire, int sync)
    {
        Position = position;
        Facing = facing;
        Moving = moving;
        Fire = fire;
        Sync = sync;
    }
}
