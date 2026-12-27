namespace Content.Shared.Body.Components;

public sealed partial class BloodstreamComponent
{
    [DataField]
    public SortedDictionary<float, float> BloodlossStages = new();
}
