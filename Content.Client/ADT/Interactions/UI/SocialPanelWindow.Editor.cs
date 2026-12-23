using System.Linq;
using System.Numerics;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Shared.ADT.Interactions;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Interactions.UI;

public sealed partial class SocialPanelWindow
{
    private static readonly Dictionary<SocialRequirement, LocId> PartNames = new()
    {
        [SocialRequirement.Hands] = "adt-social-hands",
        [SocialRequirement.Mouth] = "adt-social-mouth",
        [SocialRequirement.Tail] = "adt-social-tail",
        [SocialRequirement.Wings] = "adt-social-wings",
        [SocialRequirement.Telekinesis] = "adt-social-telekinesis",
    };

    private static readonly Dictionary<SocialScope, LocId> ScopeNames = new()
    {
        [SocialScope.Others] = "adt-social-scope-others",
        [SocialScope.Self] = "adt-social-scope-self",
        [SocialScope.Both] = "adt-social-scope-both",
    };

    private readonly Dictionary<SocialRequirement, CheckBox> _userParts = new();
    private readonly Dictionary<SocialRequirement, CheckBox> _targetParts = new();
    private CustomInteraction? _editing;
    private FancyWindow? _editorWindow;
    private ActionRow? _editingBase;
    private string _defaultMessage = string.Empty;
    private SocialScope? _scopeBeforeTarget;
    private int _variant;

    private SocialScope SelectedScope
    {
        get => !ScopeSelf.Pressed ? SocialScope.Others : ScopeOthers.Pressed ? SocialScope.Both : SocialScope.Self;
        set
        {
            ScopeSelf.Pressed = value != SocialScope.Others;
            ScopeOthers.Pressed = value != SocialScope.Self;
        }
    }

    private void InitializeEditor()
    {
        ScopeSelf.OnToggled += args =>
        {
            if (!args.Pressed)
                ScopeOthers.Pressed = true;
        };
        ScopeOthers.OnToggled += args =>
        {
            if (!args.Pressed)
                ScopeSelf.Pressed = true;
        };

        void AddRequirements(BoxContainer parent, Dictionary<SocialRequirement, CheckBox> boxes)
        {
            foreach (var (part, label) in PartNames)
            {
                var box = new CheckBox { Text = Loc.GetString(label) };
                parent.AddChild(box);
                boxes.Add(part, box);
            }
        }
        AddRequirements(UserParts, _userParts);
        AddRequirements(TargetParts, _targetParts);

        InitializeSounds();
        HugReaction.OnItemSelected += args => SelectReaction(Settings.HugReactions, args.Id);
        PetReaction.OnItemSelected += args => SelectReaction(Settings.PetReactions, args.Id);
        PetTailReaction.OnItemSelected += args => SelectReaction(Settings.PetTailReactions, args.Id);
        PetWingsReaction.OnItemSelected += args => SelectReaction(Settings.PetWingsReactions, args.Id);

        OnClose += () => _editorWindow?.Close();
        Create.OnPressed += _ => Edit(null);
        Cancel.OnPressed += _ => _editorWindow?.Close();
        ResetAction.OnPressed += _ => SaveOverride(null);
        SaveButton.OnPressed += _ => SaveAction();
        Previous.OnPressed += _ => { _variant--; UpdatePreview(); };
        Next.OnPressed += _ => { _variant++; UpdatePreview(); };
        Message.OnTextChanged += _ => { _variant = 0; UpdatePreview(); };
        ActionName.IsValid = value => value.Length <= CustomInteraction.MaxNameLength;
        ActionName.OnTextChanged += _ => UpdatePreview();
    }

    private void SelectReaction(Dictionary<int, string> selections, int id)
    {
        if (id == 0)
            selections.Remove(_system.Slot);
        else
            selections[_system.Slot] = _system.Actions[id - 1].Id;
        Save(true);
    }

    private void RefreshReactions()
    {
        void Populate(OptionButton option, Dictionary<int, string> selections)
        {
            var selected = 0;
            option.Clear();
            option.AddItem(Loc.GetString("adt-social-reaction-off"), 0);
            for (var i = 0; i < Math.Min(_system.Actions.Count, _system.Limit); i++)
            {
                var action = _system.Actions[i];
                if (action.Scope == SocialScope.Self)
                    continue;
                option.AddItem(action.Name, i + 1);
                if (selections.GetValueOrDefault(_system.Slot) == action.Id)
                    selected = i + 1;
            }
            option.SelectId(selected);
            option.Disabled = !Settings.AllowCustom || option.ItemCount == 1;
        }
        Populate(HugReaction, Settings.HugReactions);
        Populate(PetReaction, Settings.PetReactions);
        PetTailIcon.Visible = PetTailLabel.Visible = PetTailReaction.Visible = (_state.ReactionParts & SocialRequirement.Tail) != 0;
        PetWingsIcon.Visible = PetWingsLabel.Visible = PetWingsReaction.Visible = (_state.ReactionParts & SocialRequirement.Wings) != 0;
        if (PetTailReaction.Visible)
            Populate(PetTailReaction, Settings.PetTailReactions);
        if (PetWingsReaction.Visible)
            Populate(PetWingsReaction, Settings.PetWingsReactions);
    }

    private void RefreshCustomList()
    {
        CustomRows.RemoveAllChildren();
        var count = _system.Actions.Count;
        Create.Disabled = count >= _system.Limit;
        LimitLabel.Text = Loc.GetString(Create.Disabled ? "adt-social-limit" : "adt-social-count",
            ("count", count), ("max", _system.Limit));
        foreach (var action in _system.Actions)
        {
            var card = new PanelContainer { StyleClasses = { StyleClass.PanelDeep } };
            var content = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, Margin = new Thickness(6), SeparationOverride = 4 };
            var row = new BoxContainer { SeparationOverride = 4 };
            row.AddChild(Glyph("custom"));
            row.AddChild(new Label { Text = action.Name, ClipText = true, HorizontalExpand = true, ToolTip = action.Message });
            var edit = Icon("edit", "adt-social-edit");
            edit.Name = "Edit";
            edit.OnPressed += _ => Edit(action);
            var delete = Icon("delete", "adt-social-delete");
            delete.Name = "Delete";
            delete.OnPressed += _ => Delete(action);
            row.AddChild(edit);
            row.AddChild(delete);
            content.AddChild(row);
            var description = new RichTextLabel { StyleClasses = { StyleClass.FontSmall }, Modulate = Color.LightGray };
            description.SetMessage(Describe(action));
            content.AddChild(description);
            card.AddChild(content);
            CustomRows.AddChild(card);
        }
    }

    private string Describe(CustomInteraction action)
    {
        var sounds = action.Sounds.Count == 0 ? Loc.GetString("adt-social-none") :
            string.Join(", ", action.Sounds.Select(SoundName));
        return Loc.GetString(ScopeNames[action.Scope]) + " · " + Requirements(action.User, action.Target) +
               "\n" + Loc.GetString("adt-social-sounds", ("sounds", sounds));
    }

    private static string Requirements(SocialRequirement user, SocialRequirement target, int? range = null)
    {
        string Parts(SocialRequirement parts) => parts == SocialRequirement.None ? Loc.GetString("adt-social-none") :
            string.Join(", ", PartNames.Where(p => (parts & p.Key) != 0).Select(p => Loc.GetString(p.Value)));
        var distance = range is { } tiles
            ? Loc.GetString("adt-social-tiles", ("count", tiles))
            : Loc.GetString("adt-social-in-reach");
        if (user == SocialRequirement.None && target == SocialRequirement.None)
            return Loc.GetString("adt-social-no-requirements", ("range", distance));
        return Loc.GetString("adt-social-requirements", ("range", distance), ("user", Parts(user)), ("target", Parts(target)));
    }

    private void EditRow(ActionRow item)
    {
        if (item.Custom != null)
        {
            if (_system.Actions.FirstOrDefault(action => action.Id == item.Custom.Id) is { } own)
                Edit(own);
            return;
        }

        var value = _system.Overrides.GetValueOrDefault(item.Key);
        _defaultMessage = item.Action is { } prototype
            ? string.Join(" / ", prototype.Messages.Select(id => Loc.GetString(id,
                ("user", CustomInteraction.UserToken), ("target", CustomInteraction.TargetToken))))
            : _system.EmoteTemplate(item.Emote!);
        _editing = null;
        _editingBase = item;
        ActionName.Text = item.Action != null ? Loc.GetString(item.Action.Name) : item.Name;
        TextHint.Text = Loc.GetString(item.Action?.RequiresTarget == true ? "adt-social-edit-target" : "adt-social-edit-self");
        ShowEditor(value is { Message.Length: > 0 } ? value.Message : _defaultMessage, value?.Sounds);
    }

    private void Edit(CustomInteraction? action)
    {
        _editing = action;
        _editingBase = null;
        action ??= new CustomInteraction { Scope = SocialScope.Self };
        ActionName.Text = action.Name;
        TextHint.Text = Loc.GetString("adt-social-text-hint");
        _scopeBeforeTarget = null;
        SelectedScope = action.Scope;
        foreach (var (part, box) in _userParts)
            box.Pressed = (action.User & part) != 0;
        foreach (var (part, box) in _targetParts)
            box.Pressed = (action.Target & part) != 0;
        ShowEditor(action.Message, action.Sounds);
    }

    private void ShowEditor(string message, List<string>? sounds)
    {
        if (_editorWindow == null)
        {
            _editorWindow = new FancyWindow { MinSize = new Vector2(460, 420), SetSize = new Vector2(548, 582) };
            EditorPage.Orphan();
            SoundPage.Orphan();
            _editorWindow.ContentsContainer.AddChild(EditorPage);
            _editorWindow.ContentsContainer.AddChild(SoundPage);
        }

        _editorWindow.Title = Loc.GetString(_editing == null && _editingBase == null ? "adt-social-create" : "adt-social-edit");
        ScopePanel.Visible = PartPanel.Visible = ScopeOptions.Visible = PartOptions.Visible = ActionName.Editable =
            _editingBase == null;
        ResetAction.Visible = _editingBase != null;
        Message.TextRope = new Rope.Leaf(message);
        Message.CursorPosition = default;
        Message.SelectionStart = default;
        _selectedSounds.Clear();
        if (sounds != null)
            _selectedSounds.AddRange(sounds);
        UpdateSoundSummary();
        EditorScroll.VScroll = 0;
        _variant = 0;
        UpdatePreview();
        ShowSounds(false);
        _editorWindow.OpenCentered();
    }

    private static SocialRequirement SelectedParts(Dictionary<SocialRequirement, CheckBox> boxes)
    {
        var value = SocialRequirement.None;
        foreach (var (part, box) in boxes)
        {
            if (box.Pressed)
                value |= part;
        }
        return value;
    }

    private void UpdatePreview()
    {
        var message = Rope.Collapse(Message.TextRope);
        var requiresTarget = CustomInteraction.HasTarget(message);
        if (_editingBase == null && requiresTarget)
        {
            _scopeBeforeTarget ??= SelectedScope;
            SelectedScope = SocialScope.Others;
        }
        else if (_editingBase == null && _scopeBeforeTarget is { } previous)
        {
            SelectedScope = previous;
            _scopeBeforeTarget = null;
        }
        ScopeSelf.Disabled = ScopeOthers.Disabled = requiresTarget;

        var variants = CustomInteraction.SplitVariants(message);
        var count = variants.Length;
        _variant = count == 0 ? 0 : (_variant + count) % count;
        Previous.Disabled = Next.Disabled = count < 2;
        PreviewTitle.Text = Loc.GetString("adt-social-preview", ("index", count == 0 ? 0 : _variant + 1), ("count", count));
        var targetName = _state.Self && requiresTarget ? Loc.GetString("adt-social-preview-target") : _state.TargetName;
        PreviewText.SetMessage(count == 0 ? string.Empty : CustomInteraction.Format(variants[_variant], _state.UserName, targetName));
        var original = _editingBase != null && message == _defaultMessage;
        var tooLong = !original && message.Length > CustomInteraction.MaxMessageLength;
        var invalid = _editingBase != null && !original &&
            !SocialActionOverride.ValidVariants(variants, _editingBase.Action?.RequiresTarget == true);
        Validation.Visible = tooLong || invalid;
        Validation.Text = tooLong ? Loc.GetString("adt-social-message-limit", ("max", CustomInteraction.MaxMessageLength)) : TextHint.Text;
        SaveButton.Disabled = tooLong || invalid || count == 0 || string.IsNullOrWhiteSpace(ActionName.Text);
    }

    private void SaveOverride(SocialActionOverride? value)
    {
        if (_editingBase == null)
            return;

        if (value != null && !value.Sanitize(_editingBase.Action?.RequiresTarget == true, _system.Sounds))
        {
            Validation.Visible = true;
            Validation.Text = Loc.GetString("adt-social-invalid");
            return;
        }

        if (_system.SaveOverride(_editingBase.Key, value))
            _editorWindow?.Close();
        else
        {
            Validation.Visible = true;
            Validation.Text = Loc.GetString("adt-social-save-error");
        }
    }

    private void SaveAction()
    {
        if (_editingBase != null)
        {
            var message = Rope.Collapse(Message.TextRope);
            if (message == _defaultMessage)
                message = string.Empty;
            SaveOverride(message.Length == 0 && _selectedSounds.Count == 0 ? null : new SocialActionOverride
            {
                Message = message,
                Sounds = _selectedSounds.ToList(),
            });
            return;
        }

        var action = new CustomInteraction
        {
            Id = _editing?.Id ?? Guid.NewGuid().ToString("N"),
            Name = ActionName.Text,
            Message = Rope.Collapse(Message.TextRope),
            Scope = SelectedScope,
            User = SelectedParts(_userParts),
            Target = SelectedParts(_targetParts),
            Sounds = _selectedSounds.ToList(),
        };

        var actions = _system.Actions;
        var index = _editing == null ? actions.Count : actions.IndexOf(_editing);
        if (!action.Sanitize(_system.Sounds) || index < 0 || index >= _system.Limit)
        {
            Validation.Visible = true;
            Validation.Text = Loc.GetString("adt-social-invalid");
            return;
        }

        if (_editing == null)
            actions.Add(action);
        else
            actions[index] = action;

        if (SaveActionChanges(action))
            _editorWindow?.Close();
        else if (_editing == null)
            actions.RemoveAt(index);
        else
            actions[index] = _editing;
    }

    private void Delete(CustomInteraction action)
    {
        var index = _system.Actions.IndexOf(action);
        if (index < 0)
            return;

        _system.Actions.RemoveAt(index);
        if (!SaveActionChanges(action, deleted: true))
            _system.Actions.Insert(index, action);
    }

    private bool SaveActionChanges(CustomInteraction action, bool deleted = false)
    {
        if (!deleted && action.Scope != SocialScope.Self)
            return Save(true);

        var slot = _system.Slot;
        var key = SocialPanelState.OwnPrefix + action.Id;
        var hidden = deleted && Settings.Hidden.Remove(key);
        var favorite = deleted && Settings.Favorites.Remove(key);
        List<Dictionary<int, string>> removed = [];
        foreach (var (_, slots) in Settings.ReactionSlots())
        {
            if (slots.GetValueOrDefault(slot) != action.Id)
                continue;

            slots.Remove(slot);
            removed.Add(slots);
        }

        if (Save(true))
            return true;

        foreach (var slots in removed)
            slots[slot] = action.Id;
        if (hidden)
            Settings.Hidden.Add(key);
        if (favorite)
            Settings.Favorites.Add(key);
        return false;
    }
}
