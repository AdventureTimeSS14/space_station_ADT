using System.Text;
using Content.Client.Administration.Managers;
using Content.Client.Eui;
using Content.Shared.ADT.PerfMetrics;
using Content.Shared.Administration;
using Content.Shared.Eui;
using Robust.Shared.ContentPack;
using Robust.Shared.Utility;

namespace Content.Client.ADT.PerfMetrics;

public sealed class PerfMetricsEui : BaseEui
{
    [Dependency] private IClientAdminManager _admin = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private ILogManager _log = default!;

    private static readonly ResPath ExportDir = new("/perf_metrics");

    private readonly PerfMetricsWindow _window;
    private readonly StringBuilder _export = new();
    private string? _exportName;
    private int _exportNext;

    public PerfMetricsEui()
    {
        IoCManager.InjectDependencies(this);

        _window = new PerfMetricsWindow();
        _window.OnClose += () => SendMessage(new CloseEuiMessage());
        _window.RefreshPressed += () => SendMessage(new PerfMetricsEuiMsg.Refresh());
        _window.ClearPressed += () => SendMessage(new PerfMetricsEuiMsg.Clear());
        _window.ExportPressed += csv => SendMessage(new PerfMetricsEuiMsg.Export(csv));
        _window.CollectingToggled += value => SendMessage(new PerfMetricsEuiMsg.SetCollecting(value));
        _window.FeatureToggled += (feature, value) => SendMessage(new PerfMetricsEuiMsg.SetFeature(feature, value));
    }

    public override void Opened()
    {
        base.Opened();

        if (!_admin.HasFlag(AdminFlags.Host))
        {
            SendMessage(new CloseEuiMessage());
            return;
        }

        _window.OpenCentered();
    }

    public override void Closed()
    {
        base.Closed();

        _window.Close();
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is PerfMetricsEuiState metrics)
            _window.UpdateState(metrics);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is not PerfMetricsEuiMsg.ExportChunk chunk || !_admin.HasFlag(AdminFlags.Host))
            return;

        if (chunk.Index == 0)
        {
            _export.Clear();
            _exportName = chunk.FileName;
            _exportNext = 0;
        }

        if (chunk.FileName != _exportName || chunk.Index != _exportNext)
        {
            _window.SetExportStatus(Loc.GetString("perf-metrics-export-failed"));
            _exportName = null;
            return;
        }

        _export.Append(chunk.Data);
        _exportNext++;
        _window.SetExportStatus(Loc.GetString("perf-metrics-export-progress", ("current", _exportNext), ("total", chunk.Total)));

        if (_exportNext < chunk.Total)
            return;

        var path = UniquePath(SanitizeFileName(chunk.FileName));
        try
        {
            using var writer = _resources.UserData.OpenWriteText(path);
            writer.Write(_export.ToString());
            _window.SetExportStatus(Loc.GetString("perf-metrics-export-done", ("path", path.ToString())));
        }
        catch (Exception e)
        {
            _log.GetSawmill("perf_metrics").Error($"Failed to write {path}: {e}");
            _window.SetExportStatus(Loc.GetString("perf-metrics-export-write-failed", ("error", e.Message)));
        }
        finally
        {
            _export.Clear();
            _exportName = null;
        }
    }

    private ResPath UniquePath(string fileName)
    {
        _resources.UserData.CreateDir(ExportDir);

        var path = ExportDir / fileName;
        var stem = path.FilenameWithoutExtension;
        var extension = path.Extension;
        for (var i = 2; _resources.UserData.Exists(path); i++)
        {
            path = ExportDir / $"{stem}_{i}.{extension}";
        }

        return path;
    }

    private static string SanitizeFileName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            sb.Append(char.IsLetterOrDigit(c) || c is '_' or '-' or '.' ? c : '_');
        }

        return sb.ToString();
    }
}
