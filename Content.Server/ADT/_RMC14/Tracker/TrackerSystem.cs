// SPDX-License-Identifier: MIT
// Copyright (c) 2026 RMC-14, https://github.com/RMC-14/RMC-14

using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Server.GameObjects;

namespace Content.Server._RMC14.Tracker;

public sealed partial class TrackerSystem : EntitySystem
{
    [Dependency] private SharedMoverController _mover = default!;
    [Dependency] private TransformSystem _transform = default!;

    public const short OffSeverity = 0;
    public const short CenterSeverity = 1;

    private static readonly Dictionary<Direction, short> AlertSeverity = new()
    {
        { Direction.South, 2 },
        { Direction.SouthEast, 3 },
        { Direction.East, 4 },
        { Direction.NorthEast, 5 },
        { Direction.North, 6 },
        { Direction.NorthWest, 7 },
        { Direction.West, 8 },
        { Direction.SouthWest, 9 },
    };

    public short GetAlertSeverity(EntityUid uid, EntityUid? target)
    {
        if (target is not { } tracked || TerminatingOrDeleted(tracked))
            return OffSeverity;

        var position = _transform.GetMapCoordinates(uid);
        var trackedPosition = _transform.GetMapCoordinates(tracked);
        if (position.MapId != trackedPosition.MapId)
            return OffSeverity;

        var vector = trackedPosition.Position - position.Position;
        if (vector.Length() < 1)
            return CenterSeverity;

        if (TryComp<InputMoverComponent>(uid, out var mover))
            vector = (-_mover.GetParentGridAngle(mover)).RotateVec(vector);

        return AlertSeverity.GetValueOrDefault(vector.ToWorldAngle().GetDir(), CenterSeverity);
    }
}
