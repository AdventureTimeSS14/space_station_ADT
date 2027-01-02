using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Content.Shared.ADT.Conjurer;
using Content.Shared.Contraband;
using Content.Shared.FixedPoint;
using Content.Shared.Item;
using Content.Shared.Prototypes;
using Content.Shared.Tag;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Conjurer;

public sealed class ConjurerProtoInfo
{
    public readonly EntityPrototype Prototype;
    public readonly HashSet<string> Ancestors = new();
    public readonly List<List<string>> IdWords = new();
    public readonly List<string> SuffixWords;
    public readonly List<EntityPrototype> Contents = new();
    public readonly bool IsItem;
    public readonly double Price;

    public ConjurerProtoInfo(EntityPrototype prototype, List<string> suffixWords, bool isItem, double price)
    {
        Prototype = prototype;
        SuffixWords = suffixWords;
        IsItem = isItem;
        Price = price;
    }
}

public sealed class ConjurerCatalogItem
{
    public readonly ConjurerProtoInfo Info;
    public readonly int[] Groups;

    public ConjurerCatalogItem(ConjurerProtoInfo info, int[] groups)
    {
        Info = info;
        Groups = groups;
    }
}

public sealed class ConjurerCatalog
{
    public readonly Dictionary<string, ConjurerCatalogItem> Items = new();
    public List<ConjurerCatalogEntry>? NetEntries;
    public FixedPoint2 NetCost;
    public float NetMultiplier;
}

public sealed partial class ConjurerSystem
{
    private static readonly Regex WordRegex = new("[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+", RegexOptions.Compiled);

    private readonly Dictionary<string, ConjurerCatalog> _catalogs = new();
    private readonly Dictionary<string, CatalogJob> _jobs = new();
    private readonly List<string> _finishedJobs = new();
    private readonly HashSet<string> _reportedComponents = new();
    private Task<Dictionary<string, ConjurerProtoInfo>>? _indexTask;
    private int _catalogVersion;

    private sealed class CatalogJob
    {
        public readonly Task<ConjurerCatalog> Task;
        public readonly int Version;
        public readonly CatalogRequest Request;
        public readonly HashSet<EntityUid> Waiting = new();
        public readonly List<Action<ConjurerCatalog>> Callbacks = new();

        public CatalogJob(Task<ConjurerCatalog> task, int version, CatalogRequest request)
        {
            Task = task;
            Version = version;
            Request = request;
        }
    }

    private sealed record CatalogRequest(
        string Key,
        ProtoId<ConjurerFilterPrototype> Safety,
        IReadOnlyList<ProtoId<ConjurerFilterPrototype>> Filters,
        ConjurerFilter? Filter,
        IReadOnlyList<ConjurerLimitGroup> Groups);

    private void InitializeCatalog()
    {
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (!args.WasModified<EntityPrototype>() && !args.WasModified<ConjurerFilterPrototype>())
            return;

        var pending = _jobs.Values.Where(job => job.Callbacks.Count > 0).ToList();

        _catalogVersion++;
        _indexTask = null;
        _catalogs.Clear();
        _jobs.Clear();

        foreach (var job in pending)
        {
            var restarted = StartCatalogJob(job.Request);
            restarted.Callbacks.AddRange(job.Callbacks);
            _jobs[job.Request.Key] = restarted;
        }

        var query = EntityQueryEnumerator<ConjurerComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            TryGetCatalog((uid, comp), out _, _ui.IsUiOpen(uid, ConjurerUiKey.Key));
        }
    }

    private void UpdateCatalogJobs()
    {
        if (_jobs.Count == 0)
            return;

        _finishedJobs.Clear();
        foreach (var (key, job) in _jobs)
        {
            if (job.Task.IsCompleted)
                _finishedJobs.Add(key);
        }

        foreach (var key in _finishedJobs)
        {
            var job = _jobs[key];
            _jobs.Remove(key);

            if (job.Version != _catalogVersion)
                continue;

            if (!job.Task.IsCompletedSuccessfully)
            {
                Log.Error($"Failed to build conjurer catalog {key}: {job.Task.Exception}");
                continue;
            }

            var catalog = job.Task.GetAwaiter().GetResult();
            _catalogs[key] = catalog;

            foreach (var uid in job.Waiting)
            {
                if (!TryComp<ConjurerComponent>(uid, out var comp) || !_ui.IsUiOpen(uid, ConjurerUiKey.Key))
                    continue;

                SendCatalog((uid, comp), catalog);
                UpdateUi((uid, comp));
            }

            foreach (var callback in job.Callbacks)
            {
                callback(catalog);
            }
        }
    }

    public bool TryGetCatalog(Entity<ConjurerComponent> ent, [NotNullWhen(true)] out ConjurerCatalog? catalog, bool notify = false)
    {
        var comp = ent.Comp;
        var request = new CatalogRequest(GetCatalogKey(ent), comp.Safety, comp.Filters, comp.Filter, comp.Groups);
        return TryGetCatalog(request, out catalog, notify ? ent.Owner : null, null);
    }

    public bool TryGetCatalog(
        ProtoId<ConjurerFilterPrototype> safety,
        IReadOnlyList<ProtoId<ConjurerFilterPrototype>> filters,
        [NotNullWhen(true)] out ConjurerCatalog? catalog,
        Action<ConjurerCatalog>? onReady = null)
    {
        var builder = new StringBuilder(safety);
        foreach (var filter in filters)
        {
            builder.Append('|').Append(filter);
        }

        var request = new CatalogRequest(builder.ToString(), safety, filters, null, Array.Empty<ConjurerLimitGroup>());
        return TryGetCatalog(request, out catalog, null, onReady);
    }

    private bool TryGetCatalog(CatalogRequest request, [NotNullWhen(true)] out ConjurerCatalog? catalog, EntityUid? notify, Action<ConjurerCatalog>? onReady)
    {
        if (_catalogs.TryGetValue(request.Key, out catalog))
            return true;

        if (!_jobs.TryGetValue(request.Key, out var job))
        {
            job = StartCatalogJob(request);
            _jobs[request.Key] = job;
        }

        if (notify is { } uid)
            job.Waiting.Add(uid);

        if (onReady != null)
            job.Callbacks.Add(onReady);

        return false;
    }

    private void ForgetCatalog(Entity<ConjurerComponent> ent)
    {
        if (ent.Comp.Filter.IsEmpty())
            return;

        var key = GetCatalogKey(ent);
        _catalogs.Remove(key);
        _jobs.Remove(key);
    }

    private string GetCatalogKey(Entity<ConjurerComponent> ent)
    {
        var builder = new StringBuilder();

        if (!ent.Comp.Filter.IsEmpty())
            builder.Append(ent.Owner.Id).Append('#');

        builder.Append(ent.Comp.Safety);

        foreach (var filter in ent.Comp.Filters)
        {
            builder.Append('|').Append(filter);
        }

        foreach (var group in ent.Comp.Groups)
        {
            builder.Append(';').AppendJoin(',', group.Match);
        }

        return builder.ToString();
    }

    private CatalogJob StartCatalogJob(CatalogRequest request)
    {
        if (!TryCollectFilters(request, out var filters, out var groups))
            return new CatalogJob(Task.FromResult(new ConjurerCatalog()), _catalogVersion, request);

        foreach (var filter in filters.Concat(groups.SelectMany(g => g)))
        {
            ValidateFilter(filter);
        }

        var indexTask = _indexTask ??= Task.Run(BuildIndex);
        var task = Task.Run(async () => BuildCatalog(await indexTask, filters, groups));
        return new CatalogJob(task, _catalogVersion, request);
    }

    private bool TryCollectFilters(
        CatalogRequest request,
        [NotNullWhen(true)] out List<ConjurerFilter>? filters,
        [NotNullWhen(true)] out List<List<ConjurerFilter>>? groups)
    {
        filters = null;
        groups = null;

        if (!_proto.TryIndex(request.Safety, out var safety))
        {
            Log.Error($"Conjurer safety filter {request.Safety} does not exist, so the catalog stays empty.");
            return false;
        }

        var resultFilters = new List<ConjurerFilter> { safety.Filter };

        foreach (var id in request.Filters)
        {
            if (!_proto.TryIndex(id, out var filter))
            {
                Log.Error($"Conjurer filter {id} does not exist, so the catalog stays empty.");
                return false;
            }

            resultFilters.Add(filter.Filter);
        }

        if (request.Filter != null)
            resultFilters.Add(request.Filter);

        var resultGroups = new List<List<ConjurerFilter>>();
        foreach (var group in request.Groups)
        {
            var match = new List<ConjurerFilter>();
            foreach (var id in group.Match)
            {
                if (!_proto.TryIndex(id, out var filter))
                {
                    Log.Error($"Conjurer group filter {id} does not exist, so the catalog stays empty.");
                    return false;
                }

                match.Add(filter.Filter);
            }

            resultGroups.Add(match);
        }

        filters = resultFilters;
        groups = resultGroups;
        return true;
    }

    private void ValidateFilter(ConjurerFilter filter)
    {
        foreach (var name in filter.RequireAllComponents.Concat(filter.RequireAnyComponents).Concat(filter.ForbiddenComponents))
        {
            if (_factory.GetComponentAvailability(name) != ComponentAvailability.Unknown)
                continue;

            if (_reportedComponents.Add(name))
                Log.Error($"Conjurer filter references unknown component {name}.");
        }

        foreach (var exception in filter.Exceptions)
        {
            ValidateFilter(exception.Match);
        }
    }

    private Dictionary<string, ConjurerProtoInfo> BuildIndex()
    {
        var index = new Dictionary<string, ConjurerProtoInfo>();

        foreach (var proto in _proto.EnumeratePrototypes<EntityPrototype>())
        {
            if (proto.Abstract || proto.HideSpawnMenu)
                continue;

            var info = new ConjurerProtoInfo(proto,
                SplitWords(proto.EditorSuffix),
                proto.HasComp<ItemComponent>(_factory),
                _pricing.GetEstimatedPrice(proto));

            foreach (var (id, _) in _proto.EnumerateAllParents<EntityPrototype>(proto.ID, true))
            {
                if (info.Ancestors.Add(id))
                    info.IdWords.Add(SplitWords(id));
            }

            CollectContents(proto, info.Contents, new HashSet<string> { proto.ID }, 0);
            index[proto.ID] = info;
        }

        return index;
    }

    private ConjurerCatalog BuildCatalog(
        Dictionary<string, ConjurerProtoInfo> index,
        List<ConjurerFilter> filters,
        List<List<ConjurerFilter>> groups)
    {
        var catalog = new ConjurerCatalog();
        var words = new Dictionary<string, List<string>>();
        var groupIndices = new List<int>();

        foreach (var info in index.Values)
        {
            var allowed = true;

            foreach (var filter in filters)
            {
                if (Passes(filter, info, words))
                    continue;

                allowed = false;
                break;
            }

            if (!allowed)
                continue;

            groupIndices.Clear();
            for (var i = 0; i < groups.Count; i++)
            {
                if (groups[i].Any(filter => Passes(filter, info, words)))
                    groupIndices.Add(i);
            }

            var itemGroups = groupIndices.Count == 0 ? Array.Empty<int>() : groupIndices.ToArray();
            catalog.Items[info.Prototype.ID] = new ConjurerCatalogItem(info, itemGroups);
        }

        return catalog;
    }

    private void CollectContents(EntityPrototype proto, List<EntityPrototype> contents, HashSet<string> visited, int depth)
    {
        if (depth >= 4)
            return;

        foreach (var id in GetReferencedPrototypes(proto))
        {
            if (!visited.Add(id) || !_proto.TryIndex<EntityPrototype>(id, out var referenced))
                continue;

            contents.Add(referenced);
            CollectContents(referenced, contents, visited, depth + 1);
        }
    }

    private IEnumerable<string> GetReferencedPrototypes(EntityPrototype proto)
    {
        if (proto.TryComp<BallisticAmmoProviderComponent>(out var ballistic, _factory) && ballistic.Proto is { } ballisticProto)
            yield return ballisticProto;

        if (proto.TryComp<RevolverAmmoProviderComponent>(out var revolver, _factory) && revolver.FillPrototype is { } revolverProto)
            yield return revolverProto;

        if (proto.TryComp<CartridgeAmmoComponent>(out var cartridge, _factory))
            yield return cartridge.Prototype;

        if (proto.TryComp<BasicEntityAmmoProviderComponent>(out var basic, _factory))
            yield return basic.Proto;

        if (proto.TryComp<BatteryAmmoProviderComponent>(out var battery, _factory))
            yield return battery.Prototype;
    }

    private bool Passes(ConjurerFilter filter, ConjurerProtoInfo info, Dictionary<string, List<string>> words)
    {
        var proto = info.Prototype;

        if (filter.AllowedIds.Count > 0 && !filter.AllowedIds.Contains(proto.ID))
            return false;

        if (filter.ForbiddenIds.Contains(proto.ID))
            return false;

        foreach (var name in filter.RequireAllComponents)
        {
            if (!proto.Components.ContainsKey(name))
                return false;
        }

        if (filter.RequireAnyComponents.Count > 0 && !filter.RequireAnyComponents.Any(proto.Components.ContainsKey))
            return false;

        foreach (var name in filter.ForbiddenComponents)
        {
            if (proto.Components.ContainsKey(name))
                return false;

            foreach (var content in info.Contents)
            {
                if (content.Components.ContainsKey(name))
                    return false;
            }
        }

        if (filter.RequireAnyTags.Count > 0 || filter.ForbiddenTags.Count > 0)
        {
            proto.TryComp<TagComponent>(out var tags, _factory);

            if (filter.RequireAnyTags.Count > 0 && (tags == null || !filter.RequireAnyTags.Any(tags.Tags.Contains)))
                return false;

            if (tags != null && filter.ForbiddenTags.Any(tags.Tags.Contains))
                return false;
        }

        if (filter.RequireAnyParents.Count > 0 && !filter.RequireAnyParents.Any(info.Ancestors.Contains))
            return false;

        if (filter.ForbiddenParents.Any(info.Ancestors.Contains))
            return false;

        foreach (var category in proto.Categories)
        {
            if (filter.ForbiddenCategories.Contains(category.ID))
                return false;
        }

        if (filter.ForbiddenReagents.Count > 0)
        {
            foreach (var (_, solution) in _solution.EnumerateSolutions(proto))
            {
                foreach (var (reagent, _) in solution.Contents)
                {
                    if (filter.ForbiddenReagents.Contains(reagent.Prototype))
                        return false;
                }
            }
        }

        var skipPrice = false;
        var skipContraband = false;
        var skipWords = false;

        foreach (var exception in filter.Exceptions)
        {
            if (!Passes(exception.Match, info, words))
                continue;

            skipPrice |= exception.Skip.Contains(ConjurerFilterCheck.Price);
            skipContraband |= exception.Skip.Contains(ConjurerFilterCheck.Contraband);
            skipWords |= exception.Skip.Contains(ConjurerFilterCheck.Words);
        }

        if (!skipWords && HasForbiddenWords(filter, info, words))
            return false;

        if (!skipContraband && filter.ForbiddenContraband.Count > 0)
        {
            if (HasForbiddenContraband(filter, proto))
                return false;

            foreach (var content in info.Contents)
            {
                if (HasForbiddenContraband(filter, content))
                    return false;
            }
        }

        if (!skipPrice)
        {
            if (filter.MinPrice is { } minPrice && info.Price < minPrice)
                return false;

            if (filter.MaxPrice is { } maxPrice && info.Price > maxPrice)
                return false;
        }

        return true;
    }

    private static bool HasForbiddenWords(ConjurerFilter filter, ConjurerProtoInfo info, Dictionary<string, List<string>> words)
    {
        foreach (var keyword in filter.ForbiddenIdWords)
        {
            if (IsAcronym(keyword))
            {
                if (info.Ancestors.Any(id => id.Contains(keyword, StringComparison.Ordinal)))
                    return true;

                continue;
            }

            var keywordWords = GetKeywordWords(keyword, words);
            foreach (var idWords in info.IdWords)
            {
                if (ContainsSequence(idWords, keywordWords))
                    return true;
            }
        }

        foreach (var keyword in filter.ForbiddenSuffixWords)
        {
            if (IsAcronym(keyword))
            {
                if (info.Prototype.EditorSuffix?.Contains(keyword, StringComparison.Ordinal) == true)
                    return true;

                continue;
            }

            if (ContainsSequence(info.SuffixWords, GetKeywordWords(keyword, words)))
                return true;
        }

        return false;
    }

    private bool HasForbiddenContraband(ConjurerFilter filter, EntityPrototype proto)
    {
        return proto.TryComp<ContrabandComponent>(out var contraband, _factory)
               && filter.ForbiddenContraband.Contains(contraband.Severity);
    }

    private static bool IsAcronym(string keyword)
    {
        return keyword.Length > 0 && keyword.All(c => char.IsUpper(c) || char.IsDigit(c));
    }

    private static List<string> GetKeywordWords(string keyword, Dictionary<string, List<string>> cache)
    {
        if (!cache.TryGetValue(keyword, out var words))
        {
            words = SplitWords(keyword);
            cache[keyword] = words;
        }

        return words;
    }

    private static List<string> SplitWords(string? text)
    {
        var words = new List<string>();
        if (string.IsNullOrEmpty(text))
            return words;

        foreach (Match match in WordRegex.Matches(text))
        {
            words.Add(match.Value.ToLowerInvariant());
        }

        return words;
    }

    private static bool ContainsSequence(List<string> words, List<string> sequence)
    {
        if (sequence.Count == 0 || sequence.Count > words.Count)
            return false;

        for (var i = 0; i <= words.Count - sequence.Count; i++)
        {
            var match = true;
            for (var j = 0; j < sequence.Count; j++)
            {
                if (words[i + j] == sequence[j])
                    continue;

                match = false;
                break;
            }

            if (match)
                return true;
        }

        return false;
    }
}
