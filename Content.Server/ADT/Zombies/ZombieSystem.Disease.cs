using System.Linq;
using Content.Server.ADT.Virology;
using Content.Server.GameTicking;
using Content.Shared.ADT.Interaction.Components;
using Content.Shared.ADT.Virology;
using Content.Shared.Antag;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Movement.Components;
using Content.Shared.Polymorph;
using Content.Shared.Whitelist;
using Content.Shared.Zombies;
using Robust.Shared.GameStates;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.Zombies;

public sealed partial class ZombieSystem
{
    [Dependency] private ADTDiseaseSystem _disease = default!;
    [Dependency] private GameTicker _gameTicker = default!;

    private void InitializeDisease()
    {
        SubscribeLocalEvent<ZombieComponent, EntityZombifiedEvent>(OnZombified);
        SubscribeLocalEvent<ZombieComponent, ADTDiseaseContractAttemptEvent>(OnContractAttempt);
        SubscribeLocalEvent<IncurableZombieComponent, ADTDiseaseStageIncreaseAttemptEvent>(OnInitialStageAttempt);
        SubscribeLocalEvent<InitialInfectedComponent, ComponentStartup>(OnInitialStartup);
        SubscribeLocalEvent<InitialInfectedComponent, ComponentGetStateAttemptEvent>(OnInitialGetState);
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<ZombieComponent, PolymorphedEvent>(OnZombiePolymorphed);
        SubscribeLocalEvent<IncurableZombieComponent, PolymorphedEvent>(OnIncurablePolymorphed);

        InitializeClasses();
    }

    private void OnZombified(Entity<ZombieComponent> ent, ref EntityZombifiedEvent args)
    {
        var disease = ADTDisease.FromPrototype(ProtoMan.Index(ent.Comp.Disease));
        disease.Stage = disease.MaxStages;
        disease.Carrier = true;
        disease.Discovered = true;
        disease.Incurable = true;

        if (TryComp<IncurableZombieComponent>(ent, out var incurable))
        {
            QueueDel(incurable.Action);
            incurable.Action = null;
        }

        _disease.ReplaceAll(ent, disease);

        if (HasComp<IncurableZombieComponent>(ent) || HasComp<InitialInfectedComponent>(ent) || _random.Prob(ent.Comp.ClassChoiceChance))
            GrantClassMenu(ent);

        GrantNightVision(ent);
        DirtyInitialInfected();
    }

    private void OnZombiePolymorphed(Entity<ZombieComponent> ent, ref PolymorphedEvent args)
    {
        if (HasComp<IncurableZombieComponent>(ent))
            return;

        TransferZombie(ent, args.NewEntity);
    }

    private void OnIncurablePolymorphed(Entity<IncurableZombieComponent> ent, ref PolymorphedEvent args)
    {
        var target = args.NewEntity;
        if (target == ent.Owner)
            return;

        if (HasComp<InitialInfectedComponent>(ent))
            EnsureComp<InitialInfectedComponent>(target);

        if (!TryComp<IncurableZombieComponent>(target, out var incurable))
        {
            incurable = AddComp<IncurableZombieComponent>(target);
            if (incurable.Action == null)
                OnPendingMapInit(target, incurable, new MapInitEvent());
        }

        incurable.TurnUnlock = ent.Comp.TurnUnlock;
        incurable.ForcedTurn = ent.Comp.ForcedTurn;

        if (TryComp<ZombieComponent>(ent, out var zombie))
            TransferZombie((ent.Owner, zombie), target);
    }

    private void TransferZombie(Entity<ZombieComponent> ent, EntityUid target)
    {
        if (target == ent.Owner)
            return;

        ZombifyEntity(target);
        if (!TryComp<ZombieComponent>(target, out var zombie))
            return;

        if (ent.Comp.CanChooseClass && !zombie.CanChooseClass)
        {
            GrantClassMenu((target, zombie));
        }
        else if (!ent.Comp.CanChooseClass && zombie.CanChooseClass)
        {
            zombie.CanChooseClass = false;
            ClearClassActions(zombie);
        }

        if (ent.Comp.Class is { } classId && zombie.Class == null && ProtoMan.TryIndex(classId, out var zombieClass))
            ApplyClass((target, zombie), zombieClass);
    }

    private void OnInitialStartup(Entity<InitialInfectedComponent> ent, ref ComponentStartup args)
    {
        DirtyInitialInfected();
    }

    private void OnPlayerAttached(PlayerAttachedEvent args)
    {
        if (CanSeeInitialInfected(args.Entity))
            DirtyInitialInfected();
    }

    private void OnInitialGetState(Entity<InitialInfectedComponent> ent, ref ComponentGetStateAttemptEvent args)
    {
        if (args.Player?.AttachedEntity is { } viewer && !CanSeeInitialInfected(viewer))
            args.Cancelled = true;
    }

    private bool CanSeeInitialInfected(EntityUid uid)
    {
        return HasComp<InitialInfectedComponent>(uid)
            || HasComp<ZombieComponent>(uid)
            || HasComp<ShowAntagIconsComponent>(uid);
    }

    private void DirtyInitialInfected()
    {
        var query = AllEntityQuery<InitialInfectedComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            Dirty(uid, comp);
        }
    }

    private void OnContractAttempt(Entity<ZombieComponent> ent, ref ADTDiseaseContractAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void InfectInitial(Entity<IncurableZombieComponent> ent)
    {
        var disease = ADTDisease.FromPrototype(ProtoMan.Index(ent.Comp.Disease));
        disease.Hide();

        if (_disease.Contract(ent, disease) is { } contracted)
            contracted.Incurable = true;

        var now = _timing.CurTime;
        var unlock = _gameTicker.RoundStartTimeSpan + ent.Comp.TurnDelay;
        ent.Comp.TurnUnlock = unlock > now ? unlock : now;
        ent.Comp.ForcedTurn = ent.Comp.TurnUnlock + ent.Comp.ForcedTurnDelay;

        if (ent.Comp.TurnUnlock > now)
            _actions.SetCooldown(ent.Comp.Action, now, ent.Comp.TurnUnlock);
    }

    private void OnInitialStageAttempt(Entity<IncurableZombieComponent> ent, ref ADTDiseaseStageIncreaseAttemptEvent args)
    {
        if (args.Disease.Prototype != ent.Comp.Disease || HasComp<ZombieComponent>(ent))
            return;

        if (_timing.CurTime >= ent.Comp.ForcedTurn)
            args.Forced = true;
        else if (_timing.CurTime < ent.Comp.TurnUnlock || !_mobState.IsDead(ent))
            args.Cancelled = true;
    }

    private void TryInfect(EntityUid target, ZombieComponent zombie)
    {
        var disease = ADTDisease.FromPrototype(ProtoMan.Index(zombie.Disease));
        _disease.Contract(target, disease, ADTDiseaseSpread.Bites);
    }

    private static Solution ScaleBlood(BloodstreamComponent? stream, Solution reagents)
    {
        var scaled = reagents.Clone();
        if (stream != null)
            scaled.ScaleTo(stream.BloodReferenceSolution.Volume);

        return scaled;
    }

    private void RestrictHands(Entity<HandsComponent> ent, ZombieComponent zombie)
    {
        SetHandWhitelist(ent, zombie.HandWhitelist);
        EnsureComp<BlockCombatModeInteractComponent>(ent);
    }

    private void SetHandWhitelist(Entity<HandsComponent> ent, EntityWhitelist? whitelist)
    {
        var hands = new List<(string Name, Hand Hand)>();
        foreach (var name in _hands.EnumerateHands(ent.AsNullable()).ToList())
        {
            if (_hands.TryGetHand(ent.AsNullable(), name, out var hand))
                hands.Add((name, hand.Value));
        }

        _hands.RemoveHands(ent.AsNullable());

        foreach (var (name, hand) in hands)
        {
            _hands.AddHand(ent.AsNullable(), name, hand with
            {
                Whitelist = whitelist,
            });
        }
    }

    private void ScaleSpeed(EntityUid uid, float modifier)
    {
        if (!TryComp<MovementSpeedModifierComponent>(uid, out var move))
            return;

        _movementSpeedModifier.ChangeBaseSpeed(uid, move.BaseWalkSpeed * modifier, move.BaseSprintSpeed * modifier, move.Acceleration, move);
        _movementSpeedModifier.RefreshMovementSpeedModifiers(uid);
    }
}
