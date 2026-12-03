using System.Numerics;
using Content.Client.Resources;
using Content.Shared.CrewManifest;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;

namespace Content.Client.CrewManifest.UI;

public sealed class CrewManifestSection : BoxContainer
{
    public CrewManifestSection(
        IPrototypeManager prototypeManager,
        SpriteSystem spriteSystem,
        DepartmentPrototype section,
        List<CrewManifestEntry> entries)
    {
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        Margin = new Thickness(0, 6, 0, 2);

        var header = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            Margin = new Thickness(0, 0, 8, 4),
        };
        header.AddChild(new PanelContainer
        {
            SetWidth = 4,
            VerticalExpand = true,
            Margin = new Thickness(0, 2, 8, 2),
            PanelOverride = new StyleBoxFlat(section.Color),
        });
        header.AddChild(new Label
        {
            Text = Loc.GetString(section.Name),
            StyleClasses = { "LabelHeading" },
            VerticalAlignment = VAlignment.Center,
            HorizontalExpand = true,
        });
        header.AddChild(new Label
        {
            Text = Loc.GetString("crew-manifest-section-count", ("count", entries.Count)),
            StyleClasses = { "LabelSubText" },
            VerticalAlignment = VAlignment.Center,
        });
        AddChild(header);

        foreach (var entry in entries)
            AddChild(CreateEntry(prototypeManager, spriteSystem, section.Color, entry));
    }

    private static Control CreateEntry(
        IPrototypeManager prototypeManager,
        SpriteSystem spriteSystem,
        Color departmentColor,
        CrewManifestEntry entry)
    {
        var card = new PanelContainer
        {
            StyleClasses = { "BackgroundDark" },
            HorizontalExpand = true,
            Margin = new Thickness(0, 0, 8, 4),
        };

        var row = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            Margin = new Thickness(0, 4, 8, 4),
        };

        row.AddChild(new PanelContainer
        {
            SetWidth = 4,
            VerticalExpand = true,
            Margin = new Thickness(0, 0, 8, 0),
            PanelOverride = new StyleBoxFlat(departmentColor),
        });

        var jobColumn = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SizeFlagsStretchRatio = 1.2f,
            VerticalAlignment = VAlignment.Center,
        };
        var icon = new TextureRect
        {
            TextureScale = new Vector2(2, 2),
            VerticalAlignment = VAlignment.Center,
            MinWidth = 16,
            Margin = new Thickness(0, 0, 8, 0),
        };
        if (prototypeManager.TryIndex<JobIconPrototype>(entry.JobIcon, out var jobIcon))
            icon.Texture = spriteSystem.Frame0(jobIcon.Icon);
        jobColumn.AddChild(icon);
        jobColumn.AddChild(new Label
        {
            Text = entry.JobTitle,
            StyleClasses = { "LabelKeyText" },
            VerticalAlignment = VAlignment.Center,
            ClipText = true,
            HorizontalExpand = true,
        });
        row.AddChild(jobColumn);
        row.AddChild(new Label
        {
            Text = entry.Name,
            FontOverride = IoCManager.Resolve<IResourceCache>().GetFont("/Fonts/NotoSans/NotoSans-Regular.ttf", 14),
            StyleClasses = { "LabelSubText" },
            Align = Label.AlignMode.Left,
            VerticalAlignment = VAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            ClipText = true,
            HorizontalExpand = true,
            SizeFlagsStretchRatio = 1f,
        });
        card.AddChild(row);
        return card;
    }

    public void ApplyPalette(Color ink, Color muted)
    {
        Paint(this, ink, muted);
    }

    private static void Paint(Control control, Color ink, Color muted)
    {
        if (control is Label label)
        {
            var count = label.HasStyleClass("LabelSubText") && !label.HorizontalExpand;
            label.FontColorOverride = count ? muted : ink;
        }

        foreach (var child in control.Children)
            Paint(child, ink, muted);
    }
}
