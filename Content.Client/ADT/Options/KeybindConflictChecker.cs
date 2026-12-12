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

    private const string CommonContext = "common";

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

    private static readonly Dictionary<string, BoundKeyFunction[]> SessionContexts = new()
    {
        ["shuttle"] = new[]
        {
            ContentKeyFunctions.ShuttleStrafeUp,
            ContentKeyFunctions.ShuttleStrafeDown,
            ContentKeyFunctions.ShuttleStrafeLeft,
            ContentKeyFunctions.ShuttleStrafeRight,
            ContentKeyFunctions.ShuttleRotateLeft,
            ContentKeyFunctions.ShuttleRotateRight,
            ContentKeyFunctions.ShuttleBrake,
        },
        ["posing"] = new[]
        {
            ContentKeyFunctions.TogglePosing,
            ContentKeyFunctions.PosingOffsetUp,
            ContentKeyFunctions.PosingOffsetDown,
            ContentKeyFunctions.PosingOffsetLeft,
            ContentKeyFunctions.PosingOffsetRight,
            ContentKeyFunctions.PosingRotatePositive,
            ContentKeyFunctions.PosingRotateNegative,
        },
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

    private static readonly HashSet<BoundKeyFunction> TextFocusAndWorldFunctions = new()
    {
        ContentKeyFunctions.CycleChatChannelForward,
        ContentKeyFunctions.CycleChatChannelBackward,
    };

    private readonly HashSet<(KeyCombo, string, string)> _defaultSharedPairs = new();
    private bool _defaultsLoaded;

    [Flags]
    private enum InputState
    {
        None = 0,
        World = 1 << 0,
        TextFocus = 1 << 1,
        Arcade = 1 << 2,
    }

    private readonly record struct KeyCombo(Keyboard.Key BaseKey, Keyboard.Key Mod1, Keyboard.Key Mod2, Keyboard.Key Mod3);

    private sealed class ContextView
    {
        public readonly string Name;
        private readonly IInputCmdContext _context;
        private readonly HashSet<BoundKeyFunction>? _ownFunctions;

        public ContextView(string name, IInputCmdContext context, HashSet<BoundKeyFunction>? ownFunctions)
        {
            Name = name;
            _context = context;
            _ownFunctions = ownFunctions;
        }

        public bool Has(BoundKeyFunction function)
        {
            if (_ownFunctions != null && _ownFunctions.Contains(function))
                return true;

            return _context.FunctionExistsHierarchy(function);
        }
    }

    public KeybindConflictChecker()
    {
        IoCManager.InjectDependencies(this);
    }

    public Dictionary<IKeyBinding, List<BoundKeyFunction>> FindConflicts()
    {
        LoadDefaultSharedPairs();

        var contexts = GetContexts();

        var byCombo = new Dictionary<KeyCombo, List<IKeyBinding>>();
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
        foreach (var (combo, bindings) in byCombo)
        {
            if (bindings.Count < 2)
                continue;

            foreach (var binding in bindings)
            {
                foreach (var other in bindings)
                {
                    if (other.Function == binding.Function || !IsConflict(combo, binding, other, contexts))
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

    private List<ContextView> GetContexts()
    {
        var contexts = new List<ContextView>();
        foreach (var name in ContextNames)
        {
            if (_input.Contexts.TryGetContext(name, out var context))
            {
                contexts.Add(new ContextView(name, context, null));
                continue;
            }

            if (SessionContexts.TryGetValue(name, out var functions)
                && _input.Contexts.TryGetContext(CommonContext, out var common))
            {
                contexts.Add(new ContextView(name, common, new HashSet<BoundKeyFunction>(functions)));
            }
        }

        return contexts;
    }

    private bool IsConflict(KeyCombo combo, IKeyBinding first, IKeyBinding second, List<ContextView> contexts)
    {
        if ((GetStates(first) & GetStates(second)) == InputState.None)
            return false;

        if (_defaultSharedPairs.Contains(GetPair(combo, first.Function, second.Function)))
            return false;

        foreach (var context in contexts)
        {
            if (CanFire(context, first) && CanFire(context, second))
                return true;
        }

        return false;
    }

    private static bool CanFire(ContextView context, IKeyBinding binding)
    {
        if (binding.BindingType == KeyBindingType.Command)
            return true;

        if (MovementFunctions.Contains(binding.Function) && MovementBlockingContexts.Contains(context.Name))
            return false;

        return context.Has(binding.Function);
    }

    private static InputState GetStates(IKeyBinding binding)
    {
        if (binding.BindingType == KeyBindingType.Command)
            return binding.CommandWhenUIFocused ? InputState.World | InputState.TextFocus : InputState.World;

        var function = binding.Function;
        if (ArcadeFunctions.Contains(function))
            return InputState.Arcade;

        if (TextFocusAndWorldFunctions.Contains(function))
            return InputState.World | InputState.TextFocus;

        if (function == EngineKeyFunctions.MultilineTextSubmit
            || function.FunctionName.StartsWith("Text", StringComparison.Ordinal))
            return InputState.TextFocus;

        return InputState.World;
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

        var byCombo = new Dictionary<KeyCombo, List<BoundKeyFunction>>();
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

        foreach (var (combo, functions) in byCombo)
        {
            for (var i = 0; i < functions.Count; i++)
            {
                for (var j = i + 1; j < functions.Count; j++)
                {
                    _defaultSharedPairs.Add(GetPair(combo, functions[i], functions[j]));
                }
            }
        }
    }

    private static (KeyCombo, string, string) GetPair(KeyCombo combo, BoundKeyFunction first, BoundKeyFunction second)
    {
        var a = first.FunctionName;
        var b = second.FunctionName;
        return string.CompareOrdinal(a, b) <= 0 ? (combo, a, b) : (combo, b, a);
    }

    private static KeyCombo GetCombo(Keyboard.Key baseKey, Keyboard.Key mod1, Keyboard.Key mod2, Keyboard.Key mod3)
    {
        var mods = new[] { mod1, mod2, mod3 };
        Array.Sort(mods);
        return new KeyCombo(baseKey, mods[0], mods[1], mods[2]);
    }
}
