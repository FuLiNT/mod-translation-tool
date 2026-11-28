using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ModTranslationTool;

public enum LangFormat { Lang, Json }

/// <summary>Bir dil dosyasının (.lang veya .json) anahtar/değer içeriği; anahtar sırası korunur.</summary>
public sealed class LangData
{
    public LangFormat Format { get; }
    public List<string> Keys { get; } = new();
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);
    public int Count => Keys.Count;

    public LangData(LangFormat format) { Format = format; }

    public void Set(string key, string value)
    {
        if (!Values.ContainsKey(key)) Keys.Add(key);
        Values[key] = value;
    }

    public static string Ext(LangFormat f) => f == LangFormat.Lang ? "lang" : "json";

    public static LangData? Parse(string text, LangFormat format)
    {
        text = text.TrimStart('﻿');
        var d = new LangData(format);
        if (format == LangFormat.Lang)
        {
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                var t = line.TrimStart();
                if (t.Length == 0 || t[0] == '#') continue;
                int i = line.IndexOf('=');
                if (i < 1) continue;
                d.Set(line[..i], line[(i + 1)..]);
            }
            return d;
        }
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String) d.Set(p.Name, p.Value.GetString() ?? "");
            return d;
        }
        catch { return null; }
    }

    public string Serialize()
    {
        if (Format == LangFormat.Lang)
        {
            var sb = new StringBuilder();
            foreach (var k in Keys) sb.Append(k).Append('=').Append(Values[k]).Append('\n');
            return sb.ToString();
        }
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        }))
        {
            w.WriteStartObject();
            foreach (var k in Keys) w.WriteString(k, Values[k]);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    // %s, %d, %1$s, %.1f, %%, §a, \n, {0}, <etiket>
    static readonly Regex TokenRx = new(
        @"%%|(?<!\d)%(\d+\$)?[-#+ 0,(]*\d*(\.\d+)?[a-zA-Z%]|§.|\\n|\{\d+\}|<[^>\s]+>",
        RegexOptions.Compiled);

    // FTB Quests metinleri: ek olarak &a renk kodları ve {@pagebreak}, {image:...} gibi yönergeler
    static readonly Regex TokenRxExt = new(
        @"%%|(?<!\d)%(\d+\$)?[-#+ 0,(]*\d*(\.\d+)?[a-zA-Z%]|§.|\\n|\{\d+\}|<[^>\s]+>|&[0-9a-fk-orA-FK-OR]|\{[^{}\s][^{}]*\}|\$\([^)]*\)",
        RegexOptions.Compiled);

    // Numarasız biçim belirteci (%s, %d, %.1f): Java bunları sırayla doldurur, bu yüzden sırası korunmalıdır.
    static readonly Regex SiraliRx = new(@"^%[-#+ 0,(]*\d*(\.\d+)?[a-zA-Z]$", RegexOptions.Compiled);

    /// <summary>
    /// Doğrulama için kanonik yer tutucu imzası. Numaralı (%1$s), renk kodu, {0}, etiket vb. yer tutucular sıra-bağımsız
    /// çoklu küme olarak karşılaştırılır (çeviride yer değiştirebilir); numarasız %s/%d dizisinin sırası korunur.
    /// </summary>
    public static string Tokens(string s, bool ext = false)
    {
        var serbest = new List<string>(); var sirali = new List<string>();
        foreach (Match m in (ext ? TokenRxExt : TokenRx).Matches(s))
            (SiraliRx.IsMatch(m.Value) ? sirali : serbest).Add(m.Value);
        serbest.Sort(StringComparer.Ordinal);
        return string.Join("|", serbest.Concat(sirali));
    }

    /// <summary>Yer tutucular çıkarılınca hiç harf kalmıyorsa çevrilecek bir şey yoktur.</summary>
    public static bool HasLetters(string s, bool ext = false) => (ext ? TokenRxExt : TokenRx).Replace(s, "").Any(char.IsLetter);
}
