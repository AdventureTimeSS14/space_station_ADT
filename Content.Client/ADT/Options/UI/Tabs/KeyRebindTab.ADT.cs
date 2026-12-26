using Content.Client.ADT.Options;
using Robust.Client.Input;
using Robust.Shared.Input;
using Robust.Shared.Utility;

namespace Content.Client.Options.UI.Tabs;

public sealed partial class KeyRebindTab
{
    private const float NameMaxWidth = 320f;
    private const float BindButtonWidth = 150f;

    private static readonly Color ConflictColor = Color.FromHex("#FF5555");

    private readonly KeybindConflictChecker _conflictChecker = new();

    private void EnteredTreeConflicts()
    {
        _inputManager.OnKeyBindingAdded += OnConflictBindingChanged;
        _inputManager.OnKeyBindingRemoved += OnConflictBindingChanged;
        UpdateConflictStates();
    }

    private void ExitedTreeConflicts()
    {
        _inputManager.OnKeyBindingAdded -= OnConflictBindingChanged;
        _inputManager.OnKeyBindingRemoved -= OnConflictBindingChanged;
    }

    private void OnConflictBindingChanged(IKeyBinding binding)
    {
        UpdateConflictStates();
    }

    private void UpdateConflictStates()
    {
        var conflicts = _conflictChecker.FindConflicts();
        foreach (var control in _keyControls.Values)
        {
            UpdateConflictState(control.BindButton1, conflicts);
            UpdateConflictState(control.BindButton2, conflicts);
        }
    }

    private void UpdateConflictState(BindButton button, Dictionary<IKeyBinding, List<BoundKeyFunction>> conflicts)
    {
        button.Button.Label.FontColorOverride = null;
        button.Button.ToolTip = null;

        if (_currentlyRebinding == button
            || button.Binding == null
            || !conflicts.TryGetValue(button.Binding, out var functions))
            return;

        var names = new List<string>();
        foreach (var function in functions)
        {
            names.Add(GetFunctionName(function));
        }

        names.Sort(StringComparer.CurrentCulture);

        button.Button.Label.FontColorOverride = ConflictColor;
        button.Button.ToolTip = Loc.GetString("ui-options-key-conflict", ("functions", string.Join("\n", names)));
    }

    private static string GetFunctionName(BoundKeyFunction function)
    {
        var id = $"ui-options-function-{CaseConversion.PascalToKebab(function.FunctionName)}";
        return Loc.TryGetString(id, out var name) ? name : function.FunctionName;
    }
}
