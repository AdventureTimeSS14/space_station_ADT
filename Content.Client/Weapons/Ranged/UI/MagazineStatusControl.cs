using Content.Client.Items.UI;
using Content.Client.Message;
using Content.Client.Stylesheets;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Weapons.Ranged.UI;

/// <summary>
/// Displays magazine ammunition information for <see cref="BallisticAmmoProviderComponent"/>.
/// </summary>
/// <seealso cref="GunSystem"/>
public sealed partial class MagazineStatusControl : PollingItemStatusControl<MagazineStatusControl.Data>
{
    // ADT-Tweak-Start
    private readonly Func<Data> _pollData;
    private readonly string _localizationKey;
    private readonly RichTextLabel _label;

    public MagazineStatusControl(Entity<BallisticAmmoProviderComponent> parent)
        : this(() => new Data(parent.Comp.Count, parent.Comp.Capacity), "magazine-status-rounds")
    {
    }

    internal MagazineStatusControl(Func<Data> pollData, string localizationKey)
    {
        _pollData = pollData;
        _localizationKey = localizationKey;
        _label = new RichTextLabel { StyleClasses = { StyleClass.ItemStatus } };
        AddChild(_label);
        Update(_pollData());
    }

    protected override Data PollData() => _pollData();

    protected override void Update(in Data data)
    {
        var markup = Loc.GetString(_localizationKey,
            ("current", data.CurrentRounds),
            ("max", data.MaxRounds));

        _label.SetMarkup(markup);
    }
    // ADT-Tweak-End

    public readonly record struct Data(int CurrentRounds, int MaxRounds);
}
