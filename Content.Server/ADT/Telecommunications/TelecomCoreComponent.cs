using Content.Shared.ADT.Telecommunications;

namespace Content.Server.ADT.Telecommunications;

[RegisterComponent]
public sealed partial class TelecomCoreComponent : Component
{
    [DataField] public string NetworkId = "STATION-CORE";
    [DataField] public bool Enabled = true;
    /// <summary>Permanent per-core language unlock granted only by an interaction emag.</summary>
    [DataField] public bool AllLanguagesUnlocked;
    [DataField] public HashSet<string> BlockedSenders = new();
    [DataField] public TelecomSettings Settings = new();
    [DataField] public string LinkPassword = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8));
}
