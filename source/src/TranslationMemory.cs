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
    // Preserve the 1.1.3 key for compatible upgrades. Bump this when the meaning
    // of a confirmed entry changes, not for every executable rebuild.
    private const string MemoryFormat = "ST-20261206-V113-Memory";
    public static string Context(Settings cfg) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(new { BuildStamp = MemoryFormat, cfg.Model, cfg.EnglishPrompt, cfg.ChinesePrompt, Terms = cfg.Terms.Entries }))));
    private static string Key(MemoryItem item) => JsonSerializer.Serialize(new[] { item.Source, item.Language, item.Context });
    private static bool Same(MemoryItem a, MemoryItem b) => a.Source == b.Source && a.Language == b.Language && a.Context == b.Context;
    public string? Find(string source, string language, string context)
    {
        var item = state.Phrases.LastOrDefault(p => p.Confirmed && p.Source == source && p.Language == language && p.Context == context);
        return item != null && !blocked.Contains(Key(item)) && !state.Errors.Any(e => Same(e, item) && e.Target == item.Target) ? item.Target : null;
    }
    public bool Rejected(string source, string target, string language, string context) =>
        state.Errors.Any(e => e.Source == source && e.Target == target && e.Language == language && e.Context == context);
    private List<MemoryItem> WithPhrase(MemoryItem item)
    {
        var next = state.Phrases.Where(p => !Same(p, item)).ToList();
        if (next.Count >= 1000)
        {
            int oldestCandidate = next.FindIndex(p => !p.Confirmed);
            if (oldestCandidate < 0)
                throw new InvalidDataException("已保存 1000 条确认短句，请先删除不再使用的短句。");
            next.RemoveAt(oldestCandidate);
        }
        next.Add(item);
        return next;
    }
    public void Observe(MemoryItem item)
    {
        if (!Valid(item) || !Eligible(item.Source) || !Eligible(item.Target, 200) || blocked.Contains(Key(item)) ||
            state.Phrases.Any(p => Same(p, item)) || state.Errors.Any(e => Same(e, item) && e.Target == item.Target)) return;
        if (state.Phrases.Count >= 1000 && state.Phrases.All(p => p.Confirmed)) return;
        Commit(new(WithPhrase(item with { Confirmed = false }), state.Errors));
    }
    public void Confirm(MemoryItem item, string corrected)
    {
        corrected = corrected.Trim();
        if (!Valid(item) || !Eligible(item.Source) || !Eligible(corrected, 200)) throw new InvalidDataException("仅保存不含数字、链接、联系方式或换行的短句；译文最多 200 字符。");
        if (state.Errors.Any(e => Same(e, item) && e.Target == corrected)) throw new InvalidDataException("该译文曾被标记错误，请先修正译文。");
        Commit(new(WithPhrase(item with { Target = corrected, Confirmed = true, Time = DateTimeOffset.Now }), state.Errors));
        blocked.Remove(Key(item));
    }
    public void Reject(MemoryItem item)
    {
        if (!Valid(item)) throw new InvalidDataException("纠错内容超出可保存的范围。");
        blocked.Add(Key(item)); // Even a failed disk write must not reuse this entry in this session.
        Commit(new(state.Phrases.Where(p => !Same(p, item) || p.Target != item.Target).ToList(),
            state.Errors.Where(e => !(Same(e, item) && e.Target == item.Target)).Append(item with { Confirmed = false, Time = DateTimeOffset.Now }).TakeLast(200).ToList()));
        blocked.Remove(Key(item));
    }
    public void Remove(MemoryItem item) => Commit(new(state.Phrases.Where(p => !Same(p, item)).ToList(), state.Errors));
    public void UndoRejection(MemoryItem item)
    {
        Commit(new(state.Phrases, state.Errors.Where(e => !Same(e, item) || e.Target != item.Target).ToList()));
        blocked.Remove(Key(item));
    }
    public void Clear() { Commit(new([], [])); blocked.Clear(); }
    private void Commit(MemoryState next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var data = JsonSerializer.SerializeToUtf8Bytes(next);
        if (data.Length > 12_000_000) throw new InvalidDataException("记忆文件过大，请先清理不再使用的记录。");
        File.WriteAllBytes(path + ".tmp", data);
        File.Move(path + ".tmp", path, true);
        state = next;
    }
}

public sealed class TranslationRouter(Settings settings, OllamaClient client)
{
    public async Task<string> TranslateAsync(string source, string language, TranslationMemory? memory,
        string context, bool modelReady, CancellationToken ct, Func<CancellationToken, Task<bool>>? recheck = null)
    {
        ct.ThrowIfCancellationRequested();
        if (!settings.EnableMemory) memory = null;
        if (memory != null && memory.Find(source, language, context) is { } hit &&
            !settings.Terms.Entries.Any(t => t.Language == language && source.Contains(t.Source, StringComparison.Ordinal)))
        {
            settings.Log?.Invoke("LOCAL_PHRASE confirmed_memory");
            return hit;
        }
        string result;
        try { result = await client.TranslateAsync(source, language, ct, modelReady); }
        catch (ModelNotReadyException) when (!modelReady && recheck != null)
        {
            // Only a non-local request after a failed preparation probes again.
            // There is no background poll and the original job deadline still applies.
            if (!await recheck(ct)) throw;
            ct.ThrowIfCancellationRequested();
            result = await client.TranslateAsync(source, language, ct);
        }
        if (memory?.Rejected(source, result, language, context) == true)
            throw new InvalidDataException("这条译文已被你标错，未再次使用。请在短句管理中纠正，或检查自定义词库。");
        return result;
    }
}

// UI-thread state machine; it never sends keys, edits the input revision, or accesses disk.
public sealed class CorrectionGesture
{
    private MemoryItem? item;
    public bool Armed => Volatile.Read(ref item) != null;
    private string focus = "";
    private long armedAt, lastRevision, firstRelease;
    private bool held;
    private int releases;
    public void Arm(MemoryItem result, string focus, long revision, long now)
    { this.focus = focus; lastRevision = revision; armedAt = now; held = false; releases = 0; Volatile.Write(ref item, result); }
    public void Reset() { Volatile.Write(ref item, null); held = false; releases = 0; }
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
