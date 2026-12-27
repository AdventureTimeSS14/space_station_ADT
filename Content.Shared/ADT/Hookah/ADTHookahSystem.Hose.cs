using Content.Shared.Body.Components;
using Content.Shared.DoAfter;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Physics;

namespace Content.Shared.ADT.Hookah;

public sealed partial class ADTHookahSystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IngestionSystem _ingestion = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<EntityUid> _hosesToReturn = new();

    private void InitializeHose()
    {
        SubscribeLocalEvent<ADTHookahComponent, InteractHandEvent>(OnHookahInteractHand);
        SubscribeLocalEvent<ADTHookahComponent, MoveEvent>(OnHookahMove);
        SubscribeLocalEvent<ADTHookahComponent, ComponentShutdown>(OnHookahShutdown);
        SubscribeLocalEvent<ADTHookahComponent, ADTHookahPuffDoAfterEvent>(OnPuffDoAfter);

        SubscribeLocalEvent<ADTHookahHoseComponent, UseInHandEvent>(OnHoseUseInHand);
        SubscribeLocalEvent<ADTHookahHoseComponent, AfterInteractEvent>(OnHoseAfterInteract);
        SubscribeLocalEvent<ADTHookahHoseComponent, GotUnequippedHandEvent>(OnHoseUnequipped);
        SubscribeLocalEvent<ADTHookahHoseComponent, ComponentShutdown>(OnHoseShutdown);

        SubscribeLocalEvent<ADTHookahSmokerComponent, MoveEvent>(OnSmokerMove);
    }

    private void OnHookahInteractHand(Entity<ADTHookahComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (_net.IsClient)
            return;

        var user = args.User;

        if (TryComp<ADTHookahSmokerComponent>(user, out var smoker))
        {
            foreach (var held in smoker.Hoses)
            {
                if (CompOrNull<ADTHookahHoseComponent>(held)?.Hookah != ent.Owner)
                    continue;

                _popup.PopupEntity(Loc.GetString("adt-hookah-hose-already"), ent, user);
                return;
            }
        }

        if (ent.Comp.ActiveHoses.Count >= ent.Comp.Hoses)
        {
            _popup.PopupEntity(Loc.GetString("adt-hookah-hose-all-taken"), ent, user);
            return;
        }

        var hose = Spawn(ent.Comp.HoseProto, Transform(user).Coordinates);
        if (!_hands.TryPickupAnyHand(user, hose, animate: false))
        {
            Del(hose);
            return;
        }

        var hoseComp = EnsureComp<ADTHookahHoseComponent>(hose);
        hoseComp.Hookah = ent;
        hoseComp.Holder = user;
        ent.Comp.ActiveHoses.Add(hose);
        EnsureComp<ADTHookahSmokerComponent>(user).Hoses.Add(hose);

        if (TryComp<JointVisualsComponent>(hose, out var visuals))
        {
            visuals.Target = ent;
            Dirty(hose, visuals);
        }

        _popup.PopupEntity(Loc.GetString("adt-hookah-hose-take"), ent, user);
        UpdateHoseVisuals(ent);
    }

    private void OnHookahMove(Entity<ADTHookahComponent> ent, ref MoveEvent args)
    {
        if (_net.IsClient || ent.Comp.ActiveHoses.Count == 0)
            return;

        foreach (var hose in ent.Comp.ActiveHoses)
        {
            if (CompOrNull<ADTHookahHoseComponent>(hose)?.Holder is { } holder && !InHoseRange(ent, holder))
                _hosesToReturn.Add(hose);
        }

        ReturnPendingHoses();
    }

    private void OnSmokerMove(Entity<ADTHookahSmokerComponent> ent, ref MoveEvent args)
    {
        if (_net.IsClient)
            return;

        foreach (var hose in ent.Comp.Hoses)
        {
            if (CompOrNull<ADTHookahHoseComponent>(hose)?.Hookah is not { } hookah
                || !TryComp<ADTHookahComponent>(hookah, out var hookahComp)
                || !InHoseRange((hookah, hookahComp), ent))
            {
                _hosesToReturn.Add(hose);
            }
        }

        ReturnPendingHoses();
    }

    private void ReturnPendingHoses()
    {
        foreach (var hose in _hosesToReturn)
        {
            if (CompOrNull<ADTHookahHoseComponent>(hose)?.Holder is { } holder)
                _popup.PopupEntity(Loc.GetString("adt-hookah-hose-slips"), holder, holder);

            ReturnHose(hose);
        }

        _hosesToReturn.Clear();
    }

    private bool InHoseRange(Entity<ADTHookahComponent> hookah, EntityUid holder)
    {
        var hookahPos = _transform.GetMapCoordinates(hookah);
        var holderPos = _transform.GetMapCoordinates(holder);
        return hookahPos.InRange(holderPos, hookah.Comp.HoseLength);
    }

    private void OnHookahShutdown(Entity<ADTHookahComponent> ent, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        foreach (var hose in ent.Comp.ActiveHoses.ToArray())
        {
            ReturnHose(hose);
        }
    }

    private void OnHoseUnequipped(Entity<ADTHookahHoseComponent> ent, ref GotUnequippedHandEvent args)
    {
        if (_net.IsClient)
            return;

        ReturnHose(ent);
    }

    private void ReturnHose(EntityUid hose)
    {
        if (!TerminatingOrDeleted(hose))
            QueueDel(hose);
    }

    private void OnHoseShutdown(Entity<ADTHookahHoseComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Hookah is { } hookah && TryComp<ADTHookahComponent>(hookah, out var hookahComp))
        {
            hookahComp.ActiveHoses.Remove(ent);
            if (!TerminatingOrDeleted(hookah))
                UpdateHoseVisuals((hookah, hookahComp));
        }

        if (ent.Comp.Holder is { } holder && TryComp<ADTHookahSmokerComponent>(holder, out var smoker))
        {
            smoker.Hoses.Remove(ent);
            if (smoker.Hoses.Count == 0)
                RemComp<ADTHookahSmokerComponent>(holder);
        }
    }

    private void OnHoseUseInHand(Entity<ADTHookahHoseComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (_net.IsClient)
            return;

        TryStartPuff(ent, args.User);
    }

    private void OnHoseAfterInteract(Entity<ADTHookahHoseComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || args.Target != args.User)
            return;

        args.Handled = true;
        if (_net.IsClient)
            return;

        TryStartPuff(ent, args.User);
    }

    private void TryStartPuff(Entity<ADTHookahHoseComponent> ent, EntityUid user)
    {
        if (ent.Comp.Hookah is not { } hookah || !TryComp<ADTHookahComponent>(hookah, out var hookahComp))
            return;

        if (!HasComp<BloodstreamComponent>(user))
        {
            _popup.PopupEntity(Loc.GetString("adt-hookah-puff-cant"), user, user);
            return;
        }

        if (!_ingestion.HasMouthAvailable(user, user))
            return;

        var doAfter = new DoAfterArgs(EntityManager, user, hookahComp.PuffDelay, new ADTHookahPuffDoAfterEvent(), hookah, target: hookah, used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            BlockDuplicate = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        hookahComp.Puffing++;
        UpdateHoseVisuals((hookah, hookahComp));

        var hasLiquid = HasLiquid((hookah, hookahComp));
        if (hasLiquid && !Exists(hookahComp.PuffAudio))
        {
            var offset = _random.NextFloat(0f, hookahComp.PuffSoundMaxOffset);
            var audioParams = hookahComp.PuffSound.Params.WithPlayOffset(offset);
            hookahComp.PuffAudio = _audio.PlayPvs(hookahComp.PuffSound, hookah, audioParams)?.Entity;
        }

        var startMessage = hasLiquid
            ? "adt-hookah-puff-start"
            : "adt-hookah-puff-start-dry";
        _popup.PopupEntity(Loc.GetString(startMessage), user, user);
    }

    private void StopPuffing(Entity<ADTHookahComponent> ent)
    {
        ent.Comp.Puffing = Math.Max(0, ent.Comp.Puffing - 1);
        if (ent.Comp.Puffing == 0)
            ent.Comp.PuffAudio = _audio.Stop(ent.Comp.PuffAudio);

        UpdateHoseVisuals(ent);
    }

    private bool HasLiquid(Entity<ADTHookahComponent> ent)
    {
        return _solutions.TryGetSolution(ent.Owner, ent.Comp.FlaskSolution, out _, out var flask) && flask.Volume > 0;
    }

    private void UpdateHoseVisuals(Entity<ADTHookahComponent> ent)
    {
        _appearance.SetData(ent, ADTHookahVisuals.HoseFree, ent.Comp.ActiveHoses.Count < ent.Comp.Hoses);
        _appearance.SetData(ent, ADTHookahVisuals.Bubbling, ent.Comp.Puffing > 0 && HasLiquid(ent));
    }
}
