using Content.Shared.Humanoid;
using Robust.Shared.Prototypes;

namespace Content.Shared.Body;

public abstract partial class SharedVisualBodySystem
{
    private static readonly ProtoId<OrganCategoryPrototype> InteractionHead = "Head";
    private static readonly ProtoId<OrganCategoryPrototype> InteractionTorso = "Torso";

    public void GetInteractionParts(EntityUid uid, out bool head, out bool tail, out bool wings)
    {
        head = false;
        tail = false;
        wings = false;
        if (!_container.TryGetContainer(uid, BodyComponent.ContainerID, out var organs))
            return;

        var torso = false;
        foreach (var organ in organs.ContainedEntities)
        {
            if (!TryComp<OrganComponent>(organ, out var part))
                continue;

            if (part.Category == InteractionHead)
                head = true;
            else if (part.Category == InteractionTorso && TryComp<VisualOrganMarkingsComponent>(organ, out var marks))
            {
                torso = true;
                tail = marks.Markings.GetValueOrDefault(HumanoidVisualLayers.Tail) is { Count: > 0 };
                wings = marks.Markings.GetValueOrDefault(HumanoidVisualLayers.Wings) is { Count: > 0 };
            }

            if (head && torso)
                break;
        }
    }
}
