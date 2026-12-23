using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.Chemistry.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Prototypes;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Fluids;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Chemistry.Systems;

public sealed partial class ADTReagentWhitelistSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTReagentWhitelistComponent, SolutionTransferAttemptEvent>(OnTransferAttempt);
        SubscribeLocalEvent<ADTReagentWhitelistComponent, InteractUsingEvent>(OnInteractUsing, before: new[] { typeof(SolutionSpikerSystem) });
        SubscribeLocalEvent<ADTReagentWhitelistComponent, ItemSlotInsertAttemptEvent>(OnSlotInsertAttempt);
    }

    private void OnTransferAttempt(Entity<ADTReagentWhitelistComponent> ent, ref SolutionTransferAttemptEvent args)
    {
        if (args.To != ent.Owner || !TryGetSourceSolution(args.From, out var solution) || CanHold(ent, solution))
            return;

        args.Cancel(Loc.GetString(ent.Comp.Popup));
    }

    private void OnInteractUsing(Entity<ADTReagentWhitelistComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryGetPouredSolution(args.Used, out var solution))
            return;

        args.Handled = TryRefuse(ent, solution, args.User);
    }

    private void OnSlotInsertAttempt(Entity<ADTReagentWhitelistComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Item == ent.Owner && _whitelist.IsWhitelistPass(ent.Comp.MachineBlacklist, args.SlotEntity))
            args.Cancelled = true;
    }

    public bool TryRefuse(EntityUid uid, Solution solution, EntityUid? user)
    {
        if (!TryComp<ADTReagentWhitelistComponent>(uid, out var whitelist) || CanHold((uid, whitelist), solution))
            return false;

        if (user != null)
            _popup.PopupEntity(Loc.GetString(whitelist.Popup), uid, user);

        return true;
    }

    private static bool CanHold(Entity<ADTReagentWhitelistComponent> ent, Solution solution)
    {
        foreach (var reagent in solution.Contents)
        {
            if (!ent.Comp.Reagents.Contains(reagent.Reagent.Prototype))
                return false;
        }

        return true;
    }

    private bool TryGetSourceSolution(EntityUid source, [NotNullWhen(true)] out Solution? solution)
    {
        if (TryComp<ScoopableSolutionComponent>(source, out var scoopable))
            return _solution.TryGetSolution(source, scoopable.Solution, out _, out solution);

        return _solution.TryGetDrainableSolution(source, out _, out solution);
    }

    private bool TryGetPouredSolution(EntityUid used, [NotNullWhen(true)] out Solution? solution)
    {
        solution = null;

        if (TryComp<InjectorComponent>(used, out var injector))
        {
            return _proto.TryIndex(injector.ActiveModeProtoId, out var mode)
                && mode.Behavior.HasFlag(InjectorBehavior.Inject)
                && _solution.TryGetSolution(used, injector.SolutionName, out _, out solution);
        }

        if (TryComp<SolutionSpikerComponent>(used, out var spiker))
            return _solution.TryGetSolution(used, spiker.SourceSolution, out _, out solution);

        if (TryComp<AbsorbentComponent>(used, out var absorbent))
            return _solution.TryGetSolution(used, absorbent.SolutionName, out _, out solution);

        return false;
    }
}
