using Content.Shared.Damage.Components;
using Content.Shared.Popups;

namespace Content.Client.Popups;

public sealed partial class PopupSystem
{
    private const int DamagePopupTickDrift = 4;

    private bool RemovePredictedDamagePopup(PopupEntityEvent.PredictionInstance popup)
    {
        if (!HasComp<DamagePopupComponent>(GetEntity(popup.Uid)))
            return false;

        var index = _predictionInstances.FindIndex(instance => instance is PopupEntityEvent.PredictionInstance predicted
            && predicted.Uid == popup.Uid
            && predicted.Type == popup.Type
            && predicted.Message == popup.Message
            && Math.Abs((long) predicted.Tick.Value - popup.Tick.Value) <= DamagePopupTickDrift);

        if (index < 0)
            return false;

        _predictionInstances.RemoveAt(index);
        return true;
    }
}
