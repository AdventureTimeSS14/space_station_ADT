using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Linguini.Bundle;
using Linguini.Syntax.Ast;
using Linguini.Syntax.Parser;
using Robust.Shared.ContentPack;
using Robust.Shared.Localization;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.ADT.Localization;

[TestFixture]
public sealed class LocalizationValidationTest : GameTest
{
    [SidedDependency(Side.Client)] private ILocalizationManager _loc = default!;
    [SidedDependency(Side.Server)] private ILocalizationManager _serverLoc = default!;
    [SidedDependency(Side.Client)] private IResourceManager _res = default!;

    [Test]
    [RunOnSide(Side.Client)]
    public void LocalizationFilesAreValid()
    {
        var errors = new List<string>();
        var bundles = GetBundles(_loc);
        var functions = bundles.Values
            .Concat(GetBundles(_serverLoc).Values)
            .SelectMany(b => b.GetFuncEnumerable())
            .ToHashSet();

        foreach (var culture in bundles.Keys)
        {
            ValidateCulture(culture, functions, errors);
        }

        Assert.That(errors, Is.Empty, $"Found {errors.Count} localization errors:\n{string.Join('\n', errors)}");
    }

    private void ValidateCulture(CultureInfo culture, HashSet<string> functions, List<string> errors)
    {
        var files = new List<(ResPath Path, string Text, Resource Resource)>();
        foreach (var path in _res.ContentFindFiles(new ResPath($"/Locale/{culture.Name}")))
        {
            if (path.Extension != "ftl")
                continue;

            var text = _res.ContentFileReadAllText(path);
            files.Add((path, text, new LinguiniParser(text).Parse()));
        }

        var messages = new Dictionary<string, (ResPath Path, HashSet<string> Attributes)>();
        var terms = new Dictionary<string, (ResPath Path, HashSet<string> Attributes)>();

        foreach (var (path, text, resource) in files)
        {
            var lines = text.Split('\n');
            foreach (var error in resource.Errors)
            {
                var line = error.Row > 0 && error.Row <= lines.Length ? lines[error.Row - 1].TrimEnd('\r') : string.Empty;
                errors.Add($"{path}:{error.Row}: {error.Message} -> {line}");
            }

            foreach (var entry in resource.Entries)
            {
                switch (entry)
                {
                    case AstMessage message:
                        Register(messages, message.Id.ToString(), message.Attributes, path, string.Empty, errors);
                        break;
                    case AstTerm term:
                        Register(terms, term.Id.ToString(), term.Attributes, path, "-", errors);
                        break;
                }
            }
        }

        foreach (var (path, _, resource) in files)
        {
            foreach (var entry in resource.Entries)
            {
                switch (entry)
                {
                    case AstMessage message:
                        CheckPatterns(message.Value, message.Attributes, message.Id.ToString());
                        break;
                    case AstTerm term:
                        CheckPatterns(term.Value, term.Attributes, $"-{term.Id}");
                        break;
                }
            }

            void CheckPatterns(Pattern? value, List<Linguini.Syntax.Ast.Attribute> attributes, string owner)
            {
                if (value != null)
                    CheckPattern(value, owner);

                foreach (var attribute in attributes)
                {
                    CheckPattern(attribute.Value, $"{owner}.{attribute.Id}");
                }
            }

            void CheckPattern(Pattern pattern, string owner)
            {
                foreach (var element in pattern.Elements)
                {
                    if (element is Placeable placeable)
                        CheckExpression(placeable.Expression, owner);
                }
            }

            void CheckExpression(IExpression expression, string owner)
            {
                switch (expression)
                {
                    case Placeable placeable:
                        CheckExpression(placeable.Expression, owner);
                        break;
                    case SelectExpression select:
                        CheckExpression(select.Selector, owner);
                        foreach (var variant in select.Variants)
                        {
                            CheckPattern(variant.Value, owner);
                        }
                        break;
                    case MessageReference reference:
                        CheckReference(messages, reference.Id.ToString(), reference.Attribute?.ToString(), string.Empty, owner);
                        break;
                    case TermReference reference:
                        CheckReference(terms, reference.Id.ToString(), reference.Attribute?.ToString(), "-", owner);
                        CheckArguments(reference.Arguments, owner);
                        break;
                    case FunctionReference function:
                        if (!functions.Contains(function.Id.ToString()))
                            errors.Add($"{path}: {culture.Name}/{owner} calls unknown function {function.Id}");

                        CheckArguments(function.Arguments, owner);
                        break;
                    case DynamicReference reference:
                        CheckArguments(reference.Arguments, owner);
                        break;
                }
            }

            void CheckArguments(CallArguments? arguments, string owner)
            {
                if (arguments is not { } args)
                    return;

                foreach (var positional in args.PositionalArgs ?? new List<IInlineExpression>())
                {
                    CheckExpression(positional, owner);
                }

                foreach (var named in args.NamedArgs ?? new List<NamedArgument>())
                {
                    CheckExpression(named.Value, owner);
                }
            }

            void CheckReference(Dictionary<string, (ResPath Path, HashSet<string> Attributes)> known, string id, string? attribute, string prefix, string owner)
            {
                if (!known.TryGetValue(id, out var target))
                {
                    errors.Add($"{path}: {culture.Name}/{owner} references missing {prefix}{id}");
                    return;
                }

                if (attribute != null && !target.Attributes.Contains(attribute))
                    errors.Add($"{path}: {culture.Name}/{owner} references missing attribute {prefix}{id}.{attribute}");
            }
        }
    }

    private static void Register(
        Dictionary<string, (ResPath Path, HashSet<string> Attributes)> known,
        string id,
        List<Linguini.Syntax.Ast.Attribute> attributes,
        ResPath path,
        string prefix,
        List<string> errors)
    {
        if (known.TryGetValue(id, out var existing))
            errors.Add($"{path}: {prefix}{id} is already defined in {existing.Path}");

        known[id] = (path, attributes.Select(a => a.Id.ToString()).ToHashSet());
    }

    private static Dictionary<CultureInfo, FluentBundle> GetBundles(ILocalizationManager loc)
    {
        for (var type = loc.GetType(); type != null; type = type.BaseType)
        {
            var field = type.GetField("_contexts", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(loc) is Dictionary<CultureInfo, FluentBundle> bundles)
                return bundles;
        }

        Assert.Fail("Could not access the loaded Fluent bundles of the localization manager.");
        return new Dictionary<CultureInfo, FluentBundle>();
    }
}
