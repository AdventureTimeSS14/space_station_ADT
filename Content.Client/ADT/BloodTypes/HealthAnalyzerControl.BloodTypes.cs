using Content.Client.ADT.BloodTypes;
using Content.Shared.ADT.BloodTypes;

namespace Content.Client.HealthAnalyzer.UI;

public sealed partial class HealthAnalyzerControl
{
    private void UpdateBloodType(ADTBloodTypeData? bloodType)
    {
        BloodTypeTitle.Visible = bloodType != null;
        BloodTypeLabel.Visible = bloodType != null;

        if (bloodType != null)
            BloodTypeLabel.Text = _entityManager.System<ADTBloodTypeSystem>().GetDescription(bloodType);
    }
}
