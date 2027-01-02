using System.Linq;
using Content.Shared.ADT.Interactions;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.ADT.Interactions.UI;

public sealed partial class SocialPanelWindow
{
    private const int SoundsPerPage = 24;
    private readonly List<string> _selectedSounds = new();
    private readonly List<(string Id, string Name, int Category)> _catalogue = new();
    private readonly List<int> _matchingSounds = new();
    private int _soundPage;

    private void InitializeSounds()
    {
        OpenSounds.OnPressed += _ =>
        {
            if (_catalogue.Count == 0)
                BuildSoundList();
            ShowSounds(true);
            RefreshSounds(0);
        };
        SoundsDone.OnPressed += _ =>
        {
            UpdateSoundSummary();
            ShowSounds(false);
        };
        SoundCategory.OnItemSelected += args =>
        {
            SoundCategory.SelectId(args.Id);
            RefreshSounds(0);
        };
        SoundFilter.OnToggled += _ => RefreshSounds(0);
        SoundSearch.OnTextChanged += _ => RefreshSounds(0);
        SoundPrevious.OnPressed += _ => ShowSoundPage(_soundPage - 1);
        SoundNext.OnPressed += _ => ShowSoundPage(_soundPage + 1);
    }

    private void ShowSounds(bool visible)
    {
        SoundPage.Visible = visible;
        EditorPage.Visible = !visible;
    }

    private string SoundName(string id)
    {
        if (!_system.Sounds.Entries.TryGetValue(id, out var sound))
            return Loc.GetString("adt-social-none");

        var name = Loc.GetString(sound.Name);
        if (sound.Voice is { } voice)
            name = Loc.GetString("adt-social-voice-label", ("name", name), ("voice", Loc.GetString(voice)));
        return sound.Variant switch
        {
            null => name,
            0 => Loc.GetString("adt-social-random-variant", ("name", name)),
            var index => Loc.GetString("adt-social-variant", ("name", name), ("index", index.Value)),
        };
    }

    private void BuildSoundList()
    {
        var entries = _system.Sounds.Entries.Values;
        SoundCategory.AddItem(Loc.GetString("adt-social-bank-all", ("count", _system.Sounds.Entries.Count)), 0);
        foreach (var group in entries.GroupBy(sound => sound.Category).OrderBy(group => Loc.GetString(group.Key)))
        {
            var category = SoundCategory.ItemCount;
            SoundCategory.AddItem(Loc.GetString("adt-social-bank-label", ("name", Loc.GetString(group.Key)), ("count", group.Count())), category);
            foreach (var sound in group.OrderBy(sound => Loc.GetString(sound.Name)).ThenBy(sound => sound.Voice).ThenBy(sound => sound.Variant))
                _catalogue.Add((sound.Id, SoundName(sound.Id), category));
        }
        SoundCategory.SelectId(0);
    }

    private void UpdateSoundSummary()
    {
        OpenSounds.Text = Loc.GetString("adt-social-select-sounds", ("count", _selectedSounds.Count), ("max", CustomInteraction.MaxSounds));
        SelectedSounds.Visible = _selectedSounds.Count > 0 || _editingBase != null;
        SelectedSounds.SetMessage(_selectedSounds.Count == 0 ? Loc.GetString("adt-social-original-sound") :
            string.Join(", ", _selectedSounds.Select(SoundName)));
    }

    private void RefreshSounds(int page)
    {
        var query = SoundSearch.Text.Trim();
        _matchingSounds.Clear();
        for (var i = 0; i < _catalogue.Count; i++)
        {
            var sound = _catalogue[i];
            if ((SoundCategory.SelectedId == 0 || SoundCategory.SelectedId == sound.Category) &&
                (!SoundFilter.Pressed || _selectedSounds.Contains(sound.Id)) &&
                sound.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                _matchingSounds.Add(i);
        }
        ShowSoundPage(page);
    }

    private void ShowSoundPage(int page)
    {
        Sounds.RemoveAllChildren();
        SoundFilter.Text = Loc.GetString("adt-social-selected", ("count", _selectedSounds.Count), ("max", CustomInteraction.MaxSounds));
        var count = _matchingSounds.Count;
        var pages = Math.Max(1, (count + SoundsPerPage - 1) / SoundsPerPage);
        page = Math.Clamp(page, 0, pages - 1);
        if (_soundPage != page)
            SoundScroll.VScroll = 0;
        _soundPage = page;
        SoundPrevious.Disabled = _soundPage == 0;
        SoundNext.Disabled = _soundPage + 1 == pages;
        SoundRange.Text = Loc.GetString("adt-social-pages", ("page", _soundPage + 1), ("pages", pages), ("count", count));
        if (count == 0)
            Sounds.AddChild(new Label { Text = Loc.GetString("adt-social-no-results"), Margin = new Thickness(6, 4) });

        var start = _soundPage * SoundsPerPage;
        var end = Math.Min(start + SoundsPerPage, count);
        for (var i = start; i < end; i++)
        {
            var (id, name, _) = _catalogue[_matchingSounds[i]];
            var row = new BoxContainer { SeparationOverride = 1, MinHeight = 27 };
            var selected = _selectedSounds.Contains(id);
            var choose = new Button
            {
                Name = id, Text = name, ClipText = true, ToolTip = name, HorizontalExpand = true,
                ToggleMode = true, Pressed = selected,
                Disabled = !selected && _selectedSounds.Count >= CustomInteraction.MaxSounds,
            };
            Decorate(choose, selected ? "check" : "audio");
            choose.OnPressed += _ =>
            {
                if (!_selectedSounds.Remove(id) && _selectedSounds.Count < CustomInteraction.MaxSounds)
                    _selectedSounds.Add(id);
                if (SoundFilter.Pressed)
                    RefreshSounds(_soundPage);
                else
                    ShowSoundPage(_soundPage);
            };
            var listen = Icon("play", "adt-social-listen");
            listen.OnPressed += _ => _system.Preview(id);
            row.AddChild(choose);
            row.AddChild(listen);
            Sounds.AddChild(row);
        }
    }
}
