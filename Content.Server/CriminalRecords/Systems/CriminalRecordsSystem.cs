using Content.Shared.CriminalRecords;
using Content.Shared.CriminalRecords.Systems;
using Content.Shared.Security;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Server.GameTicking;
using Content.Server.Station.Systems;
using Content.Shared.CartridgeLoader;
using Content.Shared.CartridgeLoader.Cartridges;
using Robust.Shared.GameObjects;
using Content.Shared.StationRecords.Events;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Containers;

namespace Content.Server.CriminalRecords.Systems;

/// <summary>
///     Criminal records
///
///     Criminal Records inherit Station Records' core and add role-playing tools for Security:
///         - Ability to track a person's status (Detained/Wanted/None)
///         - See security officers' actions in Criminal Records in the radio
///         - See reasons for any action with no need to ask the officer personally
/// </summary>
public sealed partial class CriminalRecordsSystem : SharedCriminalRecordsSystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private CartridgeLoaderSystem _cartridge = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GeneralRecordCreatedEvent>(OnGeneralRecordCreated);
        SubscribeLocalEvent<WantedListCartridgeComponent, CriminalRecordChangedEvent>(OnRecordChanged);
        SubscribeLocalEvent<WantedListCartridgeComponent, CartridgeUiReadyEvent>(OnCartridgeUiReady);
        SubscribeLocalEvent<WantedListCartridgeComponent, CriminalHistoryAddedEvent>(OnHistoryAdded);
        SubscribeLocalEvent<WantedListCartridgeComponent, CriminalHistoryRemovedEvent>(OnHistoryRemoved);
    }

    private void OnGeneralRecordCreated(ref GeneralRecordCreatedEvent ev)
    {
        _records.AddRecordEntry(ev.Key, new CriminalRecord());
        _records.Synchronize(ev.Key);
    }

    /// <summary>
    /// Tries to change the status of the record found by the StationRecordKey.
    /// Reason should only be passed if status is Wanted, nullability isn't checked.
    /// </summary>
    /// <returns>True if the status is changed, false if not</returns>
    public bool TryChangeStatus(StationRecordKey key, SecurityStatus status, string? reason, string? initiatorName = null)
    {
        // don't do anything if its the same status
        if (!_records.TryGetRecord<CriminalRecord>(key, out var record)
            || status == record.Status)
            return false;

        OverwriteStatus(key, record, status, reason, initiatorName);

        return true;
    }

    /// <summary>
    /// Sets the status without checking previous status or reason nullability.
    /// </summary>
    public void OverwriteStatus(StationRecordKey key, CriminalRecord record, SecurityStatus status, string? reason, string? initiatorName = null)
    {
        record.Status = status;
        record.Reason = reason;
        record.InitiatorName = initiatorName;

        var name = _records.RecordName(key);
        if (name != string.Empty)
            UpdateCriminalIdentity(name, status);

        _records.Synchronize(key);

        var args = new CriminalRecordChangedEvent(record);
        NotifyReaders(ref args);
    }

    /// <summary>
    /// Tries to add a history entry to a criminal record.
    /// </summary>
    /// <returns>True if adding succeeded, false if not</returns>
    public bool TryAddHistory(StationRecordKey key, CrimeHistory entry)
    {
        if (!_records.TryGetRecord<CriminalRecord>(key, out var record))
            return false;

        record.History.Add(entry);

        var args = new CriminalHistoryAddedEvent(entry);
        NotifyReaders(ref args);

        return true;
    }

    /// <summary>
    /// Creates and tries to add a history entry using the current time.
    /// </summary>
    public bool TryAddHistory(StationRecordKey key, string line, string? initiatorName = null)
    {
        var entry = new CrimeHistory(_ticker.RoundDuration(), line, initiatorName);
        return TryAddHistory(key, entry);
    }

    /// <summary>
    /// Tries to delete a sepcific line of history from a criminal record, by index.
    /// </summary>
    /// <returns>True if the line was removed, false if not</returns>
    public bool TryDeleteHistory(StationRecordKey key, uint index)
    {
        if (!_records.TryGetRecord<CriminalRecord>(key, out var record))
            return false;

        if (index >= record.History.Count)
            return false;

        var history = record.History[(int)index];
        record.History.RemoveAt((int) index);

        var args = new CriminalHistoryRemovedEvent(history);
        NotifyReaders(ref args);

        return true;
    }

    private void OnRecordChanged(Entity<WantedListCartridgeComponent> ent, ref CriminalRecordChangedEvent args) =>
        StateChanged(ent);

    private void OnHistoryAdded(Entity<WantedListCartridgeComponent> ent, ref CriminalHistoryAddedEvent args) =>
        StateChanged(ent);

    private void OnHistoryRemoved(Entity<WantedListCartridgeComponent> ent, ref CriminalHistoryRemovedEvent args) =>
        StateChanged(ent);

    private void NotifyReaders<TEvent>(ref TEvent args) where TEvent : notnull
    {
        
        using var readers = AllEntityQuery<WantedListCartridgeComponent, CartridgeComponent>();
        while (readers.MoveNext(out var readerUid, out _, out var cartridge))
        {
            RaiseLocalEvent(readerUid, ref args);
            if (LoaderOf(readerUid, cartridge) is { } loader)
                UpdateReaderUi((readerUid, default!), loader);
        }
    }

    private EntityUid? LoaderOf(EntityUid cartridgeUid, CartridgeComponent cartridge)
    {
        if (cartridge.LoaderUid is { } loader)
            return loader;

        if (_containers.TryGetContainingContainer(cartridgeUid, out var container)
            && HasComp<CartridgeLoaderComponent>(container.Owner))
            return container.Owner;

        return null;
    }

    private void StateChanged(Entity<WantedListCartridgeComponent> ent)
    {
        if (LoaderOf(ent, Comp<CartridgeComponent>(ent)) is not { } loaderUid)
            return;

        UpdateReaderUi(ent, loaderUid);
    }

    private void OnCartridgeUiReady(Entity<WantedListCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        UpdateReaderUi(ent, args.Loader);
    }

    private void UpdateReaderUi(Entity<WantedListCartridgeComponent> ent, EntityUid loaderUid)
    {
        // The cartridge is inside the PDA, so its own grid is often empty.
        // The console finds the station because it stands on the grid.
        if (!TryComp(loaderUid, out CartridgeLoaderComponent? _))
            return;

        if (ResolveStation(loaderUid, ent.Owner) is not { } station)
            return;

        var records = new List<WantedRecord>();
        foreach (var (id, record) in _records.GetRecordsOfType<CriminalRecord>(station))
        {
            if (record.Status is SecurityStatus.None && record.History.Count == 0)
                continue;

            var key = new StationRecordKey(id, station);
            if (!_records.TryGetRecord(key, out GeneralStationRecord? general) || general == null)
                continue;

            records.Add(new WantedRecord(general, record.Status, record.Reason, record.InitiatorName, record.History));
        }

        _cartridge.UpdateCartridgeUiState(loaderUid, new WantedListUiState(records));
    }

    private EntityUid? ResolveStation(EntityUid loaderUid, EntityUid cartridgeUid)
    {
        var station = _station.GetOwningStation(loaderUid) ?? _station.GetOwningStation(cartridgeUid);
        if (station != null && HasComp<StationRecordsComponent>(station.Value))
            return station;

        var query = EntityQueryEnumerator<StationRecordsComponent>();
        if (query.MoveNext(out var uid, out _))
            return uid;

        return station;
    }
}
