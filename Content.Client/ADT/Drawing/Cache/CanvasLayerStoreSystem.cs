using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Content.Client.ADT.Drawing.Canvas;
using Content.Client.ADT.UserData;
using Robust.Shared.ContentPack;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client.ADT.Drawing.Cache;

public sealed class CanvasLayerStoreSystem : EntitySystem
{
    private static readonly ResPath Root = ADTUserData.Root / "canvas" / "layers";
    private const string ManifestName = "layers.txt";
    private const string HiddenName = "hidden.txt";
    private const string LegacySuffix = ".tmp";
    private const int MaxNameLength = 32;
    private const int MaxWriteAttempts = 5;

    private static readonly TimeSpan WriteRetryDelay = TimeSpan.FromSeconds(1);

    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IResourceManager _res = default!;

    private readonly List<PendingSave> _saves = new();
    private readonly List<PendingLoad> _loads = new();
    private readonly List<LoadRequest> _deferred = new();

    private sealed record LayerSnapshot(int Id, string Name, bool Visible, bool LocalHidden, float Opacity, Dictionary<int, (Rgba32[] Pixels, Vector2i Size)> Tiles);

    private sealed record LoadRequest(Guid Painting, CanvasLayerStack Stack, int TileCount, Func<int, Vector2i> TileSize);

    private sealed class PendingSave
    {
        public readonly Guid Painting;
        public readonly List<LayerSnapshot> Layers;
        public readonly List<(Guid Owner, int LocalId)> Hidden;
        public Task Task = Task.CompletedTask;
        public List<(int Layer, int Index, byte[] Png)>? Result;
        public int Attempts;
        public TimeSpan RetryAt;

        public PendingSave(Guid painting, List<LayerSnapshot> layers, List<(Guid Owner, int LocalId)> hidden)
        {
            Painting = painting;
            Layers = layers;
            Hidden = hidden;
        }
    }

    private sealed class PendingLoad
    {
        public readonly Guid Painting;
        public readonly CanvasLayerStack Stack;
        public readonly CanvasLayer Layer;
        public readonly int Index;
        public readonly uint Revision;
        public Task Task = Task.CompletedTask;
        public Rgba32[]? Result;

        public PendingLoad(Guid painting, CanvasLayerStack stack, CanvasLayer layer, int index)
        {
            Painting = painting;
            Stack = stack;
            Layer = layer;
            Index = index;
            Revision = layer.Surface.TileRevision(index);
        }
    }

    public bool IsLoading(Guid painting)
    {
        foreach (var load in _loads)
        {
            if (load.Painting == painting)
                return true;
        }

        foreach (var request in _deferred)
        {
            if (request.Painting == painting)
                return true;
        }

        return false;
    }

    public void Load(Guid painting, CanvasLayerStack stack, int tileCount, Func<int, Vector2i> tileSize)
    {
        var request = new LoadRequest(painting, stack, tileCount, tileSize);
        if (HasPendingSave(painting))
        {
            _deferred.Add(request);
            return;
        }

        StartLoad(request);
    }

    public void Save(Guid painting, CanvasLayerStack stack)
    {
        if (IsLoading(painting))
            return;

        var layers = new List<LayerSnapshot>();
        foreach (var layer in stack.Layers)
        {
            if (!layer.Own)
                continue;

            var tiles = new Dictionary<int, (Rgba32[], Vector2i)>();
            foreach (var index in layer.Surface.AllocatedTiles())
            {
                tiles[index] = ((Rgba32[]) layer.Surface.GetTilePixels(index).Clone(), layer.Surface.GetTileSize(index));
            }

            layers.Add(new LayerSnapshot(layer.Id, layer.Name, layer.Visible, layer.LocalHidden, layer.Opacity, tiles));
        }

        stack.ClearDirty();

        var save = new PendingSave(painting, layers, new List<(Guid Owner, int LocalId)>(stack.HiddenRemote));
        save.Task = Task.Run(() =>
        {
            save.Result = Encode(layers);
        });
        _saves.Add(save);
    }

    public void Delete(Guid painting)
    {
        _deferred.RemoveAll(r => r.Painting == painting);
        _saves.RemoveAll(s => s.Painting == painting);

        DeleteSlots(painting, null);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_loads.Count > 0)
            PumpLoads();

        if (_saves.Count > 0)
            PumpSaves();

        if (_deferred.Count > 0)
            PumpDeferred();
    }

    private bool HasPendingSave(Guid painting)
    {
        foreach (var save in _saves)
        {
            if (save.Painting == painting)
                return true;
        }

        return false;
    }

    private void StartLoad(LoadRequest request)
    {
        var stack = request.Stack;
        if (FindSource(request.Painting) is not { } dir)
            return;

        var manifest = dir / ManifestName;
        LoadHidden(dir / HiddenName, stack);

        try
        {
            using (var reader = _res.UserData.OpenText(manifest))
            {
                while (reader.ReadLine() is { } line)
                {
                    var parts = line.Split('\t', 4);
                    if (parts.Length < 4 ||
                        !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ||
                        !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var opacity) ||
                        !float.IsFinite(opacity) ||
                        id <= 0 ||
                        stack.Find(id) != null)
                    {
                        continue;
                    }

                    var name = parts[3].Length > MaxNameLength ? parts[3].Substring(0, MaxNameLength) : parts[3];
                    var layer = stack.Add(name, id);
                    if (layer == null)
                        break;

                    layer.Visible = parts[1].StartsWith('1');
                    layer.LocalHidden = parts[1].Contains('h');
                    layer.Opacity = Math.Clamp(opacity, 0f, 1f);
                }
            }

            stack.Select(null);

            foreach (var layer in stack.Layers)
            {
                foreach (var (index, path) in FindTiles(request.Painting, dir, layer.Id, request.TileCount))
                {
                    var data = ReadAll(path);
                    var size = request.TileSize(index);
                    var load = new PendingLoad(request.Painting, stack, layer, index);
                    load.Task = Task.Run(() =>
                    {
                        load.Result = Decode(data, size);
                    });
                    _loads.Add(load);
                }
            }
        }
        catch (Exception e)
        {
            Log.Error($"Failed to load canvas layers of {request.Painting}: {e}");
        }

        stack.ClearDirty();
    }

    private Dictionary<int, ResPath> FindTiles(Guid painting, ResPath source, int layer, int tileCount)
    {
        var tiles = new Dictionary<int, ResPath>();
        CollectTiles(source, layer, tileCount, tiles);

        if (source == LegacyOf(painting))
            CollectTiles(DirOf(painting), layer, tileCount, tiles);

        return tiles;
    }

    private void CollectTiles(ResPath dir, int layer, int tileCount, Dictionary<int, ResPath> tiles)
    {
        var layerDir = dir / layer.ToString(CultureInfo.InvariantCulture);
        if (!_res.UserData.IsDir(layerDir))
            return;

        foreach (var entry in _res.UserData.DirectoryEntries(layerDir))
        {
            if (!entry.EndsWith(".png") ||
                !int.TryParse(entry.Substring(0, entry.Length - 4), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) ||
                index < 0 ||
                index >= tileCount)
            {
                continue;
            }

            tiles[index] = layerDir / entry;
        }
    }

    private ResPath? FindSource(Guid painting)
    {
        var best = -1;
        foreach (var number in Slots(painting))
        {
            if (number > best && _res.UserData.Exists(SlotOf(painting, number) / ManifestName))
                best = number;
        }

        if (best >= 0)
            return SlotOf(painting, best);

        foreach (var dir in new[] { DirOf(painting), LegacyOf(painting) })
        {
            if (_res.UserData.Exists(dir / ManifestName))
                return dir;
        }

        return null;
    }

    private List<int> Slots(Guid painting)
    {
        var prefix = painting.ToString("N") + "-";
        var slots = new List<int>();
        foreach (var entry in _res.UserData.DirectoryEntries(Root))
        {
            if (entry.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(entry.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                slots.Add(number);
            }
        }

        return slots;
    }

    private void DeleteSlots(Guid painting, int? keep)
    {
        var dirs = new List<ResPath> { DirOf(painting), LegacyOf(painting) };
        foreach (var number in Slots(painting))
        {
            if (number != keep)
                dirs.Add(SlotOf(painting, number));
        }

        foreach (var dir in dirs)
        {
            try
            {
                if (_res.UserData.Exists(dir))
                    _res.UserData.Delete(dir);
            }
            catch (Exception e)
            {
                Log.Warning($"Failed to delete old canvas layers {dir}: {e.Message}");
            }
        }
    }

    private void PumpLoads()
    {
        for (var i = _loads.Count - 1; i >= 0; i--)
        {
            var load = _loads[i];
            if (!load.Task.IsCompleted)
                continue;

            _loads.RemoveAt(i);
            var layer = load.Layer;
            if (load.Result is { } pixels &&
                (!layer.UseServerCopy || layer.Versions[load.Index] == 0) &&
                load.Stack.Find(layer.Id) == layer &&
                !layer.Surface.InStroke &&
                layer.Surface.TileRevision(load.Index) == load.Revision)
            {
                layer.Surface.AdoptTile(load.Index, pixels);
                layer.SyncPending = true;
            }
        }
    }

    private void PumpSaves()
    {
        while (_saves.Count > 0)
        {
            var save = _saves[0];
            if (!save.Task.IsCompleted || _timing.RealTime < save.RetryAt)
                return;

            _saves.RemoveAt(0);
            if (save.Result is not { } tiles)
            {
                Log.Error($"Failed to encode canvas layers of {save.Painting}");
                continue;
            }

            if (Write(save.Painting, save.Layers, save.Hidden, tiles) || ++save.Attempts >= MaxWriteAttempts)
                continue;

            save.RetryAt = _timing.RealTime + WriteRetryDelay;
            _saves.Insert(0, save);
            return;
        }
    }

    private void PumpDeferred()
    {
        for (var i = _deferred.Count - 1; i >= 0; i--)
        {
            var request = _deferred[i];
            if (HasPendingSave(request.Painting))
                continue;

            _deferred.RemoveAt(i);
            StartLoad(request);
        }
    }

    private void LoadHidden(ResPath path, CanvasLayerStack stack)
    {
        try
        {
            if (!_res.UserData.Exists(path))
                return;

            using var reader = _res.UserData.OpenText(path);
            while (reader.ReadLine() is { } line)
            {
                var parts = line.Split('\t');
                if (parts.Length < 2 ||
                    !Guid.TryParse(parts[0], out var owner) ||
                    !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var localId))
                {
                    continue;
                }

                stack.HiddenRemote.Add((owner, localId));
            }

            foreach (var layer in stack.Layers)
            {
                if (!layer.Own &&
                    layer.Owner is { } user &&
                    stack.HiddenRemote.Contains((user.UserId, layer.OwnerLocalId)))
                {
                    stack.SetLocalHidden(layer, true);
                }
            }
        }
        catch (Exception e)
        {
            Log.Warning($"Failed to read hidden canvas layers: {e.Message}");
        }
    }

    private bool Write(Guid painting, List<LayerSnapshot> layers, List<(Guid Owner, int LocalId)> hidden,
        List<(int Layer, int Index, byte[] Png)> tiles)
    {
        try
        {
            if (layers.Count == 0 && hidden.Count == 0 && FindSource(painting) == null)
                return true;

            _res.UserData.CreateDir(Root);

            var number = 1;
            foreach (var slot in Slots(painting))
            {
                number = Math.Max(number, slot + 1);
            }

            var dir = SlotOf(painting, number);
            _res.UserData.CreateDir(dir);

            var manifest = new StringBuilder();
            foreach (var layer in layers)
            {
                var name = layer.Name.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
                manifest.Append(layer.Id.ToString(CultureInfo.InvariantCulture));
                manifest.Append('\t');
                manifest.Append(layer.Visible ? "1" : "0");
                if (layer.LocalHidden)
                    manifest.Append('h');

                manifest.Append('\t');
                manifest.Append(layer.Opacity.ToString("0.###", CultureInfo.InvariantCulture));
                manifest.Append('\t');
                manifest.Append(name);
                manifest.Append('\n');
                _res.UserData.CreateDir(dir / layer.Id.ToString(CultureInfo.InvariantCulture));
            }

            foreach (var (layer, index, png) in tiles)
            {
                var path = dir / layer.ToString(CultureInfo.InvariantCulture) / (index.ToString(CultureInfo.InvariantCulture) + ".png");
                using var file = _res.UserData.Open(path, FileMode.Create, FileAccess.Write, FileShare.None);
                file.Write(png, 0, png.Length);
            }

            var hiddenText = new StringBuilder();
            foreach (var (owner, localId) in hidden)
            {
                hiddenText.Append(owner.ToString());
                hiddenText.Append('\t');
                hiddenText.Append(localId.ToString(CultureInfo.InvariantCulture));
                hiddenText.Append('\n');
            }

            _res.UserData.WriteAllText(dir / HiddenName, hiddenText.ToString());
            _res.UserData.WriteAllText(dir / ManifestName, manifest.ToString());

            DeleteSlots(painting, number);
            return true;
        }
        catch (Exception e)
        {
            Log.Error($"Failed to save canvas layers of {painting}: {e}");
            return false;
        }
    }

    private static List<(int Layer, int Index, byte[] Png)> Encode(List<LayerSnapshot> layers)
    {
        var result = new List<(int, int, byte[])>();
        foreach (var layer in layers)
        {
            foreach (var (index, (pixels, size)) in layer.Tiles)
            {
                var empty = true;
                foreach (var pixel in pixels)
                {
                    if (pixel.A != 0)
                    {
                        empty = false;
                        break;
                    }
                }

                if (!empty)
                    result.Add((layer.Id, index, CanvasTileCodec.EncodePng(pixels, size.X, size.Y)));
            }
        }

        return result;
    }

    private static Rgba32[]? Decode(byte[] data, Vector2i size)
    {
        var pixels = new Rgba32[size.X * size.Y];
        return CanvasTileCodec.TryDecodePng(data, size.X, size.Y, pixels) ? pixels : null;
    }

    private byte[] ReadAll(ResPath path)
    {
        using var file = _res.UserData.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var memory = new MemoryStream();
        file.CopyTo(memory);
        return memory.ToArray();
    }

    private static ResPath DirOf(Guid painting)
    {
        return Root / painting.ToString("N");
    }

    private static ResPath LegacyOf(Guid painting)
    {
        return Root / (painting.ToString("N") + LegacySuffix);
    }

    private static ResPath SlotOf(Guid painting, int number)
    {
        return Root / (painting.ToString("N") + "-" + number.ToString(CultureInfo.InvariantCulture));
    }
}
