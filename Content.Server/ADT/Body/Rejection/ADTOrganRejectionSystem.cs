using System.Linq;
using Content.Shared.ADT.Body.Limbs;
using Content.Shared.ADT.Body.OrganHealth;
using Content.Shared.ADT.Body.Prosthesis;
using Content.Shared.Body;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.StatusEffectNew;
using Content.Shared.Zombies;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Body.Rejection;

public sealed class ADTOrganRejectionSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private OrganHealthSystem _organHealth = default!;
    [Dependency] private RoboticPartSystem _roboticPart = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OrganComponent, OrganGotInsertedEvent>(OnInserted);
        SubscribeLocalEvent<ADTOrganRejectionComponent, OrganGotRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<ADTOrganImmunityComponent, RejuvenateEvent>(OnRejuvenate);
    }

    private void OnInserted(Entity<OrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (!TryComp<ADTOrganImmunityComponent>(args.Target, out var immunity) || !IsForeign(ent, args.Target, immunity))
            return;

        if (TryComp<ADTOrganAcceptedComponent>(ent, out var accepted) && (accepted.Universal || accepted.Body == args.Target))
            return;

        var rejection = EnsureComp<ADTOrganRejectionComponent>(ent);
        rejection.NextUpdate = _timing.CurTime + immunity.UpdateInterval;
    }

    private void OnRemoved(Entity<ADTOrganRejectionComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (!TerminatingOrDeleted(ent))
            RemComp<ADTOrganRejectionComponent>(ent);
    }

    private void OnRejuvenate(Entity<ADTOrganImmunityComponent> ent, ref RejuvenateEvent args)
    {
        foreach (var organ in _body.EnumerateOrgans<ADTOrganRejectionComponent>(ent.Owner))
        {
            organ.Comp2.Progress = 0f;
        }
    }

    private bool IsForeign(Entity<OrganComponent> organ, EntityUid body, ADTOrganImmunityComponent immunity)
    {
        if (organ.Comp.Category is not { } category || immunity.IgnoredCategories.Contains(category))
            return false;

        if (!HasComp<OrganHealthComponent>(organ) && !HasComp<LimbOrganComponent>(organ))
            return false;

        if (_roboticPart.IsRobotic(organ))
            return false;

        if (!TryComp<InitialBodyComponent>(body, out var initialBody) || Prototype(organ) is not { } proto)
            return false;

        var organs = initialBody.Organs;
        return !organs.TryGetValue(category, out var native) || !IsRelated(proto.ID, native.Id);
    }

    private bool IsRelated(string organ, string native)
    {
        return ProtoMan.EnumerateParents<EntityPrototype>(organ, true).Any(parent => parent.ID == native)
               || ProtoMan.EnumerateParents<EntityPrototype>(native).Any(parent => parent.ID == organ);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var lostLimbs = new List<(EntityUid Limb, EntityUid Body, LocId Popup)>();

        var query = EntityQueryEnumerator<ADTOrganRejectionComponent, OrganComponent>();
        while (query.MoveNext(out var uid, out var rejection, out var organ))
        {
            if (now < rejection.NextUpdate)
                continue;

            if (organ.Body is not { } body || !TryComp<ADTOrganImmunityComponent>(body, out var immunity))
            {
                RemCompDeferred<ADTOrganRejectionComponent>(uid);
                continue;
            }

            rejection.NextUpdate = now + immunity.UpdateInterval;

            if (_mobState.IsDead(body) || HasComp<ZombieComponent>(body))
                continue;

            if (_status.HasStatusEffect(body, immunity.SuppressionEffect))
            {
                Suppress((uid, rejection), body, immunity);
                continue;
            }

            rejection.Progress = Math.Min(1f, rejection.Progress + Share(immunity.UpdateInterval, immunity.RejectionTime));

            if (rejection.Progress >= 1f && HasComp<LimbOrganComponent>(uid))
            {
                lostLimbs.Add((uid, body, immunity.LimbLostPopup));
                continue;
            }

            Reject((uid, rejection), body, immunity);
        }

        foreach (var (limb, body, popup) in lostLimbs)
        {
            _popup.PopupEntity(Loc.GetString(popup, ("organ", limb)), body, body, PopupType.LargeCaution);
            _body.TryRemoveOrgan(limb);
        }
    }

    private static float Share(TimeSpan interval, TimeSpan total)
    {
        return total <= TimeSpan.Zero ? 1f : (float) (interval / total);
    }

    private void Suppress(Entity<ADTOrganRejectionComponent> organ, EntityUid body, ADTOrganImmunityComponent immunity)
    {
        var recovery = Share(immunity.UpdateInterval, immunity.RejectionTime) * immunity.SuppressedRecovery;
        organ.Comp.Progress = Math.Max(0f, organ.Comp.Progress - recovery);
        organ.Comp.Adaptation += Share(immunity.UpdateInterval, immunity.AdaptationTime);

        if (organ.Comp.Adaptation < 1f)
            return;

        EnsureComp<ADTOrganAcceptedComponent>(organ).Body = body;
        RemCompDeferred<ADTOrganRejectionComponent>(organ);
        _popup.PopupEntity(Loc.GetString(immunity.AcceptedPopup, ("organ", organ.Owner)), body, body, PopupType.Medium);
    }

    private void Reject(Entity<ADTOrganRejectionComponent> organ, EntityUid body, ADTOrganImmunityComponent immunity)
    {
        var progress = organ.Comp.Progress;
        if (progress < immunity.MildThreshold)
            return;

        var failed = progress >= 1f;
        var severe = progress >= immunity.SevereThreshold;

        if (severe)
        {
            _damageable.TryChangeDamage(body, failed ? immunity.FailedDamage : immunity.SevereDamage, ignoreResistances: true, interruptsDoAfters: false);
            DamageOrgan(organ, immunity, failed);
        }

        if (_mobState.IsIncapacitated(body) || !_random.Prob(immunity.SymptomChance))
            return;

        var popup = failed ? immunity.FailedPopup : severe ? immunity.SeverePopup : immunity.MildPopup;
        _popup.PopupEntity(Loc.GetString(popup, ("organ", organ.Owner)), body, body, severe ? PopupType.MediumCaution : PopupType.SmallCaution);
    }

    private void DamageOrgan(EntityUid organ, ADTOrganImmunityComponent immunity, bool failed)
    {
        if (!TryComp<OrganHealthComponent>(organ, out var health))
            return;

        var maxDamage = health.MaxDamage;
        if (failed)
        {
            _organHealth.Rot((organ, health), maxDamage);
            return;
        }

        _organHealth.ChangeDamage((organ, health), maxDamage * Share(immunity.UpdateInterval, immunity.RejectionTime * (1f - immunity.SevereThreshold)));
    }
}
