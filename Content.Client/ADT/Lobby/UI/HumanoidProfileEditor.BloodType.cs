using Content.Shared.ADT.BloodTypes;
using Content.Shared.Humanoid.Prototypes;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private readonly List<ADTBloodTypePrototype> _bloodTypes = new();

    private void InitializeBloodTypes()
    {
        _bloodTypes.AddRange(ADTBloodTypePicker.GetOrdered(_prototypeManager));
        for (var i = 0; i < _bloodTypes.Count; i++)
        {
            BloodTypeButton.AddItem(_bloodTypes[i].Name, i);
        }

        BloodTypeButton.OnItemSelected += args =>
        {
            BloodTypeButton.SelectId(args.Id);
            Profile = Profile?.WithBloodType(_bloodTypes[args.Id].ID);
            ReloadProfilePreview();
        };
    }

    private void UpdateBloodTypeControls()
    {
        if (Profile == null || !_prototypeManager.TryIndex<SpeciesPrototype>(Profile.Species, out var species))
            return;

        BloodTypeContainer.Visible = _prototypeManager.TryIndex(species.Prototype, out var mob) &&
            mob.HasComp<ADTBloodTypeComponent>(_entManager.ComponentFactory);

        if (Profile.GetBloodType(_prototypeManager) is not { } chosen)
            return;

        var index = _bloodTypes.FindIndex(type => type.ID == chosen.Id);
        if (index >= 0)
            BloodTypeButton.SelectId(index);
    }
}
