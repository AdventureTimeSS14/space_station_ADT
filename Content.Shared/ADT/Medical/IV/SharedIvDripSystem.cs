using System.Linq;
using Content.Shared.ADT.BloodTypes;
using Content.Shared.ADT.IPC;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.DragDrop;
using Content.Shared.Examine;
using Content.Shared.Ghost.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Medical.IV;

public abstract class SharedIvDripSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedADTBloodTypeSystem _bloodType = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<IVDripComponent, EntInsertedIntoContainerMessage>(OnIVDripEntInserted);
        SubscribeLocalEvent<IVDripComponent, GetVerbsEvent<AlternativeVerb>>(AddSetTransferAmountIVDripVerbs);
        SubscribeLocalEvent<IVDripComponent, EntRemovedFromContainerMessage>(OnIVDripEntRemoved);
        SubscribeLocalEvent<IVDripComponent, AfterAutoHandleStateEvent>(OnIVDripAfterHandleState);
        SubscribeLocalEvent<IVDripComponent, EntityUnpausedEvent>(OnIVDripUnPaused);

        SubscribeLocalEvent<IVDripComponent, CanDragEvent>(OnIVDripCanDrag);
        SubscribeLocalEvent<IVDripComponent, CanDropDraggedEvent>(OnIVDripCanDropDragged);
        SubscribeLocalEvent<IVDripComponent, DragDropDraggedEvent>(OnIVDripDragDropDragged);
        SubscribeLocalEvent<IVDripComponent, InteractHandEvent>(OnIVInteractHand,
            before: new[] { typeof(ItemSlotsSystem) });
        SubscribeLocalEvent<IVDripComponent, GetVerbsEvent<InteractionVerb>>(OnIVVerbs);
        SubscribeLocalEvent<IVDripComponent, IVNeedleDoAfterEvent>(OnIVNeedle);

        SubscribeLocalEvent<BloodstreamComponent, CanDropTargetEvent>(OnPatientCanDropTarget);

        SubscribeLocalEvent<BloodPackComponent, MapInitEvent>(OnBloodPackMapInitEvent);
        SubscribeLocalEvent<BloodPackComponent, EntInsertedIntoContainerMessage>(OnBloodPackEntInserted);
        SubscribeLocalEvent<BloodPackComponent, SolutionChangedEvent>(OnBloodPackSolutionChanged);
        SubscribeLocalEvent<BloodPackComponent, AfterAutoHandleStateEvent>(OnBloodPackAfterHandleState);
        SubscribeLocalEvent<BloodPackComponent, EntityUnpausedEvent>(OnBloodPackUnpaused);
        SubscribeLocalEvent<BloodPackComponent, ExaminedEvent>(OnBloodPackExamined);
        SubscribeLocalEvent<BloodPackComponent, UseInHandEvent>(OnBloodPackUseInHand,
            before: new[] { typeof(IngestionSystem) });
        SubscribeLocalEvent<BloodPackComponent, AfterInteractEvent>(OnBloodPackAfterInteract,
            before: new[] { typeof(IngestionSystem) });
        SubscribeLocalEvent<BloodPackComponent, IVNeedleDoAfterEvent>(OnBloodPackNeedle);
    }

    private void AddSetTransferAmountIVDripVerbs(Entity<IVDripComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        if (ent.Comp.TransferAmounts.Count <= 1)
            return;

        var user = args.User;

        var min = ent.Comp.TransferAmounts.Min();
        var max = ent.Comp.TransferAmounts.Max();
        var cur = ent.Comp.CurrentTransferAmount;
        var toggleAmount = cur == max ? min : max;

        var priority = 0;
        AlternativeVerb toggleVerb = new()
        {
            Text = Loc.GetString("comp-solution-transfer-verb-toggle", ("amount", toggleAmount)),
            Category = VerbCategory.SetTransferAmount,
            Act = () =>
            {
                ent.Comp.CurrentTransferAmount = toggleAmount;
                _popup.PopupClient(Loc.GetString("comp-solution-transfer-set-amount", ("amount", toggleAmount)), user, user);
                Dirty(ent);
            },

            Priority = priority
        };
        args.Verbs.Add(toggleVerb);

        priority -= 1;

        foreach (var amount in ent.Comp.TransferAmounts)
        {
            AlternativeVerb verb = new()
            {
                Text = Loc.GetString("comp-solution-transfer-verb-amount", ("amount", amount)),
                Category = VerbCategory.SetTransferAmount,
                Act = () =>
                {
                    ent.Comp.CurrentTransferAmount = amount;
                    _popup.PopupClient(Loc.GetString("comp-solution-transfer-set-amount", ("amount", amount)), user, user);
                    Dirty(ent);
                },

                Priority = priority
            };

            priority -= 1;

            args.Verbs.Add(verb);
        }
    }

    private void OnIVDripEntInserted(Entity<IVDripComponent> iv, ref EntInsertedIntoContainerMessage args)
    {
        UpdateIVVisuals(iv);

        if (_net.IsClient || args.Container.ID != iv.Comp.Slot)
            return;

        if (!TryComp<BloodPackComponent>(args.Entity, out var pack) || pack.AttachedTo is not { } patient)
            return;

        SetConnection(args.Entity, null);

        if (iv.Comp.AttachedTo == null && InRange(iv, patient, iv.Comp.Range))
            SetConnection(iv, patient);
    }

    private void OnIVDripEntRemoved(Entity<IVDripComponent> iv, ref EntRemovedFromContainerMessage args)
    {
        UpdateIVVisuals(iv);
    }

    private void OnIVDripAfterHandleState(Entity<IVDripComponent> iv, ref AfterAutoHandleStateEvent args)
    {
        UpdateIVAppearance(iv);
    }

    private void OnIVDripUnPaused(Entity<IVDripComponent> iv, ref EntityUnpausedEvent args)
    {
        iv.Comp.TransferAt += args.PausedTime;
    }

    private void OnIVDripCanDrag(Entity<IVDripComponent> iv, ref CanDragEvent args)
    {
        args.Handled = true;
    }

    private void OnIVDripCanDropDragged(Entity<IVDripComponent> iv, ref CanDropDraggedEvent args)
    {
        if (TryComp<BloodstreamComponent>(args.Target, out var bloodstream) &&
            bloodstream.CanBeIVDripped && InRange(iv, args.Target, iv.Comp.Range))
        {
            args.Handled = true;
            args.CanDrop = true;
        }
    }

    private void OnPatientCanDropTarget(Entity<BloodstreamComponent> patient, ref CanDropTargetEvent args)
    {
        var iv = args.Dragged;
        if (TryComp(iv, out IVDripComponent? ivComp) &&
            InRange(iv, patient, ivComp.Range) && patient.Comp.CanBeIVDripped)
        {
            args.Handled = true;
            args.CanDrop = true;
        }
    }

    private void OnIVDripDragDropDragged(Entity<IVDripComponent> iv, ref DragDropDraggedEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (iv.Comp.AttachedTo is { } attached && attached != args.Target)
        {
            _popup.PopupClient(Loc.GetString("cm-iv-already-attached"), iv, args.User);
            return;
        }

        StartNeedle(iv, args.User, args.Target, iv.Comp.NeedleDelay, iv.Comp.AttachedTo != null, iv.Comp.Range, null);
    }

    private void OnIVInteractHand(Entity<IVDripComponent> iv, ref InteractHandEvent args)
    {
        if (args.Handled || iv.Comp.AttachedTo is not { } patient)
            return;

        args.Handled = true;
        Detach(iv, args.User, patient);
    }

    private void OnIVVerbs(Entity<IVDripComponent> iv, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (HasComp<GhostComponent>(args.User) || !args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        args.Verbs.Add(new InteractionVerb
        {
            Act = () => ToggleInject(iv, user),
            Text = Loc.GetString("cm-iv-verb-toggle-inject")
        });
    }

    private void OnIVNeedle(Entity<IVDripComponent> iv, ref IVNeedleDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;
        FinishNeedle(iv, args.User, target, iv.Comp.AttachedTo, iv.Comp.Range);
    }

    private void OnBloodPackMapInitEvent(Entity<BloodPackComponent> pack, ref MapInitEvent args)
    {
        if (!_solutionContainer.TryGetSolution(pack.Owner, pack.Comp.Solution, out _, out var packSolution))
            return;

        UpdatePackVisuals(pack, packSolution);
    }

    private void OnBloodPackEntInserted(Entity<BloodPackComponent> pack, ref EntInsertedIntoContainerMessage args)
    {
        if (TryComp<SolutionComponent>(args.Entity, out var solution) && solution.Id == pack.Comp.Solution)
            UpdatePackVisuals(pack, solution.Solution);
    }

    private void OnBloodPackSolutionChanged(Entity<BloodPackComponent> pack, ref SolutionChangedEvent args)
    {
        UpdatePackVisuals(pack, args.Solution.Comp.Solution);
    }

    private void OnBloodPackAfterHandleState(Entity<BloodPackComponent> pack, ref AfterAutoHandleStateEvent args)
    {
        UpdatePackAppearance(pack);
    }

    private void OnBloodPackUnpaused(Entity<BloodPackComponent> pack, ref EntityUnpausedEvent args)
    {
        pack.Comp.TransferAt += args.PausedTime;
    }

    private void OnBloodPackExamined(Entity<BloodPackComponent> pack, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString(pack.Comp.Injecting ? "cm-iv-pack-examine-injecting" : "cm-iv-pack-examine-taking"));

        if (pack.Comp.AttachedTo is { } patient && Exists(patient))
        {
            args.PushMarkup(Loc.GetString("cm-iv-pack-examine-attached",
                ("target", Identity.Entity(patient, EntityManager))));
        }

        if (!_solutionContainer.TryGetSolution(pack.Owner, pack.Comp.Solution, out _, out var solution))
            return;

        var shown = new HashSet<string>();
        foreach (var reagent in solution.Contents)
        {
            if (SharedADTBloodTypeSystem.GetData(reagent.Reagent) is not { } data)
                continue;

            var description = _bloodType.GetDescription(data);
            if (shown.Add(description))
                args.PushMarkup(Loc.GetString("cm-iv-pack-examine-blood", ("blood", description)));
        }
    }

    private void OnBloodPackUseInHand(Entity<BloodPackComponent> pack, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        pack.Comp.Injecting = !pack.Comp.Injecting;
        Dirty(pack);
        PopupMode(pack, args.User, pack.Comp.Injecting);
    }

    private void OnBloodPackAfterInteract(Entity<BloodPackComponent> pack, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<BloodstreamComponent>(target))
            return;

        args.Handled = true;

        if (pack.Comp.AttachedTo is { } attached && attached != target)
        {
            _popup.PopupClient(Loc.GetString("cm-iv-already-attached"), pack, args.User);
            return;
        }

        StartNeedle(pack, args.User, target, pack.Comp.NeedleDelay, pack.Comp.AttachedTo != null, pack.Comp.Range, pack);
    }

    private void OnBloodPackNeedle(Entity<BloodPackComponent> pack, ref IVNeedleDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;
        FinishNeedle(pack, args.User, target, pack.Comp.AttachedTo, pack.Comp.Range);
    }

    private void StartNeedle(
        EntityUid source,
        EntityUid user,
        EntityUid target,
        TimeSpan delay,
        bool detaching,
        float range,
        EntityUid? used)
    {
        if (!detaching && !CanAttach(source, user, target, range))
            return;

        if (target == user)
        {
            FinishNeedle(source, user, target, detaching ? target : null, range);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, user, delay, new IVNeedleDoAfterEvent(), source, target, used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = used != null,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        PopupAction(detaching ? "cm-iv-detach-start" : "cm-iv-attach-start", user, target);
    }

    private void FinishNeedle(EntityUid source, EntityUid user, EntityUid target, EntityUid? attached, float range)
    {
        if (attached == target)
        {
            Detach(source, user, target);
            return;
        }

        if (attached != null || !CanAttach(source, user, target, range))
            return;

        DetachOthers(source, target);
        SetConnection(source, target);
        PopupAction("cm-iv-attach", user, target);
    }

    private bool CanAttach(EntityUid source, EntityUid user, EntityUid target, float range)
    {
        if (!InRange(source, target, range))
            return false;

        if (HasComp<SiliconComponent>(target) ||
            !TryComp<BloodstreamComponent>(target, out var bloodstream) ||
            !bloodstream.CanBeIVDripped)
        {
            _popup.PopupClient(Loc.GetString("cm-iv-attach-fail"), target, user);
            return false;
        }

        return true;
    }

    private void DetachOthers(EntityUid source, EntityUid target)
    {
        var attached = new List<EntityUid>();

        var stands = EntityQueryEnumerator<IVDripComponent>();
        while (stands.MoveNext(out var uid, out var stand))
        {
            if (uid != source && stand.AttachedTo == target)
                attached.Add(uid);
        }

        var packs = EntityQueryEnumerator<BloodPackComponent>();
        while (packs.MoveNext(out var uid, out var pack))
        {
            if (uid != source && pack.AttachedTo == target)
                attached.Add(uid);
        }

        foreach (var uid in attached)
        {
            SetConnection(uid, null);
        }
    }

    private void Detach(EntityUid source, EntityUid user, EntityUid target)
    {
        SetConnection(source, null);
        PopupAction("cm-iv-detach", user, target);
    }

    protected void Rip(EntityUid source, EntityUid target)
    {
        var damage = CompOrNull<IVDripComponent>(source)?.RipDamage ?? CompOrNull<BloodPackComponent>(source)?.RipDamage;
        SetConnection(source, null);

        if (TerminatingOrDeleted(target))
            return;

        if (damage != null)
            _damageable.TryChangeDamage(target, damage, true);

        _popup.PopupEntity(Loc.GetString("cm-iv-rip", ("target", Identity.Entity(target, EntityManager))), target);
    }

    protected void Slip(EntityUid source, EntityUid target)
    {
        SetConnection(source, null);

        if (!TerminatingOrDeleted(target))
            _popup.PopupEntity(Loc.GetString("cm-iv-slip", ("target", Identity.Entity(target, EntityManager))), target);
    }

    private void SetConnection(EntityUid source, EntityUid? target)
    {
        if (TryComp<IVDripComponent>(source, out var stand))
        {
            stand.AttachedTo = target;
            Dirty(source, stand);
            UpdateIVAppearance((source, stand));
        }
        else if (TryComp<BloodPackComponent>(source, out var pack))
        {
            pack.AttachedTo = target;
            Dirty(source, pack);
        }

        OnConnectionChanged(source, target);
    }

    protected virtual void OnConnectionChanged(EntityUid source, EntityUid? target)
    {
    }

    protected bool InRange(EntityUid source, EntityUid to, float range)
    {
        var sourcePos = _transform.GetMapCoordinates(source);
        var toPos = _transform.GetMapCoordinates(to);
        return sourcePos.InRange(toPos, range);
    }

    private void ToggleInject(Entity<IVDripComponent> iv, EntityUid user)
    {
        iv.Comp.Injecting = !iv.Comp.Injecting;
        Dirty(iv);
        PopupMode(iv, user, iv.Comp.Injecting);
    }

    private void PopupMode(EntityUid uid, EntityUid user, bool injecting)
    {
        _popup.PopupClient(Loc.GetString(injecting ? "cm-iv-now-injecting" : "cm-iv-now-taking"), uid, user);
    }

    private void PopupAction(string message, EntityUid user, EntityUid target)
    {
        var targetName = Identity.Entity(target, EntityManager);
        var userName = Identity.Entity(user, EntityManager);
        _popup.PopupPredicted(
            Loc.GetString($"{message}-self", ("target", targetName)),
            Loc.GetString($"{message}-others", ("user", userName), ("target", targetName)),
            target,
            user);
    }

    private void UpdatePackVisuals(Entity<BloodPackComponent> pack, Solution solution)
    {
        if (_containers.TryGetContainingContainer(pack.Owner, out var container) &&
            TryComp(container.Owner, out IVDripComponent? iv))
        {
            iv.FillColor = solution.GetColor(_prototype);
            iv.FillPercentage = (int) (solution.Volume / solution.MaxVolume * 100);
            Dirty(container.Owner, iv);
            UpdateIVAppearance((container.Owner, iv));
        }

        if (_net.IsClient)
            return;

        var label = GetLabel(pack.Comp, solution);
        if (label == pack.Comp.Label)
            return;

        pack.Comp.Label = label;
        Dirty(pack);
    }

    private string? GetLabel(BloodPackComponent pack, Solution solution)
    {
        ADTBloodTypeData? found = null;
        foreach (var reagent in solution.Contents)
        {
            if (SharedADTBloodTypeSystem.GetData(reagent.Reagent) is not { } data)
                continue;

            if (found != null && !found.Equals(data))
                return pack.MixedLabel;

            found = data;
        }

        return found != null && _prototype.TryIndex(found.BloodType, out var type) ? type.Label : null;
    }

    private void UpdateIVVisuals(Entity<IVDripComponent> iv)
    {
        if (_net.IsClient)
        {
            UpdateIVAppearance(iv);
            return;
        }

        if (!_containers.TryGetContainer(iv, iv.Comp.Slot, out var container))
            return;

        foreach (var entity in container.ContainedEntities)
        {
            if (!TryComp(entity, out BloodPackComponent? pack) ||
                !_solutionContainer.TryGetSolution(entity, pack.Solution, out var solEnt))
                continue;

            var solution = solEnt.Value.Comp.Solution;
            iv.Comp.FillColor = solution.GetColor(_prototype);
            iv.Comp.FillPercentage = (int) (solution.Volume / solution.MaxVolume * 100);
            Dirty(iv);
            UpdateIVAppearance(iv);
            return;
        }

        iv.Comp.FillColor = Color.White;
        iv.Comp.FillPercentage = 0;
        Dirty(iv);
        UpdateIVAppearance(iv);
    }

    protected virtual void UpdateIVAppearance(Entity<IVDripComponent> iv)
    {
    }

    protected virtual void UpdatePackAppearance(Entity<BloodPackComponent> pack)
    {
    }
}
