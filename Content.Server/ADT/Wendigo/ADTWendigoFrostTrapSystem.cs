using Content.Shared.ADT.Salvage.Components;
using Content.Shared.ADT.Wendigo;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.Audio.Systems;

namespace Content.Server.ADT.Wendigo;

public sealed partial class ADTWendigoFrostTrapSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWendigoFrostTrapComponent, StepTriggerAttemptEvent>(OnStepTriggerAttempt);
        SubscribeLocalEvent<ADTWendigoFrostTrapComponent, StepTriggeredOnEvent>(OnStepTriggered);
    }

    private void OnStepTriggerAttempt(Entity<ADTWendigoFrostTrapComponent> ent, ref StepTriggerAttemptEvent args)
    {
        args.Continue = HasComp<MobStateComponent>(args.Tripper) && !HasComp<MegafaunaComponent>(args.Tripper);
    }

    private void OnStepTriggered(Entity<ADTWendigoFrostTrapComponent> ent, ref StepTriggeredOnEvent args)
    {
        _damageable.TryChangeDamage(args.Tripper, ent.Comp.Damage, origin: ent.Owner);
        _status.TryUpdateStatusEffectDuration(args.Tripper, ent.Comp.StatusEffect, ent.Comp.EffectDuration);

        if (ent.Comp.TriggerSound is { } sound)
            _audio.PlayPvs(sound, ent);
    }
}
