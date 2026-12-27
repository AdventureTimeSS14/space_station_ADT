using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Arena;

public static class ADTArenaDelta
{
    public const int CommandSize = 5;
    public const int TicRate = 35;
}

[Serializable, NetSerializable]
public sealed class ADTArenaDeltaInputMessage : BoundUserInterfaceMessage
{
    public readonly int Run;
    public readonly int Start;
    public readonly byte[] Commands;

    public ADTArenaDeltaInputMessage(int run, int start, byte[] commands)
    {
        Run = run;
        Start = start;
        Commands = commands;
    }
}

[Serializable, NetSerializable]
public sealed class ADTArenaDeltaClaimMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ADTArenaDeltaRestartMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ADTArenaDeltaInputEvent : EntityEventArgs
{
    public readonly NetEntity Console;
    public readonly int Run;
    public readonly int Start;
    public readonly byte[] Commands;

    public ADTArenaDeltaInputEvent(NetEntity console, int run, int start, byte[] commands)
    {
        Console = console;
        Run = run;
        Start = start;
        Commands = commands;
    }
}

[Serializable, NetSerializable]
public sealed class ADTArenaDeltaSyncRequestEvent : EntityEventArgs
{
    public readonly NetEntity Console;
    public readonly int Run;

    public ADTArenaDeltaSyncRequestEvent(NetEntity console, int run)
    {
        Console = console;
        Run = run;
    }
}
