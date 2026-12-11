using System.Linq;
using Content.Shared.Atmos;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Temperature;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Hookah;

public sealed partial class ADTHookahSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedPointLightSystem _light = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    private readonly List<Entity<ADTHookahCoalComponent>> _burntOut = new();
    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();

        InitializeCoal();
        InitializeHose();

        SubscribeLocalEvent<ADTHookahComponent, MapInitEvent>(OnHookahMapInit);
        SubscribeLocalEvent<ADTHookahComponent, InteractUsingEvent>(OnHookahInteractUsing);
        SubscribeLocalEvent<ADTHookahComponent, ItemSlotInsertAttemptEvent>(OnHookahInsertAttempt);
        SubscribeLocalEvent<ADTHookahComponent, ItemSlotEjectAttemptEvent>(OnHookahEjectAttempt);
        SubscribeLocalEvent<ADTHookahComponent, EntInsertedIntoContainerMessage>(OnHookahInserted);
        SubscribeLocalEvent<ADTHookahComponent, EntRemovedFromContainerMessage>(OnHookahRemoved);
        SubscribeLocalEvent<ADTHookahComponent, IsHotEvent>(OnHookahIsHot);
        SubscribeLocalEvent<ADTHookahComponent, ExtinguishEvent>(OnHookahExtinguish);
        SubscribeLocalEvent<ADTHookahComponent, ExaminedEvent>(OnHookahExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckInterval;

        var query = EntityQueryEnumerator<ADTActiveHookahCoalComponent, ADTHookahCoalComponent>();
        while (query.MoveNext(out var uid, out _, out var coal))
        {
            if (now >= coal.BurnEnd)
                _burntOut.Add((uid, coal));
        }

        foreach (var coal in _burntOut)
        {
            SetCoalState(coal, ADTHookahCoalState.Ash);
        }

        _burntOut.Clear();
    }

    private void OnHookahMapInit(Entity<ADTHookahComponent> ent, ref MapInitEvent args)
    {
        UpdateHookah(ent);
    }

    private void OnHookahInteractUsing(Entity<ADTHookahComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (HasComp<ADTHookahCoalComponent>(args.Used))
        {
            if (GetBowlItem(ent) != null)
                return;

            _popup.PopupClient(Loc.GetString("adt-hookah-coal-no-tobacco"), ent, args.User);
            args.Handled = true;
            return;
        }

        var isHot = new IsHotEvent();
        RaiseLocalEvent(args.Used, isHot);
        if (!isHot.IsHot)
            return;

        var lit = false;
        foreach (var coal in GetCoals(ent))
        {
            if (coal.Comp.State != ADTHookahCoalState.Unlit)
                continue;

            SetCoalState(coal, ADTHookahCoalState.Lit, args.User, playSound: !lit);
            lit = true;
        }

        if (!lit)
            return;

        _popup.PopupClient(Loc.GetString("adt-hookah-coals-lit"), ent, args.User);
        args.Handled = true;
    }

    private void OnHookahInsertAttempt(Entity<ADTHookahComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Slot.ID is not { } id || !ent.Comp.CoalSlots.Contains(id))
            return;

        if (GetBowlItem(ent) == null)
            args.Cancelled = true;
    }

    private void OnHookahEjectAttempt(Entity<ADTHookahComponent> ent, ref ItemSlotEjectAttemptEvent args)
    {
        if (args.Slot.ID != ent.Comp.BowlSlot)
            return;

        if (GetCoals(ent).Any())
            args.Cancelled = true;
    }

    private void OnHookahInserted(Entity<ADTHookahComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (IsHookahSlot(ent, args.Container.ID))
            UpdateHookah(ent);
    }

    private void OnHookahRemoved(Entity<ADTHookahComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (IsHookahSlot(ent, args.Container.ID))
            UpdateHookah(ent);
    }

    private void OnHookahIsHot(Entity<ADTHookahComponent> ent, ref IsHotEvent args)
    {
        if (CountCoals(ent, ADTHookahCoalState.Lit) > 0)
            args.IsHot = true;
    }

    private void OnHookahExtinguish(Entity<ADTHookahComponent> ent, ref ExtinguishEvent args)
    {
        var first = true;
        foreach (var coal in GetCoals(ent))
        {
            if (coal.Comp.State != ADTHookahCoalState.Lit)
                continue;

            SetCoalState(coal, ADTHookahCoalState.Unlit, playSound: first);
            first = false;
        }
    }

    private void OnHookahExamined(Entity<ADTHookahComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(ADTHookahComponent)))
        {
            if (GetBowlItem(ent) is { } tobacco)
                args.PushMarkup(Loc.GetString("adt-hookah-examine-tobacco", ("item", tobacco)));

            var lit = CountCoals(ent, ADTHookahCoalState.Lit);
            var unlit = CountCoals(ent, ADTHookahCoalState.Unlit);
            var ash = CountCoals(ent, ADTHookahCoalState.Ash);

            if (lit > 0)
                args.PushMarkup(Loc.GetString("adt-hookah-examine-coals-lit", ("count", lit)));

            if (unlit > 0)
                args.PushMarkup(Loc.GetString("adt-hookah-examine-coals-unlit", ("count", unlit)));

            if (ash > 0)
                args.PushMarkup(Loc.GetString("adt-hookah-examine-coals-ash", ("count", ash)));

            if (lit > ent.Comp.OptimalCoals)
                args.PushMarkup(Loc.GetString("adt-hookah-examine-overheat"));
            else if (IsHeated(ent))
                args.PushMarkup(Loc.GetString("adt-hookah-examine-heated"));
            else if (ent.Comp.HeatStart != null)
                args.PushMarkup(Loc.GetString("adt-hookah-examine-heating"));
        }
    }

    public EntityUid? GetBowlItem(Entity<ADTHookahComponent> ent)
    {
        return _itemSlots.GetItemOrNull(ent.Owner, ent.Comp.BowlSlot);
    }

    public IEnumerable<Entity<ADTHookahCoalComponent>> GetCoals(Entity<ADTHookahComponent> ent)
    {
        foreach (var slot in ent.Comp.CoalSlots)
        {
            if (_itemSlots.GetItemOrNull(ent.Owner, slot) is not { } item)
                continue;

            if (TryComp<ADTHookahCoalComponent>(item, out var coal))
                yield return (item, coal);
        }
    }

    public int CountCoals(Entity<ADTHookahComponent> ent, ADTHookahCoalState state)
    {
        var count = 0;
        foreach (var coal in GetCoals(ent))
        {
            if (coal.Comp.State == state)
                count++;
        }

        return count;
    }

    public bool IsHeated(Entity<ADTHookahComponent> ent)
    {
        return ent.Comp.HeatStart is { } start && _timing.CurTime >= start + ent.Comp.HeatUpTime;
    }

    private bool IsHookahSlot(Entity<ADTHookahComponent> ent, string id)
    {
        return id == ent.Comp.BowlSlot || ent.Comp.CoalSlots.Contains(id);
    }

    private void UpdateHookah(Entity<ADTHookahComponent> ent)
    {
        if (_timing.ApplyingState)
            return;

        var hasTobacco = GetBowlItem(ent) != null;
        var lit = CountCoals(ent, ADTHookahCoalState.Lit);

        var coalsVisual = ADTHookahCoalState.None;
        if (lit > 0)
            coalsVisual = ADTHookahCoalState.Lit;
        else if (CountCoals(ent, ADTHookahCoalState.Unlit) > 0)
            coalsVisual = ADTHookahCoalState.Unlit;
        else if (CountCoals(ent, ADTHookahCoalState.Ash) > 0)
            coalsVisual = ADTHookahCoalState.Ash;

        TimeSpan? heatStart = null;
        if (hasTobacco && lit > 0)
            heatStart = ent.Comp.HeatStart ?? _timing.CurTime;

        if (ent.Comp.HeatStart != heatStart)
        {
            ent.Comp.HeatStart = heatStart;
            Dirty(ent);
        }

        _appearance.SetData(ent, ADTHookahVisuals.Tobacco, hasTobacco);
        _appearance.SetData(ent, ADTHookahVisuals.Coals, coalsVisual);
        _light.SetEnabled(ent, lit > 0);
    }
}
