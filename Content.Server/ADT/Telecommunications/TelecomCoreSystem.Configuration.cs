using System.Linq;
using Content.Server.ADT.Language;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Emag.Systems;
using System.Text.Json;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Telecommunications;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Telecommunications;

public sealed partial class TelecomCoreSystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;

    /// <summary>Unresolved localization keys are not usable display names.</summary>
    public static bool HasTranslatedName(string id) =>
        Robust.Shared.Localization.Loc.TryGetString($"language-{id}-name", out var name) &&
        !string.IsNullOrWhiteSpace(name) && !name.Contains("language-", StringComparison.OrdinalIgnoreCase);

    /// <summary>These exclusions are permanent, including on emagged cores.</summary>
    public static bool IsSupportedConversionLanguage(LanguagePrototype language) =>
        !language.Abstract && language.LanguageType is not CollectiveMind && HasTranslatedName(language.ID);

    /// <summary>Only the starting languages of playable species are available on an intact core.</summary>
    public HashSet<string> BasicLanguages() => _prototypes.EnumeratePrototypes<SpeciesPrototype>()
        .Where(species => species.RoundStart)
        .SelectMany(species => species.DefaultLanguages).Select(language => language.Id)
        .Where(id => _prototypes.TryIndex<LanguagePrototype>(id, out var language) && IsSupportedConversionLanguage(language))
        .ToHashSet(StringComparer.Ordinal);

    public bool IsConversionLanguage(EntityUid uid, string? id)
    {
        if (!TryComp<TelecomCoreComponent>(uid, out var core)) return false;
        if (id == null) return true;
        if (!_prototypes.TryIndex<LanguagePrototype>(id, out var language) || !IsSupportedConversionLanguage(language)) return false;
        return core.AllLanguagesUnlocked || _prototypes.EnumeratePrototypes<SpeciesPrototype>()
            .Any(species => species.RoundStart && species.DefaultLanguages.Any(language => language.Id == id));
    }

    public TelecomSettings EffectiveSettings(EntityUid uid, TelecomCoreComponent core)
    {
        var settings = core.Settings.Copy();
        if (!IsConversionLanguage(uid, settings.Language)) settings.Language = null;
        return settings;
    }

    private void OnCoreEmagged(Entity<TelecomCoreComponent> ent, ref GotEmaggedEvent args)
    {
        if (args.Handled || ent.Comp.AllLanguagesUnlocked || (args.Type & EmagType.Interaction) == 0)
            return;
        ent.Comp.AllLanguagesUnlocked = true;
        args.Handled = true;
        _feedback[ent] = Loc.GetString("adt-telecom-emag-unlocked");
        UpdateUi(ent);
    }

    public string ExportSettings(TelecomSettings settings) => JsonSerializer.Serialize(new
    {
        toggle_job_icons = settings.ShowJobIcons,
        toggle_name_color = settings.NameColor,
        toggle_command_bold = settings.CommandBold,
        job_icon_at_end = settings.JobIconAtEnd,
        setting_language = settings.Language
    });

    /// <summary>Atomic, bounded import; legacy job styling fields are accepted but no longer applied.</summary>
    public bool TryImportSettings(EntityUid uid, string json)
    {
        if (!TryComp<TelecomCoreComponent>(uid, out var core) || json.Length > 8192)
            return false;
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 4 });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return false;
            var next = EffectiveSettings(uid, core);
            var seen = new HashSet<string>();
            foreach (var prop in document.RootElement.EnumerateObject())
            {
                if (!seen.Add(prop.Name))
                    return false;
                switch (prop.Name)
                {
                    case "toggle_job_icons": next.ShowJobIcons = prop.Value.GetBoolean(); break;
                    case "toggle_jobs": _ = prop.Value.GetBoolean(); break;
                    case "toggle_job_color": _ = prop.Value.GetBoolean(); break;
                    case "toggle_name_color": next.NameColor = prop.Value.GetBoolean(); break;
                    case "toggle_command_bold": next.CommandBold = prop.Value.GetBoolean(); break;
                    case "job_icon_at_end": next.JobIconAtEnd = prop.Value.GetBoolean(); break;
                    case "job_indicator_type":
                        if (prop.Value.GetString() is not (null or "Name (Job)" or "Name - Job" or "[Job] Name" or "(Job) Name"))
                            return false;
                        break;
                    case "setting_language":
                        next.Language = prop.Value.GetString();
                        if (next.Language == "--DISABLE--" || next.Language == "") next.Language = null;
                        if (!IsConversionLanguage(uid, next.Language)) return false;
                        break;
                    default: return false;
                }
            }
            core.Settings = next;
            return true;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return false;
        }
    }
}
