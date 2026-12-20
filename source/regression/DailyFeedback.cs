using System.Diagnostics;
using System.Text.Json;
using SpaceTranslate;

// Opt-in only. Exercise fixed fixtures, never a live input box or personal memory.
internal static class DailyFeedback
{
    internal static async Task Run()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceTranslate", "settings.json");
        var settings = JsonSerializer.Deserialize<Settings>(await File.ReadAllTextAsync(path)) ?? throw new InvalidDataException();
        int calls = 0;
        settings.Log = line => { if (line.StartsWith("MODEL_IN_MASKED ")) calls++; };
        using var client = new OllamaClient(settings);
        Console.WriteLine($"{settings.BuildStamp} / {settings.Model}");
        using (var warm = new CancellationTokenSource(TimeSpan.FromMinutes(2)))
        {
            var clock = Stopwatch.StartNew();
            await client.WarmUpAsync(warm.Token);
            Console.WriteLine($"Model ready in {clock.ElapsedMilliseconds}ms");
        }
        (string Source, string Language)[] fixtures = [
            ("你好，请问需要多少件？", "en"),
            ("还有货", "en"),
            ("还有货吗？", "en"),
            ("我帮你问问当前价格", "en"),
            ("请你帮我问问当前价格", "en"),
            ("发送了这款产品", "en"),
            ("27年一月出售", "en"),
            ("展览用的3d打印产品已经开始制作了。为了让喷涂后的纹理更清楚，我降低了层高，这样应该能保留更多细节，我想这也是你希望看到的效果。", "en"),
            ("这是表格，你可以再核对一下", "en"),
            ("This is a table, can you double-check it for me?", "zh"),
            ("我帮你问一下供应商，明天不一定有货。", "en"),
            ("这款还有货，不过还不能保证明天发货。", "en"),
            ("这款产品将在2027年一月出售，价格是380。", "en"),
            ("请确认这两款3D打印产品是不是同一个型号。", "en"),
            ("我还没发送这款产品。", "en"),
            ("Please ship on 2028-02-29, do not ship early.", "zh"),
            ("我帮你确认一下运费，暂时还不能答应。", "en"),
            ("这款还有货吗？", "en"),
            ("Can you check the figures in this table?", "zh"),
            ("I bought a wooden table for the office.", "zh"),
            ("请把这款产品的信息发给我。", "en"),
            ("2027年十一月二号之前不要发货。", "en")
        ];
        int failed = 0;
        for (int i = 0; i < fixtures.Length; i++)
        {
            var (source, language) = fixtures[i];
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(settings.TimeoutSeconds));
            var watch = Stopwatch.StartNew();
            int before = calls;
            try
            {
                string result = await client.TranslateAsync(source, language, timeout.Token);
                Console.WriteLine($"{i + 1} RETURNED {watch.ElapsedMilliseconds}ms requests={calls - before} {result}");
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine($"{i + 1} FAIL {watch.ElapsedMilliseconds}ms requests={calls - before} {ex.GetType().Name} {ex.Message}");
            }
        }
        Console.WriteLine($"{fixtures.Length - failed} RETURNED / {failed} FAIL / 0 SKIP. Review semantics separately. Warmup timed separately.");
        Environment.ExitCode = failed == 0 ? 0 : 1;
    }
}
