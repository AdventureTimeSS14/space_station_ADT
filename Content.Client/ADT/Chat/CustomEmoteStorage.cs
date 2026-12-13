using System.Linq;
using Content.Client.ADT.UserData;
using Robust.Shared.ContentPack;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Utility;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Content.Client.ADT.Chat;

/// <summary>
/// Пользовательские эмоуты и автозамены лежат в аппдате: /ADT/custom_emotes.yml.
/// Окно настройки работает со строками "триггер=значение", на диске они хранятся парами.
/// </summary>
public static class CustomEmoteStorage
{
    private static readonly ResPath SavePath = ADTUserData.Root / "custom_emotes.yml";

    public static (string Emotes, string Replacements) Load(
        IResourceManager resources,
        ISerializationManager serialization,
        ISawmill sawmill)
    {
        if (!resources.UserData.Exists(SavePath))
            return (string.Empty, string.Empty);

        try
        {
            using var reader = resources.UserData.OpenText(SavePath);
            var yaml = new YamlStream();
            yaml.Load(reader);

            var data = serialization.Read<CustomEmoteData>(
                yaml.Documents[0].RootNode.ToDataNode(),
                notNullableOverride: true);

            return (Join(data.Emotes), Join(data.Replacements));
        }
        catch (Exception e)
        {
            sawmill.Error($"Failed to load custom emotes: {e}");
            return (string.Empty, string.Empty);
        }
    }

    public static bool Save(
        IResourceManager resources,
        ISerializationManager serialization,
        ISawmill sawmill,
        string emotes,
        string replacements)
    {
        var data = new CustomEmoteData
        {
            Emotes = ToEntries(emotes),
            Replacements = ToEntries(replacements),
        };

        try
        {
            resources.UserData.CreateDir(SavePath.Directory);

            var node = serialization.WriteValue(data, notNullableOverride: true);
            using var writer = resources.UserData.OpenWriteText(SavePath);
            var yaml = new YamlStream { new YamlDocument(node.ToYamlNode()) };
            yaml.Save(new YamlMappingFix(new Emitter(writer)), false);
            return true;
        }
        catch (Exception e)
        {
            sawmill.Error($"Failed to save custom emotes: {e}");
            return false;
        }
    }

    private static string Join(List<CustomEmoteEntry> entries)
    {
        return string.Join('\n', entries.Select(e => $"{e.Trigger}={e.Emote}"));
    }

    private static List<CustomEmoteEntry> ToEntries(string raw)
    {
        return CustomEmoteParser.ParseEntries(raw)
            .Select(e => new CustomEmoteEntry { Trigger = e.Trigger, Emote = e.Emote })
            .ToList();
    }
}

[DataDefinition]
public sealed partial class CustomEmoteData
{
    [DataField]
    public List<CustomEmoteEntry> Emotes = new();

    [DataField]
    public List<CustomEmoteEntry> Replacements = new();
}

[DataDefinition]
public sealed partial class CustomEmoteEntry
{
    [DataField(required: true)]
    public string Trigger = string.Empty;

    [DataField(required: true)]
    public string Emote = string.Empty;
}
