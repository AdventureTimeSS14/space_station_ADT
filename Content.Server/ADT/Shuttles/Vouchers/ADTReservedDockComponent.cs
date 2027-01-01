namespace Content.Server.ADT.Shuttles.Vouchers;

[RegisterComponent, Access(typeof(ADTShuttleVoucherSystem))]
public sealed partial class ADTReservedDockComponent : Component
{
    [ViewVariables]
    public EntityUid Shuttle;

    [ViewVariables]
    public Box2 Area;
}
