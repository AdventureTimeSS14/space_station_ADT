namespace Content.Shared.DoAfter;

public sealed class GetDoAfterDelayMultiplierEvent(float multiplier = 1f, DoAfterEvent? action = null) : EntityEventArgs
{
    public readonly DoAfterEvent? Action = action;
    public float Multiplier = multiplier;
}
