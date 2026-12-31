using System.Linq;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Gravity;
using Content.Shared.Movement.Systems;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiEffectsSystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;

    private readonly Dictionary<EntityUid, Dictionary<AiModifier, float>> _borgPrograms = new();
    private readonly Dictionary<EntityUid, float> _borgCompute = new();
    private HashSet<AiModifier>? _borgModifiers;

    internal float BorgCompute(EntityUid grid) => _borgCompute.GetValueOrDefault(grid);

    public void RefreshBorgPrograms()
    {
        _borgPrograms.Clear();
        var brains = EntityQueryEnumerator<StationAiProjectsComponent>();
        while (brains.MoveNext(out var brain, out var data))
        {
            if (!data.Connected || !_projects.TryGetGrid(brain, out var grid))
                continue;

            _borgModifiers ??= data.Catalog.Values
                .Where(def => def.Branch == AiProjectBranch.Borg)
                .SelectMany(def => def.Modifiers.Keys).ToHashSet();
            foreach (var kind in _borgModifiers)
            {
                var value = data.Modifier(kind);
                if (value <= 0)
                    continue;

                if (!_borgPrograms.TryGetValue(grid, out var programs))
                    _borgPrograms[grid] = programs = new();
                programs[kind] = MathF.Max(value, programs.GetValueOrDefault(kind));
            }
        }

        UpdateLinkedBorgs();
    }

    internal void UpdateLinkedBorgs()
    {
        _borgCompute.Clear();
        if (_borgPrograms.Count == 0 && Count<StationAiBorgProgramsComponent>() == 0)
            return;

        var borgs = EntityQueryEnumerator<BorgChassisComponent, TransformComponent>();
        while (borgs.MoveNext(out var borg, out var chassis, out var transform))
        {
            if (transform.GridUid is not { } grid || !_borgPrograms.TryGetValue(grid, out var programs) ||
                !_remote.CanReceiveBorgPrograms(borg))
            {
                if (!RemComp<StationAiBorgProgramsComponent>(borg))
                    continue;
                UpdateBorgExtensions((borg, chassis));
                RefreshBorgStats(borg);
                continue;
            }

            if (chassis.Active && programs.TryGetValue(AiModifier.BorgCompute, out var compute))
                _borgCompute[grid] = _borgCompute.GetValueOrDefault(grid) + compute;

            var current = EnsureComp<StationAiBorgProgramsComponent>(borg);
            var reserve = programs.TryGetValue(AiModifier.BorgReserveThreshold, out var threshold) &&
                (!_cells.TryGetBatteryFromSlot(borg, out var cell) || _battery.GetChargeLevel(cell.Value.AsNullable()) < threshold);
            var changed = !current.Modifiers.DictionaryEquals(programs);
            UpdateBorgExtensions((borg, chassis), programs);
            if (!changed && current.LowCharge == reserve)
                continue;

            if (changed)
                current.Modifiers = new(programs);
            current.LowCharge = reserve;
            Dirty(borg, current);
            RefreshBorgStats(borg);
        }
    }

    private void RefreshBorgStats(EntityUid borg)
    {
        _movement.RefreshMovementSpeedModifiers(borg);
        _gravity.RefreshWeightless(borg);
        if (_cells.TryGetBatteryFromSlot(borg, out var cell))
            _battery.RefreshChargeRate(cell.Value.AsNullable());
    }
}
