using System.Linq;
using Content.Server.Access.Systems;
using Content.Shared.ADT.Medical.SuitSensors;
using Content.Shared.ADT.Security.SecApartment;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;

namespace Content.Server.ADT.Security.SecApartment;

public sealed partial class SecuritySquadsSystem
{
    [Dependency] private IdCardSystem _idCards = default!;
    [Dependency] private InventorySystem _inventory = default!;

    private bool TryGetWornRecord(EntityUid wearer, out StationRecordKey record)
    {
        record = default;
        if (TerminatingOrDeleted(wearer) || !_inventory.TryGetSlotEntity(wearer, "id", out var slot))
            return false;

        if (!_idCards.TryGetIdCard(slot.Value, out var card))
            return false;

        var key = CompOrNull<StationRecordKeyStorageComponent>(card.Owner)?.Key;
        if (key == null)
            return false;

        record = key.Value;
        return true;
    }

    private void RefreshWearers(bool searchImmediately = false)
    {
        var findMissing = searchImmediately || _timing.CurTime >= _nextWearerSearch;
        if (findMissing)
            _nextWearerSearch = _timing.CurTime + RetryInterval;

        Dictionary<StationRecordKey, SecuritySquadsComponent>? unresolved = null;
        var stations = EntityQueryEnumerator<SecuritySquadsComponent>();
        while (stations.MoveNext(out var station, out var data))
        {
            foreach (var id in data.Wearers.Keys.ToArray())
            {
                var wearer = data.Wearers[id];
                if (data.Assignments.ContainsKey(id) &&
                    TryGetWornRecord(wearer, out var key) &&
                    key.Equals(new StationRecordKey(id, station)))
                    continue;

                data.Wearers.Remove(id);
                RemoveIcon(wearer);
            }
        }

        // Prevent clearing a newly assigned icon when a wearer changes stations.
        stations = EntityQueryEnumerator<SecuritySquadsComponent>();
        while (stations.MoveNext(out var station, out var data))
        {
            foreach (var (id, squadId) in data.Assignments)
            {
                if (!data.Squads.TryGetValue(squadId, out var squad))
                    continue;

                if (data.Wearers.TryGetValue(id, out var wearer))
                    SetIcon(wearer, squad.Icon);
                else if (findMissing)
                    (unresolved ??= new()).Add(new StationRecordKey(id, station), data);
            }
        }

        if (unresolved == null || unresolved.Count == 0)
            return;

        var candidates = EntityQueryEnumerator<InventoryComponent, MobStateComponent>();
        while (unresolved.Count > 0 && candidates.MoveNext(out var wearer, out _, out _))
        {
            if (!TryGetWornRecord(wearer, out var record) || !unresolved.Remove(record, out var data))
                continue;

            data.Wearers[record.Id] = wearer;
            SetIcon(wearer, data.Squads[data.Assignments[record.Id]].Icon);
        }
    }

    private void SetIcon(EntityUid wearer, SecuritySquadIcon icon)
    {
        var hud = EnsureComp<SecuritySquadHudComponent>(wearer);
        if (hud.Icon != icon)
        {
            hud.Icon = icon;
            Dirty(wearer, hud);
        }
    }

    private void RemoveIcon(EntityUid wearer)
    {
        if (!TerminatingOrDeleted(wearer))
            RemComp<SecuritySquadHudComponent>(wearer);
    }

    private static SquadHealth GetHealth(ADTSuitSensorStatus sensor)
    {
        if (!sensor.IsAlive)
            return SquadHealth.Dead;

        // Binary sensors must not disclose critical state or damage.
        if (sensor.Mode != ADTSuitSensorMode.SensorBinary)
        {
            if (sensor.IsCritical)
                return SquadHealth.Critical;

            if (sensor.DamagePercentage is float damage && float.IsFinite(damage))
            {
                // Same five damage levels as the ADT crew monitor.
                var level = (int)MathF.Round(Math.Clamp(damage, 0f, 1f) * 4f);
                return (SquadHealth)((int)SquadHealth.Health0 + level);
            }
        }

        return SquadHealth.Alive;
    }
}
