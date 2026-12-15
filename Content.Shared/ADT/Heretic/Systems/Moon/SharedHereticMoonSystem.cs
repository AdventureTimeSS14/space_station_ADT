using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.ADT.Heretic.Moon;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.Jittering;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Interaction.Events;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Random;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Heretic.Systems.Moon;

public abstract class SharedHereticMoonSystem : EntitySystem
{
    [Dependency] protected readonly IGameTiming Timing = default!;
    [Dependency] protected readonly INetManager Net = default!;
    [Dependency] protected readonly IRobustRandom Random = default!;
    [Dependency] protected readonly SharedHereticSystem Heretic = default!;
    [Dependency] protected readonly StatusEffectsSystem Status = default!;
    [Dependency] protected readonly SharedTransformSystem Xform = default!;
    [Dependency] protected readonly SharedChatSystem Chat = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedJitteringSystem _jitter = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MoonConfusedComponent, InteractionAttemptEvent>(OnConfusedInteraction);
    }

    private void OnConfusedInteraction(Entity<MoonConfusedComponent> ent, ref InteractionAttemptEvent args)
    {
        args.Cancelled = true;
    }

    public bool IsHereticOrLunatic(EntityUid uid)
    {
        return HasComp<MoonLunaticComponent>(uid) || Heretic.IsHereticOrGhoul(uid);
    }

    public bool TryAddMoonStatus(EntityUid target, EntProtoId status, TimeSpan duration)
    {
        if (IsHereticOrLunatic(target))
            return false;

        return Status.TryAddStatusEffectDuration(target, status, duration);
    }

    public void ApplyBladeEffect(EntityUid performer, EntityUid target)
    {
        if (!TryComp<MoonPassiveComponent>(performer, out var passive) || !HasComp<MobStateComponent>(target))
            return;

        AdjustSanity(target, -passive.BladeSanityDamage);

        var sane = !_mobState.IsIncapacitated(target) && GetSanity(target) >= passive.BladeSaneThreshold;
        _damageable.TryChangeDamage(target, sane ? passive.BladeDamage : passive.BladeWeakenedDamage, origin: performer);
        _jitter.DoJitter(target, passive.BladeJitterTime, true);
        CauseHallucinations(target, passive.HallucinationCount, passive.HallucinationDuration, true);
    }

    public void ApplyGraspEffect(EntityUid performer, EntityUid target, int stage)
    {
        if (!TryComp<MoonPassiveComponent>(performer, out var passive))
            return;

        Status.TryAddStatusEffectDuration(performer, passive.GraspHideStatus, passive.GraspHideTime);

        if (target == performer || !HasComp<MobStateComponent>(target) || IsHereticOrLunatic(target))
            return;

        AdjustSanity(target, -passive.GraspSanityDamage);

        if (stage >= passive.GraspMarkStage)
            Status.TryAddStatusEffectDuration(target, passive.MarkStatus, passive.GraspStatusTime);

        Status.TryAddStatusEffectDuration(target, passive.ConfusedStatus, passive.GraspStatusTime);
        CauseHallucinations(target, passive.HallucinationCount, passive.HallucinationDuration, false);
    }

    public void ApplyMarkEffect(EntityUid performer, EntityUid target)
    {
        if (!TryComp<MoonPassiveComponent>(performer, out var passive))
            return;

        _jitter.DoJitter(target, passive.MarkJitterTime, true);
        Status.TryAddStatusEffectDuration(target, passive.MarkSlurStatus, passive.MarkSlurTime);
        _damageable.TryChangeDamage(target, passive.MarkDamage, origin: performer);
    }

    public float GetSanity(EntityUid uid)
    {
        return TryComp<HereticSanityComponent>(uid, out var sanity) ? sanity.Current : float.MaxValue;
    }

    public void AdjustSanity(EntityUid uid, float amount)
    {
        var sanity = EnsureComp<HereticSanityComponent>(uid);
        var value = Math.Clamp(sanity.Current + amount, 0f, sanity.Max);
        if (MathHelper.CloseTo(value, sanity.Current))
            return;

        sanity.Current = value;
        Dirty(uid, sanity);
    }

    public void CauseHallucinations(EntityUid victim, int count, float duration, bool emote)
    {
        if (Net.IsClient || TerminatingOrDeleted(victim))
            return;

        var coords = Xform.GetMapCoordinates(victim);
        if (coords.MapId == MapId.Nullspace)
            return;

        var sanity = EnsureComp<HereticSanityComponent>(victim);
        for (var i = 0; i < count; i++)
        {
            var app = Spawn(sanity.Apparition, coords.Offset(Random.NextVector2(-sanity.ApparitionRange, sanity.ApparitionRange)));
            var comp = EnsureComp<MoonHallucinationComponent>(app);
            comp.Victim = victim;
            comp.DespawnAt = Timing.CurTime + TimeSpan.FromSeconds(duration);
        }

        if (emote)
            Chat.TryEmoteWithoutChat(victim, "Laugh");

        var ev = new MoonHallucinationsEvent(victim, duration);
        RaiseLocalEvent(victim, ref ev);
    }
}
