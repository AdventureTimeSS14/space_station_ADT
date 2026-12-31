using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

public static class StationAiOverclock
{
    public const byte Precision = 2;
    public const float SpeedStep = 0.1f;
    public const float MultiplierStep = 0.05f;
    public const float MinSpeed = 0.1f;
    public const float MaxSpeed = 10f;
    public const float MinMultiplier = 0.5f;
    public const float MaxMultiplier = 3.5f;

    public static bool IsValidSpeed(float value) => value is >= MinSpeed and <= MaxSpeed;
    public static bool IsValidMultiplier(float value) => value is >= MinMultiplier and <= MaxMultiplier;
}

[Serializable, NetSerializable]
public enum StationAiOverclockUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum StationAiOverclockResult : byte
{
    Stable,
    ExcessPower,
    ExcessSpeed,
}

[Serializable, NetSerializable]
public readonly record struct StationAiOverclockAttempt(float Speed, float Multiplier, StationAiOverclockResult Result);

[Serializable, NetSerializable]
public sealed class StationAiOverclockState : BoundUserInterfaceState
{
    public float TestSeconds;
    public NetEntity? Cpu;
    public float Speed;
    public float Multiplier;
    public float BasePower;
    public bool Running;
    public StationAiOverclockAttempt[] History = [];
}

[Serializable, NetSerializable]
public sealed class StationAiOverclockMessage(NetEntity cpu, float speed, float multiplier, bool cancel)
    : BoundUserInterfaceMessage
{
    public readonly NetEntity Cpu = cpu;
    public readonly float Speed = speed;
    public readonly float Multiplier = multiplier;
    public readonly bool Cancel = cancel;
}
