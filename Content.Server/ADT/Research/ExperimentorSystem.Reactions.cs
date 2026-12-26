using Content.Shared.ADT.Research;
using Content.Shared.Sprite;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Research;

public sealed partial class ExperimentorSystem
{
    private static float Risk(Entity<ExperimentorComponent> ent) => 1f - ent.Comp.Reduction / 100f;

    private LocId? RunReaction(Entity<ExperimentorComponent> ent, EntityUid item, ExperimentType type, EntityUid user)
    {
        if (type == ExperimentType.Discover)
            return Reveal(ent, item, _random.Pick(ent.Comp.Discoveries));

        var risk = Risk(ent);
        var effect = Malfunction(ent, item, ref type, user, risk);
        if (!HasSample(ent, item))
            return effect;

        if (IsRelic(item))
        {
            var chance = type is ExperimentType.Poke or ExperimentType.Irradiate ? 0.20f : 0.35f;
            if (!_random.Prob(chance * risk))
                return effect ?? "adt-experimentor-failed";

            switch (type)
            {
                case ExperimentType.Poke:
                    return Reveal(ent, item, "ADTExperimentorTeleporter");
                case ExperimentType.Irradiate:
                    ent.Comp.CloneNext = true;
                    DestroySample(ent);
                    return "adt-experimentor-clone-next";
                case ExperimentType.Gas:
                    return Reveal(ent, item, "ADTExperimentorPerfectMix");
                case ExperimentType.Heat:
                    return Reveal(ent, item, "ADTExperimentorPetSpray");
                case ExperimentType.Freeze:
                    return Reveal(ent, item, "ADTExperimentorRapidDupe");
                case ExperimentType.Obliterate:
                    DestroySample(ent);
                    ent.Comp.Improvements++;
                    var output = Output(ent);
                    for (var i = 0; i < 3; i++)
                    {
                        var mineral = SpawnAtPosition(_random.Pick(ent.Comp.Minerals), output);
                        _stack.SetCount((mineral, null), 10);
                    }
                    return "adt-experimentor-minerals";
            }
        }

        if (!IsCritical(item) || !_random.Prob(0.35f))
            return effect ?? "adt-experimentor-success";

        switch (type)
        {
            case ExperimentType.Poke:
                ent.Comp.Improvements++;
                return "adt-experimentor-improved";
            case ExperimentType.Irradiate:
                if (CloneError(item) == null)
                    ent.Comp.Copies = ent.Comp.Reduction;
                Eject(ent);
                return null;
            default:
                return CriticalReward(ent, type);
        }
    }

    private LocId Reveal(Entity<ExperimentorComponent> ent, EntityUid item, EntProtoId result)
    {
        var position = Output(ent);
        _audio.PlayPvs(ReactionSound, ent.Owner);
        EmitSmoke(position);
        var product = SpawnAtPosition(result, position);
        if (TryComp<RandomSpriteComponent>(item, out var from) && TryComp<RandomSpriteComponent>(product, out var to))
        {
            to.Selected = new(from.Selected);
            Dirty(product, to);
        }
        DestroySample(ent);
        return "adt-experimentor-revealed";
    }
}
