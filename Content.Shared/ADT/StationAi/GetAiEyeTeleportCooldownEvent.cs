namespace Content.Shared.ADT.StationAi;

[ByRefEvent]
public record struct GetAiEyeTeleportCooldownEvent()
{
    public float Multiplier = 1f;
}
