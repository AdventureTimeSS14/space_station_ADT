using Content.Server.Silicons.Borgs;
using Content.Server.Wires;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Wires;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed partial class ADTBorgResetModuleWireAction : ComponentWireAction<BorgSwitchableTypeComponent>
{
    public override string Name { get; set; } = "wire-name-borg-reset-module";
    public override Color Color { get; set; } = Color.Purple;
    public override bool LightRequiresPower { get; set; } = false;
    public override object StatusKey { get; } = nameof(ADTBorgResetModuleWireAction);

    public override StatusLightState? GetLightState(Wire wire, BorgSwitchableTypeComponent comp)
        => comp.SelectedBorgType != null ? StatusLightState.On : StatusLightState.Off;

    public override bool Cut(EntityUid user, Wire wire, BorgSwitchableTypeComponent comp)
    {
        return EntityManager.System<BorgSwitchableTypeSystem>().TryResetBorgType((wire.Owner, comp), user);
    }

    public override bool Mend(EntityUid user, Wire wire, BorgSwitchableTypeComponent comp)
    {
        return true;
    }

    public override void Pulse(EntityUid user, Wire wire, BorgSwitchableTypeComponent comp)
    {
    }
}
