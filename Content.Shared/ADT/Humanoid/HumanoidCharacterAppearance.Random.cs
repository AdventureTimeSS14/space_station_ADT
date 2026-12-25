using System.Linq;
using Content.Shared.ADT.Humanoid.Prototypes;
using Content.Shared.Body;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Shared.Humanoid;

public sealed partial class HumanoidCharacterAppearance
{
    private const int MaxRandomDecorations = 2;
    private const float MaxRandomDecorationChance = 0.35f;
    private const float NearDefaultSkinChance = 0.7f;

    private static readonly HashSet<HumanoidVisualLayers> RandomDecorationLayers = new()
    {
        HumanoidVisualLayers.Special,
        HumanoidVisualLayers.Tail,
        HumanoidVisualLayers.Wings,
        HumanoidVisualLayers.TailOverlay,
        HumanoidVisualLayers.Chest,
        HumanoidVisualLayers.Head,
        HumanoidVisualLayers.Snout,
        HumanoidVisualLayers.SnoutCover,
        HumanoidVisualLayers.SnoutOverlay,
        HumanoidVisualLayers.HeadSide,
        HumanoidVisualLayers.HeadTop,
    };

    private static readonly IReadOnlyList<Color> NaturalEyeColors = new List<Color>
    {
        Color.Brown,
        Color.Gray,
        Color.Azure,
        Color.SteelBlue,
        Color.Black,
        Color.FromHex("#b5832b"),
        Color.FromHex("#d6b440"),
        Color.FromHex("#5f8a3a"),
        Color.FromHex("#3f6e8c"),
        Color.FromHex("#8a3a2a"),
    };

    private static CharacterPalette GetNaturalPalette(SpeciesPrototype species, SkinColorationPrototype skinType, IRobustRandom random)
    {
        var strategy = skinType.Strategy;
        var skin = strategy.InputType switch
        {
            SkinColorationStrategyInput.Unary => strategy.FromUnary(random.NextFloat(0f, 100f)),
            _ => strategy.EnsureVerified(RandomNaturalSkin(species.DefaultSkinTone, random)),
        };

        var hair = random.Pick(HairStyles.RealisticHairColors);
        hair = ShiftValue(hair, random.NextFloat(-0.12f, 0.12f));

        var eyes = skinType.RealisticColors
            ? random.Pick(RealisticEyeColors)
            : random.Pick(NaturalEyeColors);

        if (skinType.SquashEyeHairColors)
        {
            hair = strategy.ClosestSkinColor(hair);
            eyes = strategy.EnsureVerified(eyes);
        }

        return new CharacterPalette(skin, hair, eyes);
    }

    private static Color RandomNaturalSkin(Color defaultTone, IRobustRandom random)
    {
        var hsv = Color.ToHsv(defaultTone);

        if (random.Prob(NearDefaultSkinChance))
            hsv.X = Wrap01(hsv.X + random.NextFloat(-0.08f, 0.08f));
        else
            hsv.X = random.NextFloat();

        hsv.Y = Math.Clamp(hsv.Y + random.NextFloat(-0.2f, 0.2f), 0.15f, 0.65f);
        hsv.Z = Math.Clamp(hsv.Z + random.NextFloat(-0.2f, 0.2f), 0.3f, 0.85f);
        hsv.W = 1f;

        return Color.FromHsv(hsv);
    }

    private static float Wrap01(float value)
    {
        value %= 1f;
        if (value < 0f)
            value += 1f;

        return value;
    }

    private static Color ShiftValue(Color color, float delta)
    {
        var hsv = Color.ToHsv(color);
        hsv.Z = Math.Clamp(hsv.Z + delta, 0f, 1f);
        return Color.FromHsv(hsv);
    }

    private static Dictionary<ProtoId<OrganCategoryPrototype>, Dictionary<HumanoidVisualLayers, List<Marking>>> RandomizeNaturalMarkings(
        SpeciesPrototype species,
        Sex sex,
        CharacterPalette palette,
        IPrototypeManager protoMan,
        IRobustRandom random)
    {
        var markingManager = IoCManager.Resolve<MarkingManager>();
        var markingData = markingManager.GetMarkingData(species);
        var filters = protoMan.EnumeratePrototypes<MarkingRandomFilterPrototype>().ToList();

        Dictionary<ProtoId<OrganCategoryPrototype>, Dictionary<HumanoidVisualLayers, List<Marking>>> markings = new();
        List<(Dictionary<HumanoidVisualLayers, List<Marking>> Target, HumanoidVisualLayers Layer, MarkingsLimits Limits, Dictionary<string, MarkingPrototype> Pool)> decorations = new();

        foreach (var (organ, organData) in markingData)
        {
            if (!protoMan.TryIndex(organData.Group, out var groupProto))
                continue;

            Dictionary<HumanoidVisualLayers, List<Marking>> layerMarkings = new();
            foreach (var layer in organData.Layers)
            {
                var layerLimits = groupProto.Limits.GetValueOrDefault(layer);
                if (layerLimits is null || layerLimits.Limit <= 0)
                    continue;

                var pool = markingManager.MarkingsByLayerAndGroupAndSex(layer, organData.Group, sex)
                    .Where(pair => IsRandomAllowed(pair.Value, filters))
                    .ToDictionary();

                if (pool.Count == 0)
                    continue;

                if (layer is HumanoidVisualLayers.Hair or HumanoidVisualLayers.FacialHair)
                {
                    layerMarkings[layer] = PickHairsRandomMarking(layer, layerLimits, pool, palette.HairColor, random);
                    continue;
                }

                if (layerLimits.Required)
                {
                    var picked = PickNaturalMarking(pool, palette, new List<Marking>(), random);
                    layerMarkings[layer] = picked is { } marking
                        ? new List<Marking> { marking }
                        : new List<Marking>();
                    continue;
                }

                if (!RandomDecorationLayers.Contains(layer))
                    continue;

                decorations.Add((layerMarkings, layer, layerLimits, pool));
            }

            markings.Add(organ, layerMarkings);
        }

        random.Shuffle(decorations);

        var added = 0;
        foreach (var (target, layer, limits, pool) in decorations)
        {
            if (added >= MaxRandomDecorations)
                break;

            if (!random.Prob(Math.Min(limits.Weight, MaxRandomDecorationChance)))
                continue;

            var existing = target.GetOrNew(layer);
            if (PickNaturalMarking(pool, palette, existing, random) is not { } marking)
                continue;

            existing.Add(marking);
            added++;
        }

        return markings;
    }

    private static bool IsRandomAllowed(MarkingPrototype marking, List<MarkingRandomFilterPrototype> filters)
    {
        if (marking.RandomWeight <= 0f)
            return false;

        foreach (var filter in filters)
        {
            if (filter.Markings.Contains(marking.ID))
                return false;

            foreach (var sprite in marking.Sprites)
            {
                if (sprite is not SpriteSpecifier.Rsi rsi)
                    continue;

                var path = rsi.RsiPath.ToString();
                foreach (var excluded in filter.Sprites)
                {
                    if (path.Contains(excluded, StringComparison.OrdinalIgnoreCase))
                        return false;
                }
            }
        }

        return true;
    }

    private static Marking? PickNaturalMarking(
        Dictionary<string, MarkingPrototype> pool,
        CharacterPalette palette,
        List<Marking> existing,
        IRobustRandom random)
    {
        var id = PickWeightedMarkingId(pool, random);
        if (id is null || !pool.TryGetValue(id, out var proto))
            return null;

        var accent = random.Prob(0.5f)
            ? palette.HairColor
            : ShiftValue(palette.SkinColor, random.NextFloat(-0.3f, -0.12f));

        List<Color> colors = new();
        foreach (var sprite in proto.Sprites)
        {
            var name = sprite switch
            {
                SpriteSpecifier.Rsi rsi => rsi.RsiState,
                SpriteSpecifier.Texture texture => texture.TexturePath.Filename,
                _ => null,
            };

            var coloring = name == null || proto.Coloring.Layers is not { } layers || !layers.TryGetValue(name, out var layerColoring)
                ? proto.Coloring.Default
                : layerColoring;

            colors.Add(coloring.Type is not null
                ? coloring.GetColor(palette.SkinColor, palette.EyeColor, existing)
                : accent);
        }

        return new Marking(proto, colors);
    }
}
