using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Gibbing;
using Content.Shared.Mobs;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using BeforeOldStatusEffectAddedEvent = Content.Shared.StatusEffect.BeforeOldStatusEffectAddedEvent;

namespace Content.Server.ADT.Heretic.Systems.Moon;

public sealed partial class HereticMoonSystem
{
    [Dependency] private readonly GibbingSystem _gibbing = default!;

    private void InitializeRegalia()
    {
        SubscribeLocalEvent<MoonRegaliaWearerComponent, BeforeDamageChangedEvent>(OnRegaliaBeforeDamage);
        SubscribeLocalEvent<MoonRegaliaWearerComponent, DamageChangedEvent>(OnRegaliaDamageChanged);
        SubscribeLocalEvent<MoonRegaliaWearerComponent, MobStateChangedEvent>(OnRegaliaMobState);
        SubscribeLocalEvent<MoonRegaliaWearerComponent, BeforeStatusEffectAddedEvent>(OnRegaliaBeforeStatus);
        SubscribeLocalEvent<MoonRegaliaWearerComponent, BeforeOldStatusEffectAddedEvent>(OnRegaliaBeforeOldStatus);
        SubscribeLocalEvent<MoonRegaliaWearerComponent, KnockDownAttemptEvent>(OnRegaliaKnockdown);
        SubscribeLocalEvent<MoonRegaliaWearerComponent, ComponentShutdown>(OnRegaliaShutdown);
    }

    private void OnRegaliaBeforeDamage(Entity<MoonRegaliaWearerComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled || args.Damage.Empty)
            return;

        var total = args.Damage.GetTotal().Float() * ent.Comp.DamageMultiplier;
        if (total <= 0f)
            return;

        args.Damage = new DamageSpecifier(_proto.Index(ent.Comp.ConvertedDamageType), total);
    }

    private void OnRegaliaDamageChanged(Entity<MoonRegaliaWearerComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageDelta == null ||
            !args.DamageDelta.DamageDict.TryGetValue(ent.Comp.ConvertedDamageType, out var delta))
            return;

        ent.Comp.BrainDamage = Math.Max(0f, ent.Comp.BrainDamage + delta.Float());

        short severity = 1;
        for (var i = ent.Comp.BrainThresholds.Count - 1; i >= 0; i--)
        {
            if (ent.Comp.BrainDamage < ent.Comp.BrainThresholds[i])
                continue;

            severity = (short) (i + 1);
            break;
        }

        _alerts.ShowAlert(ent.Owner, ent.Comp.Alert, severity);
    }

    private void OnRegaliaMobState(Entity<MoonRegaliaWearerComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            _gibbing.Gib(ent);
    }

    private void OnRegaliaBeforeStatus(Entity<MoonRegaliaWearerComponent> ent, ref BeforeStatusEffectAddedEvent args)
    {
        if (ent.Comp.BlockedStatuses.Contains(args.Effect))
            args.Cancelled = true;
    }

    private void OnRegaliaBeforeOldStatus(Entity<MoonRegaliaWearerComponent> ent, ref BeforeOldStatusEffectAddedEvent args)
    {
        if (ent.Comp.BlockedOldStatuses.Contains(args.EffectKey))
            args.Cancelled = true;
    }

    private void OnRegaliaKnockdown(Entity<MoonRegaliaWearerComponent> ent, ref KnockDownAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnRegaliaShutdown(Entity<MoonRegaliaWearerComponent> ent, ref ComponentShutdown args)
    {
        if (!HasComp<HereticSanityComponent>(ent))
            _alerts.ClearAlert(ent.Owner, ent.Comp.Alert);
    }

    private void UpdateRegalia(TimeSpan now)
    {
        var query = EntityQueryEnumerator<MoonRegaliaWearerComponent>();
        while (query.MoveNext(out var uid, out var regalia))
        {
            if (now < regalia.NextBurn)
                continue;

            regalia.NextBurn = now + regalia.BurnInterval;

            if (_mobState.IsDead(uid) || IsHereticOrLunatic(uid))
                continue;

            _damage.TryChangeDamage(uid, regalia.BurnDamage, true);
            Chat.TryEmoteWithoutChat(uid, "Laugh");
        }
    }
}
