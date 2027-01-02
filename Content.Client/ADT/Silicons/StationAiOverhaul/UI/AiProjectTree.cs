using System.Linq;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.UI;

internal enum AiProjectFilter { All, Available, Active, Completed }

internal sealed class AiProjectTree : BoxContainer
{
    private readonly Dictionary<AiProjectId, AiProjectRow> _rows = new();
    private readonly List<AiProjectRow> _exchangeRows = [];
    internal AiProjectId Selected { get; private set; }
    internal IEnumerable<AiProjectId> Projects => _rows.Keys;
    internal AiProjectRow this[AiProjectId id] => _rows[id];
    public event Action<AiProjectId>? OnSelected;

    public AiProjectTree(IEnumerable<AiProjectDefinition> entries, SpriteSystem sprites)
    {
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 0;
        foreach (var def in entries)
        {
            var row = new AiProjectRow(def, sprites.Frame0(def.Icon)) { Visible = false };
            if (row.UsesExchange)
                _exchangeRows.Add(row);
            row.OnPressed += _ => OnSelected?.Invoke(def.Number);
            _rows.Add(def.Number, row);
            AddChild(row);
        }
        Selected = _rows.Keys.First();
    }

    public void Select(AiProjectId id)
    {
        if (Selected != id)
            this[Selected].Pressed = false;
        Selected = id;
        this[id].Pressed = true;
    }

    public void UpdateExchange(AiResourceExchange exchange)
    {
        foreach (var row in _exchangeRows)
            row.UpdateExchange(exchange);
    }

    public AiProjectId? VisibleSelection()
    {
        if (this[Selected].Visible)
            return Selected;
        foreach (var (id, row) in _rows)
        {
            if (row.Visible)
                return id;
        }
        return null;
    }

    public void UpdateNode(AiProjectView view, AiProjectFilter filter, string query)
    {
        if (!_rows.TryGetValue(view.Id, out var row))
            return;
        row.Visible = (query.Length == 0 || row.Matches(query)) && (filter switch
        {
            AiProjectFilter.Available => view.Unlocked && !view.Researched,
            AiProjectFilter.Active => view.Running || view.Allocation > 0,
            AiProjectFilter.Completed => view.Researched,
            _ => true,
        });
        if (row.Visible)
            row.ShowState(view);
    }
}
