namespace Content.Server.ADT.Economy;

[RegisterComponent]
public sealed partial class BankCartridgeComponent : Component
{
    [ViewVariables]
    public int? AccountId;

    [ViewVariables]
    public EntityUid? Loader;

    [ViewVariables]
    public TimeSpan NextPinAttempt;

    public string AccountLinkResult = string.Empty;

    public string TransferResult = string.Empty;
}
