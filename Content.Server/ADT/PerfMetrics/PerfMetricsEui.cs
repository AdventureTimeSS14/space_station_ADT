using System.Globalization;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared.ADT.PerfMetrics;
using Content.Shared.Administration;
using Content.Shared.Eui;
using Robust.Shared.Player;

namespace Content.Server.ADT.PerfMetrics;

public sealed partial class PerfMetricsEui : BaseEui
{
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private IEntitySystemManager _systems = default!;

    public const int ChunkSize = 48_000;

    private PerfMetricsSystem _metrics = default!;

    public PerfMetricsEui()
    {
        IoCManager.InjectDependencies(this);
    }

    public static bool CanUse(IAdminManager admin, ICommonSession session)
    {
        return admin.HasAdminFlag(session, AdminFlags.Host);
    }

    public override void Opened()
    {
        base.Opened();

        _metrics = _systems.GetEntitySystem<PerfMetricsSystem>();
        _admin.OnPermsChanged += OnPermsChanged;

        if (!CanUse(_admin, Player))
        {
            Close();
            return;
        }

        StateDirty();
    }

    public override void Closed()
    {
        base.Closed();

        _admin.OnPermsChanged -= OnPermsChanged;
    }

    private void OnPermsChanged(AdminPermsChangedEventArgs args)
    {
        if (args.Player == Player && !CanUse(_admin, Player))
            Close();
    }

    public override EuiStateBase GetNewState()
    {
        return _metrics.BuildState();
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (!CanUse(_admin, Player))
        {
            Close();
            return;
        }

        switch (msg)
        {
            case PerfMetricsEuiMsg.Refresh:
                StateDirty();
                break;

            case PerfMetricsEuiMsg.Clear:
                _metrics.Clear();
                StateDirty();
                break;

            case PerfMetricsEuiMsg.SetCollecting collecting:
                _metrics.SetCollecting(collecting.Enabled);
                StateDirty();
                break;

            case PerfMetricsEuiMsg.SetFeature feature:
                _metrics.SetFeature(feature.Feature, feature.Enabled);
                StateDirty();
                break;

            case PerfMetricsEuiMsg.Export export:
                SendExport(export.Csv);
                break;
        }
    }

    private void SendExport(bool csv)
    {
        var data = csv ? _metrics.ExportCsv() : _metrics.ExportJson();
        var fileName = $"perf_metrics_{DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}.{(csv ? "csv" : "json")}";
        var total = Math.Max(1, (data.Length + ChunkSize - 1) / ChunkSize);

        for (var i = 0; i < total; i++)
        {
            var start = i * ChunkSize;
            var length = Math.Min(ChunkSize, data.Length - start);
            SendMessage(new PerfMetricsEuiMsg.ExportChunk(fileName, i, total, length > 0 ? data.Substring(start, length) : string.Empty));
        }
    }
}
