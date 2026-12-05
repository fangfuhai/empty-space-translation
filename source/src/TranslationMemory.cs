using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SpaceTranslate;

public sealed record MemoryItem(string Source, string Target, string Language, string Context, bool Confirmed, DateTimeOffset Time);
public sealed record MemoryState(List<MemoryItem> Phrases, List<MemoryItem> Errors);

public sealed class TranslationMemory
{
    private readonly string path;
    private MemoryState state = new([], []);
    private readonly HashSet<string> blocked = [];
    public IReadOnlyList<MemoryItem> Phrases => state.Phrases.AsReadOnly();
    public IReadOnlyList<MemoryItem> Errors => state.Errors.AsReadOnly();
    public TranslationMemory(string path)
    {
        this.path = path;
        if (!File.Exists(path)) return;
        if (new FileInfo(path).Length > 12_000_000) throw new InvalidDataException("记忆文件过大，未加载。");
        var loaded = JsonSerializer.Deserialize<MemoryState>(File.ReadAllText(path)) ?? throw new InvalidDataException("记忆文件无效。");
        if (loaded.Phrases == null || loaded.Errors == null || loaded.Phrases.Count > 1000 || loaded.Errors.Count > 200 ||
            loaded.Phrases.Any(p => !Valid(p) || !Eligible(p.Source) || !Eligible(p.Target, 200)) || loaded.Errors.Any(p => !Valid(p)))
            throw new InvalidDataException("记忆文件格式无效，未加载。");
        state = loaded;
    }
    private static bool Valid(MemoryItem p) => p != null && p.Source != null && p.Target != null && p.Context != null &&
        p.Source.Length is > 0 and <= 4000 && p.Target.Length is > 0 and <= 24000 && p.Context.Length == 64 && Languages.Names.ContainsKey(p.Language ?? "");
    // Conservative automatic collection: no numbers, contacts, links or multiline text.
    public static bool Eligible(string text, int limit = 30) => !string.IsNullOrWhiteSpace(text) && text.Length <= limit &&
        !text.Any(c => char.IsDigit(c) || char.IsControl(c)) && text.IndexOfAny(['@', '/', '\\', ':', '：']) < 0 &&
        !text.Contains("www.", StringComparison.OrdinalIgnoreCase) && !text.Contains("ZX", StringComparison.Ordinal);
    public static string Context(Settings cfg) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(new { cfg.BuildStamp, cfg.Model, cfg.EnglishPrompt, cfg.ChinesePrompt, Terms = cfg.Terms.Entries }))));
    private static string Key(MemoryItem item) => JsonSerializer.Serialize(new[] { item.Source, item.Language, item.Context });
    private static bool Same(MemoryItem a, MemoryItem b) => a.Source == b.Source && a.Language == b.Language && a.Context == b.Context;
    public string? Find(string source, string language, string context)
    {
        var item = state.Phrases.LastOrDefault(p => p.Confirmed && p.Source == source && p.Language == language && p.Context == context);
        return item != null && !blocked.Contains(Key(item)) && !state.Errors.Any(e => Same(e, item) && e.Target == item.Target) ? item.Target : null;
    }
    public void Observe(MemoryItem item)
    {
        if (!Eligible(item.Source) || !Eligible(item.Target, 200) || blocked.Contains(Key(item)) ||
            state.Phrases.Any(p => Same(p, item)) || state.Errors.Any(e => Same(e, item) && e.Target == item.Target)) return;
        Commit(new(state.Phrases.Append(item with { Confirmed = false }).TakeLast(1000).ToList(), state.Errors));
    }
    public void Confirm(MemoryItem item, string corrected)
    {
        corrected = corrected.Trim();
        if (!Eligible(item.Source) || !Eligible(corrected, 200)) throw new InvalidDataException("仅保存不含数字、链接、联系方式或换行的短句；译文最多 200 字符。");
        if (state.Errors.Any(e => Same(e, item) && e.Target == corrected)) throw new InvalidDataException("该译文曾被标记错误，请先修正译文。");
        Commit(new(state.Phrases.Where(p => !Same(p, item)).Append(item with { Target = corrected, Confirmed = true, Time = DateTimeOffset.Now }).TakeLast(1000).ToList(), state.Errors));
        blocked.Remove(Key(item));
    }
    public void Reject(MemoryItem item)
    {
        blocked.Add(Key(item)); // Even a failed disk write must not reuse this entry in this session.
        Commit(new(state.Phrases.Where(p => !Same(p, item)).ToList(),
            state.Errors.Where(e => !(Same(e, item) && e.Target == item.Target)).Append(item with { Confirmed = false, Time = DateTimeOffset.Now }).TakeLast(200).ToList()));
    }
    public void Remove(MemoryItem item) => Commit(new(state.Phrases.Where(p => !Same(p, item)).ToList(), state.Errors));
    public void Clear() { Commit(new([], [])); blocked.Clear(); }
    private void Commit(MemoryState next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(next), new UTF8Encoding(false));
        File.Move(path + ".tmp", path, true);
        state = next;
    }
}

// UI-thread state machine; it never sends keys, edits the input revision, or accesses disk.
public sealed class CorrectionGesture
{
    private MemoryItem? item;
    private string focus = "";
    private long armedAt, lastRevision, firstRelease;
    private bool held;
    private int releases;
    public void Arm(MemoryItem result, string focus, long revision, long now)
    { item = result; this.focus = focus; lastRevision = revision; armedAt = now; held = false; releases = 0; }
    public void Reset() { item = null; held = false; releases = 0; }
    public void Check(string currentFocus, long now) { if (currentFocus != focus || now - armedAt > 10000) Reset(); }
    public MemoryItem? Input(int key, bool down, bool modifiers, bool composing, string currentFocus, long revision, long now)
    {
        if (item == null || revision <= lastRevision) return null;
        Check(currentFocus, now);
        if (item == null) return null;
        if (revision != lastRevision + 1 || key != 8 || modifiers || composing || (releases == 1 && now - firstRelease > 450))
        { Reset(); return null; }
        lastRevision = revision;
        if (down) { if (held) Reset(); else held = true; return null; }
        if (!held) { Reset(); return null; }
        held = false;
        if (++releases == 1) { firstRelease = now; return null; }
        var result = item; Reset(); return result;
    }
}
