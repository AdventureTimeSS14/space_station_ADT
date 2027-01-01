using Content.Server.ADT.Shuttles.Vouchers;
using Content.Server.Shuttles.Components;

namespace Content.Server.Shuttles.Systems;

public sealed partial class DockingSystem
{
    [Dependency] private ADTShuttleVoucherSystem _vouchers = default!;

    public DockingConfig? GetDockingConfig(EntityUid shuttle, EntityUid grid, Entity<DockingComponent> gridDock)
    {
        return GetDockingConfigPrivate(shuttle, grid, GetDocks(shuttle), [gridDock]);
    }
}
