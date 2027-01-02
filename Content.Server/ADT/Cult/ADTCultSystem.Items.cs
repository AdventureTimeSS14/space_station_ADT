using System.Linq;
using Content.Shared.Actions;
using Content.Shared.ADT.Cult;
using Content.Shared.Damage;
using Content.Shared.Hands;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory.Events;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private ViewSubscriberSystem _viewSubscriber = default!;

    private void InitializeItems()
    {
        SubscribeLocalEvent<ADTCultStoneComponent, UseInHandEvent>(OnStoneUse);
        SubscribeLocalEvent<ADTCultStoneComponent, GetVerbsEvent<AlternativeVerb>>(OnStoneVerbs);
        SubscribeLocalEvent<ADTCultStoneComponent, GotUnequippedHandEvent>(OnStoneDropped);
        SubscribeLocalEvent<ADTCultStoneComponent, ComponentShutdown>(OnStoneShutdown);
        SubscribeLocalEvent<ADTCultStatueComponent, ComponentShutdown>(OnStatueShutdown);
        SubscribeLocalEvent<ADTCultBladeComponent, GetItemActionsEvent>(OnBladeActions);
        SubscribeLocalEvent<ADTCultBladeComponent, ADTCultSummonShieldEvent>(OnSummonShield);
        SubscribeLocalEvent<ADTCultBladeComponent, GotEquippedHandEvent>(OnBladeEquipped);
        SubscribeLocalEvent<ADTCultMirrorShieldComponent, GotUnequippedHandEvent>(OnShieldDropped);
        SubscribeLocalEvent<ADTCultBlindfoldComponent, BeingEquippedAttemptEvent>(OnBlindfoldAttempt);
    }

    private void OnStoneVerbs(Entity<ADTCultStoneComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !IsCultist(args.User))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(ent.Comp.Capture ? "adt-cult-stone-mode-normal" : "adt-cult-stone-mode-capture"),
            Act = () =>
            {
                ent.Comp.Capture = !ent.Comp.Capture;
                Popup.PopupEntity(Loc.GetString(ent.Comp.Capture ? "adt-cult-stone-set-capture" : "adt-cult-stone-set-normal"), user, user);
            },
        });
    }

    private void OnStoneUse(Entity<ADTCultStoneComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !IsCultist(args.User) || !TryComp<ActorComponent>(args.User, out var actor))
            return;

        args.Handled = true;

        if (ent.Comp.Statue != null)
        {
            StopWatching(ent);
            return;
        }

        var statues = new List<EntityUid>();
        var query = EntityQueryEnumerator<ADTCultStatueComponent>();
        while (query.MoveNext(out var uid, out var statue))
        {
            if (statue.Viewpoint && HasComp<ADTCultCaptureComponent>(uid) == ent.Comp.Capture)
                statues.Add(uid);
        }

        if (statues.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-stone-nothing"), args.User, args.User);
            return;
        }

        var target = _random.Pick(statues);
        ent.Comp.User = args.User;
        ent.Comp.Statue = target;
        _viewSubscriber.AddViewSubscriber(target, actor.PlayerSession);
        _eye.SetTarget(args.User, target);
        _appearance.SetData(target, ADTCultStructureVisuals.Active, true);
    }

    private void StopWatching(Entity<ADTCultStoneComponent> ent)
    {
        if (ent.Comp.Statue is { } statue && !TerminatingOrDeleted(statue))
        {
            _appearance.SetData(statue, ADTCultStructureVisuals.Active, false);

            if (TryComp<ActorComponent>(ent.Comp.User, out var actor))
                _viewSubscriber.RemoveViewSubscriber(statue, actor.PlayerSession);
        }

        if (ent.Comp.User is { } user && !TerminatingOrDeleted(user))
            _eye.SetTarget(user, null);

        ent.Comp.Statue = null;
        ent.Comp.User = null;
    }

    private void OnStoneDropped(Entity<ADTCultStoneComponent> ent, ref GotUnequippedHandEvent args)
    {
        StopWatching(ent);
    }

    private void OnStoneShutdown(Entity<ADTCultStoneComponent> ent, ref ComponentShutdown args)
    {
        StopWatching(ent);
    }

    private void OnStatueShutdown(Entity<ADTCultStatueComponent> ent, ref ComponentShutdown args)
    {
        var query = EntityQueryEnumerator<ADTCultStoneComponent>();
        while (query.MoveNext(out var uid, out var stone))
        {
            if (stone.Statue != ent.Owner)
                continue;

            var user = stone.User;
            StopWatching((uid, stone));

            if (user is not { } victim || TerminatingOrDeleted(victim))
                continue;

            Damage(victim, stone.PainDamage, 0);
            Popup.PopupEntity(Loc.GetString("adt-cult-stone-pain"), victim, victim, PopupType.LargeCaution);
        }
    }

    private void OnBladeActions(Entity<ADTCultBladeComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.InHands && IsCultist(args.User) && HasTech(ADTCultTech.MirrorShield))
            args.AddAction(ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnBladeEquipped(Entity<ADTCultBladeComponent> ent, ref GotEquippedHandEvent args)
    {
        if (!IsCultist(args.User))
            Popup.PopupEntity(Loc.GetString("adt-cult-blade-fear"), args.User, args.User, PopupType.MediumCaution);
    }

    private void OnSummonShield(Entity<ADTCultBladeComponent> ent, ref ADTCultSummonShieldEvent args)
    {
        if (args.Handled || !IsCultist(args.Performer))
            return;

        var shield = Spawn(ent.Comp.Shield, Transform(args.Performer).Coordinates);
        if (!_hands.TryPickupAnyHand(args.Performer, shield, checkActionBlocker: false))
        {
            QueueDel(shield);
            Popup.PopupEntity(Loc.GetString("adt-cult-shield-hands"), args.Performer, args.Performer);
            return;
        }

        args.Handled = true;
    }

    private void OnShieldDropped(Entity<ADTCultMirrorShieldComponent> ent, ref GotUnequippedHandEvent args)
    {
        QueueDel(ent);
    }

    private void OnBlindfoldAttempt(Entity<ADTCultBlindfoldComponent> ent, ref BeingEquippedAttemptEvent args)
    {
        if (args.Cancelled || IsCultist(args.EquipTarget))
            return;

        args.Reason = "adt-cult-blindfold-reject";
        args.Cancel();
        _status.TryAddStatusEffectDuration(args.EquipTarget, ent.Comp.Effect, ent.Comp.Blur);
    }
}
