using System.Diagnostics;
using System.Net;
using System.Text.Json;
using SpaceTranslate;

if (args is ["live-feedback"]) { await LiveFeedback(); return; }
if (args is ["live-feedback", var selected]) { await LiveFeedback(selected); return; }
if (args is ["live-languages"]) { await LiveLanguages(); return; }
if (args is ["live-october"]) { await OctoberFeedback.Run(); return; }
if (args is ["live-october", var selectedOctober]) { await OctoberFeedback.Run(selectedOctober); return; }
if (args is ["live-november"]) { await OctoberFeedback.Run("november"); return; }
if (args is ["live-daily"]) { await DailyFeedback.Run(); return; }
int passed = 0, failed = 0;
async Task Check(string name, Func<Task> action)
{
    try { await action(); Console.WriteLine("PASS " + name); passed++; }
    catch (Exception e) { Console.WriteLine($"FAIL {name}: {e}"); failed++; }
}
void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}");
}
Task Sync(Action action) { action(); return Task.CompletedTask; }
void Reject(Action action)
{
    try { action(); } catch (InvalidDataException) { return; }
    throw new Exception("Expected InvalidDataException");
}
async Task RejectAsync(Func<Task> action)
{
    try { await action(); } catch (InvalidDataException) { return; }
    throw new Exception("Expected InvalidDataException");
}
await Check("daily exact replies keep availability questions, speaker roles and completed actions distinct", async () =>
{
    using var client = new OllamaClient(new Settings(),new MockHandler(_ => throw new Exception("Unexpected HTTP call")));
    foreach (var (source, target) in new[] {
        ("还有货", "Inventory is sufficient."), ("还有货。", "Inventory is sufficient."), ("还有货？", "Is it still in stock?"),
        ("还有货吗", "Is it still in stock?"), ("还有货吗?", "Is it still in stock?"),
        ("我帮你问问当前价格", "Let me check what the current price is for you."),
        ("请你帮我问问当前价格", "Please check the current price for me."),
        ("发送了这款产品", "I've sent the information about this product."),
        ("这是表格，你可以再核对一下", "Here's the table. You can double-check it."),
        ("27年一月出售", "Available for purchase in January ’27."),
        ("2028年12月出售。", "Available for purchase in December 2028.") })
        Equal(target,await client.TranslateAsync(source,"en",CancellationToken.None,allowModel:false));
    Equal("这是表格，你能帮我再核对一下吗？",await client.TranslateAsync("This is a table, can you double-check it for me?","zh",CancellationToken.None,allowModel:false));
});
await Check("negated, longer, other-language and non-matching messages never use a nearby local reply", async () =>
{
    using var client = new OllamaClient(new Settings(),new MockHandler(_ => throw new Exception("Unavailable model contacted")));
    foreach (var source in new[] { "我还没发送这款产品", "没有货", "还有货，但是明天不发货", "我帮你问问当前价格？", "27年一月不出售", "27年一月出售吗？", "请发送这款产品", "还有货……" })
    {
        try { await client.TranslateAsync(source,"en",CancellationToken.None,false); throw new Exception("Wrong local reply"); }
        catch (ModelNotReadyException) { }
    }
    try { await client.TranslateAsync("还有货","fr",CancellationToken.None,false); throw new Exception("Wrong language"); }
    catch (ModelNotReadyException) { }
});
await Check("3D remains a single fact in prose, never a loose digit or a substring of a SKU", () => Sync(() =>
{
    var text = new ProtectedText("这件3d打印产品需要100元。",true);
    Equal(2,text.ProtectedCount);
    string dimension = text.ProtectedMap.Single(p => p.Value == "3D").Key;
    string price = text.ProtectedMap.Single(p => p.Value == "CNY 100").Key;
    Equal("This 3D-printed product costs CNY 100.",text.Restore($"This {dimension}-printed product costs {price}."));
    Reject(() => text.Restore($"This {dimension} 3D product costs {price}."));
    Reject(() => text.Restore($"This product costs {price}."));
    foreach (string code in new[] { "A3d", "13d", "3dB", "AB-3d-123", "0.3d", "3d-XY", "3d后发货" })
    {
        var p = new ProtectedText(code,true);
        Equal(code,p.Restore(p.Masked)); Equal(false,p.ProtectedMap.Values.Contains("3D"));
    }
}));
await Check("year-month preserves two-digit precision and distinguishes full dates and counts", () => Sync(() =>
{
    foreach (var (source, expected) in new[] { ("27年一月", "January ’27"), ("二七年一月", "January ’27"),
        ("二〇二七年十二月份", "December 2027"), ("2027年1月", "January 2027"), ("27年1月2日","January 2 ’27"),
        ("28年2月29日","February 29 ’28"), ("2027年1月2日","2027-01-02") })
    {
        var p = new ProtectedText(source,true);
        Equal(expected,p.Restore(p.Masked));
        var reverse = new ProtectedText(source,false); Equal(source,reverse.Restore(reverse.Masked));
    }
    var month = new ProtectedText("27年1月",true);
    Equal("Available in January ’27.",month.Restore("Available on " + month.Masked + "."));
    Equal("It depends on January ’27.",month.Restore("It depends on " + month.Masked + "."));
    foreach (var source in new[] { "27年1月10个订单", "27年1月10套", "27年1月10美元", "27年1月10rmb", "27年1月10日元" })
    {
        var count = new ProtectedText(source, true);
        Equal(2,count.ProtectedCount); Equal("January ’27",count.ProtectedMap.Values.First());
        Equal(false,count.ProtectedMap.Keys.Any(k=>k.Contains("DATE")));
    }
    Reject(() => month.Restore("Available in January 2027."));
    foreach (var s in new[] { "27年2月29日","2027年13月","27年0月" }) Reject(() => new ProtectedText(s,true));
}));
await Check("price difference wording only changes an explicit difference, never a total", () => Sync(() =>
{
    var price = new ProtectedText("高20rmb",true);
    Equal("It costs more. The price is higher by RMB 20.",price.Restore("It costs more. The price is higher " + price.Masked[1..] + "."));
    var total = new ProtectedText("价格20rmb",true);
    Equal("The higher RMB 20 price.",total.Restore("The higher " + total.ProtectedMap.Keys.Single() + " price."));
}));
await Check("mismatched roles retry with the original source and persistent mistakes are withheld", async () =>
{
    foreach(var (source,bad,good) in new[]{
        ("我来帮你确认运费","Please confirm the shipping cost for me.","Let me check the shipping cost for you."),
        ("麻烦你帮我问问运费","I'll check the shipping cost for you.","Please check the shipping cost for me."),
        ("这款玩具还有货","Is this toy in stock?","This toy is still in stock.") })
    {
        int requests=0;
        using var client=new OllamaClient(new Settings(),new MockHandler(async request=>
        {
            using var json=JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var messages=json.RootElement.GetProperty("messages");
            Equal(2,messages.GetArrayLength()); Equal(source,messages[1].GetProperty("content").GetString());
            return Reply(++requests==2 ? good : bad);
        }));
        Equal(good,await client.TranslateAsync(source,true,CancellationToken.None));
        await RejectAsync(()=>client.TranslateAsync(source,true,CancellationToken.None));
        Equal(4,requests);
    }
    using var multi=new OllamaClient(new Settings(),new MockHandler(_=>Task.FromResult(Reply("Please wait, I'll check for you."))));
    Equal("Please wait, I'll check for you.",await multi.TranslateAsync("我帮你查一下，请稍等。",true,CancellationToken.None));
});
await Check("ambiguous JSON responses cannot silently select a wrong translation", async () =>
{
    foreach (string content in new[] { """{"translation":"Yes","translation":"No"}""", """{"text":"Yes","translation":"No"}""", """{"translation":"Hello","error":"missing"}""" })
    {
        using var client=new OllamaClient(new Settings(),new MockHandler(_=>Task.FromResult(Reply(content))));
        await RejectAsync(()=>client.TranslateAsync("你好",true,CancellationToken.None));
    }
});
await Check("model preload really contacts Ollama and rejects failed or incomplete acknowledgements", async () =>
{
    int calls = 0;
    using var client = new OllamaClient(new Settings(),new MockHandler(async request =>
    {
        calls++;
        using var data = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
        var root = data.RootElement;
        Equal("/api/chat",request.RequestUri!.AbsolutePath);
        Equal(0,root.GetProperty("messages").GetArrayLength());
        Equal(8192,root.GetProperty("options").GetProperty("num_ctx").GetInt32());
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(calls switch
        {
            1 => """{"done":false}""", 2 => """{"done":true,"error":"failed"}""",
            3 => """{"done":true,"done_reason":"unload"}""", _ => """{"done":true,"done_reason":"load"}"""
        }) };
    }));
    for (int i=0;i<3;i++) await RejectAsync(()=>client.WarmUpAsync(CancellationToken.None));
    await client.WarmUpAsync(CancellationToken.None);
    Equal(4,calls);
});
await Check("failed startup recovers on demand without polling for local matches or translating after cancellation", async () =>
{
    int probes=0, calls=0;
    var settings = new Settings();
    using var client = new OllamaClient(settings,new MockHandler(_ => { calls++; return Task.FromResult(Reply("I'll check it.")); }));
    var router = new TranslationRouter(settings,client);
    Task<bool> Probe(CancellationToken ct) => Task.FromResult(++probes == 2);
    Task<string> Run(string source) => router.TranslateAsync(source,"en",null,"",false,CancellationToken.None,Probe);
    Equal("No problem.",await Run("没问题")); Equal(0,probes);
    try { await Run("我去看一下"); throw new Exception("Model missing"); }
    catch (ModelNotReadyException) { }
    Equal(0,calls); Equal(1,probes);
    Equal("I'll check it.",await Run("我去看一下")); Equal(2,probes); Equal(1,calls);
    using var cancel=new CancellationTokenSource();
    try
    {
        await router.TranslateAsync("我去看一下","en",null,"",false,cancel.Token,_=>{cancel.Cancel();return Task.FromResult(true);});
        throw new Exception("Cancellation ignored");
    }
    catch (OperationCanceledException) { }
    Equal(1,calls);
});
await Check("confirmed memory survives compatible upgrades and a repeated bad translation is withheld", async () =>
{
    var dir = Path.Combine(Path.GetTempPath(),"SpaceTranslate-router-"+Guid.NewGuid());
    var path = Path.Combine(dir,"translation-memory.json");
    try
    {
        var settings = new Settings { EnableMemory = true };
        int calls = 0;
        using var client = new OllamaClient(settings,new MockHandler(_ => { calls++; return Task.FromResult(Reply("Ask me.")); }));
        var router = new TranslationRouter(settings,client);
        string key = TranslationMemory.Context(settings);
        string oldKey = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { BuildStamp = "ST-20261206-V113-Memory", settings.Model, settings.EnglishPrompt, settings.ChinesePrompt, Terms = settings.Terms.Entries })));
        var item = new MemoryItem("询问一下吧","Ask me.","en",oldKey,false,DateTimeOffset.Now);
        var memory = new TranslationMemory(path);
        memory.Confirm(item,"Let me ask.");
        memory = new TranslationMemory(path);
        Task<string> Translate(bool ready = false) => router.TranslateAsync(item.Source,"en",memory,key,ready,CancellationToken.None);
        Equal("Let me ask.",await Translate()); Equal(0,calls);
        memory.Reject(item with {Target="Let me ask."});
        Equal("Ask me.",await Translate(true));
        memory.Reject(item);
        await RejectAsync(()=>Translate(true)); Equal(2,calls);
        memory.UndoRejection(item);
        Equal("Ask me.",await Translate(true));
        memory.Confirm(item,"Let me check.");
        memory.Reject(item); // An old report must not evict a newer correction.
        Equal("Let me check.",await Translate());
        settings.EnableMemory=false;
        Equal("Ask me.",await Translate(true)); Equal(4,calls);
    }
    finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
});
await Check("offline lookup respects glossary priority, cancellation and rejection of a built-in phrase", async () =>
{
    var dir = Path.Combine(Path.GetTempPath(),"SpaceTranslate-offline-"+Guid.NewGuid());
    try
    {
        var settings = new Settings {EnableMemory=true};
        using var client = new OllamaClient(settings,new MockHandler(_ => throw new Exception("Unexpected HTTP call")));
        var router = new TranslationRouter(settings,client);
        var memory = new TranslationMemory(Path.Combine(dir,"memory.json"));
        var item = new MemoryItem("还有货","Inventory is sufficient.","en",TranslationMemory.Context(settings),false,DateTimeOffset.Now);
        memory.Reject(item);
        await RejectAsync(()=>router.TranslateAsync(item.Source,"en",memory,item.Context,false,CancellationToken.None));
        memory.Confirm(item,"Still in stock.");
        Equal("Still in stock.",await router.TranslateAsync(item.Source,"en",memory,item.Context,false,CancellationToken.None));
        try { await router.TranslateAsync(item.Source,"en",memory,item.Context,false,new CancellationToken(true)); throw new Exception("Cancellation ignored"); }
        catch (OperationCanceledException) { }
        settings.Terms = Terminology.Parse("en\t还有货\tIn stock.");
        item = item with { Context=TranslationMemory.Context(settings) };
        memory.Confirm(item,"Still in stock.");
        Equal("In stock.",await router.TranslateAsync(item.Source,"en",memory,item.Context,false,CancellationToken.None));
    }
    finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
});
await Check("a full memory evicts candidates before confirmed replies", () => Sync(() =>
{
    var dir=Path.Combine(Path.GetTempPath(),"SpaceTranslate-full-"+Guid.NewGuid());
    try
    {
        Directory.CreateDirectory(dir);
        var path=Path.Combine(dir,"memory.json");
        string key=TranslationMemory.Context(new Settings());
        var items=Enumerable.Range(0,1000).Select(i=>new MemoryItem("词"+(char)(0x4e00+i),"Text","en",key,i!=2,DateTimeOffset.Now)).ToList();
        File.WriteAllText(path,JsonSerializer.Serialize(new MemoryState(items,[])));
        var memory=new TranslationMemory(path);
        var next=new MemoryItem("新词","Word","en",key,false,DateTimeOffset.Now);
        memory.Observe(next);
        Equal(1000,memory.Phrases.Count);
        Equal("Text",memory.Find(items[0].Source,"en",key));
        Equal(false,memory.Phrases.Contains(items[2]));
        memory.Confirm(next,"New word");
        memory.Observe(next with { Source="另一个词" });
        Equal(1000,new TranslationMemory(path).Phrases.Count(p=>p.Confirmed));
    }
    finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
}));
await Check("memory candidates never become trusted by repetition, confirmation persists", () => Sync(() =>
{
    string dir = Path.Combine(Path.GetTempPath(), "SpaceTranslate-memory-" + Guid.NewGuid());
    string path = Path.Combine(dir, "translation-memory.json");
    try
    {
        var memory = new TranslationMemory(path);
        var item = new MemoryItem("还有货", "It is still in stock.", "en", TranslationMemory.Context(new Settings()), false, DateTimeOffset.Now);
        memory.Observe(item); memory.Observe(item); Equal(1,memory.Phrases.Count);
        Equal<string?>(null,memory.Find(item.Source,item.Language,item.Context));
        memory.Confirm(item,item.Target);
        Equal(item.Target,new TranslationMemory(path).Find(item.Source,item.Language,item.Context));
        Equal<string?>(null,memory.Find("还有货吗",item.Language,item.Context));
        Equal<string?>(null,memory.Find(item.Source,"zh",item.Context));
        Equal<string?>(null,memory.Find(item.Source,item.Language,TranslationMemory.Context(new Settings { Model="different" })));
        memory.Reject(item);
        Equal(0,memory.Phrases.Count); Equal(1,memory.Errors.Count);
        memory.Observe(item); Equal(0,memory.Phrases.Count);
        Reject(()=>memory.Confirm(item,item.Target));
        memory.Confirm(item,"Still in stock.");
        Equal("Still in stock.",memory.Find(item.Source,item.Language,item.Context));
        memory.Clear(); Equal(0,new TranslationMemory(path).Errors.Count);
    }
    finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
}));
await Check("memory collection excludes long text numbers contacts and preserves punctuation", () => Sync(() =>
{
    Equal(true,TranslationMemory.Eligible("还有货吗？"));
    foreach(string source in new[] { "价格为100", "name@example.com", "https://example.com", "hello\nworld", new string('字',31) }) Equal(false,TranslationMemory.Eligible(source));
    Equal(false,new Settings().EnableMemory);
}));
await Check("failed correction persistence blocks the old cache in the current session", () => Sync(() =>
{
    string dir=Path.Combine(Path.GetTempPath(),"SpaceTranslate-memory-"+Guid.NewGuid());
    string path=Path.Combine(dir,"translation-memory.json");
    try
    {
        var memory=new TranslationMemory(path);
        var item=new MemoryItem("我会的","I can do that.","en",TranslationMemory.Context(new Settings()),false,DateTimeOffset.Now);
        memory.Confirm(item,item.Target);
        Directory.CreateDirectory(path+".tmp");
        try { memory.Reject(item); throw new Exception("Expected write failure"); }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
        Equal<string?>(null,memory.Find(item.Source,item.Language,item.Context));
        Directory.Delete(path+".tmp"); memory.Reject(item);
        Equal<string?>(null,new TranslationMemory(path).Find(item.Source,item.Language,item.Context));
        File.WriteAllText(path,"broken json");
        try { _=new TranslationMemory(path); throw new Exception("Expected invalid file failure"); }
        catch (JsonException) { }
    }
    finally { if(Directory.Exists(dir)) Directory.Delete(dir,true); }
}));
await Check("double backspace requires two physical releases and fires once", () => Sync(() =>
{
    var gesture=new CorrectionGesture();
    var item=new MemoryItem("还有货","Is there stock?","en",new string('A',64),false,DateTimeOffset.Now);
    gesture.Arm(item,"editor",100,1000);
    Equal<MemoryItem?>(null,gesture.Input(8,true,false,false,"editor",101,1100));
    Equal<MemoryItem?>(null,gesture.Input(8,false,false,false,"editor",102,1150));
    Equal<MemoryItem?>(null,gesture.Input(8,true,false,false,"editor",103,1200));
    Equal(item,gesture.Input(8,false,false,false,"editor",104,1250));
    Equal<MemoryItem?>(null,gesture.Input(8,false,false,false,"editor",105,1300));
}));
await Check("double backspace rejects repeat, typing, focus changes, modifiers and stale delivery", () => Sync(() =>
{
    var item=new MemoryItem("还有货","Is there stock?","en",new string('A',64),false,DateTimeOffset.Now);
    foreach (string scenario in new[] { "repeat", "typing", "focus", "modifier", "ime", "gap", "expired", "slow", "reset", "focus-return" })
    {
        var g=new CorrectionGesture(); g.Arm(item,"editor",100,1000);
        g.Input(8,true,false,false,"editor",101,1100);
        if(scenario=="repeat") g.Input(8,true,false,false,"editor",102,1120);
        if(scenario=="typing") g.Input(65,true,false,false,"editor",102,1120);
        if(scenario=="reset") g.Reset();
        if(scenario=="focus-return") g.Check("other",1120);
        g.Input(8,false,scenario=="modifier",scenario=="ime",scenario=="focus"?"other":"editor",scenario=="gap"?103:102,scenario=="expired"?12000:1150);
        g.Input(8,true,false,false,"editor",103,scenario=="slow"?2000:1200);
        Equal<MemoryItem?>(null,g.Input(8,false,false,false,"editor",104,scenario=="slow"?2050:1250));
    }
}));
await Check("future commitment exact replies preserve punctuation and glossary priority", async () =>
{
    using var client = new OllamaClient(new Settings(), new MockHandler(_ => throw new Exception("Unexpected model request")));
    Equal("I will.", await client.TranslateAsync("我会的",true,CancellationToken.None));
    Equal("I will.", await client.TranslateAsync("我会的。",true,CancellationToken.None));
    Equal("I will!", await client.TranslateAsync("我会的！",true,CancellationToken.None));
    using var custom = new OllamaClient(new Settings { Terms = Terminology.Parse("en\t我会的\tWill do.") },new MockHandler(_ => throw new Exception("Unexpected request")));
    Equal("Will do.",await custom.TranslateAsync("我会的",true,CancellationToken.None));
});
await Check("ability negation uncertainty and longer sentences use contextual translation", async () =>
{
    int calls = 0;
    using var client = new OllamaClient(new Settings(),new MockHandler(async request =>
    {
        calls++;
        string body = await request.Content!.ReadAsStringAsync();
        Equal(true,body.Contains("Distinguish future intention from ability"));
        return Reply("A contextual translation.");
    }));
    foreach (string source in new[] { "我会游泳", "我不会的", "我可能会", "我会的，但不能保证明天完成", "我会检查后告诉你" })
        await client.TranslateAsync(source,true,CancellationToken.None);
    Equal(5,calls);
});
await Check("startup launches once and waits for delayed service readiness", async () =>
{
    int probes=0,starts=0,waits=0;
    bool result=await ServiceReadiness.WaitAsync(_ => ++probes<4 ? Task.FromException<bool>(new HttpRequestException()) : Task.FromResult(true),
        () => starts++,(_,_) => { waits++; return Task.CompletedTask; },CancellationToken.None);
    Equal(true,result); Equal(4,probes); Equal(1,starts); Equal(3,waits);
    Equal(false,await ServiceReadiness.WaitAsync(_ => Task.FromResult(false),() => throw new Exception("Must not launch or download"),(_,_) => throw new Exception("Must not wait"),CancellationToken.None));
});
await Check("startup failures are bounded and cancellation prevents launch", async () =>
{
    int probes=0,starts=0;
    try { await ServiceReadiness.WaitAsync(_ => { probes++; throw new HttpRequestException(); },()=>starts++,(_,_)=>Task.CompletedTask,CancellationToken.None); throw new Exception("Expected failure"); }
    catch(IOException) { }
    Equal(30,probes); Equal(1,starts);
    using var cancel=new CancellationTokenSource(); cancel.Cancel();
    try { await ServiceReadiness.WaitAsync(_=>throw new Exception("Must not probe"),()=>starts++,(_,_)=>Task.CompletedTask,cancel.Token); throw new Exception("Expected cancellation"); }
    catch(OperationCanceledException) { }
    Equal(1,starts);
});
await Check("startup malformed responses and launch failures propagate", async () =>
{
    await RejectAsync(()=>ServiceReadiness.WaitAsync(_=>throw new InvalidDataException("bad response"),()=>throw new Exception("Must not launch"),(_,_)=>Task.CompletedTask,CancellationToken.None));
    try { await ServiceReadiness.WaitAsync(_=>throw new HttpRequestException(),()=>throw new IOException("launch failed"),(_,_)=>throw new Exception("Must not wait"),CancellationToken.None); throw new Exception("Expected launch failure"); }
    catch(IOException e) { Equal("launch failed",e.Message); }
});
await Check("approximate amounts stay vague and cannot become exact thousands", () => Sync(() =>
{
    foreach (var pair in new[] { ("好几千块钱", "several thousand CNY"), ("几十美元", "several tens of USD"), ("几百美元", "several hundred USD"), ("几万rmb", "several tens of thousands RMB") })
    {
        var text = new ProtectedText(pair.Item1, true);
        Equal(1, text.ProtectedCount); Equal(pair.Item2, text.Restore(text.Masked));
        Reject(() => text.Restore("1000 CNY"));
        Equal(pair.Item1, new ProtectedText(pair.Item1, false, language: "zh").Restore(text.Masked));
    }
    foreach (string source in new[] { "好几千个玩具", "几千元件", "一块蛋糕", "三个单元", "这个模块" })
    {
        var text = new ProtectedText(source, true);
        Equal(source, text.Restore(text.Masked));
        Equal(false, text.ProtectedMap.Values.Any(v => v.Contains("CNY")));
    }
}));
await Check("currency code case and complete quarter ranges preserve facts", () => Sync(() =>
{
    foreach (string source in new[] { "20rmb", "20Rmb", "20RMB" })
    { var text = new ProtectedText(source, true); Equal(1,text.ProtectedCount); Equal("RMB 20",text.Restore(text.Masked)); }
    foreach (string source in new[] { "27Q4-28Q1", "2027Q4–2028Q1", "27q4" })
    { var text = new ProtectedText(source, true); Equal(1,text.ProtectedCount); Equal(source,text.Restore(text.Masked)); Reject(() => text.Restore("28Q1")); }
    var word = new ProtectedText("20rmbody", true); Equal("20rmbody",word.Restore(word.Masked));
}));
await Check("quick replies and confirmed QTA meaning use local exact matching", async () =>
{
    using var client = new OllamaClient(new Settings(), new MockHandler(_ => throw new Exception("Unexpected request")));
    foreach (var pair in new[] { ("稍等","One moment, please."), ("没问题","No problem."), ("请等待一下","Please wait a moment."), ("qta","expedited sample"), ("QTA","expedited sample") })
        Equal(pair.Item2, await client.TranslateAsync(pair.Item1,true,CancellationToken.None));
    Equal("加急样品",await client.TranslateAsync("qta",false,CancellationToken.None));
    Equal("shipping mark",await client.TranslateAsync("唛头",true,CancellationToken.None));
    var terms = Terminology.Parse("en\tqta\trush sample");
    Equal("rush sample", new ProtectedText("qta",true,terms).Restore("[ZXQTERM0Z]"));
    Equal("shipping label", new ProtectedText("唛头",true,Terminology.Parse("en\t唛头\tshipping label")).Restore("[ZXQTERM0Z]"));
    var unexpanded = new ProtectedText("qtable",true,Terminology.Empty); Equal("qtable",unexpanded.Restore(unexpanded.Masked));
});
await Check("long replies and negatives never hit a quick-reply substring", async () =>
{
    int calls = 0;
    using var client = new OllamaClient(new Settings(), new MockHandler(_ => { calls++; return Task.FromResult(Reply("A contextual translation")); }));
    foreach (string source in new[] { "不是没问题", "请等待一下，但不要付款", "稍等，我不能保证有货" }) await client.TranslateAsync(source,true,CancellationToken.None);
    Equal(3,calls);
});
await Check("amount metadata never invites expansion and lost amounts still fail after retry", async () =>
{
    int calls = 0;
    using var client = new OllamaClient(new Settings(),new MockHandler(async request =>
    {
        calls++;
        string body = await request.Content!.ReadAsStringAsync();
        foreach (string leaked in new[] { "several thousand", "CNY", "RMB", "20rmb" }) Equal(false,body.Contains(leaked));
        Equal(true,body.Contains("monetary amount"));
        return Reply("We hope to make that much profit.");
    }));
    await RejectAsync(() => client.TranslateAsync("赚好几千块钱，比20rmb多",true,CancellationToken.None));
    Equal(2,calls);
});
await Check("multiline layout requires title and every nonempty line, restores blank lines", () => Sync(() =>
{
    var layout = new TranslationLayout("标题\n\n内容\n");
    Equal("Title\n\nBody\n", layout.RestoreJson("{\"line000\":\"Title\",\"line002\":\"Body\"}"));
    foreach (string bad in new[] { "{}", "{\"line002\":\"Body\"}", "{\"line000\":\"\",\"line002\":\"Body\"}", "{\"line000\":\"Title\",\"line000\":\"Body\"}" }) Reject(() => layout.RestoreJson(bad));
    Equal("A\nB\nC", TranslationLayout.CleanBreaks("A<br>B<dr/>C","标题\n正文"));
    Equal("<br>", TranslationLayout.CleanBreaks("<br>","请保留<br>"));
    Equal("x < 5", TranslationLayout.CleanBreaks("x < 5","x < 5"));
}));
await Check("multiline requests require each line and hide literal bare prices", async () =>
{
    using var client = new OllamaClient(new Settings(),new MockHandler(async request =>
    {
        string body = await request.Content!.ReadAsStringAsync();
        Equal(false, body.Contains("260"));
        using var json = JsonDocument.Parse(body);
        Equal(2,json.RootElement.GetProperty("format").GetProperty("required").GetArrayLength());
        return Reply("{\"line000\":\"Title\",\"line002\":\"The price is [ZXQ0Z].\"}");
    }));
    Equal("Title\n\nThe price is 260.",await client.TranslateAsync("标题\n\n价格260",true,CancellationToken.None));
});
await Check("startup is opt-in, quoted, reversible, and failures propagate", () => Sync(() =>
{
    var store = new FakeStartupStore();
    var startup = new StartupRegistration(store,@"C:\Program Files\空格翻译\SpaceTranslate.exe");
    Equal(false,startup.Enabled); Equal(0,store.Writes);
    startup.SetEnabled(true); Equal(true,startup.Enabled); Equal(true,startup.UsesCurrentExecutable);
    Equal("\"C:\\Program Files\\空格翻译\\SpaceTranslate.exe\" --background",store.Command);
    startup.SetEnabled(false); Equal(false,startup.Enabled);
    Reject(() => StartupRegistration.BuildCommand("program.exe"));
    Reject(() => StartupRegistration.BuildCommand("C:\\bad\"path.exe"));
    store.Fail = true;
    try { startup.SetEnabled(true); throw new Exception("Expected IO failure"); } catch (IOException) { }
}));
await Check("glossary validates complete input and rejects duplicates and protected facts", () => Sync(() =>
{
    Equal(2, Terminology.Parse("# comment\nen\t轴承\tbearing\nfr\t轴承\troulement").Entries.Count);
    foreach (string invalid in new[] { "xx\t轴承\tx", "en\t轴承", "en\t轴承\t", "en\t轴承\tx\nen\t轴承\ty", "en\t价格\t100美元", "en\tAB-123\tpart" })
        Reject(() => Terminology.Parse(invalid));
}));
await Check("glossary longest match, language isolation, boundaries and strict restoration", () => Sync(() =>
{
    var terms = Terminology.Parse("en\t轴承\tbearing\nen\t滚珠轴承\tball bearing\nen\tcat\tfeline\nfr\t轴承\troulement");
    var text = new ProtectedText("滚珠轴承和轴承 cat category 100美元", true, terms, "en");
    Equal("ball bearing和bearing feline category USD 100", text.Restore(text.Masked));
    Equal(4, text.ProtectedCount);
    Reject(() => text.Restore("nothing"));
    Reject(() => text.Restore(text.Masked + text.ProtectedMap.Keys.Last()));
    Equal("roulement", new ProtectedText("轴承", true, terms, "fr").Restore("[ZXQTERM0Z]"));
    var collision = new ProtectedText("[ZXQTERM0Z] 轴承", true, terms, "en");
    Equal("[ZXQTERM0Z] bearing", collision.Restore(collision.Masked));
}));
await Check("user glossary wins over built-in phrase and remains out of saved settings", async () =>
{
    var settings = new Settings { Terms = Terminology.Parse("en\t我知道了\tUnderstood.") };
    Equal(false, JsonSerializer.Serialize(settings).Contains("Understood"));
    using var client = new OllamaClient(settings, new MockHandler(_ => Task.FromResult(Reply("{\"translation\":\"[ZXQTERM0Z]\"}"))));
    Equal("Understood.", await client.TranslateAsync("我知道了", "en", CancellationToken.None));
});
await Check("each language uses its own prompt and accepts its writing system", async () =>
{
    foreach (var pair in new Dictionary<string,string> { ["fr"]="Bonjour", ["tr"]="Merhaba", ["th"]="สวัสดี", ["ja"]="こんにちは", ["ru"]="Здравствуйте", ["es"]="Hola", ["ko"]="안녕하세요" })
    {
        using var client = new OllamaClient(new Settings(), new MockHandler(async request =>
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            string prompt = json.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
            Equal(true, prompt.Contains("Translate ALL user text into " + Languages.PromptName(pair.Key)));
            Equal(false, prompt.Contains("Output must be Simplified Chinese"));
            return Reply(JsonSerializer.Serialize(new { translation = pair.Value }));
        }));
        Equal(pair.Value, await client.TranslateAsync("你好", pair.Key, CancellationToken.None));
    }
});
await Check("support export excludes raw output, arbitrary errors, personal paths and hashes", () => Sync(() =>
{
    Equal("ERROR stage=request type=IOException", SupportEvents.Filter("ERROR stage=request type=IOException"));
    foreach (string message in new[] { "START Exe=C:\\Users\\private", "FATAL private chat", "MODEL_OUT_RAW sha=1234", "ERROR 私人文字", "MODEL hello\nprivate" })
        Equal<string?>(null, SupportEvents.Filter(message));
}));
await Check("term tokens survive a sentence; values are hidden from model prompt", async () =>
{
    var settings = new Settings { Terms = Terminology.Parse("fr\t滚珠轴承\troulement à billes") };
    using var client = new OllamaClient(settings, new MockHandler(async request =>
    {
        string body = await request.Content!.ReadAsStringAsync();
        Equal(false, body.Contains("roulement"));
        return Reply("{\"translation\":\"Envoyez [ZXQTERM0Z] demain.\"}");
    }));
    Equal("Envoyez roulement à billes demain.", await client.TranslateAsync("明天发送滚珠轴承。", "fr", CancellationToken.None));
});
await Check("non-Japanese foreign targets reject Chinese residue after bounded retry", async () =>
{
    foreach (string code in new[] { "fr", "tr", "th", "ru", "es", "ko" })
    {
        int calls = 0;
        using var client = new OllamaClient(new Settings(), new MockHandler(_ =>
        { calls++; return Task.FromResult(Reply("{\"translation\":\"hello 不要提前\"}")); }));
        await RejectAsync(() => client.TranslateAsync("不要提前", code, CancellationToken.None));
        Equal(2, calls);
    }
});
await Check("language settings save atomically and old configuration defaults to English", () => Sync(() =>
{
    var old = JsonSerializer.Deserialize<Settings>("{}")!;
    Equal("en", old.TargetLanguage);
    string folder = Path.Combine(Path.GetTempPath(), "SpaceTranslate-settings-test-" + Guid.NewGuid());
    Directory.CreateDirectory(folder);
    string path = Path.Combine(folder, "settings.json");
    try
    {
        old.TargetLanguage = "ja"; old.Save(path);
        Equal("ja", Settings.Load(path).TargetLanguage);
        Equal(false, File.Exists(path + ".tmp"));
        old.TargetLanguage = "es"; old.Save(path);
        Equal("es", Settings.Load(path).TargetLanguage);
    }
    finally { File.Delete(path); Directory.Delete(folder); }
}));
await Check("wait-and-see is an exact whole-sentence match without added praise", async () =>
{
    using var client = new OllamaClient(new Settings(), new MockHandler(_ => throw new Exception("Unexpected model request")));
    foreach (string source in new[] { "那我就拭目以待吧", "那我就拭目以待吧。" })
        Equal("I'll just wait and see then.", await client.TranslateAsync(source, true, CancellationToken.None));
});
await Check("ISO leap date is one intact fact in both directions", () => Sync(() =>
{
    foreach (bool english in new[] { true, false })
    {
        var p = new ProtectedText("Please ship on 2028-02-29, do not ship early.", english);
        Equal(1, p.ProtectedCount);
        Equal(true, p.ProtectedMap.Keys.Single().Contains("DATE"));
        Equal("Please ship on 2028-02-29, do not ship early.", p.Restore(p.Masked));
        string token = p.ProtectedMap.Keys.Single();
        Reject(() => p.Restore("请在2028-02-29发货，不要提前发货。"));
        Reject(() => p.Restore(token + token));
        Reject(() => p.Restore(token.Replace("ZXQ", "XZQ")));
    }
    foreach (string invalid in new[] { "2027-02-29", "2028-04-31", "2028-00-01" })
        Reject(() => new ProtectedText(invalid, false));
    foreach (string code in new[] { "SKU2028-02-29A", "AB-2028-02-29", "2028-02-29-ABC" })
    {
        var p = new ProtectedText(code, false);
        Equal(false, p.ProtectedMap.Keys.Any(k => k.Contains("DATE")));
        Equal(code, p.Restore(p.Masked));
    }
}));
await Check("exact shipping instruction uses a validated local date, never extending to changed conditions", async () =>
{
    using var client = new OllamaClient(new Settings(),new MockHandler(_ => throw new Exception("Unexpected model request")));
    foreach (string date in new[] { "2028-02-29", "2030-11-15" })
        Equal($"请在{date}发货，不要提前发货。",await client.TranslateAsync($"Please ship on {date}, do not ship early.","zh",CancellationToken.None,false));
    await RejectAsync(()=>client.TranslateAsync("Please ship on 2027-02-29, do not ship early.","zh",CancellationToken.None,false));
    foreach (string source in new[] { "Please ship on 2028-02-29, do ship early.", "Please ship on 2028-02-29, do not ship early. Check with me first.", "Please ship by 2028-02-29, do not ship early." })
    {
        try { await client.TranslateAsync(source,"zh",CancellationToken.None,false); throw new Exception("Wrong local instruction"); }
        catch(ModelNotReadyException) { }
    }
});
await Check("Chinese request hides date values and restores date with the shipping refusal", async () =>
{
    int calls = 0;
    using var client = new OllamaClient(new Settings(), new MockHandler(async request =>
    {
        calls++;
        string body = await request.Content!.ReadAsStringAsync();
        Equal(false, body.Contains("2028-02-29"));
        using var json = JsonDocument.Parse(body);
        string user = json.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!;
        Equal("Please ship on [ZXQDATE0Z], do not ship early. Confirm first.", user);
        return Reply("{\"translation\":\"请在[ZXQDATE0Z]发货，不要提前发货。请先确认。\"}");
    }));
    Equal("请在2028-02-29发货，不要提前发货。请先确认。", await client.TranslateAsync("Please ship on 2028-02-29, do not ship early. Confirm first.", false, CancellationToken.None));
    Equal(1,calls);
});
await Check("Chinese numeral dates and omitted day suffix are exact local translations", async () =>
{
    using var client = new OllamaClient(new Settings(), new MockHandler(_ => throw new Exception("Unexpected model request")));
    foreach (var pair in new[] {
        ("二〇二六年九月二十九日", "2026-09-29"), ("二零二六年九月二十九号", "2026-09-29"),
        ("二千零二十六年九月二十九", "2026-09-29"), ("十月二十七", "Oct 27"), ("9月10", "Sep 10"),
        ("十二月三十一号", "Dec 31"), ("二〇二八年二月二十九日", "2028-02-29"), ("2026年9月29日", "2026-09-29") })
        Equal(pair.Item2, await client.TranslateAsync(pair.Item1, true, CancellationToken.None));
});
await Check("invalid and ambiguous date numerals fail instead of guessing", () => Sync(() =>
{
    foreach (string source in new[] { "二〇二六年二月二十九日", "十三月十日", "九月三十一", "十十月二日", "2026年0月1日" })
        Reject(() => new ProtectedText(source, true));
}));
await Check("dates embedded in prose stay whole; counts are not dates", () => Sync(() =>
{
    var p = new ProtectedText("请在九月十号发货，十月二十七到货", true);
    Equal(2, p.ProtectedCount);
    Equal("请在Sep 10发货，Oct 27到货", p.Restore(p.Masked));
    Equal<string?>(null, p.StandaloneDate);
    foreach (string source in new[] { "9月10个订单", "九月十件货", "这个月二十天", "一块蛋糕、这个模块、三个单元" })
    {
        var text = new ProtectedText(source, true);
        Equal(false, text.ProtectedMap.Keys.Any(x => x.Contains("DATE")));
        Equal(source, text.Restore(text.Masked));
    }
}));
await Check("Chinese currency amounts preserve exact numeric value as whole facts", () => Sync(() =>
{
    foreach (var pair in new[] {
        ("八百八十八人民币", "CNY 888"), ("一千零二十美元", "USD 1020"), ("三万零五十日元", "JPY 30050"),
        ("一亿零三万零五人民币", "CNY 100030005"), ("两百点五美金", "USD 200.5"), ("一百零二欧元", "EUR 102") })
    {
        var p = new ProtectedText(pair.Item1, true);
        Equal(1, p.ProtectedCount);
        Equal(pair.Item2, p.Restore(p.Masked));
    }
    Reject(() => new ProtectedText("一百二人民币", true));
    Reject(() => new ProtectedText("一万二美元", true));
}));
await Check("Chinese classifiers and longer words never become money", () => Sync(() =>
{
    foreach (string source in new[] { "一块蛋糕", "三元组", "十元件", "1块蛋糕", "100元件", "两个单元", "模块" })
    {
        var p = new ProtectedText(source, true);
        Equal(source, p.Restore(p.Masked));
        Equal(false, p.ProtectedMap.Values.Any(x => x.StartsWith("CNY")));
    }
}));
await Check("new Chinese amount, missing fact and duplicate fact are rejected", () => Sync(() =>
{
    var p = new ProtectedText("八百八十八人民币", true);
    string key = p.ProtectedMap.Keys.Single();
    Reject(() => p.Restore("No amount"));
    Reject(() => p.Restore(key + key));
    Reject(() => p.Restore(key + " 加一百美元"));
    Equal("CNY 888", p.Restore(key));
}));
await Check("reverse direction retains Chinese amount and date spelling", () => Sync(() =>
{
    foreach (string source in new[] { "八百八十八人民币", "二〇二六年九月二十九日" })
    {
        var p = new ProtectedText(source, false);
        Equal(source, p.Restore(p.Masked));
    }
}));
await Check("reassurance exact matches add no shipment promise", async () =>
{
    using var client = new OllamaClient(new Settings(), new MockHandler(_ => throw new Exception("Unexpected model request")));
    Equal("You can rest assured.", await client.TranslateAsync("你可以放心", true, CancellationToken.None));
    Equal("You can rest assured about tomorrow.", await client.TranslateAsync("明天，你可以放心", true, CancellationToken.None));
    Equal("It will arrive tomorrow, so you can rest assured.", await client.TranslateAsync("明天就到了，你可以放心", true, CancellationToken.None));
});
await Check("reassurance negation and longer sentences do not hit phrase dictionary", async () =>
{
    int calls = 0;
    using var client = new OllamaClient(new Settings(), new MockHandler(_ => { calls++; return Task.FromResult(Reply("I am still worried.")); }));
    foreach (string source in new[] { "我不放心", "你不可以放心", "明天，你可以放心，但我不能保证到货", "你可以放心，我已核对地址" })
        await client.TranslateAsync(source, true, CancellationToken.None);
    Equal(4, calls);
});
await Check("colon prefix and body are required in one stateless contextual request", async () =>
{
    int calls = 0;
    using var client = new OllamaClient(new Settings(), new MockHandler(async request =>
    {
        calls++;
        using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
        var root = json.RootElement;
        Equal(2, root.GetProperty("messages").GetArrayLength());
        Equal(2, root.GetProperty("format").GetProperty("required").GetArrayLength());
        string readableInput = root.GetProperty("messages")[1].GetProperty("content").GetString()!;
        Equal(true, readableInput.Contains("接下来测试")); // The model must see Chinese, not literal \\u escapes.
        using var input = JsonDocument.Parse(readableInput);
        Equal("接下来测试一段稍微长一点的东西", input.RootElement.GetProperty("prefix").GetString());
        Equal("我不知道为什么。", input.RootElement.GetProperty("body").GetString());
        return Reply(JsonSerializer.Serialize(new { prefix = "Next, let's test something a little longer", translation = "I don't know why." }));
    }));
    Equal("Next, let's test something a little longer: I don't know why.", await client.TranslateAsync("接下来测试一段稍微长一点的东西：我不知道为什么。", true, CancellationToken.None));
    Equal(1, calls);
});
await Check("missing, empty or punctuation-only prefix fails rather than silently dropping it", async () =>
{
    foreach (string content in new[] { "{\"translation\":\"Hello\"}", "{\"prefix\":\"\",\"translation\":\"Hello\"}", "{\"prefix\":\"：\",\"translation\":\"Hello\"}", "Hello" })
    {
        int calls = 0;
        using var client = new OllamaClient(new Settings(), new MockHandler(_ => { calls++; return Task.FromResult(Reply(content)); }));
        await RejectAsync(() => client.TranslateAsync("测试：你好", true, CancellationToken.None));
        Equal(2, calls);
    }
});
await Check("prefix repair can recover; no extra translation request for the body", async () =>
{
    int calls = 0;
    using var client = new OllamaClient(new Settings(), new MockHandler(_ => Task.FromResult(Reply(++calls == 1 ? "{\"translation\":\"Hello\"}" : "{\"prefix\":\"Test\",\"translation\":\"Hello\"}"))));
    Equal("Test: Hello", await client.TranslateAsync("测试：你好", true, CancellationToken.None));
    Equal(2, calls);
});
await Check("URL and clock colon are not split as a label", async () =>
{
    using var client = new OllamaClient(new Settings(), new MockHandler(async request =>
    {
        using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
        Equal(1, json.RootElement.GetProperty("format").GetProperty("required").GetArrayLength());
        return Reply("Hello");
    }));
    Equal("Hello", await client.TranslateAsync("https://example.com", true, CancellationToken.None));
    // Clock numbers are protected; asserting the request shape occurs before the expected missing-fact failure.
    await RejectAsync(() => client.TranslateAsync("12:30", true, CancellationToken.None));
});
await Check("short tokens are stable and cannot collide with literal source tokens", () => Sync(() =>
{
    var first = new ProtectedText("100块钱", true);
    var second = new ProtectedText("100块钱", true);
    Equal(first.Masked, second.Masked);
    var collision = new ProtectedText(first.Masked + "是标签，100块钱是价格", true);
    Equal(false, collision.ProtectedMap.Keys.Any(first.Masked.Contains));
    Equal(first.Masked + "是标签，CNY 100是价格", collision.Restore(collision.Masked));
}));
await Check("English schema excludes raw JSON delimiters and Chinese while allowing tokens", async () =>
{
    using var client = new OllamaClient(new Settings(), new MockHandler(async request =>
    {
        using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
        string pattern = json.RootElement.GetProperty("format").GetProperty("properties").GetProperty("translation").GetProperty("pattern").GetString()!;
        Equal(true, System.Text.RegularExpressions.Regex.IsMatch("Hello [ZXQ0Z].", pattern));
        foreach(string invalid in new[]{"你好", "hello\"},\"body\":\"bad", "hello\\world", "hello\nworld"})
            Equal(false, System.Text.RegularExpressions.Regex.IsMatch(invalid, pattern));
        return Reply("Hello");
    }));
    Equal("Hello", await client.TranslateAsync("你好", true, CancellationToken.None));
});
Console.WriteLine($"{passed} PASS / {failed} FAIL / 0 SKIP");
Environment.ExitCode = failed == 0 ? 0 : 1;

static HttpResponseMessage Reply(string content) => new(HttpStatusCode.OK)
{ Content = new StringContent(JsonSerializer.Serialize(new { done = true, message = new { content } })) };

static async Task LiveLanguages()
{
    string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceTranslate", "settings.json");
    var settings = JsonSerializer.Deserialize<Settings>(await File.ReadAllTextAsync(path)) ?? throw new InvalidDataException("Missing settings");
    settings.Terms = Terminology.Parse("fr\t滚珠轴承\troulement à billes");
    using var client = new OllamaClient(settings);
    int failures = 0;
    foreach (string language in new[] { "en", "zh", "fr", "tr", "th", "ja", "ru", "es", "ko" })
    {
        using var ct = new CancellationTokenSource(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        try
        {
            string source = language == "zh" ? "Please ship tomorrow, but do not ship early." : language == "fr" ? "请明天发出滚珠轴承，但不要提前发货。" : "请明天发货，但不要提前发货。";
            string result = await client.TranslateAsync(source, language, ct.Token);
            Console.WriteLine(JsonSerializer.Serialize(new {language, status="RETURNED", result}));
        }
        catch (Exception e) { failures++; Console.WriteLine($"FAIL {language} {e.GetType().Name}: {e.Message}"); }
    }
    Console.WriteLine($"{9-failures} RETURNED / {failures} FAIL / 0 SKIP; human language review required.");
    Environment.ExitCode = failures == 0 ? 0 : 1;
}
static async Task LiveFeedback(string selected = "")
{
    string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceTranslate", "settings.json");
    var settings = JsonSerializer.Deserialize<Settings>(await File.ReadAllTextAsync(path)) ?? throw new InvalidDataException("Missing settings");
    settings.Validate();
    Console.WriteLine($"Model={settings.Model}; Build={settings.BuildStamp}");
    settings.Log = line => { if (line.StartsWith("MODEL retry") || line.StartsWith("LOCAL_")) Console.WriteLine(line); };
    using var client = new OllamaClient(settings, selected.Length > 0 ? new FixtureTraceHandler() : null);
    string[] cases = [
        "二〇二六年九月二十九日", "十月二十七", "9月10", "你可以放心", "明天，你可以放心", "明天就到了，你可以放心",
        "八百八十八人民币怎么可能转换成778美金呢？你以为是日元吗，欧元也不是这么点钱才对啊，你是不是数学不好",
        "接下来测试一段稍微长一点的东西：我给他100块钱，然后他还给我50美金。我不知道是为什么，反正最后，我就只剩下20日元了",
        "我不放心，而且我不能保证明天到货。", "你可以放心，我已经核对过地址了，但我不能保证明天到货。",
        "Tomorrow, you can放心, I have chosen the fastest logistics",
        "以下只是一个例子，不是承诺：我可能在十月二十七发货，但还没有确定。",
        "那我就拭目以待吧", "Please ship on 2028-02-29, do not ship early."
    ];
    int failures = 0;
    var selectedIds = selected.Length == 0 ? [] : selected.Split(',').Select(int.Parse).ToHashSet();
    int completed = 0;
    for (int i = 0; i < cases.Length; i++)
    {
        if (selectedIds.Count > 0 && !selectedIds.Contains(i + 1)) continue;
        completed++;
        using var ct = new CancellationTokenSource(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        var watch = Stopwatch.StartNew();
        try { Console.WriteLine(JsonSerializer.Serialize(new { id = i + 1, status = "RETURNED", result = await client.TranslateAsync(cases[i], i != 13, ct.Token), elapsed_ms = watch.ElapsedMilliseconds })); }
        catch (Exception e) { failures++; Console.WriteLine(JsonSerializer.Serialize(new { id = i + 1, status = "FAIL", error = e.GetType().Name, message = e.Message, elapsed_ms = watch.ElapsedMilliseconds })); }
    }
    Console.WriteLine($"Live: {completed - failures} RETURNED / {failures} FAIL / 0 SKIP; semantic review required.");
    Environment.ExitCode = failures == 0 ? 0 : 1;
}
sealed class MockHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request);
}
sealed class FakeStartupStore : IStartupStore
{
    public string? Command;
    public int Writes;
    public bool Fail;
    public string? Read() => Command;
    public void Write(string value) { if (Fail) throw new IOException("fake failure"); Command=value; Writes++; }
    public void Remove() { if (Fail) throw new IOException("fake failure"); Command=null; }
}
// Opt-in trace only for the fixed fixtures above, never real desktop/private input.
sealed class FixtureTraceHandler : DelegatingHandler
{
    public FixtureTraceHandler() : base(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var response = await base.SendAsync(request, ct);
        try
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (json.RootElement.TryGetProperty("message", out var message))
                Console.WriteLine("FIXTURE_RAW " + message.GetProperty("content").GetString());
            return response;
        }
        catch { response.Dispose(); throw; }
    }
}
