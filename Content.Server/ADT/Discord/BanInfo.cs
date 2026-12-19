using Content.Server.Administration.Managers;
using Content.Shared.Database;
using Robust.Shared.Player;

namespace Content.Server.ADT.Discord;

public sealed class BanInfo
{
    public required CreateBanInfo Source { get; init; }
    public string? Target { get; set; }
    public ICommonSession? Player { get; set; }
    public string? AdminName { get; set; }
    public uint Minutes { get; set; }
    public string Reason { get; set; } = string.Empty;
    public NoteSeverity Severity { get; set; }
    public DateTimeOffset BanTime { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset? Expires { get; set; }
    public List<string> Roles { get; set; } = new();

    public string BanId { get; set; } = string.Empty;
    public string ServerName { get; set; } = string.Empty;
    public string Round { get; set; } = string.Empty;
    public List<string> Departments { get; set; } = new();
    public List<string> Jobs { get; set; } = new();
    public List<string> Antags { get; set; } = new();
    public bool AllAntags { get; set; }
}
