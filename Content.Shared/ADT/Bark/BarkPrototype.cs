using Content.Shared.ADT.CCVar;
using Content.Shared.Humanoid;
using JetBrains.Annotations;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Audio;

namespace Content.Shared.ADT.SpeechBarks;

[Prototype("speechBark")]
public sealed partial class BarkPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public bool RoundStart = true;

    [DataField]
    public string Name = "Default";

    [DataField]
    public string Category = "Standard_barks";

    [DataField(required: true)]
    public SoundSpecifier Sound { get; private set; } = default!;
}

[DataDefinition]
[Serializable, NetSerializable]
public sealed partial class BarkData
{
    [DataField]
    public ProtoId<BarkPrototype> Proto = "Human1";

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public SoundSpecifier? Sound = null;

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float MinVar = 0.1f;

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float MaxVar = 0.5f;

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float Pitch = 1f;

    public BarkData WithProto(string proto)
    {
        var data = Copy();
        data.Proto = proto;
        return data;
    }

    public BarkData WithPitch(float pitch)
    {
        var data = Copy();
        data.Pitch = pitch;
        return data;
    }

    public BarkData WithMinVar(float var)
    {
        var data = Copy();
        data.MinVar = var;
        return data;
    }

    public BarkData WithMaxVar(float var)
    {
        var data = Copy();
        data.MaxVar = var;
        return data;
    }

    public BarkData(ProtoId<BarkPrototype> proto, float pitch, float minVar, float maxVar)
    {
        Proto = proto;
        Pitch = pitch;
        MinVar = minVar;
        MaxVar = maxVar;
    }

    public BarkData Copy()
    {
        return new BarkData()
        {
            Proto = Proto,
            Sound = Sound,
            Pitch = Pitch,
            MinVar = MinVar,
            MaxVar = MaxVar
        };
    }

    public BarkData Validated(IConfigurationManager cfg, IPrototypeManager prototypes)
    {
        var minDelay = cfg.GetCVar(ADTCCVars.BarksMinDelay);
        var maxDelay = cfg.GetCVar(ADTCCVars.BarksMaxDelay);
        var pitch = Math.Clamp(Pitch, cfg.GetCVar(ADTCCVars.BarksMinPitch), cfg.GetCVar(ADTCCVars.BarksMaxPitch));
        var minVar = Math.Clamp(MinVar, minDelay, maxDelay);
        var maxVar = Math.Clamp(MaxVar, minVar, maxDelay);
        var proto = prototypes.HasIndex(Proto) ? Proto : new BarkData().Proto;

        return new BarkData(proto, pitch, minVar, maxVar);
    }

    public bool MemberwiseEquals(BarkData other)
    {
        if (Proto != other.Proto)       return false;
        if (Sound != other.Sound)       return false;
        if (Pitch != other.Pitch)       return false;
        if (MinVar != other.MinVar)     return false;
        if (MaxVar != other.MaxVar)     return false;
        return true;
    }
}
