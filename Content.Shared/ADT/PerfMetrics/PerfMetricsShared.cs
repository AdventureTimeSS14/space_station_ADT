using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.PerfMetrics;

[Flags, Serializable, NetSerializable]
public enum PerfFeatureFlags : byte
{
    None = 0,
    PredictionScope = 1 << 0,
    NetGate = 1 << 1,
    PvsLod = 1 << 2,
    AdaptiveBuffer = 1 << 3,
    ContactCulling = 1 << 4,
}

[Serializable, NetSerializable]
public sealed class ClientPerfReportEvent : EntityEventArgs
{
    public float WindowSeconds;
    public int Frames;
    public float AvgFrameMs;
    public float P50FrameMs;
    public float P95FrameMs;
    public float P99FrameMs;
    public float MaxFrameMs;
    public int SlowFrames33;
    public int SlowFrames50;
    public int Ticks;
    public float AvgPredictedTicks;
    public int MaxPredictedTicks;
    public int StarvedTicks;
    public float AvgBufferedStates;
    public int PingMs;
    public int EntityCount;
    public int MobCount;
    public long CulledContacts;
    public bool Predicting;
    public int BufferSize;
    public int TickBias;
    public PerfFeatureFlags ClientFeatures;
}

[Serializable, NetSerializable]
public sealed class PerfMetricsGroup
{
    public PerfFeatureFlags Features;
    public int Samples;
    public int Players;
    public float AvgFps;
    public float AvgP95FrameMs;
    public float AvgP99FrameMs;
    public float SlowFramePercent;
    public float AvgPredictedTicks;
    public float AvgPingMs;
    public float AvgMobs;
}

[Serializable, NetSerializable]
public sealed class PerfMetricsEuiState : EuiStateBase
{
    public int ClientRows;
    public int ServerRows;
    public int Players;
    public float ReportInterval;
    public bool Collecting;
    public PerfFeatureFlags Features;
    public float AvgServerTickMs;
    public float MaxServerTickMs;
    public List<PerfMetricsGroup> Groups = new();
}

public static class PerfMetricsEuiMsg
{
    [Serializable, NetSerializable]
    public sealed class Refresh : EuiMessageBase;

    [Serializable, NetSerializable]
    public sealed class Clear : EuiMessageBase;

    [Serializable, NetSerializable]
    public sealed class SetCollecting(bool enabled) : EuiMessageBase
    {
        public readonly bool Enabled = enabled;
    }

    [Serializable, NetSerializable]
    public sealed class SetFeature(PerfFeatureFlags feature, bool enabled) : EuiMessageBase
    {
        public readonly PerfFeatureFlags Feature = feature;
        public readonly bool Enabled = enabled;
    }

    [Serializable, NetSerializable]
    public sealed class Export(bool csv) : EuiMessageBase
    {
        public readonly bool Csv = csv;
    }

    [Serializable, NetSerializable]
    public sealed class ExportChunk(string fileName, int index, int total, string data) : EuiMessageBase
    {
        public readonly string FileName = fileName;
        public readonly int Index = index;
        public readonly int Total = total;
        public readonly string Data = data;
    }
}
