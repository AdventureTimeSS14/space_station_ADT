using Content.Server.ADT.Silicons.StationAiOverhaul;
using Content.Server.Light.Components;
using Content.Shared.Light;

namespace Content.Server.Light.EntitySystems;

public sealed partial class EmergencyLightSystem
{
    private bool TryUpdateStationAiLight(Entity<EmergencyLightComponent> entity)
    {
        if (!TryComp<StationAiEmergencyLightComponent>(entity, out var aiLight) ||
            aiLight.LifeStage != ComponentLifeStage.Running)
            return false;

        TurnOn(entity, Color.Red);
        SetState(entity.Owner, entity.Comp, EmergencyLightState.On);
        return true;
    }
}
