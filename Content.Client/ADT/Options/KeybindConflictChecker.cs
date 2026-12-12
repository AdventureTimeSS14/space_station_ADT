using Content.Shared.Input;
using Robust.Client.Input;
using Robust.Shared.ContentPack;
using Robust.Shared.Input;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Options;

public sealed class KeybindConflictChecker
{
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IResourceManager _resource = default!;
    [Dependency] private ISerializationManager _serialization = default!;

    private static readonly ResPath DefaultKeybindsPath = new("/keybinds.yml");

    private static readonly string[] ContextNames =
    {
        "common",
        "human",
        "ghost",
        "aghost",
        "editor",
        "shuttle",
        "posing",
    };

    private static readonly HashSet<string> MovementBlockingContexts = new()
    {
        "shuttle",
        "posing",
    };

    private static readonly HashSet<BoundKeyFunction> MovementFunctions = new()
    {
        EngineKeyFunctions.MoveUp,
        EngineKeyFunctions.MoveDown,
        EngineKeyFunctions.MoveLeft,
        EngineKeyFunctions.MoveRight,
        EngineKeyFunctions.Walk,
    };

    private static readonly HashSet<BoundKeyFunction> ArcadeFunctions = new()
    {
        ContentKeyFunctions.ArcadeUp,
        ContentKeyFunctions.ArcadeDown,
        ContentKeyFunctions.ArcadeLeft,
        ContentKeyFunctions.ArcadeRight,
        ContentKeyFunctions.Arcade1,
        ContentKeyFunctions.Arcade2,
        ContentKeyFunctions.Arcade3,
    };

    private readonly HashSet<(string, string)> _defaultSharedPairs = new();
    private bool _defaultsLoaded;

    private enum InputDomain
    {
        Game,
        Text,
        Arcade,
    }

    public KeybindConflictChecker()
    {
        IoCManager.InjectDependencies(this);
    }

    public Dictionary<IKeyBinding, List<BoundKeyFunction>> FindConflicts()
    {
        LoadDefaultSharedPairs();

        var contexts = new List<IInputCmdContext>();
        foreach (var name in ContextNames)
        {
            if (_input.Contexts.TryGetContext(name, out var context))
                contexts.Add(context);
        }

        var byCombo = new Dictionary<(Keyboard.Key, Keyboard.Key, Keyboard.Key, Keyboard.Key), List<IKeyBinding>>();
        foreach (var binding in _input.AllBindings)
        {
            var combo = GetCombo(binding.BaseKey, binding.Mod1, binding.Mod2, binding.Mod3);
            if (!byCombo.TryGetValue(combo, out var bindings))
            {
                bindings = new List<IKeyBinding>();
                byCombo[combo] = bindings;
            }

            bindings.Add(binding);
        }

        var result = new Dictionary<IKeyBinding, List<BoundKeyFunction>>();
        foreach (var bindings in byCombo.Values)
        {
            if (bindings.Count < 2)
                continue;

            foreach (var binding in bindings)
            {
                foreach (var other in bindings)
                {
                    if (other.Function == binding.Function || !IsConflict(binding, other, contexts))
                        continue;

                    if (!result.TryGetValue(binding, out var functions))
                    {
                        functions = new List<BoundKeyFunction>();
                        result[binding] = functions;
                    }

                    if (!functions.Contains(other.Function))
                        functions.Add(other.Function);
                }
            }
        }

        return result;
    }

    private bool IsConflict(IKeyBinding first, IKeyBinding second, List<IInputCmdContext> contexts)
    {
        if (GetDomain(first.Function) != GetDomain(second.Function))
            return false;

        if (_defaultSharedPairs.Contains(GetPair(first.Function, second.Function)))
            return false;

        foreach (var context in contexts)
        {
            if (CanFire(context, first) && CanFire(context, second))
                return true;
        }

        return false;
    }

    private static bool CanFire(IInputCmdContext context, IKeyBinding binding)
    {
        if (binding.BindingType == KeyBindingType.Command)
            return true;

        if (MovementFunctions.Contains(binding.Function) && MovementBlockingContexts.Contains(context.Name))
            return false;

        return context.FunctionExistsHierarchy(binding.Function);
    }

    private static InputDomain GetDomain(BoundKeyFunction function)
    {
        if (ArcadeFunctions.Contains(function))
            return InputDomain.Arcade;

        if (function == EngineKeyFunctions.MultilineTextSubmit
            || function.FunctionName.StartsWith("Text", StringComparison.Ordinal))
            return InputDomain.Text;

        return InputDomain.Game;
    }

    private void LoadDefaultSharedPairs()
    {
        if (_defaultsLoaded)
            return;

        _defaultsLoaded = true;

        if (!_resource.ContentFileExists(DefaultKeybindsPath))
            return;

        var yaml = _resource.ContentFileReadYaml(DefaultKeybindsPath);
        if (yaml.Documents.Count == 0)
            return;

        var root = yaml.Documents[0].RootNode.ToDataNodeCast<MappingDataNode>();
        if (!root.TryGet("binds", out var bindsNode))
            return;

        var registrations = _serialization.Read<KeyBindingRegistration[]>(bindsNode, notNullableOverride: true);

        var byCombo = new Dictionary<(Keyboard.Key, Keyboard.Key, Keyboard.Key, Keyboard.Key), List<BoundKeyFunction>>();
        foreach (var registration in registrations)
        {
            if (registration.Type == KeyBindingType.Command)
                continue;

            var combo = GetCombo(registration.BaseKey, registration.Mod1, registration.Mod2, registration.Mod3);
            if (!byCombo.TryGetValue(combo, out var functions))
            {
                functions = new List<BoundKeyFunction>();
                byCombo[combo] = functions;
            }

            functions.Add(registration.Function);
        }

        foreach (var functions in byCombo.Values)
        {
            for (var i = 0; i < functions.Count; i++)
            {
                for (var j = i + 1; j < functions.Count; j++)
                {
                    _defaultSharedPairs.Add(GetPair(functions[i], functions[j]));
                }
            }
        }
    }

    private static (string, string) GetPair(BoundKeyFunction first, BoundKeyFunction second)
    {
        var a = first.FunctionName;
        var b = second.FunctionName;
        return string.CompareOrdinal(a, b) <= 0 ? (a, b) : (b, a);
    }

    private static (Keyboard.Key, Keyboard.Key, Keyboard.Key, Keyboard.Key) GetCombo(
        Keyboard.Key baseKey,
        Keyboard.Key mod1,
        Keyboard.Key mod2,
        Keyboard.Key mod3)
    {
        var mods = new[] { mod1, mod2, mod3 };
        Array.Sort(mods);
        return (baseKey, mods[0], mods[1], mods[2]);
    }
}
