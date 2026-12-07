using Content.Shared.ADT.Telecommunications;

namespace Content.Server.ADT.Telecommunications;

[RegisterComponent]
public sealed partial class MessageServerComponent : Component
{
    [DataField] public List<PdaMessageLogEntry> Messages = new();
    [DataField] public int MaxMessages = 2000;
    public int Revision;
    public int LastUiRevision = -1;
    public bool? LastUiOnline;
}
