using Content.Shared.Fluids.Components;

namespace Content.Shared.ADT.Throwing;

public static class ADTSteadyThrow
{
    /// <summary>
    ///     Бросает ли существо ёмкость с жидкостью аккуратно: без вращения, пролития и разбития.
    /// </summary>
    public static bool Applies(IEntityManager entMan, EntityUid? user, EntityUid thrown)
    {
        return user is { } thrower
            && entMan.HasComponent<ADTSteadyThrowComponent>(thrower)
            && entMan.HasComponent<SpillableComponent>(thrown);
    }
}
