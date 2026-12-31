using Content.Shared.Actions;
using Content.Shared.ADT.PAI.Components;
using Content.Shared.CombatMode;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.MouseRotator;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.PAI.Systems;

public abstract partial class SharedADTPaiProjectorSystem : EntitySystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTPaiHologramComponent, GettingPickedUpAttemptEvent>(OnPickupAttempt);
        SubscribeLocalEvent<ADTPaiHologramComponent, MoveInputEvent>(OnMoveInput);

        SubscribeLocalEvent<ADTPaiProjectorComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
        SubscribeLocalEvent<ADTPaiProjectorComponent, InRangeOverrideEvent>(OnInRange);
        SubscribeLocalEvent<ADTPaiProjectorComponent, ADTPaiToggleRestEvent>(OnToggleRest);
        SubscribeLocalEvent<ADTPaiProjectorComponent, ToggleCombatActionEvent>(OnToggleCombat, after: [typeof(SharedCombatModeSystem)]);
    }

    protected virtual void OnForbidden(Entity<ADTPaiProjectorComponent> ent)
    {
    }

    protected virtual void OnRestingChanged(Entity<ADTPaiHologramComponent> ent)
    {
    }

    private void OnPickupAttempt(Entity<ADTPaiHologramComponent> ent, ref GettingPickedUpAttemptEvent args)
    {
        if (args.Cancelled || _proto.Index(ent.Comp.Chassis).HeldPrefix != null)
            return;

        args.Cancel();

        if (args.ShowPopup)
            _popup.PopupClient(Loc.GetString("adt-pai-holoform-too-big"), ent.Owner, args.User);
    }

    private void OnMoveInput(Entity<ADTPaiHologramComponent> ent, ref MoveInputEvent args)
    {
        if (_timing.ApplyingState || !args.HasDirectionalMovement)
            return;

        SetResting(ent, false);
    }

    private void OnGetVerbs(Entity<ADTPaiProjectorComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || args.User == ent.Owner)
            return;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString(ent.Comp.Allowed ? "adt-pai-verb-holoform-forbid" : "adt-pai-verb-holoform-allow"),
            Act = () => SetAllowed(ent, !ent.Comp.Allowed),
        });

        var category = new VerbCategory("adt-pai-verb-range", null);
        foreach (var range in ent.Comp.Ranges)
        {
            args.Verbs.Add(new Verb
            {
                Category = category,
                Text = Loc.GetString("adt-pai-verb-range-option", ("range", range)),
                Priority = -range,
                Disabled = ent.Comp.Range == range,
                Act = () => SetRange(ent, range),
            });
        }
    }

    private void OnInRange(Entity<ADTPaiProjectorComponent> ent, ref InRangeOverrideEvent args)
    {
        if (args.Handled || ent.Comp.Hologram is not { } hologram || !Exists(hologram) || !Exists(args.Target))
            return;

        if (!_examine.InRangeUnOccluded(hologram, args.Target, ExamineSystemShared.ExamineRange))
            return;

        args.Handled = true;
        args.InRange = true;
    }

    private void OnToggleRest(Entity<ADTPaiProjectorComponent> ent, ref ADTPaiToggleRestEvent args)
    {
        if (args.Handled || !TryComp<ADTPaiHologramComponent>(ent.Comp.Hologram, out var hologram))
            return;

        SetResting((ent.Comp.Hologram.Value, hologram), !hologram.Resting);
        args.Handled = true;
    }

    private void OnToggleCombat(Entity<ADTPaiProjectorComponent> ent, ref ToggleCombatActionEvent args)
    {
        if (ent.Comp.Hologram is not { } hologram || !Exists(hologram))
            return;

        if (_combat.IsInCombatMode(ent.Owner))
        {
            EnsureComp<MouseRotatorComponent>(hologram);
            EnsureComp<NoRotateOnMoveComponent>(hologram);
            return;
        }

        RemComp<MouseRotatorComponent>(hologram);
        RemComp<NoRotateOnMoveComponent>(hologram);
    }

    private void SetAllowed(Entity<ADTPaiProjectorComponent> ent, bool allowed)
    {
        ent.Comp.Allowed = allowed;
        Dirty(ent);

        if (!allowed)
            OnForbidden(ent);
    }

    private void SetRange(Entity<ADTPaiProjectorComponent> ent, int range)
    {
        ent.Comp.Range = range;
        Dirty(ent);
    }

    private void SetResting(Entity<ADTPaiHologramComponent> ent, bool resting)
    {
        if (ent.Comp.Resting == resting)
            return;

        ent.Comp.Resting = resting;
        Dirty(ent);
        OnRestingChanged(ent);

        if (TryComp<ADTPaiProjectorComponent>(ent.Comp.Card, out var projector))
            _actions.SetToggled(projector.RestActionEntity, resting);
    }
}
