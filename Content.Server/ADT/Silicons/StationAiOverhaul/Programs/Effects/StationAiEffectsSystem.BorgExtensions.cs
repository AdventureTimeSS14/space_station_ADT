using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.ADT.Silicons.Borgs;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

[RegisterComponent]
public sealed partial class StationAiBorgExtensionComponent : Component
{
    public int AddedModules;
    public int LastCapacity;
    public bool Vision;
    public bool OriginalFov;
    public bool OriginalLight;
}

public sealed partial class StationAiEffectsSystem
{
    [Dependency] private SharedBorgSystem _borgModules = default!;
    [Dependency] private SharedEyeSystem _borgEyes = default!;

    private void InitializeBorgExtensions()
    {
        SubscribeLocalEvent<BorgChassisComponent, AfterBorgTypeSelectEvent>(OnBorgTypeSelected);
    }

    private void OnBorgTypeSelected(Entity<BorgChassisComponent> ent, ref AfterBorgTypeSelectEvent args)
    {
        if (!TryComp<StationAiBorgExtensionComponent>(ent, out var data))
            return;
        data.AddedModules = 0;
        UpdateBorgExtensions(ent, CompOrNull<StationAiBorgProgramsComponent>(ent)?.Modifiers);
    }

    private void UpdateBorgExtensions(Entity<BorgChassisComponent> borg, Dictionary<AiModifier, float>? programs = null)
    {
        var capacity = (int) (programs?.GetValueOrDefault(AiModifier.BorgExtraModule) ?? 0);
        var vision = programs?.GetValueOrDefault(AiModifier.BorgVision) > 0;
        if (!TryComp<StationAiBorgExtensionComponent>(borg, out var data))
        {
            if (capacity == 0 && !vision)
                return;
            data = AddComp<StationAiBorgExtensionComponent>(borg);
        }

        var chassis = borg.Comp;
        if (data.AddedModules != capacity || data.AddedModules > 0 && chassis.MaxModules != data.LastCapacity)
        {
            var baseline = chassis.MaxModules - (chassis.MaxModules == data.LastCapacity ? data.AddedModules : 0);
            _borgModules.SetMaxModules(borg, baseline + capacity);
            data.AddedModules = capacity;
            data.LastCapacity = chassis.MaxModules;
        }
        if (vision != data.Vision && TryComp<EyeComponent>(borg, out var eye))
        {
            if (vision)
            {
                data.OriginalFov = eye.DrawFov;
                data.OriginalLight = eye.DrawLight;
            }
            _borgEyes.SetDrawFov(borg, !vision && data.OriginalFov, eye);
            _borgEyes.SetDrawLight((borg.Owner, eye), !vision && data.OriginalLight);
            data.Vision = vision;
        }
        if (capacity == 0 && !vision)
            RemComp<StationAiBorgExtensionComponent>(borg);
    }
}
