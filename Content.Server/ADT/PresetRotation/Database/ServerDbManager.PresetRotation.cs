using System.Threading.Tasks;
using Content.Server.ADT.PresetRotation;

namespace Content.Server.Database;

public partial interface IServerDbManager
{
    Task<PresetRotationState?> GetPresetRotationAsync(string server);
    Task SavePresetRotationAsync(string server, PresetRotationState state);
}

public sealed partial class ServerDbManager
{
    public Task<PresetRotationState?> GetPresetRotationAsync(string server)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetPresetRotation(server));
    }

    public Task SavePresetRotationAsync(string server, PresetRotationState state)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.SavePresetRotation(server, state));
    }
}
