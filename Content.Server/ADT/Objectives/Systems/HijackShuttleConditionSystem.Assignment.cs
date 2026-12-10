using Content.Server.Objectives.Components;
using Content.Server.PDA.Ringer;
using Content.Server.Store.Systems;
using Content.Server.StoreDiscount.Systems;
using Content.Server.Traitor.Uplink;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Store.Components;

namespace Content.Server.Objectives.Systems;

public sealed partial class HijackShuttleConditionSystem
{
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private StoreSystem _store = default!;

    private void InitializeHijackAssignment()
    {
        SubscribeLocalEvent<ObjectiveComponent, RequirementCheckEvent>(OnObjectiveRequirementCheck);
        SubscribeLocalEvent<HijackShuttleConditionComponent, ObjectiveAfterAssignEvent>(OnHijackAssigned);
        SubscribeLocalEvent<StoreInitializedEvent>(OnUplinkInitialized);
    }

    private void OnObjectiveRequirementCheck(Entity<ObjectiveComponent> ent, ref RequirementCheckEvent args)
    {
        if (!args.Cancelled && _mind.TryGetObjectiveComp<HijackShuttleConditionComponent>(args.MindId, out _, args.Mind))
            args.Cancelled = true;
    }

    private void OnHijackAssigned(Entity<HijackShuttleConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        for (var i = args.Mind.Objectives.Count - 1; i >= 0; i--)
        {
            if (args.Mind.Objectives[i] != ent.Owner)
                _mind.TryRemoveObjective(args.MindId, args.Mind, i);
        }

        var query = AllEntityQuery<RingerAccessUplinkComponent, StoreComponent>();
        while (query.MoveNext(out var uid, out _, out var store))
        {
            if (store.AccountOwner != args.MindId)
                continue;

            GrantUplinkBalance(ent, (uid, store));
            break;
        }
    }

    private void OnUplinkInitialized(ref StoreInitializedEvent args)
    {
        if (TryComp<MindComponent>(args.TargetUser, out var mind) &&
            _mind.TryGetObjectiveComp<HijackShuttleConditionComponent>(args.TargetUser, out var hijack, mind) &&
            TryComp<StoreComponent>(args.Store, out var store) && store.AccountOwner == args.TargetUser &&
            HasComp<RingerAccessUplinkComponent>(args.Store))
        {
            GrantUplinkBalance((hijack.Owner, hijack), (args.Store, store));
        }
    }

    private void GrantUplinkBalance(Entity<HijackShuttleConditionComponent> ent, Entity<StoreComponent> store)
    {
        if (ent.Comp.UplinkBalanceGranted)
            return;

        var currency = UplinkSystem.TelecrystalCurrencyPrototype;
        var allocated = store.Comp.Balance.GetValueOrDefault(currency) + store.Comp.BalanceSpent.GetValueOrDefault(currency);
        var additional = ent.Comp.UplinkBalance - allocated;

        if (additional <= 0 || _store.TryAddCurrency(new() { { currency, additional } }, store, store.Comp))
            ent.Comp.UplinkBalanceGranted = true;
    }
}
