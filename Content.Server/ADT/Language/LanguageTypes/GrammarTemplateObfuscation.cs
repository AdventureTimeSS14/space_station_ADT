using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Content.Server.Chat.Systems;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.TenCodes;
using Content.Shared.ADT.TTS;
using Content.Shared.Chat;
using Content.Shared.Speech;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Language;

/// <summary>
/// Server-side domain-grouped grammatical obfuscator for Neorussian (USSP / СССП).
/// Enforces:
///  - 5 coherent semantic domains (combat, tech, docs, casual, med);
///  - strict person/number/gender agreement inside each clause;
///  - strict preposition-case pairing (pre-paired places + Gen/Loc/Acc pools);
///  - length-matched templates (1-2, 3-5, 6+ words);
///  - no repeated words or pronouns inside a sentence.
/// </summary>
[DataDefinition]
public sealed partial class GrammarTemplateObfuscation : ILanguageType
{
    public ProtoId<LanguagePrototype> Language { get; set; }

    [DataField]
    public Color? Color { get; set; }

    [DataField]
    public Color? WhisperColor { get; set; }

    /// <inheritdoc/>
    [DataField]
    public bool RaiseEvent { get; set; } = true;

    /// <summary>
    /// Resource path to the domain-grouped JSON lexicon (e.g. /ADT/Languages/neorussian_lexicon.json).
    /// </summary>
    [DataField(required: true)]
    public ResPath LexiconPath { get; set; } = default!;

    /// <summary>
    /// When true, mixes the round seed into the deterministic per-sentence hash.
    /// </summary>
    [DataField]
    public bool UseRoundSeed { get; set; } = false;

    /// <inheritdoc/>
    [DataField("verbs")]
    public Dictionary<string, List<string>> SuffixSpeechVerbs { get; set; } = new()
    {
        { "chat-speech-verb-suffix-exclamation-strong", new() },
        { "chat-speech-verb-suffix-exclamation", new() },
        { "chat-speech-verb-suffix-question", new() },
        { "chat-speech-verb-suffix-stutter", new() },
        { "chat-speech-verb-suffix-mumble", new() },
        { "Default", new() },
    };

    /// <inheritdoc/>
    [DataField]
    public int? FontSize { get; set; } = null;

    /// <inheritdoc/>
    [DataField]
    public string? Font { get; set; } = null;

    private static readonly ConcurrentDictionary<string, GrammarLexicon> LexiconCache = new();

    private static readonly string[] DomainNames = ["combat", "tech", "docs", "casual", "med"];
    private static readonly string[] AllGroups = ["1sg", "2sg", "3sgM", "3sgF", "1pl", "2pl", "3pl"];

    private static readonly string[] GreetingTriggers =
    [
        "привет", "здрав", "добр", "салют", "хай", "здаров", "приветик",
        "hi", "hello", "hey", "salut", "dobry", "priwet", "zdraste",
    ];

    private static readonly string[] WhoTriggers = ["кто ", "kto ", "who "];

    private static readonly (string Domain, string[] Keywords)[] DomainHints =
    [
        ("combat", ["враг", "оборон", "отряд", "шлюз", "огон", "атак", "стрел", "штурм", "патрул", "пост", "бой", "периметр", "сектор", "тревог"]),
        ("tech", ["реактор", "генератор", "кабел", "панел", "лазер", "клапан", "насос", "ремонт", "почин", "датчик", "терминал", "пилорам", "пресс"]),
        ("docs", ["документ", "приказ", "пропуск", "рапорт", "бланк", "директив", "дежурн", "штаб", "отчет", "отчёт", "подпис", "контрол"]),
        ("med", ["врач", "доктор", "мед", "ранен", "токсин", "анализ", "таблет", "лекар", "лечи", "пациент", "больн", "изолятор"]),
        ("casual", ["столов", "есть", "еда", "обед", "завтрак", "ужин", "чай", "кофе", "вод", "хлеб", "отдых", "смен", "пошли", "инструмент", "ключ"]),
    ];

    private static readonly string[] ExclamationPrefixes =
    [
        "Aktung!",
        "Wnimanje!",
        "Ordnung!",
        "Befel!",
        "Trewozno!",
        "Ostorozno!",
    ];

    // --- Length-matched Narrative (.) templates ---
    private static readonly string[] NarrShort =
    [
        "{Pron} {VerbPres} {Obj} {Place}",
        "{AdvTime} {Pron} {Modal} {VerbInf} {Obj}",
        "{Pron} {VerbPast} {Obj} {Place}",
        "{PrepLoc} {LocNoun} {VerbPast3} {Subject} der {German}",
    ];

    private static readonly string[] NarrLong =
    [
        "{Address}, {Pron} {Modal} {VerbInf} {Obj} {Place}, {Conj} {AdvTime} {VerbPres2} {Obj2}",
        "{AdvTime} {Pron} {VerbPres} {Obj} {Place}, {Conj} {Adv} {VerbPres2} {Obj2}",
        "{Subject} der {German} {VerbPastSubj} {Obj} {Place}, {Conj} {AdvTime} {VerbPresSubj2} {Obj2}",
        "{Address}, {PrepGen} {GenNoun} {Pron} {VerbPast} {Obj}, {Conj} {Modal2} {VerbInf2} {Obj2} {Place}",
    ];

    // --- Length-matched Exclamation (!) templates ---
    private static readonly string[] ExclShort =
    [
        "{Prefix} {VerbImp} {Obj} {Adv}",
        "{Address}, {VerbImp} {Obj} {Place}",
        "{Prefix} {Pron} {Modal} {VerbInf} {Obj}",
    ];

    private static readonly string[] ExclLong =
    [
        "{Prefix} {Address}, {VerbImp} {Obj} {Place} i {VerbImp2} {Obj2} {Adv}",
        "{Prefix} {Pron} {Modal} {VerbInf} {Obj} {Place}, potom {VerbImp2} {Obj2} {PrepGen} {GenNoun}",
        "{Address}, {VerbImp} {Obj} {Place} - {Subject} der {German} {VerbPastSubj} {Adv}",
    ];

    // --- Length-matched Question (?) templates ---
    private static readonly string[] QuesWhoShort =
    [
        "Kto {VerbPres3sg} {Obj} {Place}",
        "Kto {VerbPastM} {Obj} {Place}",
        "Kto {Modal3sgM} {VerbInf} {Obj}",
    ];

    private static readonly string[] QuesWhoLong =
    [
        "Kto {VerbPastM} {Obj} {Place}, {Conj} {Modal3sgM} {VerbInf2} {Obj2} {PrepGen} {GenNoun}",
        "Kto {VerbPres3sg} {Obj} {Place}, {Conj} {AdvTime} {VerbPres3sg2} {Obj2}",
    ];

    private static readonly string[] QuesAdvShort =
    [
        "{QwordAdv} {Pron} {VerbPres} {Obj}",
        "{QwordAdv} {Pron} {VerbPast} {Obj} {Place}",
        "{QwordAdv} {Pron} {Modal} {VerbInf} {Obj}",
    ];

    private static readonly string[] QuesAdvLong =
    [
        "{Address}, {QwordAdv} {Pron} {VerbPres} {Obj} {Place}, {Conj} {Modal2} {VerbInf2} {Obj2}",
        "{QwordAdv} {Pron} {VerbPast} {Obj} {Place}, {Conj} {AdvTime} {VerbPres2} {Obj2}",
    ];

    public void Speak(
        EntityUid uid,
        string message,
        string name,
        SpeechVerbPrototype verb,
        ChatTransmitRange range,
        IEntityManager entMan,
        out bool success,
        out string resultMessage)
    {
        var lang = entMan.System<LanguageSystem>();
        var chat = entMan.System<ChatSystem>();
        var random = IoCManager.Resolve<IRobustRandom>();
        success = false;

        message = chat.TransformSpeech(uid, message);

        var coloredMessage = lang.AccentuateMessage(uid, Language, message);
        var obfuscated = ObfuscateText(message, UseRoundSeed ? lang.Seed : 0);
        var coloredLanguageMessage = chat.SanitizeInGameICMessageLanguages(uid, obfuscated, out _);

        resultMessage = FormattedMessage.EscapeText(coloredMessage);
        if (string.IsNullOrEmpty(coloredMessage))
            return;

        coloredMessage = ADTSpeechStress.Strip(coloredMessage);
        coloredLanguageMessage = ADTSpeechStress.Strip(coloredLanguageMessage);
        message = ADTSpeechStress.Strip(message);

        var unknownMessage = chat.ObfuscateMessageReadability(coloredMessage, 0.2f);
        var unknownLanguageMessage = chat.ObfuscateMessageReadability(coloredLanguageMessage, 0.2f);

        coloredMessage = entMan.System<ADTTenCodeSystem>().Highlight(uid, coloredMessage);

        if (Color != null)
        {
            coloredMessage = $"[color={Color.Value.ToHex()}]{coloredMessage}[/color]";
            coloredLanguageMessage = $"[color={Color.Value.ToHex()}]{coloredLanguageMessage}[/color]";
            unknownMessage = $"[color={Color.Value.ToHex()}]{unknownMessage}[/color]";
            unknownLanguageMessage = $"[color={Color.Value.ToHex()}]{unknownLanguageMessage}[/color]";
        }

        List<string> verbStrings = verb.SpeechVerbStrings;
        var verbsReplaced = false;
        foreach (var str in ILanguageType.SpeechSuffixes)
        {
            if (message.EndsWith(Loc.GetString(str)) && SuffixSpeechVerbs.TryGetValue(str, out var strings) && strings.Count > 0)
            {
                verbStrings = strings;
                verbsReplaced = true;
            }
        }

        if (!verbsReplaced && SuffixSpeechVerbs.TryGetValue("Default", out var defaultStrings) && defaultStrings.Count > 0)
            verbStrings = defaultStrings;

        var fontSize = FontSize ?? verb.FontSize;
        var font = !string.IsNullOrEmpty(Font) ? Font : verb.FontId;

        name = FormattedMessage.EscapeText(name);

        var wrappedMessage = Loc.GetString(verb.Bold && Font == null ? "chat-manager-entity-say-bold-wrap-message" : "chat-manager-entity-say-wrap-message",
            ("entityName", name),
            ("verb", Loc.GetString(random.Pick(verbStrings))),
            ("fontType", font),
            ("fontSize", fontSize),
            ("defaultFont", verb.FontId),
            ("defaultSize", verb.FontSize),
            ("message", coloredMessage));

        var wrappedLanguageMessage = Loc.GetString(verb.Bold && Font == null ? "chat-manager-entity-say-bold-wrap-message" : "chat-manager-entity-say-wrap-message",
            ("entityName", name),
            ("verb", Loc.GetString(random.Pick(verbStrings))),
            ("fontType", font),
            ("fontSize", fontSize),
            ("defaultFont", verb.FontId),
            ("defaultSize", verb.FontSize),
            ("message", coloredLanguageMessage));

        var wrappedUnknownMessage = Loc.GetString("chat-manager-entity-say-unknown-wrap-message",
            ("fontType", font),
            ("fontSize", fontSize),
            ("defaultFont", verb.FontId),
            ("defaultSize", verb.FontSize),
            ("message", unknownMessage));

        var wrappedUnknownLanguageMessage = Loc.GetString("chat-manager-entity-say-unknown-wrap-message",
            ("fontType", font),
            ("fontSize", fontSize),
            ("defaultFont", verb.FontId),
            ("defaultSize", verb.FontSize),
            ("message", unknownLanguageMessage));

        var isShout = message.TrimEnd().EndsWith("!");
        chat.SendInVoiceRange(ChatChannel.Local, message, wrappedMessage, wrappedLanguageMessage, uid, range, language: Language, ignoreWalls: isShout,
            unknownMessage: unknownMessage, wrappedUnknownMessage: wrappedUnknownMessage,
            unknownLanguageMessage: unknownLanguageMessage, wrappedUnknownLanguageMessage: wrappedUnknownLanguageMessage,
            languageMessage: FormattedMessage.RemoveMarkupPermissive(coloredLanguageMessage));
        success = true;
    }

    public void Whisper(
        EntityUid uid,
        string message,
        string name,
        string nameIdentity,
        ChatTransmitRange range,
        IEntityManager entMan,
        out bool success,
        out string resultMessage,
        out string resultObfMessage)
    {
        var lang = entMan.System<LanguageSystem>();
        var chat = entMan.System<ChatSystem>();
        success = false;

        message = chat.TransformSpeech(uid, message);

        var accentMessage = lang.AccentuateMessage(uid, Language, message);
        var obfuscatedRaw = ObfuscateText(message, UseRoundSeed ? lang.Seed : 0);
        var languageMessage = chat.SanitizeInGameICMessageLanguages(uid, obfuscatedRaw, out _);
        var obfuscatedMessage = chat.ObfuscateMessageReadability(accentMessage, 0.2f);
        var obfuscatedLanguageMessage = chat.ObfuscateMessageReadability(languageMessage, 0.2f);

        resultMessage = FormattedMessage.EscapeText(accentMessage);
        resultObfMessage = FormattedMessage.EscapeText(obfuscatedMessage);
        if (string.IsNullOrEmpty(accentMessage))
            return;

        accentMessage = ADTSpeechStress.Strip(accentMessage);
        languageMessage = ADTSpeechStress.Strip(languageMessage);
        obfuscatedMessage = ADTSpeechStress.Strip(obfuscatedMessage);
        obfuscatedLanguageMessage = ADTSpeechStress.Strip(obfuscatedLanguageMessage);
        message = ADTSpeechStress.Strip(message);

        accentMessage = entMan.System<ADTTenCodeSystem>().Highlight(uid, accentMessage);

        if (WhisperColor != null)
        {
            accentMessage = $"[color={WhisperColor.Value.ToHex()}]{accentMessage}[/color]";
            languageMessage = $"[color={WhisperColor.Value.ToHex()}]{languageMessage}[/color]";
            obfuscatedMessage = $"[color={WhisperColor.Value.ToHex()}]{obfuscatedMessage}[/color]";
            obfuscatedLanguageMessage = $"[color={WhisperColor.Value.ToHex()}]{obfuscatedLanguageMessage}[/color]";
        }

        name = FormattedMessage.EscapeText(name);

        var wrappedMessage = Loc.GetString("chat-manager-entity-whisper-wrap-message",
            ("entityName", name),
            ("fontType", Font ?? "NotoSansDisplayItalic"),
            ("fontSize", FontSize ?? 11),
            ("defaultFont", "NotoSansDisplayItalic"),
            ("defaultSize", 11),
            ("message", accentMessage));

        var wrappedobfuscatedMessage = Loc.GetString("chat-manager-entity-whisper-wrap-message",
            ("entityName", nameIdentity),
            ("fontType", Font ?? "NotoSansDisplayItalic"),
            ("fontSize", FontSize ?? 11),
            ("defaultFont", "NotoSansDisplayItalic"),
            ("defaultSize", 11),
            ("message", obfuscatedMessage));

        var wrappedUnknownMessage = Loc.GetString("chat-manager-entity-whisper-unknown-wrap-message",
            ("fontType", Font ?? "NotoSansDisplayItalic"),
            ("fontSize", FontSize ?? 11),
            ("defaultFont", "NotoSansDisplayItalic"),
            ("defaultSize", 11),
            ("message", obfuscatedMessage));

        var wrappedLanguageMessage = Loc.GetString("chat-manager-entity-whisper-wrap-message",
            ("fontType", Font ?? "NotoSansDisplayItalic"),
            ("fontSize", FontSize ?? 11),
            ("defaultFont", "NotoSansDisplayItalic"),
            ("defaultSize", 11),
            ("entityName", name),
            ("message", languageMessage));

        var wrappedobfuscatedLanguageMessage = Loc.GetString("chat-manager-entity-whisper-wrap-message",
            ("fontType", Font ?? "NotoSansDisplayItalic"),
            ("fontSize", FontSize ?? 11),
            ("defaultFont", "NotoSansDisplayItalic"),
            ("defaultSize", 11),
            ("entityName", nameIdentity),
            ("message", obfuscatedLanguageMessage));

        var wrappedUnknownLanguageMessage = Loc.GetString("chat-manager-entity-whisper-unknown-wrap-message",
            ("fontType", Font ?? "NotoSansDisplayItalic"),
            ("fontSize", FontSize ?? 11),
            ("defaultFont", "NotoSansDisplayItalic"),
            ("defaultSize", 11),
            ("message", obfuscatedLanguageMessage));

        chat.SendWhisper(uid, Language, range, message, obfuscatedMessage,
            FormattedMessage.RemoveMarkupPermissive(languageMessage),
            FormattedMessage.RemoveMarkupPermissive(obfuscatedLanguageMessage),
            wrappedMessage, wrappedobfuscatedMessage, wrappedUnknownMessage,
            wrappedLanguageMessage, wrappedobfuscatedLanguageMessage, wrappedUnknownLanguageMessage);
        success = true;
    }

    public string ObfuscateText(string input, int roundSeed = 0)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var lexicon = GetLexicon();
        var segments = SplitSentences(input);
        var sb = new StringBuilder();

        for (var i = 0; i < segments.Count; i++)
        {
            if (i > 0)
                sb.Append(' ');

            sb.Append(GenerateSentence(segments[i], lexicon, roundSeed, i));
        }

        return sb.ToString();
    }

    private GrammarLexicon GetLexicon()
    {
        var key = LexiconPath.ToString();
        if (LexiconCache.TryGetValue(key, out var cached))
            return cached;

        var res = IoCManager.Resolve<IResourceManager>();
        if (!res.ContentFileExists(LexiconPath))
            return GrammarLexicon.Fallback;

        try
        {
            var json = res.ContentFileReadAllText(LexiconPath);
            var parsed = JsonSerializer.Deserialize<GrammarLexicon>(json);
            if (parsed != null && parsed.Domains.Count > 0)
            {
                LexiconCache[key] = parsed;
                return parsed;
            }
        }
        catch
        {
            // Fall through to safe fallback lexicon
        }

        return GrammarLexicon.Fallback;
    }

    private readonly record struct SentenceSegment(
        string LeadingWrap,
        string Body,
        string TrailingPunct,
        string TrailingWrap,
        bool StartsUpper,
        int WordCount);

    private static List<SentenceSegment> SplitSentences(string input)
    {
        var result = new List<SentenceSegment>();
        var i = 0;
        var len = input.Length;

        while (i < len)
        {
            while (i < len && char.IsWhiteSpace(input[i]))
                i++;
            if (i >= len)
                break;

            var leadStart = i;
            while (i < len && IsOpenQuote(input[i]))
                i++;
            var leadingWrap = input[leadStart..i];

            var bodyStart = i;
            while (i < len && !IsSentenceEnd(input[i]))
                i++;
            var body = input[bodyStart..i].Trim();

            var punctStart = i;
            while (i < len && IsSentenceEnd(input[i]))
                i++;
            var trailingPunct = input[punctStart..i];

            var trailStart = i;
            while (i < len && IsCloseQuote(input[i]))
                i++;
            var trailingWrap = input[trailStart..i];

            // Strip trailing close quotes from body when there is no terminating .!? (e.g. "Привет")
            if (trailingWrap.Length == 0 && body.Length > 0)
            {
                var bodyEnd = body.Length;
                while (bodyEnd > 0 && IsCloseQuote(body[bodyEnd - 1]))
                    bodyEnd--;
                if (bodyEnd < body.Length)
                {
                    trailingWrap = body[bodyEnd..];
                    body = body[..bodyEnd].TrimEnd();
                }
            }

            if (body.Length == 0 && trailingPunct.Length == 0)
                continue;

            var firstLetter = body.FirstOrDefault(char.IsLetter);
            var startsUpper = firstLetter != '\0' && char.IsUpper(firstLetter);
            var wordCount = CountWords(body);

            result.Add(new SentenceSegment(leadingWrap, body, trailingPunct, trailingWrap, startsUpper, wordCount));
        }

        return result;
    }

    private static string GenerateSentence(SentenceSegment seg, GrammarLexicon lex, int roundSeed, int idx)
    {
        var lowerBody = seg.Body.ToLowerInvariant();
        var seed = ComputeStableHash($"{lowerBody}|{seg.TrailingPunct}|{roundSeed}|{idx}");
        var rng = new DeterministicRng(seed);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var isQuestion = seg.TrailingPunct.Contains('?');
        var isExclamation = seg.TrailingPunct.Contains('!');
        var isLong = seg.WordCount >= 6;
        var isWho = WhoTriggers.Any(t => lowerBody.StartsWith(t, StringComparison.Ordinal)) || lowerBody == "кто";

        if (seg.WordCount == 0)
            return $"{seg.LeadingWrap}{seg.TrailingPunct}{seg.TrailingWrap}";

        string generated;
        if (seg.WordCount <= 2)
        {
            generated = PickShortPhrase(lowerBody, isQuestion, isExclamation, lex, rng);
        }
        else
        {
            var domainName = DetectDomain(lowerBody, rng, lex);
            var domain = lex.Domains[domainName];
            var group = rng.Pick(AllGroups);

            var tpls = lex.Templates;
            string tpl;
            if (isQuestion)
            {
                if (isWho)
                    tpl = rng.Pick(isLong ? PickPool(tpls?.QuesWhoLong, QuesWhoLong) : PickPool(tpls?.QuesWhoShort, QuesWhoShort));
                else
                    tpl = rng.Pick(isLong ? PickPool(tpls?.QuesAdvLong, QuesAdvLong) : PickPool(tpls?.QuesAdvShort, QuesAdvShort));
            }
            else if (isExclamation)
            {
                tpl = rng.Pick(isLong ? PickPool(tpls?.ExclLong, ExclLong) : PickPool(tpls?.ExclShort, ExclShort));
            }
            else
            {
                tpl = rng.Pick(isLong ? PickPool(tpls?.NarrLong, NarrLong) : PickPool(tpls?.NarrShort, NarrShort));
            }

            generated = FillTemplate(tpl, lex, domain, group, rng, used);
        }

        if (generated.Length > 0)
        {
            generated = CapitalizeAfterSentencePunct(generated);
            if (seg.StartsUpper)
                generated = char.ToUpperInvariant(generated[0]) + generated[1..];
            else
                generated = char.ToLowerInvariant(generated[0]) + generated[1..];
        }

        var lead = seg.LeadingWrap;
        var trail = seg.TrailingWrap;
        if (lead.Contains('«') && !trail.Contains('»'))
            trail = "»" + trail;
        if (lead.Contains('(') && !trail.Contains(')'))
            trail = ")" + trail;

        return $"{lead}{generated}{seg.TrailingPunct}{trail}";
    }

    private static string DetectDomain(string lowerBody, DeterministicRng rng, GrammarLexicon lex)
    {
        foreach (var (domain, keywords) in DomainHints)
        {
            if (!lex.Domains.ContainsKey(domain))
                continue;
            if (keywords.Any(kw => lowerBody.Contains(kw, StringComparison.Ordinal)))
                return domain;
        }

        var avail = DomainNames.Where(lex.Domains.ContainsKey).ToArray();
        return avail.Length > 0 ? rng.Pick(avail) : lex.Domains.Keys.First();
    }

    private static string PickShortPhrase(
        string lowerBody,
        bool isQuestion,
        bool isExclamation,
        GrammarLexicon lex,
        DeterministicRng rng)
    {
        if (isQuestion)
            return rng.Pick(lex.ShortQuestion);

        if (GreetingTriggers.Any(t => lowerBody.Contains(t, StringComparison.Ordinal)))
            return rng.Pick(lex.ShortGreeting);

        if (isExclamation)
            return rng.Pick(lex.ShortCommand);

        return rng.Pick(lex.ShortConfirm);
    }

    private static string FillTemplate(
        string template,
        GrammarLexicon lex,
        DomainLexicon dom,
        string group,
        DeterministicRng rng,
        HashSet<string> used)
    {
        var presKey = group is "3sgM" or "3sgF" ? "3sg" : group;
        var pastKey = group is "1sg" or "2sg" or "3sgM" ? "m" : (group == "3sgF" ? "f" : "pl");
        var impKey = group is "1pl" or "2pl" or "3pl" ? "pl" : "sg";

        VerbEntry PickVerb()
        {
            for (var a = 0; a < 10; a++)
            {
                var v = rng.Pick(dom.Verbs);
                if (!used.Contains(v.Inf))
                {
                    used.Add(v.Inf);
                    return v;
                }
            }
            return rng.Pick(dom.Verbs);
        }

        var v1 = PickVerb();
        var v2 = PickVerb();

        IReadOnlyList<string> exPool = lex.ExPrefixes is { Count: > 0 } ? lex.ExPrefixes : ExclamationPrefixes;

        var chosenSubject = PickUnique(dom.Subjects, rng, used);
        var subjIsFem = IsFeminineSubject(chosenSubject);

        var obj1Pool = v1.Objects is { Count: > 0 } ? v1.Objects : dom.Objects;
        var obj2Pool = v2.Objects is { Count: > 0 } ? v2.Objects : dom.Objects;

        var s = template;
        s = ReplaceToken(s, "{Prefix}", () => PickUnique(exPool, rng, used));
        s = ReplaceToken(s, "{Address}", () => PickUnique(lex.Address, rng, used));
        s = ReplaceToken(s, "{QwordAdv}", () => PickUnique(lex.QwordsAdv, rng, used));
        s = ReplaceToken(s, "{Conj}", () => PickUnique(lex.Conj, rng, used));
        s = ReplaceToken(s, "{Adv}", () => PickUnique(lex.Adv, rng, used));
        s = ReplaceToken(s, "{AdvTime}", () => PickUnique(lex.AdvTime, rng, used));
        s = ReplaceToken(s, "{PrepGen}", () => PickUnique(lex.PrepGen, rng, used));
        s = ReplaceToken(s, "{PrepLoc}", () => PickUnique(lex.PrepLoc, rng, used));
        s = ReplaceToken(s, "{PrepAcc}", () => PickUnique(lex.PrepAcc, rng, used));

        s = ReplaceToken(s, "{Pron}", () => PickUnique(GetGroupList(lex.Pron, group), rng, used));
        s = ReplaceToken(s, "{Modal}", () => PickUnique(GetGroupList(lex.Modal, group), rng, used));
        s = ReplaceToken(s, "{Modal2}", () => PickUnique(GetGroupList(lex.Modal, group), rng, used));
        s = ReplaceToken(s, "{Modal3sgM}", () => PickUnique(GetGroupList(lex.Modal, "3sgM"), rng, used));

        s = ReplaceToken(s, "{Obj}", () => PickUnique(obj1Pool, rng, used));
        s = ReplaceToken(s, "{Obj2}", () => PickUnique(obj2Pool, rng, used));
        s = ReplaceToken(s, "{Subject}", () => chosenSubject);
        s = ReplaceToken(s, "{Place}", () => PickUnique(dom.Places, rng, used));
        s = ReplaceToken(s, "{GenNoun}", () => PickUnique(dom.GenNouns, rng, used));
        s = ReplaceToken(s, "{LocNoun}", () => PickUnique(dom.LocNouns, rng, used));
        s = ReplaceToken(s, "{German}", () => PickUnique(dom.GermanDer, rng, used));

        s = ReplaceToken(s, "{VerbInf}", () => v1.Inf);
        s = ReplaceToken(s, "{VerbInf2}", () => v2.Inf);
        s = ReplaceToken(s, "{VerbPres}", () => v1.Pres.GetValueOrDefault(presKey, v1.Inf));
        s = ReplaceToken(s, "{VerbPres2}", () => v2.Pres.GetValueOrDefault(presKey, v2.Inf));
        s = ReplaceToken(s, "{VerbPres3sg}", () => v1.Pres.GetValueOrDefault("3sg", v1.Inf));
        s = ReplaceToken(s, "{VerbPres3sg2}", () => v2.Pres.GetValueOrDefault("3sg", v2.Inf));
        s = ReplaceToken(s, "{VerbPresSubj2}", () => v2.Pres.GetValueOrDefault("3sg", v2.Inf));
        s = ReplaceToken(s, "{VerbPast}", () => v1.Past.GetValueOrDefault(pastKey, v1.Inf));
        s = ReplaceToken(s, "{VerbPastM}", () => v1.Past.GetValueOrDefault("m", v1.Inf));
        s = ReplaceToken(s, "{VerbPast3}", () => v1.Past.GetValueOrDefault(subjIsFem ? "f" : "m", v1.Inf));
        s = ReplaceToken(s, "{VerbPastSubj}", () => v1.Past.GetValueOrDefault(subjIsFem ? "f" : "m", v1.Inf));
        s = ReplaceToken(s, "{VerbImp}", () => v1.Imp.GetValueOrDefault(impKey, v1.Inf));
        s = ReplaceToken(s, "{VerbImp2}", () => v2.Imp.GetValueOrDefault(impKey, v2.Inf));

        return s;
    }

    private static IReadOnlyList<string> PickPool(List<string>? custom, IReadOnlyList<string> fallback)
        => custom is { Count: > 0 } ? custom : fallback;

    private static IReadOnlyList<string> GetGroupList(Dictionary<string, List<string>> dict, string key)
    {
        if (dict.TryGetValue(key, out var list) && list.Count > 0)
            return list;
        return dict.Values.FirstOrDefault() is { } fallback ? fallback : Array.Empty<string>();
    }

    private static readonly HashSet<string> FeminineSubjects = new(StringComparer.OrdinalIgnoreCase)
    {
        "brigada", "komanda", "smena", "gruppa", "ohrana", "zastawa", "sistema", "stancija", "brigad",
    };

    private static bool IsFeminineSubject(string subject)
    {
        foreach (var part in subject.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (FeminineSubjects.Contains(part))
                return true;
        }
        return false;
    }

    private static string PickUnique(IReadOnlyList<string> list, DeterministicRng rng, HashSet<string> used)
    {
        if (list.Count == 0)
            return string.Empty;

        for (var attempt = 0; attempt < 16; attempt++)
        {
            var candidate = rng.Pick(list);
            var words = candidate.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var conflict = false;
            foreach (var w in words)
            {
                if (w.Length < 4)
                    continue;
                var lw = w.ToLowerInvariant();
                var stem = lw.Length >= 5 ? lw[..5] : lw;
                if (used.Contains(lw) || used.Contains(stem))
                {
                    conflict = true;
                    break;
                }
            }

            if (conflict || used.Contains(candidate))
                continue;

            used.Add(candidate);
            foreach (var w in words)
            {
                if (w.Length < 4)
                    continue;
                var lw = w.ToLowerInvariant();
                used.Add(lw);
                if (lw.Length >= 5)
                    used.Add(lw[..5]);
            }
            return candidate;
        }

        return rng.Pick(list);
    }

    private static string CapitalizeAfterSentencePunct(string text)
    {
        var sb = new StringBuilder(text.Length);
        var capNext = false;
        foreach (var ch in text)
        {
            if (capNext && char.IsLetter(ch))
            {
                sb.Append(char.ToUpperInvariant(ch));
                capNext = false;
                continue;
            }

            sb.Append(ch);
            if (ch is '!' or '?' or '.')
                capNext = true;
            else if (!char.IsWhiteSpace(ch))
                capNext = false;
        }

        return sb.ToString();
    }

    private static string ReplaceToken(string input, string token, Func<string> valueFactory)
    {
        var idx = input.IndexOf(token, StringComparison.Ordinal);
        if (idx < 0)
            return input;

        var sb = new StringBuilder(input.Length + 16);
        var pos = 0;
        while (idx >= 0)
        {
            sb.Append(input, pos, idx - pos);
            sb.Append(valueFactory());
            pos = idx + token.Length;
            idx = input.IndexOf(token, pos, StringComparison.Ordinal);
        }

        sb.Append(input, pos, input.Length - pos);
        return sb.ToString();
    }

    private static int CountWords(string body)
    {
        var count = 0;
        var inWord = false;
        foreach (var ch in body)
        {
            if (char.IsLetterOrDigit(ch))
            {
                if (!inWord)
                {
                    count++;
                    inWord = true;
                }
            }
            else
            {
                inWord = false;
            }
        }

        return count;
    }

    private static bool IsSentenceEnd(char ch) => ch is '.' or '!' or '?';

    private static bool IsOpenQuote(char ch) => ch is '"' or '\'' or '«' or '„' or '(';

    private static bool IsCloseQuote(char ch) => ch is '"' or '\'' or '»' or '“' or ')';

    private static uint ComputeStableHash(string text)
    {
        var hash = 2166136261u;
        foreach (var ch in text)
        {
            hash ^= ch;
            hash *= 16777619u;
        }

        return hash;
    }

    private sealed class DeterministicRng(uint seed)
    {
        private uint _state = seed == 0 ? 1u : seed;

        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 1)
                return 0;

            var x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return (int)(x % (uint)maxExclusive);
        }

        public T Pick<T>(IReadOnlyList<T> list) => list[Next(list.Count)];
    }

    private sealed class VerbEntry
    {
        [JsonPropertyName("inf")] public string Inf { get; set; } = string.Empty;
        [JsonPropertyName("pres")] public Dictionary<string, string> Pres { get; set; } = new();
        [JsonPropertyName("past")] public Dictionary<string, string> Past { get; set; } = new();
        [JsonPropertyName("imp")] public Dictionary<string, string> Imp { get; set; } = new();
        [JsonPropertyName("objects")] public List<string>? Objects { get; set; }
    }

    private sealed class DomainLexicon
    {
        [JsonPropertyName("verbs")] public List<VerbEntry> Verbs { get; set; } = new();
        [JsonPropertyName("objects")] public List<string> Objects { get; set; } = new();
        [JsonPropertyName("subjects")] public List<string> Subjects { get; set; } = new();
        [JsonPropertyName("places")] public List<string> Places { get; set; } = new();
        [JsonPropertyName("genNouns")] public List<string> GenNouns { get; set; } = new();
        [JsonPropertyName("locNouns")] public List<string> LocNouns { get; set; } = new();
        [JsonPropertyName("germanDer")] public List<string> GermanDer { get; set; } = new();
    }

    private sealed class TemplateSet
    {
        [JsonPropertyName("narrShort")] public List<string>? NarrShort { get; set; }
        [JsonPropertyName("narrLong")] public List<string>? NarrLong { get; set; }
        [JsonPropertyName("exclShort")] public List<string>? ExclShort { get; set; }
        [JsonPropertyName("exclLong")] public List<string>? ExclLong { get; set; }
        [JsonPropertyName("quesWhoShort")] public List<string>? QuesWhoShort { get; set; }
        [JsonPropertyName("quesWhoLong")] public List<string>? QuesWhoLong { get; set; }
        [JsonPropertyName("quesAdvShort")] public List<string>? QuesAdvShort { get; set; }
        [JsonPropertyName("quesAdvLong")] public List<string>? QuesAdvLong { get; set; }
    }

    private sealed class GrammarLexicon
    {
        [JsonPropertyName("exPrefixes")] public List<string>? ExPrefixes { get; set; }
        [JsonPropertyName("templates")] public TemplateSet? Templates { get; set; }
        [JsonPropertyName("shortGreeting")] public List<string> ShortGreeting { get; set; } = new();
        [JsonPropertyName("shortCommand")] public List<string> ShortCommand { get; set; } = new();
        [JsonPropertyName("shortConfirm")] public List<string> ShortConfirm { get; set; } = new();
        [JsonPropertyName("shortQuestion")] public List<string> ShortQuestion { get; set; } = new();
        [JsonPropertyName("address")] public List<string> Address { get; set; } = new();
        [JsonPropertyName("qwordsAdv")] public List<string> QwordsAdv { get; set; } = new();
        [JsonPropertyName("conj")] public List<string> Conj { get; set; } = new();
        [JsonPropertyName("adv")] public List<string> Adv { get; set; } = new();
        [JsonPropertyName("advTime")] public List<string> AdvTime { get; set; } = new();
        [JsonPropertyName("prepGen")] public List<string> PrepGen { get; set; } = new();
        [JsonPropertyName("prepLoc")] public List<string> PrepLoc { get; set; } = new();
        [JsonPropertyName("prepAcc")] public List<string> PrepAcc { get; set; } = new();
        [JsonPropertyName("pron")] public Dictionary<string, List<string>> Pron { get; set; } = new();
        [JsonPropertyName("modal")] public Dictionary<string, List<string>> Modal { get; set; } = new();
        [JsonPropertyName("domains")] public Dictionary<string, DomainLexicon> Domains { get; set; } = new();

        public static readonly GrammarLexicon Fallback = new()
        {
            ShortGreeting = ["Dobry den", "Priwet"],
            ShortCommand = ["Aktung", "Wnimanje", "Stoj"],
            ShortConfirm = ["Tak toczno", "Gut", "Prinjato"],
            ShortQuestion = ["Kto tam", "Gde ty"],
            Address = ["tovarisci", "brat", "komandir"],
            QwordsAdv = ["gde", "kogda", "pochemu"],
            Conj = ["i", "no", "poka"],
            Adv = ["bystro", "tiho", "gut"],
            AdvTime = ["segodnja", "sejchas", "skoro"],
            PrepGen = ["bez", "ot", "u"],
            PrepLoc = ["na", "w"],
            PrepAcc = ["na", "w"],
            Pron = new()
            {
                ["1sg"] = ["ja"], ["2sg"] = ["ty"], ["3sgM"] = ["on"], ["3sgF"] = ["ona"],
                ["1pl"] = ["my"], ["2pl"] = ["wy"], ["3pl"] = ["oni"],
            },
            Modal = new()
            {
                ["1sg"] = ["dolzen"], ["2sg"] = ["dolzen"], ["3sgM"] = ["dolzen"], ["3sgF"] = ["dolzna"],
                ["1pl"] = ["dolzny"], ["2pl"] = ["dolzny"], ["3pl"] = ["dolzny"],
            },
            Domains = new()
            {
                ["combat"] = new()
                {
                    Verbs = [new() { Inf = "proweriti", Pres = new() { ["1sg"] = "prowerju", ["2sg"] = "prowerish", ["3sg"] = "prowerit", ["1pl"] = "prowerimo", ["2pl"] = "prowerite", ["3pl"] = "prowerjat" }, Past = new() { ["m"] = "proweril", ["f"] = "prowerila", ["pl"] = "prowerili" }, Imp = new() { ["sg"] = "prower", ["pl"] = "prowerte" } }],
                    Objects = ["sektor", "perimetr"],
                    Subjects = ["otrad", "patrul"],
                    Places = ["na poste", "u shluza"],
                    GenNouns = ["sektora", "perimetra"],
                    LocNouns = ["poste", "sektore"],
                    GermanDer = ["Kontrol", "Ordnung"],
                },
            },
        };
    }
}
