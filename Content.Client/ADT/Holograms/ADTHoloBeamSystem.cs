using Content.Shared.ADT.Holograms;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Holograms;

public sealed partial class ADTHoloBeamSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private ADTHoloBeamOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTHoloBeamComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTHoloBeamComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ADTHoloBeamVisualsComponent, ComponentShutdown>(OnVisualsShutdown);

        _overlay = new ADTHoloBeamOverlay(EntityManager);
        _overlays.AddOverlay(_overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlays.RemoveOverlay(_overlay);
    }

    private void OnStartup(Entity<ADTHoloBeamComponent> ent, ref ComponentStartup args)
    {
        EnsureComp<ADTHoloBeamVisualsComponent>(ent).Shader = _proto.Index<ShaderPrototype>(ent.Comp.Shader).InstanceUnique();
    }

    private void OnShutdown(Entity<ADTHoloBeamComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            RemCompDeferred<ADTHoloBeamVisualsComponent>(ent);
    }

    private void OnVisualsShutdown(Entity<ADTHoloBeamVisualsComponent> ent, ref ComponentShutdown args)
    {
        ent.Comp.Shader?.Dispose();
        ent.Comp.Shader = null;
    }
}
