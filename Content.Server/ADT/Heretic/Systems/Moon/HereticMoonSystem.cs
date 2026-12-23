using Content.Server.ADT.Hallucinations.Components;
using Content.Server.ADT.Hallucinations.Systems;
using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.ADT.Heretic.Moon;
using Content.Shared.ADT.Heretic.Systems.Moon;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.EntityEffects.Effects.StatusEffects;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Heretic;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Station;
using Content.Shared.Stunnable;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Heretic.Systems.Moon;

public sealed partial class HereticMoonSystem : SharedHereticMoonSystem
{
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedStationSystem _station = default!;
    [Dependency] private readonly SchizophreniaSystem _schizophrenia = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MoonConvertedComponent, ComponentStartup>(OnConvertedStartup);
        SubscribeLocalEvent<MoonConvertedComponent, ComponentShutdown>(OnConvertedShutdown);
        SubscribeLocalEvent<MoonConvertedComponent, DamageChangedEvent>(OnReleaseDamage<MoonConvertedComponent>);
        SubscribeLocalEvent<MoonMarkStatusComponent, ComponentStartup>(OnMarkStartup);
        SubscribeLocalEvent<MoonMarkStatusComponent, DamageChangedEvent>(OnReleaseDamage<MoonMarkStatusComponent>);

        SubscribeLocalEvent<HereticSanityComponent, ExaminedEvent>(OnSanityExamined);
        SubscribeLocalEvent<HereticSanityComponent, ComponentShutdown>(OnSanityShutdown);
        SubscribeLocalEvent<CanHallucinateComponent, MoonHallucinationsEvent>(OnMoonHallucinations);

        SubscribeLocalEvent<MoonPassiveComponent, BeforeStatusEffectAddedEvent>(OnPassiveBeforeStatus);
        SubscribeLocalEvent<MoonPassiveComponent, Content.Shared.StatusEffect.BeforeOldStatusEffectAddedEvent>(OnPassiveBeforeOldStatus);

        SubscribeLocalEvent<MoonIllusionComponent, DamageChangedEvent>(OnIllusionDamage);

        InitializeParade();
        InitializeAmulet();
        InitializeRegalia();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = Timing.CurTime;
        UpdateSanity(now);
        UpdatePassive(now);
        UpdateAura(now);
        UpdateHallucinations(now);
        UpdateParade();
        UpdateRegalia(now);
    }

    private void OnReleaseDamage<T>(Entity<T> ent, ref DamageChangedEvent args) where T : BaseMoonReleaseOnDamageComponent
    {
        if (!args.DamageIncreased || args.DamageDelta == null)
            return;

        ent.Comp.DamageSustained += args.DamageDelta.GetTotal().Float();
        if (ent.Comp.DamageSustained < ent.Comp.ReleaseThreshold)
            return;

        Status.TryRemoveStatusEffect(ent, ent.Comp.Status);

        if (ent.Comp.ReleasePopup is { } popup)
            _popup.PopupEntity(Loc.GetString(popup), ent, ent);
    }

    private void OnConvertedStartup(Entity<MoonConvertedComponent> ent, ref ComponentStartup args)
    {
        Status.TrySetStatusEffectDuration(ent, ent.Comp.MuteStatus);
        _popup.PopupEntity(Loc.GetString("heretic-moon-converted-popup"), ent, ent);
    }

    private void OnConvertedShutdown(Entity<MoonConvertedComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        Status.TryRemoveStatusEffect(ent, ent.Comp.MuteStatus);
        RemCompDeferred<MoonLunaticComponent>(ent);
    }

    private void OnMarkStartup(Entity<MoonMarkStatusComponent> ent, ref ComponentStartup args)
    {
        Chat.TryEmoteWithoutChat(ent, "Laugh");
        _popup.PopupEntity(Loc.GetString("heretic-moon-mark-popup"), ent, ent);
    }

    private void OnSanityExamined(Entity<HereticSanityComponent> ent, ref ExaminedEvent args)
    {
        var frac = ent.Comp.Max > 0f ? ent.Comp.Current / ent.Comp.Max : 1f;
        var key = frac switch
        {
            > 0.66f => "heretic-moon-sanity-calm",
            > 0.33f => "heretic-moon-sanity-uneasy",
            > 0.16f => "heretic-moon-sanity-fraying",
            _ => "heretic-moon-sanity-shattered",
        };

        args.PushMarkup(Loc.GetString(key));
    }

    private void OnSanityShutdown(Entity<HereticSanityComponent> ent, ref ComponentShutdown args)
    {
        _alerts.ClearAlert(ent.Owner, ent.Comp.Alert);
    }

    private void OnMoonHallucinations(Entity<CanHallucinateComponent> ent, ref MoonHallucinationsEvent args)
    {
        if (!Heretic.IsHereticOrGhoul(ent))
            _schizophrenia.AddOrAdjustHallucinations(ent.Owner, "HereticMoonPack", args.Duration, StatusEffectMetabolismType.Update);
    }

    private void OnPassiveBeforeStatus(Entity<MoonPassiveComponent> ent, ref BeforeStatusEffectAddedEvent args)
    {
        if (!args.Cancelled && ent.Comp.BlockedStatuses.Contains(args.Effect) && HasSleepImmunity(ent))
            args.Cancelled = true;
    }

    private void OnPassiveBeforeOldStatus(Entity<MoonPassiveComponent> ent, ref Content.Shared.StatusEffect.BeforeOldStatusEffectAddedEvent args)
    {
        if (!args.Cancelled && ent.Comp.BlockedOldStatuses.Contains(args.EffectKey) && HasSleepImmunity(ent))
            args.Cancelled = true;
    }

    private bool HasSleepImmunity(Entity<MoonPassiveComponent> ent)
    {
        return Heretic.TryGetHereticComponent(ent, out var heretic, out _) && heretic.PathStage >= ent.Comp.SleepImmunityStage;
    }

    private void UpdateSanity(TimeSpan now)
    {
        var query = EntityQueryEnumerator<HereticSanityComponent>();
        while (query.MoveNext(out var uid, out var sanity))
        {
            if (now < sanity.NextRegen)
                continue;

            sanity.NextRegen = now + sanity.RegenInterval;

            if (sanity.Current < sanity.Max)
            {
                sanity.Current = Math.Min(sanity.Max, sanity.Current + sanity.RegenPerSecond * (float) sanity.RegenInterval.TotalSeconds);
                Dirty(uid, sanity);
            }

            if (!HasComp<MoonPassiveComponent>(uid) && !HasComp<MoonLunaticComponent>(uid))
                continue;

            var step = sanity.Max / (sanity.AlertSeverities - 1);
            var severity = (short) Math.Clamp(1 + (int) ((sanity.Max - sanity.Current) / step), 1, sanity.AlertSeverities);
            if (sanity.LastSeverity == severity)
                continue;

            sanity.LastSeverity = severity;
            _alerts.ShowAlert(uid, sanity.Alert, severity);
        }
    }

    private void UpdatePassive(TimeSpan now)
    {
        var query = EntityQueryEnumerator<MoonPassiveComponent>();
        while (query.MoveNext(out var uid, out var passive))
        {
            if (now < passive.NextHeal)
                continue;

            passive.NextHeal = now + passive.HealInterval;

            if (!Heretic.TryGetHereticComponent(uid, out var heretic, out _))
                continue;

            var seconds = (float) passive.HealInterval.TotalSeconds;
            var heal = heretic.Ascended
                ? passive.AscendedHeal * seconds
                : Math.Max(passive.MinHeal, Math.Max(1, heretic.PathStage) * passive.HealPerStage * seconds);

            if (!heretic.Ascended && !passive.AmuletEquipped)
                heal *= passive.NoAmuletMultiplier;

            _damage.TryChangeDamage(uid, new DamageSpecifier(_proto.Index(passive.HealType), -heal), true, false);
        }
    }

    private void UpdateAura(TimeSpan now)
    {
        var query = EntityQueryEnumerator<MoonAscensionAuraComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var aura, out var xform))
        {
            if (now < aura.NextTick)
                continue;

            aura.NextTick = now + aura.TickInterval;

            var station = _station.GetOwningStation(uid);
            _mobs.Clear();
            _lookup.GetEntitiesInRange(xform.Coordinates, aura.Radius, _mobs);
            foreach (var mob in _mobs)
            {
                if (mob.Owner == uid ||
                    _mobState.IsDead(mob) ||
                    IsHereticOrLunatic(mob) ||
                    !HasComp<ActorComponent>(mob) ||
                    _station.GetOwningStation(mob) != station)
                    continue;

                AffectByAura(uid, aura, mob);
            }
        }
    }

    private void AffectByAura(EntityUid heretic, MoonAscensionAuraComponent aura, EntityUid mob)
    {
        if (Random.Prob(aura.HallucinationChance))
            CauseHallucinations(mob, 1, 15f, false);

        AdjustSanity(mob, -aura.SanityDamage);

        if (Status.HasStatusEffect(mob, aura.ConfusionStatus))
            _popup.PopupEntity(Loc.GetString("heretic-moon-aura-cacophony"), mob, mob);

        Status.TryAddStatusEffectDuration(mob, aura.ConfusionStatus, aura.ConfusionTime);
        Status.TryAddStatusEffectDuration(mob, BlindnessSystem.BlindingStatusEffect, aura.BlindnessTime);

        if (GetSanity(mob) > aura.ConvertThreshold)
            return;

        if (!HasComp<MindShieldComponent>(mob))
        {
            ConvertToLunatic(mob, heretic);
            return;
        }

        _popup.PopupEntity(Loc.GetString("heretic-moon-aura-mindshield"), mob, mob, PopupType.Large);

        var blast = new HashSet<Entity<MobStateComponent>>();
        _lookup.GetEntitiesInRange(Transform(mob).Coordinates, aura.BlastRadius, blast);
        foreach (var caught in blast)
        {
            _damage.TryChangeDamage(caught.Owner, aura.MindShieldBlast, true, false, origin: heretic);
        }
    }

    private void UpdateHallucinations(TimeSpan now)
    {
        var query = EntityQueryEnumerator<MoonHallucinationComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.DespawnAt || comp.Victim is not { } victim || TerminatingOrDeleted(victim))
            {
                QueueDel(uid);
                continue;
            }

            if (now < comp.NextMove)
                continue;

            comp.NextMove = now + comp.MoveInterval;

            var coords = Xform.GetMapCoordinates(victim);
            if (coords.MapId == MapId.Nullspace)
            {
                QueueDel(uid);
                continue;
            }

            Xform.SetMapCoordinates(uid, coords.Offset(Random.NextVector2(-comp.MoveRange, comp.MoveRange)));
        }
    }

    private void OnIllusionDamage(Entity<MoonIllusionComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta == null)
            return;

        if (args.Origin is { } attacker && Heretic.IsHereticOrGhoul(attacker))
            return;

        _audio.PlayPvs(ent.Comp.Sound, ent);

        var caster = ent.Comp.Caster;
        var channel = caster != null && TryComp<MoonPassiveComponent>(caster, out var passive) && passive.AmuletEquipped;

        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Radius, _mobs);
        foreach (var mob in _mobs)
        {
            if (IsHereticOrLunatic(mob) || HasComp<MoonIllusionComponent>(mob))
                continue;

            if (channel)
                ChannelAmulet(caster!.Value, mob);

            _stun.TryUpdateParalyzeDuration(mob.Owner, ent.Comp.StunTime);
            _stun.TryKnockdown(mob.Owner, ent.Comp.StunTime, true);
            _damage.TryChangeDamage(mob.Owner, ent.Comp.Damage, true, origin: ent);
            AdjustSanity(mob, -ent.Comp.SanityDamage);
        }

        QueueDel(ent);
    }

    public void ConvertToLunatic(EntityUid target, EntityUid master)
    {
        var lunatic = EnsureComp<MoonLunaticComponent>(target);
        lunatic.Master = master;
        Dirty(target, lunatic);

        Status.TryAddStatusEffectDuration(target, lunatic.ConvertStatus, lunatic.ConvertTime);

        foreach (var action in lunatic.Actions)
        {
            _actions.AddAction(target, action);
        }

        if (lunatic.Gift is { } gift)
            Spawn(gift, Transform(target).Coordinates);

        RechargeMoonSpells(master);
        CauseHallucinations(target, lunatic.Hallucinations, lunatic.HallucinationTime, true);
    }

    private void RechargeMoonSpells(EntityUid heretic)
    {
        if (!TryComp(heretic, out MoonPassiveComponent? passive))
            return;

        var now = Timing.CurTime;
        foreach (var action in _actions.GetActions(heretic))
        {
            if (action.Comp.Cooldown is not { } cooldown ||
                Prototype(action) is not { } proto ||
                !passive.RechargedActions.Contains(proto.ID))
                continue;

            var remaining = cooldown.End - now;
            if (remaining <= TimeSpan.Zero)
                continue;

            var reduced = remaining - (cooldown.End - cooldown.Start) * passive.RechargeFraction;
            if (reduced <= TimeSpan.Zero)
                _actions.ClearCooldown(action.AsNullable());
            else
                _actions.SetCooldown(action.AsNullable(), cooldown.Start, now + reduced);
        }
    }
}
