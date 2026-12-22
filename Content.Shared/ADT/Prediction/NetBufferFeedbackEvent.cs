using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Prediction;

[Serializable, NetSerializable]
public sealed class NetBufferFeedbackEvent(int total, int late, int minLead) : EntityEventArgs
{
    public readonly int Total = total;
    public readonly int Late = late;
    public readonly int MinLead = minLead;
}
