using Content.Client.Overlays;
using Content.Shared.ADT.Security.SecApartment;
using Content.Shared.StatusIcon.Components;

namespace Content.Client.ADT.Security.SecApartment;

public sealed partial class SecuritySquadHudSystem : EntitySystem
{
    [Dependency] private ShowCriminalRecordIconsSystem _criminalRecords = default!;
    [Dependency] private ShowHealthIconsSystem _medical = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<SecuritySquadHudComponent, GetStatusIconsEvent>(CollectIcon);
    }

    private void CollectIcon(Entity<SecuritySquadHudComponent> entity, ref GetStatusIconsEvent args)
    {
        if (!_criminalRecords.IsActive || _medical.IsActive)
            return;

        var id = SecuritySquadLimits.GetIconPrototype(entity.Comp.Icon);
        if (ProtoMan.TryIndex(id, out var icon))
            args.StatusIcons.Add(icon);
    }
}
