using Content.Shared.Body;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;

namespace Content.Shared.ADT.Body;

public sealed class OrganEyeProtectionSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, GetEyeProtectionEvent>(OnBodyGetProtection);
        SubscribeLocalEvent<EyeProtectionComponent, BodyRelayedEvent<GetEyeProtectionEvent>>(OnOrganGetProtection);
    }

    private void OnBodyGetProtection(Entity<BodyComponent> ent, ref GetEyeProtectionEvent args)
    {
        _body.RelayEvent(ent, args);
    }

    private void OnOrganGetProtection(Entity<EyeProtectionComponent> ent, ref BodyRelayedEvent<GetEyeProtectionEvent> args)
    {
        args.Args.Protection += ent.Comp.ProtectionTime;
    }
}
