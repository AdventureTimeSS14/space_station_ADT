using System.Diagnostics.CodeAnalysis;

namespace Content.Client.ADT.Clothing;

/// <summary>
/// ADT uses "vulp" for its Vulpkanin inventory visuals, while upstream uses "vulpkanin".
/// Keep ADT-specific visuals preferred and accept upstream visuals as a fallback.
/// </summary>
internal static class ADTClothingSpecies
{
    public static string? GetFallbackSpeciesId(string? speciesId)
        => speciesId == "vulp" ? "vulpkanin" : null;

    public static bool TryGetVisuals(
        Dictionary<string, List<PrototypeLayerData>> visuals,
        string slot,
        string? speciesId,
        [NotNullWhen(true)] out List<PrototypeLayerData>? layers)
    {
        layers = null;
        if (speciesId == null)
            return false;

        if (visuals.TryGetValue($"{slot}-{speciesId}", out layers))
            return true;

        var fallback = GetFallbackSpeciesId(speciesId);
        return fallback != null && visuals.TryGetValue($"{slot}-{fallback}", out layers);
    }

    public static string? GetFallbackState(string state, string? speciesId)
    {
        var fallback = GetFallbackSpeciesId(speciesId);
        if (fallback == null || state.EndsWith("-vulp", StringComparison.Ordinal)
            || state.EndsWith($"-{fallback}", StringComparison.Ordinal))
            return null;

        return $"{state}-{fallback}";
    }

    public static bool IsFallbackState(string? state, string? speciesId)
    {
        var fallback = GetFallbackSpeciesId(speciesId);
        return fallback != null && state != null
            && state.EndsWith($"-{fallback}", StringComparison.Ordinal);
    }

    // Only the layers actually selected from the fallback YAML key should bypass
    // displacement. A generic toggle/accessory layer may still need its own map.
    public static bool IsFallbackVisualLayer(
        Dictionary<string, List<PrototypeLayerData>> visuals,
        string slot,
        string? speciesId,
        PrototypeLayerData layer)
    {
        var fallback = GetFallbackSpeciesId(speciesId);
        return fallback != null
            && !visuals.ContainsKey($"{slot}-{speciesId}")
            && visuals.TryGetValue($"{slot}-{fallback}", out var layers)
            && layers.Contains(layer);
    }
}
