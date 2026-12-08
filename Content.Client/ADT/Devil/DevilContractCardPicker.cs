using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Shared.ADT.Devil;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.ADT.Devil;

public sealed class DevilContractCardPicker : DefaultWindow
{
    public DevilContractCardPicker(DevilContractEffectType type, Action<DevilContractEffect> selected, int multiplier = 1, string? reason = null)
    {
        Title = Loc.GetString(type == DevilContractEffectType.Effect
            ? "adt-devil-contract-effect-catalog" : "adt-devil-contract-punishment-catalog");
        MinSize = new Vector2(510, 360);
        var sprites = IoCManager.Resolve<IEntityManager>().System<SpriteSystem>();
        var search = new LineEdit { PlaceHolder = Loc.GetString("adt-devil-contract-catalog-search") };
        var list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
        var rows = new List<(Control Row, DevilContractEffect Effect, string Name)>();
        foreach (var card in DevilContractCards.Entries.Values
                     .Where(card => DevilContractRules.GetEffectType(card.Effect) == type)
                     .OrderBy(card => card.Cost))
        {
            var icon = card.Icon != null ? sprites.Frame0(card.Icon)
                : card.Visual is { } visual ? sprites.GetPrototypeIcon(visual.Id).Default : null;
            var name = GetName(card.Effect);
            var row = new BoxContainer { SeparationOverride = 8 };
            row.AddChild(new TextureRect { Texture = icon, MinSize = new Vector2(32, 32),
                Stretch = TextureRect.StretchMode.KeepAspectCentered });
            var button = new Button { Text = name, HorizontalExpand = true };
            button.OnPressed += _ =>
            {
                selected(card.Effect);
                Close();
            };
            row.AddChild(button);
            var duration = card.Duration is { } seconds
                ? Loc.GetString("adt-devil-contract-card-duration", ("time", seconds.ToString("0.##", CultureInfo.CurrentCulture)))
                : Loc.GetString("adt-devil-contract-card-once");
            row.AddChild(new Label { Text = duration, MinWidth = 65, VerticalAlignment = VAlignment.Center });
            row.AddChild(new Label { Text = FormatPrice(card, multiplier),
                ToolTip = multiplier > 1 ? reason : null, MinWidth = 62,
                VerticalAlignment = VAlignment.Center, FontColorOverride = Color.FromHex("#F7BD83") });
            list.AddChild(row);
            rows.Add((row, card.Effect, name));
        }

        search.OnTextChanged += args =>
        {
            foreach (var (row, effect, name) in rows)
                row.Visible = name.Contains(args.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) ||
                    effect.ToString().Contains(args.Text.Trim(), StringComparison.OrdinalIgnoreCase);
        };
        var scroll = new ScrollContainer { HorizontalExpand = true, VerticalExpand = true };
        scroll.AddChild(list);
        var content = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
        content.AddChild(search);
        content.AddChild(scroll);
        Contents.AddChild(DevilWindowLayout.Scroll(content));
    }

    public static string GetName(DevilContractEffect effect) =>
        Loc.GetString($"adt-devil-effect-{effect.ToString().ToLowerInvariant()}");

    public static string FormatPrice(DevilContractCard card, int multiplier)
    {
        multiplier = Math.Max(1, multiplier);
        var price = (card.Cost * multiplier).ToString("0.##", CultureInfo.CurrentCulture);
        return multiplier == 1
            ? Loc.GetString("adt-devil-contract-catalog-row-price", ("price", price))
            : Loc.GetString("adt-devil-contract-catalog-price-protected", ("price", price), ("multiplier", multiplier));
    }
}
