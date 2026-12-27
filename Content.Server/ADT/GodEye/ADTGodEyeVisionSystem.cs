using Content.Shared.ADT.GodEye;

namespace Content.Server.ADT.GodEye;

public sealed class ADTGodEyeVisionSystem : EntitySystem
{
    [Dependency] private SharedEyeSystem _eye = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTGodEyeVisionComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTGodEyeVisionComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<ADTGodEyeVisionComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<EyeComponent>(ent, out var eye))
            return;

        ent.Comp.PreviousDrawFov = eye.DrawFov;
        _eye.SetDrawFov(ent, false, eye);
    }

    private void OnShutdown(Entity<ADTGodEyeVisionComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        _eye.SetDrawFov(ent, ent.Comp.PreviousDrawFov);
    }
}
