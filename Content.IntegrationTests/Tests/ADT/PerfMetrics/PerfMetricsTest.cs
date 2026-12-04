using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Content.IntegrationTests.Pair;
using Content.Server.ADT.PerfMetrics;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.PerfMetrics;

namespace Content.IntegrationTests.Tests.ADT.PerfMetrics;

[TestFixture]
public sealed class PerfMetricsTest
{
    private const int CsvColumns = 32;

    private static async Task<bool> WaitForRows(TestPair pair, PerfMetricsSystem metrics, int clientRows, int serverRows)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            await pair.RunTicksSync(5);
            await Task.Delay(50);
            var done = false;
            await pair.Server.WaitPost(() => done = metrics.ClientRows.Count >= clientRows && metrics.ServerRows.Count >= serverRows);
            if (done)
                return true;
        }

        return false;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == ',')
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());
        return fields;
    }

    [Test]
    public async Task ReportsAreCollectedAndExported()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var metrics = pair.Server.System<PerfMetricsSystem>();

        await pair.Server.WaitPost(() =>
        {
            pair.Server.CfgMan.SetCVar(ADTCCVars.PerfMetricsInterval, 2f);
            pair.Server.CfgMan.SetCVar(ADTCCVars.PerfMetricsEnabled, true);
            metrics.Clear();
        });

        Assert.That(await WaitForRows(pair, metrics, 2, 1), Is.True, "Отчёты клиента не дошли до сервера");

        await pair.Server.WaitPost(() =>
        {
            var row = metrics.ClientRows.First();
            Assert.That(row.Report.Frames, Is.GreaterThan(0));
            Assert.That(row.Report.P95FrameMs, Is.GreaterThanOrEqualTo(row.Report.P50FrameMs));
            Assert.That(row.Report.MaxFrameMs, Is.GreaterThanOrEqualTo(row.Report.P99FrameMs));
            Assert.That(row.Player, Is.Not.Empty);

            var server = metrics.ServerRows.First();
            Assert.That(server.AvgTickUpdateMs, Is.GreaterThan(0f));
            Assert.That(server.MaxTickUpdateMs, Is.GreaterThanOrEqualTo(server.AvgTickUpdateMs));

            using var json = JsonDocument.Parse(metrics.ExportJson());
            Assert.That(json.RootElement.GetProperty("client").GetArrayLength(), Is.EqualTo(metrics.ClientRows.Count));
            Assert.That(json.RootElement.GetProperty("server").GetArrayLength(), Is.EqualTo(metrics.ServerRows.Count));

            var lines = metrics.ExportCsv().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();
            Assert.That(lines.Count, Is.EqualTo(1 + metrics.ClientRows.Count + metrics.ServerRows.Count));
            foreach (var line in lines)
            {
                Assert.That(ParseCsvLine(line).Count, Is.EqualTo(CsvColumns), line);
            }

            var state = metrics.BuildState();
            Assert.That(state.ClientRows, Is.EqualTo(metrics.ClientRows.Count));
            Assert.That(state.Groups.Sum(g => g.Samples), Is.EqualTo(metrics.ClientRows.Count));

            pair.Server.CfgMan.SetCVar(ADTCCVars.PerfMetricsInterval, ADTCCVars.PerfMetricsInterval.DefaultValue);
            metrics.Clear();
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task InvalidReportsAreRejected()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var metrics = pair.Server.System<PerfMetricsSystem>();

        await pair.Server.WaitPost(() =>
        {
            pair.Server.CfgMan.SetCVar(ADTCCVars.PerfMetricsInterval, 600f);
            pair.Server.CfgMan.SetCVar(ADTCCVars.PerfMetricsEnabled, false);
        });
        await pair.RunTicksSync(5);
        await pair.Server.WaitPost(() =>
        {
            pair.Server.CfgMan.SetCVar(ADTCCVars.PerfMetricsEnabled, true);
            metrics.Clear();
        });
        await pair.RunTicksSync(5);

        await pair.Client.WaitPost(() =>
        {
            pair.Client.EntMan.EntityNetManager.SendSystemNetworkMessage(new ClientPerfReportEvent
            {
                WindowSeconds = 10,
                Frames = 100,
                AvgFrameMs = float.NaN,
                P50FrameMs = 1,
                P95FrameMs = 1,
                P99FrameMs = 1,
                MaxFrameMs = 1,
            });
            pair.Client.EntMan.EntityNetManager.SendSystemNetworkMessage(new ClientPerfReportEvent
            {
                WindowSeconds = 10,
                Frames = 10,
                SlowFrames33 = 50,
            });
            pair.Client.EntMan.EntityNetManager.SendSystemNetworkMessage(new ClientPerfReportEvent
            {
                WindowSeconds = 10,
                Frames = 10,
                AvgFrameMs = 5,
                P50FrameMs = 9,
                P95FrameMs = 2,
                P99FrameMs = 3,
                MaxFrameMs = 4,
            });
        });
        await pair.RunTicksSync(5);

        await pair.Server.WaitPost(() =>
        {
            Assert.That(metrics.ClientRows.Any(r => !PerfMetricsSystem.IsSane(r.Report)), Is.False);
            pair.Server.CfgMan.SetCVar(ADTCCVars.PerfMetricsInterval, ADTCCVars.PerfMetricsInterval.DefaultValue);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public void SanityCheckRejectsBrokenReports()
    {
        ClientPerfReportEvent Valid() => new()
        {
            WindowSeconds = 10,
            Frames = 100,
            AvgFrameMs = 5,
            P50FrameMs = 4,
            P95FrameMs = 8,
            P99FrameMs = 12,
            MaxFrameMs = 20,
            SlowFrames33 = 1,
            BufferSize = 2,
            TickBias = 1,
            MaxPredictedTicks = 5,
        };

        Assert.That(PerfMetricsSystem.IsSane(Valid()), Is.True);

        var nan = Valid();
        nan.AvgFrameMs = float.NaN;
        var slow = Valid();
        slow.SlowFrames33 = 101;
        var order = Valid();
        order.P95FrameMs = 2;
        var max = Valid();
        max.MaxFrameMs = 10;
        var buffer = Valid();
        buffer.BufferSize = -1;
        var bias = Valid();
        bias.TickBias = 100_000;
        var predicted = Valid();
        predicted.MaxPredictedTicks = -3;

        foreach (var report in new[] { nan, slow, order, max, buffer, bias, predicted })
        {
            Assert.That(PerfMetricsSystem.IsSane(report), Is.False);
        }
    }

    [Test]
    public async Task OnlyHostCanUsePanel()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var admin = pair.Server.ResolveDependency<IAdminManager>();
        var euiManager = pair.Server.ResolveDependency<EuiManager>();

        PerfMetricsEui? eui = null;
        await pair.Server.WaitPost(() =>
        {
            var session = pair.Server.PlayerMan.Sessions.First();
            Assert.That(PerfMetricsEui.CanUse(admin, session), Is.True, "Тестовый клиент должен быть хостом");
            eui = new PerfMetricsEui();
            euiManager.OpenEui(eui, session);
        });
        await pair.RunTicksSync(5);
        Assert.That(eui!.IsShutDown, Is.False);

        await pair.Server.WaitPost(() =>
        {
            var session = pair.Server.PlayerMan.Sessions.First();
            admin.DeAdmin(session);
            Assert.That(PerfMetricsEui.CanUse(admin, session), Is.False);
        });
        await pair.RunTicksSync(5);
        Assert.That(eui.IsShutDown, Is.True, "Окно должно закрыться после потери прав");

        PerfMetricsEui? second = null;
        await pair.Server.WaitPost(() =>
        {
            var session = pair.Server.PlayerMan.Sessions.First();
            second = new PerfMetricsEui();
            euiManager.OpenEui(second, session);
        });
        await pair.RunTicksSync(5);
        Assert.That(second!.IsShutDown, Is.True, "Окно не должно открываться без прав хоста");

        await pair.Server.WaitPost(() => admin.ReAdmin(pair.Server.PlayerMan.Sessions.First()));
        await pair.RunTicksSync(5);
        await pair.CleanReturnAsync();
    }
}
