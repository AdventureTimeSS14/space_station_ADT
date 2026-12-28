using System.ComponentModel.DataAnnotations;

namespace Content.Server.Database;

public class AdtPresetRotation
{
    [Key]
    public string Server { get; set; } = null!;

    public string? LastPreset { get; set; }

    public int IntenseStreak { get; set; }
}
