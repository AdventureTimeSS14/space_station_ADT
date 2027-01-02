using Content.Server.Power.Components;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Power;
using Content.Shared.Silicons.StationAi;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiEffectsSystem
{
    private void OnPowerScan(Entity<StationAiBrainComponent> ent, ref StationAiPowerScanEvent args)
    {
        if (args.Handled)
            return;

        if (PowerReport(ent, args.Target) is not { } report)
        {
            _popup.PopupEntity(Loc.GetString("adt-ai-telemetry-unavailable"), ent, ent);
            return;
        }

        SendTelemetry(ent, report);
        args.Handled = true;
    }

    internal string? PowerReport(EntityUid brain, EntityUid target)
    {
        if (!_projects.IsRunning(brain, AiProjectId.ScanBlackouts) || !CanExamine(brain, target))
            return null;

        var targetTransform = Transform(target);
        var range = Comp<StationAiProjectsComponent>(brain).Modifier(AiModifier.ScanBlackouts);
        var origin = _transform.GetMapCoordinates(targetTransform);
        var tiles = new HashSet<Vector2i>();
        if (!_ai.GetCameraView(brain, targetTransform.Coordinates, range, tiles) ||
            !tiles.Contains(_transform.GetGridOrMapTilePosition(target)))
            return null;

        var unpowered = 0;
        var batteries = 0;
        var lowest = 1f;
        var load = 0f;
        var supplied = 0f;
        var hv = 0;
        var mv = 0;
        var lv = 0;
        foreach (var uid in _lookup.GetEntitiesInRange(origin, range, LookupFlags.Uncontained))
        {
            if (!InProgramRange(targetTransform, uid, range) || !tiles.Contains(_transform.GetGridOrMapTilePosition(uid)) ||
                !CanExamine(brain, uid))
                continue;

            if (TryComp<ApcPowerReceiverComponent>(uid, out var receiver) && receiver.NeedsPower && !receiver.PowerDisabled)
            {
                if (!receiver.Powered)
                    unpowered++;
                load += receiver.Load;
                supplied += receiver.PowerReceived;
            }
            if (_cells.TryGetBatteryFromSlotOrEntity(uid, out var cell))
            {
                batteries++;
                lowest = MathF.Min(lowest, _battery.GetChargeLevel(cell.Value.AsNullable()));
            }
            if (TryComp<CableComponent>(uid, out var cable))
            {
                switch (cable.CableType)
                {
                    case CableType.HighVoltage: hv++; break;
                    case CableType.MediumVoltage: mv++; break;
                    case CableType.Apc: lv++; break;
                }
            }
        }

        var batteriesText = batteries == 0
            ? Loc.GetString("adt-ai-scan-no-batteries")
            : Loc.GetString("adt-ai-scan-battery", ("count", batteries), ("value", MathF.Round(lowest * 100)));
        return string.Join(" · ",
            Loc.GetString("adt-ai-scan-blackouts", ("count", unpowered)),
            Loc.GetString("adt-ai-scan-load", ("load", MathF.Round(load)), ("supplied", MathF.Round(supplied))),
            batteriesText,
            Loc.GetString("adt-ai-scan-voltages", ("hv", hv), ("mv", mv), ("lv", lv)));
    }
}
