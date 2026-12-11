using Content.Shared.ADT.MartialArts;

namespace Content.Shared.ADT.Training;

public delegate bool TrainingTierCondition(IEntityManager entMan, EntityUid uid);

public sealed record TrainingTier(
    TimeSpan Time,
    float StaminaBonus = 0f,
    float UnarmedDamageBonus = 0f,
    float PullDensityReduction = 0f,
    TrainingTierCondition? Condition = null);
public static class TrainingTiers
{
    public static readonly IReadOnlyList<TrainingTier> All =
    [
    new(TimeSpan.FromMinutes(10), StaminaBonus: 0.05f, UnarmedDamageBonus: 0.1f),
    new(TimeSpan.FromMinutes(20), StaminaBonus: 0.10f, UnarmedDamageBonus: 0.15f, PullDensityReduction: 0.10f),
    new(TimeSpan.FromMinutes(35), StaminaBonus: 0.20f, UnarmedDamageBonus: 0.25f, PullDensityReduction: 0.25f),

    // только для тех, кто владеет боевыми искусствами.
    new(TimeSpan.FromMinutes(40), StaminaBonus: 0.30f, UnarmedDamageBonus: 0.30f, PullDensityReduction: 0.50f,
        Condition: HasMartialArtsExcept(MartialArtsForms.CorporateJudo, MartialArtsForms.PTSD)),
    new(TimeSpan.FromMinutes(50), StaminaBonus: 0.45f, UnarmedDamageBonus: 0.40f, PullDensityReduction: 0.70f,
        Condition: HasMartialArt(MartialArtsForms.SleepingCarp)),
    ];
    public static TrainingTierCondition HasMartialArtsExcept(params MartialArtsForms[] blacklist)
        => (entMan, uid) => entMan.TryGetComponent<MartialArtsKnowledgeComponent>(uid, out var knowledge)
                            && Array.IndexOf(blacklist, knowledge.MartialArtsForm) < 0;
    public static bool HasMartialArts(IEntityManager entMan, EntityUid uid)
        => entMan.HasComponent<MartialArtsKnowledgeComponent>(uid);

    public static TrainingTierCondition HasMartialArt(MartialArtsForms form)
        => (entMan, uid) => entMan.TryGetComponent<MartialArtsKnowledgeComponent>(uid, out var knowledge)
                            && knowledge.MartialArtsForm == form;
}
