using System.Linq;
using Content.Shared.ADT.Radio.Components;
using Content.Shared.ADT.Radio.EntitySystems;
using Content.Shared.ADT.Telecommunications;
using Content.Shared.Roles;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Telecommunications;

public sealed partial class TelecomCoreSystem
{
    [Dependency] private SharedRadioJobIconSystem _jobIcons = default!;

    public (Color? Color, bool Command) GetJobStyle(EntityUid speaker)
    {
        var (icon, name) = TryComp<RadioJobIconComponent>(speaker, out var cached)
            ? (cached.JobIconId.Id, cached.JobName) : _jobIcons.GetJobIconPublic(speaker);
        var jobs = _prototypes.EnumeratePrototypes<JobPrototype>().Where(j => j.Icon.Id == icon).ToList();
        var job = jobs.FirstOrDefault(j => j.LocalizedName == name) ??
                  (icon is "JobIconUnknown" or "JobIconNoId" ? null : jobs.FirstOrDefault());
        if (job == null) return (null, false);
        var departments = _prototypes.EnumeratePrototypes<DepartmentPrototype>()
            .Where(d => d.Roles.Contains(job.ID)).OrderByDescending(d => d.Primary).ThenBy(d => d.ID, StringComparer.Ordinal).ToList();
        return (departments.FirstOrDefault()?.Color, departments.Any(d => d.ID == "Command"));
    }

    /// <summary>Escape the voice name before adding optional department markup.</summary>
    public static string FormatSpeaker(string plainName, Color? color, TelecomSettings settings)
    {
        var name = FormattedMessage.EscapeText(plainName);
        if (settings.NameColor && color is { } c)
            name = $"[color={c.ToHex()}]{name}[/color]";
        return name;
    }
}
