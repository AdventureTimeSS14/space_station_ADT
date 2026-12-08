using Content.Shared.Humanoid.Prototypes;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private bool _updatingHeight;

    private void InitializeHeight()
    {
        HeightSlider.OnValueChanged += _ => OnHeightSliderChanged();
    }

    private void OnHeightSliderChanged()
    {
        if (_updatingHeight || Profile == null)
            return;

        if (!_prototypeManager.TryIndex<SpeciesPrototype>(Profile.Species, out var species))
            return;

        Profile = Profile.WithHeight(species.ClampHeight(HeightSlider.Value / species.BaseHeight));
        UpdateHeightLabel(species);
        ReloadProfilePreview();
    }

    private void UpdateHeightControls()
    {
        if (Profile == null)
            return;

        if (!_prototypeManager.TryIndex<SpeciesPrototype>(Profile.Species, out var species))
            return;

        var height = species.ClampHeight(Profile.Height);
        if (!height.Equals(Profile.Height))
            Profile = Profile.WithHeight(height);

        var min = MathF.Ceiling(species.MinHeight * species.BaseHeight);
        var max = MathF.Max(min, MathF.Floor(species.MaxHeight * species.BaseHeight));

        HeightContainer.Visible = max > min;

        _updatingHeight = true;
        HeightSlider.MinValue = 0;
        HeightSlider.MaxValue = max;
        HeightSlider.MinValue = min;
        HeightSlider.Value = height * species.BaseHeight;
        _updatingHeight = false;

        UpdateHeightLabel(species);
    }

    private void UpdateHeightLabel(SpeciesPrototype species)
    {
        if (Profile == null)
            return;

        var centimeters = (int) MathF.Round(Profile.Height * species.BaseHeight);
        HeightLabel.Text = Loc.GetString("humanoid-profile-editor-height-value", ("height", centimeters));
    }
}
