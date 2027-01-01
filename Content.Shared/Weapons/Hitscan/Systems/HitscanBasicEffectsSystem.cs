using Content.Shared.ADT.Weapons.Ranged.Prediction; // ADT-Tweak
using Content.Shared.Damage;
using Content.Shared.Effects;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Robust.Shared.Player;

namespace Content.Shared.Weapons.Hitscan.Systems;

public sealed partial class HitscanBasicEffectsSystem : EntitySystem
{
    [Dependency] private SharedColorFlashEffectSystem _color = default!;
    [Dependency] private SharedADTHitPredictionSystem _hitPrediction = default!; // ADT-Tweak

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HitscanBasicEffectsComponent, HitscanDamageDealtEvent>(OnHitscanDamageDealt);
    }

    private void OnHitscanDamageDealt(Entity<HitscanBasicEffectsComponent> ent, ref HitscanDamageDealtEvent args)
    {
        if (Deleted(args.Target))
            return;

        if (ent.Comp.HitColor != null && args.DamageDealt.GetTotal() != 0)
        {
            _color.RaiseEffect(ent.Comp.HitColor.Value,
                new List<EntityUid> { args.Target },
                _hitPrediction.WithoutShooter(ent, Filter.Pvs(args.Target, entityManager: EntityManager))); // ADT-Tweak
        }

        _hitPrediction.PlayImpactSound(ent, args.Target, args.DamageDealt, ent.Comp.Sound, ent.Comp.ForceSound); // ADT-Tweak
        _hitPrediction.ConfirmHit(ent, args.Target, args.DamageDealt); // ADT-Tweak
    }
}
