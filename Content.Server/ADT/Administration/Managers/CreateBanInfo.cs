using System.Threading.Tasks;
using Content.Server.Database;

namespace Content.Server.Administration.Managers;

public abstract partial class CreateBanInfo
{
    private static readonly TimeSpan SaveTimeout = TimeSpan.FromSeconds(30);

    private readonly TaskCompletionSource<int?> _savedId = new();

    public void SetSavedBan(BanDef ban)
    {
        _savedId.TrySetResult(ban.Id);
    }

    public async Task<int?> GetSavedId()
    {
        var finished = await Task.WhenAny(_savedId.Task, Task.Delay(SaveTimeout));

        if (finished != _savedId.Task)
            return null;

        return await _savedId.Task;
    }
}
