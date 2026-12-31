using Content.Shared.ADT.Construction;
using Content.Shared.ADT.Construction.Events;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Destructible.Thresholds;
using Content.Shared.Examine;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Random;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiCpuTuningComponent : Component
{
    [DataField(required: true)]
    public int HistoryLimit;

    [DataField]
    public MinMax GrowthRange = new(0.7f, 3.5f);

    [DataField]
    public MinMax MultiplierLimitRange = new(1.25f, 2f);

    public float Speed;
    public float Multiplier;
    public float MaxMultiplier;
    public float Growth;
    public readonly List<StationAiOverclockAttempt> History = [];
}

[RegisterComponent]
public sealed partial class StationAiOverclockerComponent : Component
{
    [DataField(required: true)] public string ProcessorSlot = default!;
    [DataField(required: true)] public float PerformancePerTier;
    [DataField(required: true)] public float MaxPerformanceFactor;
    [DataField(required: true)] public float BaseTestSeconds;

    public float TestSpeed = 1f;
    public float TestSeconds => BaseTestSeconds / TestSpeed;
    public float SecondsLeft;
    public float Speed;
    public float Multiplier;
}

[RegisterComponent]
public sealed partial class ActiveStationAiOverclockComponent : Component;

public sealed partial class StationAiOverclockSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const StationAiOverclockUiKey Key = StationAiOverclockUiKey.Key;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiCpuTuningComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<StationAiCpuTuningComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<StationAiOverclockerComponent, EntInsertedIntoContainerMessage>(OnInsert);
        SubscribeLocalEvent<StationAiOverclockerComponent, EntRemovedFromContainerMessage>(OnRemove);
        SubscribeLocalEvent<StationAiOverclockerComponent, RefreshPartsEvent>(OnUpgrade);
        SubscribeLocalEvent<StationAiOverclockerComponent, UpgradeExamineEvent>(OnExamineUpgrade);
        SubscribeLocalEvent<StationAiOverclockerComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<StationAiOverclockerComponent, AnchorStateChangedEvent>(OnAnchorChanged);
        Subs.BuiEvents<StationAiOverclockerComponent>(Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpen);
            subs.Event<StationAiOverclockMessage>(OnCommand);
        });
    }

    private void OnUpgrade(Entity<StationAiOverclockerComponent> ent, ref RefreshPartsEvent args)
    {
        var comp = ent.Comp;
        comp.TestSpeed = StationAiHardwareSystem.PerformanceFactor(args.GetPartRating(MachinePartIds.Capacitor),
            comp.PerformancePerTier, comp.MaxPerformanceFactor);
        UpdateUi(ent);
    }

    private void OnExamineUpgrade(Entity<StationAiOverclockerComponent> ent, ref UpgradeExamineEvent args)
    {
        args.AddPercentageUpgrade("adt-ai-overclock-test-speed", ent.Comp.TestSpeed, true);
    }

    private void OnInit(Entity<StationAiCpuTuningComponent> ent, ref ComponentInit args)
    {
        var cpu = Comp<StationAiCpuComponent>(ent);
        var tuning = ent.Comp;
        tuning.Speed = cpu.BaseSpeed;
        tuning.Multiplier = cpu.BaseMultiplier;
        tuning.Growth = _random.NextFloat(tuning.GrowthRange.Min, tuning.GrowthRange.Max);
        var limit = tuning.MultiplierLimitRange;
        tuning.MaxMultiplier = cpu.BaseMultiplier * _random.NextFloat(limit.Min, limit.Max);
    }

    private void OnExamine(Entity<StationAiCpuTuningComponent> ent, ref ExaminedEvent args)
    {
        var watts = Comp<StationAiCpuComponent>(ent).BasePower * ent.Comp.Multiplier;
        args.PushMarkup(Loc.GetString("adt-ai-chip-stats", ("cpu", Math.Round(ent.Comp.Speed, 2)), ("watts", Math.Round(watts, 2))));
    }

    private void OnInsert(Entity<StationAiOverclockerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.ProcessorSlot)
            UpdateUi(ent);
    }

    private void OnRemove(Entity<StationAiOverclockerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.ProcessorSlot || TerminatingOrDeleted(ent))
            return;

        if (ent.Comp.SecondsLeft > 0f)
            Stop(ent);
        else
            UpdateUi(ent);
    }

    private void OnPowerChanged(Entity<StationAiOverclockerComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered && ent.Comp.SecondsLeft > 0f)
            Stop(ent);
    }

    private void OnAnchorChanged(Entity<StationAiOverclockerComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored && ent.Comp.SecondsLeft > 0f && !TerminatingOrDeleted(ent))
            Stop(ent);
    }

    private void OnOpen(Entity<StationAiOverclockerComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnCommand(Entity<StationAiOverclockerComponent> ent, ref StationAiOverclockMessage args)
    {
        if (!_ui.IsUiOpen(ent.Owner, Key, args.Actor) || _slots.GetItemOrNull(ent.Owner, ent.Comp.ProcessorSlot) is not { } cpu ||
            GetNetEntity(cpu) != args.Cpu)
            return;

        if (args.Cancel && ent.Comp.SecondsLeft > 0f)
            Stop(ent);
        else if (!args.Cancel)
            TryStart(ent, args.Speed, args.Multiplier);
    }

    public bool TryStart(Entity<StationAiOverclockerComponent> ent, float speed, float multiplier)
    {
        if (!StationAiOverclock.IsValidSpeed(speed) || !StationAiOverclock.IsValidMultiplier(multiplier) ||
            ent.Comp.SecondsLeft > 0f || ent.Comp.TestSeconds <= 0f || !Transform(ent).Anchored ||
            !_power.IsPowered(ent.Owner) || _slots.GetItemOrNull(ent.Owner, ent.Comp.ProcessorSlot) == null)
            return false;

        ent.Comp.Speed = MathF.Round(speed, StationAiOverclock.Precision);
        ent.Comp.Multiplier = MathF.Round(multiplier, StationAiOverclock.Precision);
        ent.Comp.SecondsLeft = ent.Comp.TestSeconds;
        EnsureComp<ActiveStationAiOverclockComponent>(ent);
        _slots.SetLock(ent.Owner, ent.Comp.ProcessorSlot, true);
        UpdateUi(ent);
        return true;
    }

    private void Stop(Entity<StationAiOverclockerComponent> ent, bool eject = false)
    {
        ent.Comp.SecondsLeft = 0f;
        RemCompDeferred<ActiveStationAiOverclockComponent>(ent);
        _slots.SetLock(ent.Owner, ent.Comp.ProcessorSlot, false);
        if (!eject || !_slots.TryEject(ent.Owner, ent.Comp.ProcessorSlot, null, out _))
            UpdateUi(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<ActiveStationAiOverclockComponent, StationAiOverclockerComponent>();
        while (query.MoveNext(out var uid, out _, out var machine))
        {
            if (machine.SecondsLeft <= 0f)
                continue;
            machine.SecondsLeft -= frameTime;
            if (machine.SecondsLeft > 0f)
                continue;

            if (!Transform(uid).Anchored || !_power.IsPowered(uid) || _slots.GetItemOrNull(uid, machine.ProcessorSlot) is not { } chip)
            {
                Stop((uid, machine));
                continue;
            }
            var cpu = Comp<StationAiCpuComponent>(chip);
            var tuning = Comp<StationAiCpuTuningComponent>(chip);
            var result = Check(cpu, tuning, machine.Speed, machine.Multiplier);
            if (tuning.HistoryLimit > 0)
            {
                if (tuning.History.Count >= tuning.HistoryLimit)
                    tuning.History.RemoveAt(0);
                tuning.History.Add(new StationAiOverclockAttempt(machine.Speed, machine.Multiplier, result));
            }
            tuning.Speed = result == StationAiOverclockResult.Stable ? machine.Speed : cpu.BaseSpeed;
            tuning.Multiplier = result == StationAiOverclockResult.Stable ? machine.Multiplier : cpu.BaseMultiplier;
            Stop((uid, machine), eject: result == StationAiOverclockResult.Stable);
        }
    }

    private static StationAiOverclockResult Check(StationAiCpuComponent cpu, StationAiCpuTuningComponent tuning, float speed, float multiplier)
    {
        if (speed == cpu.BaseSpeed && multiplier == cpu.BaseMultiplier)
            return StationAiOverclockResult.Stable;
        if (multiplier > tuning.MaxMultiplier)
            return StationAiOverclockResult.ExcessPower;

        var limit = cpu.BaseSpeed * 2f / (1f + MathF.Exp(-tuning.Growth * (multiplier - 1f)));
        return speed < limit ? StationAiOverclockResult.Stable : StationAiOverclockResult.ExcessSpeed;
    }

    private void UpdateUi(Entity<StationAiOverclockerComponent> ent)
    {
        if (!_ui.IsUiOpen(ent.Owner, Key))
            return;

        var state = new StationAiOverclockState { TestSeconds = ent.Comp.TestSeconds };
        if (_slots.GetItemOrNull(ent.Owner, ent.Comp.ProcessorSlot) is { } chip)
        {
            var tuning = Comp<StationAiCpuTuningComponent>(chip);
            state.Cpu = GetNetEntity(chip);
            state.Running = ent.Comp.SecondsLeft > 0f;
            state.Speed = state.Running ? ent.Comp.Speed : tuning.Speed;
            state.Multiplier = state.Running ? ent.Comp.Multiplier : tuning.Multiplier;
            state.BasePower = Comp<StationAiCpuComponent>(chip).BasePower;
            state.History = tuning.History.ToArray();
        }

        _ui.SetUiState(ent.Owner, Key, state);
    }
}
