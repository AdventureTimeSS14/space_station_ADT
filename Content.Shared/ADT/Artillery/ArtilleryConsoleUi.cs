// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Adventure Space
// Copyright (c) 2026 AdventureTimeSS14

using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Artillery;

[Serializable, NetSerializable]
public sealed class ArtilleryConsoleBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly List<ArtilleryMapEntry> Maps;
    public readonly MapId SelectedMap;
    public readonly MapCoordinates? Target;
    public readonly TimeSpan CooldownRemaining;
    public readonly bool HasCannon;
    public readonly bool CanFire;
    public readonly bool CanToggle;
    public readonly bool CannonEnabled;
    public readonly float ReceivedPower;
    public readonly float RequiredPower;
    public readonly bool FullyPowered;
    public readonly bool IsCharging;

    public ArtilleryConsoleBoundUserInterfaceState(
        List<ArtilleryMapEntry> maps,
        MapId selectedMap,
        MapCoordinates? target,
        TimeSpan cooldownRemaining,
        bool hasCannon,
        bool canFire,
        bool canToggle,
        bool cannonEnabled,
        float receivedPower,
        float requiredPower,
        bool fullyPowered,
        bool isCharging)
    {
        Maps = maps;
        SelectedMap = selectedMap;
        Target = target;
        CooldownRemaining = cooldownRemaining;
        HasCannon = hasCannon;
        CanFire = canFire;
        CanToggle = canToggle;
        CannonEnabled = cannonEnabled;
        ReceivedPower = receivedPower;
        RequiredPower = requiredPower;
        FullyPowered = fullyPowered;
        IsCharging = isCharging;
    }
}

[Serializable, NetSerializable]
public readonly record struct ArtilleryMapEntry(MapId MapId, string Name, NetEntity? Grid);

[Serializable, NetSerializable]
public sealed class ArtilleryConsoleSelectMapMessage : BoundUserInterfaceMessage
{
    public readonly MapId MapId;

    public ArtilleryConsoleSelectMapMessage(MapId mapId)
    {
        MapId = mapId;
    }
}

[Serializable, NetSerializable]
public sealed class ArtilleryConsoleSelectTargetMessage : BoundUserInterfaceMessage
{
    public readonly MapCoordinates? Target;
    public readonly uint RequestId;

    public ArtilleryConsoleSelectTargetMessage(MapCoordinates? target, uint requestId)
    {
        Target = target;
        RequestId = requestId;
    }
}

[Serializable, NetSerializable]
public sealed class ArtilleryConsoleTargetResultMessage : BoundUserInterfaceMessage
{
    public readonly uint RequestId;
    public readonly MapId SelectedMap;
    public readonly MapCoordinates? Target;

    public ArtilleryConsoleTargetResultMessage(uint requestId, MapId selectedMap, MapCoordinates? target)
    {
        RequestId = requestId;
        SelectedMap = selectedMap;
        Target = target;
    }
}

[Serializable, NetSerializable]
public sealed class ArtilleryConsoleFireMessage : BoundUserInterfaceMessage
{
    public readonly MapCoordinates Target;

    public ArtilleryConsoleFireMessage(MapCoordinates target)
    {
        Target = target;
    }
}

[Serializable, NetSerializable]
public sealed class ArtilleryConsoleToggleMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public enum ArtilleryConsoleUiKey
{
    Key
}

public static class ArtilleryTargetLimits
{
    public const float MaxCoordinate = 50000f;

    public static bool IsInBounds(Vector2 position)
    {
        return float.IsFinite(position.X) &&
               float.IsFinite(position.Y) &&
               MathF.Abs(position.X) <= MaxCoordinate &&
               MathF.Abs(position.Y) <= MaxCoordinate;
    }
}

[ByRefEvent]
public record struct ArtilleryCannonFireEvent(MapCoordinates TargetMapCoords);

