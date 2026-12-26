using Content.Shared.ADT.Heretic.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Guidebook.Heretic;

public static class HereticGuideColors
{
    public static readonly Color Accent = Color.FromHex("#8b6fa8");
    public static readonly Color Ascension = Color.FromHex("#ebcb8b");
    public static readonly Color Side = Color.FromHex("#7a8290");
    public static readonly Color Ingredient = Color.FromHex("#3b3547");
    public static readonly Color Output = Color.FromHex("#39473b");

    public static Color ForPath(string? path)
    {
        if (path == null)
            return Accent;

        return IoCManager.Resolve<IPrototypeManager>().TryIndex<HereticPathPrototype>(path, out var proto)
            ? proto.Color
            : Accent;
    }

    public static string ToMarkup(Color color)
    {
        return color.ToHexNoAlpha();
    }
}
