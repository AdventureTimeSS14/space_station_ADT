namespace Content.Shared.ADT.Virology;

public sealed class ADTLoyaltyState
{
    public string MasterName = string.Empty;

    public int SayTimer;

    public bool AwaitingReunion;

    public bool AwaitingDeath;

    public bool Swooning;

    public string? Whisper;

    public int WhisperStage;

    public TimeSpan WhisperTime;

    public TimeSpan? CryTime;
}
