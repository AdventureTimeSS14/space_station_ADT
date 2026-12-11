using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private IRobustRandom _rebirthRandom = default!;

    private static readonly EntProtoId RebirthFallback = "MobHuman";

    private void BeginRebirth(EntityUid body, ADTDevilEconomyComponent economy)
    {
        if (TerminatingOrDeleted(body) || !_mobState.IsDead(body) || GetEconomy(body) != economy)
            return;

        if (economy.Souls <= 0)
        {
            ClearDisguiseCopies(economy);
            return;
        }

        var origin = _transform.GetMoverCoordinates(body);
        DropDevilEquipment(body, origin);
        ClearDisguiseCopies(economy);

        var configuration = _devilPrototypes.Index(WizardJaunt).Configuration with
        {
            Entity = DevilJaunt,
            Duration = 10,
            TransferDamage = false,
            RevertOnDeath = false,
            RevertOnCrit = false,
            IgnoreAllowRepeatedMorphs = true,
            Cooldown = TimeSpan.Zero,
        };

        if (_polymorph.PolymorphEntity(body, configuration) is not { } spirit)
            return;

        PlayDevilCue(origin);
        var phase = Comp<ADTDevilPhaseComponent>(spirit);
        phase.Origin = origin;
        phase.Rebirth = true;
        economy.Souls--;
        SyncResources(spirit, economy);
    }

    private void OnPhaseReverted(Entity<ADTDevilPhaseComponent> ent, ref PolymorphedEvent args)
    {
        if (args.IsRevert)
            PlayDevilCue(_transform.GetMoverCoordinates(args.NewEntity));

        if (!args.IsRevert || !ent.Comp.Rebirth || GetEconomy(args.NewEntity) is not { } economy ||
            !_minds.TryGetMind(args.NewEntity, out var mind, out var mindData))
            return;

        var previous = args.NewEntity;
        var coordinates = _transform.GetMoverCoordinates(previous);
        var candidates = new List<(EntityUid Body, EntProtoId Prototype, HumanoidProfileComponent Appearance)>();
        var query = EntityQueryEnumerator<HumanoidProfileComponent, MobStateComponent>();
        while (query.MoveNext(out var candidate, out var humanoid, out var state))
        {
            if (!_mobState.IsAlive(candidate, state) ||
                !_minds.TryGetMind(candidate, out var crewMind, out _) ||
                !_devilJobs.MindTryGetJob(crewMind, out _) ||
                !TryGetDisguiseForm(previous, candidate, out var prototype, out _))
                continue;

            candidates.Add((candidate, prototype, humanoid));
        }

        EntityUid body;
        if (candidates.Count > 0)
        {
            var form = _rebirthRandom.Pick(candidates);
            body = SpawnDisguise(form.Body, form.Prototype, form.Appearance, coordinates);
            CopyDisguiseClothing(form.Body, body, economy);
        }
        else
        {
            body = SpawnAtPosition(RebirthFallback, coordinates);
            _meta.SetEntityName(body, Name(previous));
        }

        if (TryComp<DamageableComponent>(body, out var health))
            _damage.SetDamage((body, health), new DamageSpecifier());

        _minds.TransferTo(mind, body, ghostCheckOverride: true, mind: mindData);
        QueueDel(previous);
    }
}
