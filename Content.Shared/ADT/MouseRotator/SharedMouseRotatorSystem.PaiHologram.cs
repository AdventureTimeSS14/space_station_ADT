using Content.Shared.ADT.PAI.Components;

namespace Content.Shared.MouseRotator;

public abstract partial class SharedMouseRotatorSystem
{
    protected bool TryGetPaiHologram(EntityUid? user, out EntityUid hologram)
    {
        hologram = default;

        if (!TryComp<ADTPaiProjectorComponent>(user, out var projector)
            || projector.Hologram is not { } uid
            || !HasComp<MouseRotatorComponent>(uid))
        {
            return false;
        }

        hologram = uid;
        return true;
    }
}
