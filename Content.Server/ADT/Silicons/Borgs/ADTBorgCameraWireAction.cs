using Content.Server.Wires;
using Content.Shared.Popups;
using Content.Shared.SurveillanceCamera;
using Content.Shared.SurveillanceCamera.Components;
using Content.Shared.Wires;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed partial class ADTBorgCameraWireAction : ComponentWireAction<SurveillanceCameraComponent>
{
    private SharedSurveillanceCameraSystem _cameras => EntityManager.System<SharedSurveillanceCameraSystem>();

    public override string Name { get; set; } = "wire-name-borg-camera";
    public override Color Color { get; set; } = Color.LightGreen;
    public override bool LightRequiresPower { get; set; } = false;
    public override object StatusKey { get; } = nameof(ADTBorgCameraWireAction);

    public override StatusLightState? GetLightState(Wire wire, SurveillanceCameraComponent comp)
        => comp.Active ? StatusLightState.On : StatusLightState.Off;

    public override bool Cut(EntityUid user, Wire wire, SurveillanceCameraComponent comp)
    {
        _cameras.SetActive(wire.Owner, false, comp);
        return true;
    }

    public override bool Mend(EntityUid user, Wire wire, SurveillanceCameraComponent comp)
    {
        _cameras.SetActive(wire.Owner, true, comp);
        return true;
    }

    public override void Pulse(EntityUid user, Wire wire, SurveillanceCameraComponent comp)
    {
        _cameras.SetActive(wire.Owner, true, comp);
    }
}
