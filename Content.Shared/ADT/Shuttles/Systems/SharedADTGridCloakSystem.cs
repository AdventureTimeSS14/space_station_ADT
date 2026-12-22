using Content.Shared.ADT.Shuttles.Components;
using Content.Shared.Eye;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Shuttles.Systems;

public abstract partial class SharedADTGridCloakSystem : EntitySystem
{
    protected const int CloakMask = (int) VisibilityFlags.ShuttleCloak;
    protected const float DecloakDelayFraction = 0.2f;

    [Dependency] protected IGameTiming Timing = default!;

    protected float GetViewerVisibility(ADTGridCloakViewerComponent viewer, ADTGridCloakComponent cloak)
    {
        var elapsed = GetElapsed(viewer.StateStart);

        if (viewer.Aboard)
            return GetFraction(elapsed - cloak.RevealDelay, cloak.RevealTime);

        return 1f - GetFraction(elapsed, cloak.ConcealTime);
    }

    protected float GetPhaseVisibility(ADTGridCloakComponent cloak)
    {
        var elapsed = GetElapsed(cloak.PhaseStart);

        switch (cloak.Phase)
        {
            case ADTGridCloakPhase.Cloaking:
                return 1f - GetFraction(elapsed, cloak.CloakTime);
            case ADTGridCloakPhase.Cloaked:
                return 0f;
            case ADTGridCloakPhase.Decloaking:
                var delay = cloak.DecloakTime * DecloakDelayFraction;
                return GetFraction(elapsed - delay, cloak.DecloakTime - delay);
            default:
                return 1f;
        }
    }

    protected float GetElapsed(TimeSpan start)
    {
        return (float) (Timing.CurTime - start).TotalSeconds;
    }

    private static float GetFraction(float elapsed, float duration)
    {
        if (duration <= 0f)
            return elapsed >= 0f ? 1f : 0f;

        return Math.Clamp(elapsed / duration, 0f, 1f);
    }
}
