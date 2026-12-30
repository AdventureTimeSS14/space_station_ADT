using Content.IntegrationTests.Fixtures;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.ADT;

[TestFixture]
public sealed class BlobObserverTest : GameTest
{
    public override PoolSettings PoolSettings => PsDisconnected;

    /// <summary>
    /// Blob observer must survive its own startup: it deletes itself if picking up
    /// the virtual controller item fails, which silently breaks blob transformation.
    /// </summary>
    [Test]
    public async Task BlobObserverSpawnAndSurviveTest()
    {
        var map = await Pair.CreateTestMap();

        EntityUid observer = default;
        await Server.WaitPost(() =>
        {
            observer = SSpawnAtPosition("ADTMobObserverBlob", map.GridCoords);
        });

        await RunTicksSync(5);

        Assert.That(SEntMan.Deleted(observer), Is.False,
            "ADTMobObserverBlob deleted itself right after spawning (virtual item pickup failed in BlobObserverSystem.OnStartup)");
    }

    /// <summary>
    /// Blob core should spawn and initialize without errors.
    /// </summary>
    [Test]
    public async Task BlobCoreSpawnTest()
    {
        var map = await Pair.CreateTestMap();

        EntityUid core = default;
        await Server.WaitPost(() =>
        {
            core = SSpawnAtPosition("ADTCoreBlobTile", map.GridCoords);
        });

        await RunTicksSync(5);

        Assert.That(SEntMan.Deleted(core), Is.False, "ADTCoreBlobTile got deleted right after spawning");
    }
}
