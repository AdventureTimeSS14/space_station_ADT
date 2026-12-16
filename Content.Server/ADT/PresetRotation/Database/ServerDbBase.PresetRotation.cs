using System.Threading.Tasks;
using Content.Server.ADT.PresetRotation;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

public abstract partial class ServerDbBase
{
    public async Task<PresetRotationState?> GetPresetRotation(string server)
    {
        await using var db = await GetDb();

        var row = await db.DbContext.AdtPresetRotation
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Server == server);

        if (row == null)
            return null;

        return new PresetRotationState(row.LastPreset, row.IntenseStreak);
    }

    public async Task SavePresetRotation(string server, PresetRotationState state)
    {
        await using var db = await GetDb();

        var row = await db.DbContext.AdtPresetRotation
            .SingleOrDefaultAsync(r => r.Server == server);

        if (row == null)
        {
            row = new AdtPresetRotation
            {
                Server = server,
            };

            db.DbContext.AdtPresetRotation.Add(row);
        }

        row.LastPreset = state.LastPreset;
        row.IntenseStreak = state.IntenseStreak;

        await db.DbContext.SaveChangesAsync();
    }
}
