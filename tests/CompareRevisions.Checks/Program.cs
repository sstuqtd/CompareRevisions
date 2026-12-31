using System.Text;
using System.Text.Json;
using CompareRevisions.Core;
using static CompareRevisions.Checks.Fixture;

namespace CompareRevisions.Checks;

internal static partial class Program
{
    private static int _assertions;
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("FAILED: " + name);
        Console.WriteLine($"ok {++_assertions}: {name}");
    }
    private static async Task Fails<T>(Func<Task> action, string label) where T : Exception
    {
        try { await action(); }
        catch (T) { Check(true, label); return; }
        throw new Exception("Expected " + typeof(T).Name + ": " + label);
    }

    private static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Strings.Select("zh-CN");
        var zh=Strings.Current;
        Strings.Select("en-US");
        Check(zh.Keys.Order().SequenceEqual(Strings.Current.Keys.Order()) && zh.Count>200,"localization keys match");
        Check(zh.All(p=>System.Text.CompositeFormat.Parse(p.Value).MinimumArgumentCount==
            System.Text.CompositeFormat.Parse(Strings.Current[p.Key]).MinimumArgumentCount),"localization parameters match");
        Strings.Select("zh-CN");
        using var fixture = new Fixture();
        CheckLanguagePacks(fixture.Base);
        foreach (var code in Strings.Languages)
        {
            Strings.Select(code);
            Check(zh.Keys.Order().SequenceEqual(Strings.Current.Keys.Order()) &&
                zh.All(p=>System.Text.CompositeFormat.Parse(p.Value).MinimumArgumentCount==
                System.Text.CompositeFormat.Parse(Strings.Current[p.Key]).MinimumArgumentCount)
                && Strings.T("CsvHeader").Split(',').Length==12, "catalog "+code);
        }
        Check(Strings.Resolve(new System.Globalization.CultureInfo("zh-HK"))=="zh-TW" &&
              Strings.Resolve(new System.Globalization.CultureInfo("fr-CA"))=="fr-FR","regional defaults");
        Strings.Select("zh-CN");
        TestLocal(fixture.Base);
        fixture.Create();
        var svn = new SvnClient();
        using var cache = new RevisionCache(svn);
        var compare = new ComparisonService(svn, cache);
        var repo = await svn.OpenAsync(fixture.Wc);
        Check(repo.Head == 5 && repo.IsDirectory, "resolve working copy and HEAD");
        Check(repo == await svn.OpenAsync(fixture.Url), "URL and WC agree");
        var head = await svn.LogAsync(repo, count: 2);
        Check(head.Entries.Count == 2 && head.Entries[0].Revision == 5 && head.NextRevision == 3, "paged log");
        Check(head.Entries[0].Message == "更新大厅图标和活动资源" && head.Entries[0].Author == "wei.lin", "UTF-8 log");
        Check(head.Entries[1].Message.Contains(Greeting),"multilingual SVN log");
        var next = await svn.LogAsync(repo, head.NextRevision);
        Check(next.Entries.Select(x => x.Revision).SequenceEqual([3L, 2L, 1L]), "no page overlap");
        var cn = await svn.OpenAsync(Path.Combine(fixture.Wc, "Assets", "美术 #1"));
        var cnUrl = await svn.OpenAsync(fixture.Url + "/Assets/美术 #1");
        Check(cn.Url == cnUrl.Url, "non-ASCII directory in both path and URL");
        var defaults = CompareOptions.Default;
        var report = await compare.CompareAsync(repo, 2, 5, defaults);
        static ComparisonRow Get(ComparisonReport source, string path) => source.Rows.Single(x => x.Path == path);
        Check(report.ErrorCount == 0, "no SVN read errors");
        Check(Get(report, Binary).FirstDifference == 4, "binary first offset");
        Check(Get(report, Eol).Kind == ResultKind.Modified, "exact binary includes EOL and space changes");
        Check(Get(report, Added).Kind == ResultKind.Added, "added file");
        Check(Get(report, Old).Kind == ResultKind.Deleted, "file under deleted directory");
        Check(report.ExpandSelected([Get(report,"Assets/Legacy")]).Length==0, "deleted directories are excluded from export");
        Check(Get(report, Prop).Kind == ResultKind.Properties, "properties only");
        Check(Get(report, ChinesePath).Kind == ResultKind.Modified, "Unicode with space + @ % #");
        Check(Get(report, Localized).Kind == ResultKind.Modified, "Chinese, Korean, Japanese, Latin and Cyrillic path");
        Strings.Select("en-US");
        Check(Get(report,Localized).Label=="Modified" && Get(report,Localized).Detail.StartsWith("First difference") &&
            Get(report,Added).Detail=="Only in r5","existing report localizes without running svn again");
        Strings.Select("zh-CN");
        Check(report.Rows.All(x => !x.Path.EndsWith("fixed.txt")), "unchanged entries omitted");
        var crc = await compare.CompareAsync(repo, 2, 5, defaults with { Mode = ComparisonMode.Crc32 });
        Check(Get(crc, Binary).CrcA != Get(crc, Binary).CrcB && Get(crc, Binary).CrcA.HasValue, "CRC on equal-length binaries");
        var rules = new RuleOptions(IgnoreEmptyLines:true, IgnoreWhitespace:true, IgnoreCase:true, ExcludeExpressions:@"^build:\s*\d+$");
        var options = new CompareOptions(ComparisonMode.Rules, new("Assets/Scripts/Local-*.cs", "Library", ".meta"), rules);
        var filtered = await compare.CompareAsync(repo, 2, 5, options);
        Check(filtered.Rows.Count(r => r.Kind == ResultKind.Ignored) == 3, "file / folder / suffix");
        Check(Get(filtered, Blank).Kind == ResultKind.Equal, "ignore case, whitespace, empty lines and custom regex");
        Check(Get(filtered, Eol).Kind == ResultKind.Equal, "line ending normalization");
        Check(Get(filtered, Code).Kind == ResultKind.Modified, "meaningful changes remain");
        Check(Get(filtered, Binary).FirstDifference == 4, "binary fallback in rules");
        Check(Get(filtered, Prop).Kind == ResultKind.Properties, "property changes not suppressed");
        var preview = new PreviewService(svn,cache);
        var codeView = await preview.LoadAsync(filtered, Get(filtered,Code),new(true,false));
        Check(codeView.Blocks.Length >= 2 && codeView.Lines.Any(x => x.TextA == null && x.TextB!.Contains("private bool")), "side-by-side inserted lines");
        var ruleView = await preview.LoadAsync(filtered, Get(filtered,Blank),new(true,false));
        var original = await preview.LoadAsync(filtered, Get(filtered,Blank),new(false,false));
        Check(ruleView.Blocks.Length == 0 && original.Blocks.Length > 0, "raw vs rules preview");
        var newFile = await preview.LoadAsync(filtered, Get(filtered,Added),new(false,false));
        Check(newFile.Lines.All(x => x.Changed && x.TextA == null) && newFile.Lines.Count > 0, "single-sided preview");
        var hex = await preview.LoadAsync(filtered, Get(filtered,Binary),new(false,false));
        Check(hex.IsHex && hex.Lines.Count == 2 && hex.Blocks.Length == 1, "hex preview");
        var props = await preview.LoadAsync(filtered, Get(filtered,Prop),new(false,false,PreviewMode.Properties));
        Check(props.Blocks.Length==1 && props.Lines[0].TextB=="review:flag = yes","preview property difference");
        Check((await svn.PropertiesAsync(filtered.Pair.B, Prop, default)).Contains("review:flag = yes"), "read properties");
        var reversed = await compare.CompareAsync(repo, 5, 2, defaults);
        Check(Get(reversed, Added).Kind == ResultKind.Deleted && Get(reversed, Old).Kind == ResultKind.Added, "A/B reversal");
        Check(reversed.ExpandSelected([Get(reversed,"Assets/Legacy")]).Select(x=>x.Path).SequenceEqual(["Assets/Legacy",Old]), "selected new directory includes descendants");
        var fileRepo = await svn.OpenAsync(Path.Combine(fixture.Wc, ChinesePath));
        var single = await compare.CompareAsync(fileRepo, 1, 5, defaults);
        Check(single.Rows.Count == 1 && single.Rows[0].Kind == ResultKind.Modified, "single-file history");
        var first = await compare.CompareAsync(cn, 0, 1, defaults);
        Check(first.Rows.Count == 1 && first.Rows[0].Kind == ResultKind.Added, "path created after r0");
        await Fails<ArgumentException>(() => compare.CompareAsync(repo, 5, 5, defaults), "reject same revisions");
        await Fails<ArgumentException>(() => svn.OpenAsync("https://demo:secret@localhost/repo"), "reject inline password");
        await Fails<OperationCanceledException>(() => compare.CompareAsync(repo, 1, 2, options, token:new(true)), "cancelled comparison");

        string exportRoot = Directory.CreateDirectory(Path.Combine(fixture.Base, "output")).FullName;
        var export = new ExportService(cache);
        await TestChangeFilters(compare,repo,report,export,exportRoot);
        var both = await export.ExportAsync(filtered, filtered.Rows, exportRoot, ExportMode.Both);
        string A(string path) => Path.Combine(both.Folder, "A_r2", path);
        string B(string path) => Path.Combine(both.Folder, "B_r5", path);
        Check(both.Items == filtered.ExportableCount && both.Items==filtered.DifferenceCount-2 && both.Files > both.Items, "export eligible differences only");
        Check(!File.Exists(A(Old)) && !File.Exists(B(Old)) && !Directory.Exists(A("Assets/Legacy")), "deleted file and directory absent from both sides");
        Check(!File.Exists(A(Added)) && File.Exists(B(Added)), "new files only in B");
        Check(File.ReadAllBytes(B(Binary)).SequenceEqual(File.ReadAllBytes(Path.Combine(fixture.Wc, Binary))), "export exactly preserves binary");
        Check(File.ReadAllText(B(ChinesePath)) == "连续签到奖励\n立即领取\n", "export Unicode paths");
        Check(File.ReadAllText(B(Localized)) == Greeting+"\n","multilingual filename and text preserved by export");
        Check(!File.Exists(B(Eol)) && !File.Exists(B("Assets/Config/game.json.meta")) && !File.Exists(B(Blank)), "no ignored/equivalent exports");
        Check(!File.Exists(Path.Combine(both.Folder, "deleted.txt")), "no deletion list");
        Check(File.ReadAllText(Path.Combine(both.Folder, "changes.csv")).Contains("'=sample.txt"), "CSV formula protection");
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(both.Folder, "manifest.json")));
        Check(manifest.RootElement.GetProperty("Entries").GetArrayLength() == both.Items, "manifest matches exported records");
        var selected = new[] { Get(filtered, Code), Get(filtered, Old), Get(filtered, Eol) };
        var only = await export.ExportAsync(filtered, selected, exportRoot, ExportMode.NewerSide);
        Check(only.Files == 1 && only.Items == 1 && both.Folder != only.Folder, "selected B only, unique folder");
        var oldOnly = await export.ExportAsync(filtered, selected, exportRoot, ExportMode.OlderSide);
        Check(oldOnly.Files==1 && !File.Exists(Path.Combine(oldOnly.Folder,"A_r2",Old)),"deleted files also omitted in A-only export");
        var csvOnly = await export.ExportAsync(filtered, selected, exportRoot, ExportMode.ManifestOnly);
        Check(csvOnly.Files == 0 && !Directory.EnumerateDirectories(csvOnly.Folder).Any(), "manifest-only export");
        foreach (var output in new[]{both,only,oldOnly,csvOnly})
        {
            string manifests=File.ReadAllText(Path.Combine(output.Folder,"changes.csv"))+File.ReadAllText(Path.Combine(output.Folder,"manifest.json"));
            Check(!manifests.Contains("Assets/Legacy") && !manifests.Contains("old.txt") && !manifests.Contains("\"Deleted\""),"no deleted path in CSV/JSON: "+output.Items);
        }
        int before=Directory.GetDirectories(exportRoot).Length;
        await Fails<ArgumentException>(()=>export.ExportAsync(filtered,[Get(filtered,Old)],exportRoot,ExportMode.Both),"reject a selection containing only deletions");
        Check(Directory.GetDirectories(exportRoot).Length==before,"no empty output for a deletion-only selection");
        Strings.Select("en-US");
        var english=await export.ExportAsync(filtered,filtered.Rows,exportRoot,ExportMode.ManifestOnly);
        var englishCsv=File.ReadAllText(Path.Combine(english.Folder,"changes.csv"));
        Check(englishCsv.StartsWith("Status,Type,Relative path,") && englishCsv.Contains(Localized) &&
            englishCsv.Contains("Modified") && !englishCsv.Contains(Old),"localized English CSV with untouched repository paths");
        Strings.Select("zh-CN");
        await Fails<OperationCanceledException>(() => export.ExportAsync(filtered, selected, exportRoot, ExportMode.Both, token:new(true)), "cancelled export");
        var unsafeRow = new ComparisonRow(new("../outside.txt",false,ChangeKind.Added), ResultKind.Added, "");
        await Fails<InvalidDataException>(() => export.ExportAsync(filtered with { Rows = [unsafeRow] }, [unsafeRow], exportRoot, ExportMode.Both), "block unsafe paths");
        Check(!Directory.EnumerateDirectories(exportRoot, "*.partial").Any(), "no partial directory on failure");
        fixture.CreateCopy();
        var branch = await svn.OpenAsync(Path.Combine(fixture.Wc, "Branch"));
        var branchResult = await compare.CompareAsync(branch, 5, 6, defaults);
        Check(branchResult.Pair.A.Url.EndsWith("/Assets") && branchResult.Rows.Count == 1 && branchResult.Rows[0].Path == "Config/items.csv",
            "follow copied path across revisions");
        const string mixed = "Assets/Config/fixed.txt";
        fixture.Write(mixed,"unchanged  ");
        fixture.Svn("propset","review:flag","true",mixed);
        fixture.Commit("同时修改内容与属性","qa");
        var latest=await svn.OpenAsync(fixture.Wc);
        var propsFilter=defaults with { Ignore=new(IgnoreProperties:true) };
        var binaryProps=await compare.CompareAsync(latest,6,7,propsFilter);
        Check(Get(binaryProps,mixed).Entry.PropertyChanged && Get(binaryProps,mixed).Kind==ResultKind.Modified,
            "properties-only filter preserves actual content changes");
        var normalized=await compare.CompareAsync(latest,6,7,propsFilter with {Mode=ComparisonMode.Rules});
        Check(Get(normalized,mixed).Kind==ResultKind.Ignored && Get(normalized,mixed).Detail=="变更类型 · 仅属性",
            "properties-only filter applies when rules make content equal");
        Console.WriteLine($"PASS: {_assertions} assertions.");
    }

    private static async Task TestChangeFilters(ComparisonService service, Repository repo, ComparisonReport original,
        ExportService export,string root)
    {
        var legacy=JsonSerializer.Deserialize<IgnoreOptions>("""{"Files":"file.txt","Directories":"Cache","Extensions":".bak","CaseSensitive":true}""");
        Check(legacy==new IgnoreOptions("file.txt","Cache",".bak",true) && legacy.Count==3,
            "legacy settings retain patterns and have no change filters enabled");
        ChangeKind[] kinds=[ChangeKind.Added,ChangeKind.Deleted,ChangeKind.Modified,ChangeKind.Properties];
        for (int mask=0;mask<16;mask++)
        {
            var filters=new IgnoreOptions(IgnoreAdded:(mask&1)!=0,IgnoreDeleted:(mask&2)!=0,
                IgnoreModified:(mask&4)!=0,IgnoreProperties:(mask&8)!=0);
            var matcher=new IgnoreMatcher(filters);
            var selected=kinds.Where((_,i)=>(mask & (1<<i))!=0).ToHashSet();
            Check(filters.Count==selected.Count && kinds.All(kind=>
                (matcher.Match(new("test.txt",false,kind))!=null)==selected.Contains(kind)) &&
                (matcher.Match(new(".",true,ChangeKind.Properties))!=null)==filters.IgnoreProperties,
                $"independent change filters, combination {mask}");
        }
        var all=new IgnoreOptions(IgnoreAdded:true,IgnoreDeleted:true,IgnoreModified:true,IgnoreProperties:true);
        var defaults=CompareOptions.Default;
        foreach (var mode in Enum.GetValues<ComparisonMode>())
        {
            var none=await service.CompareAsync(repo,2,5,defaults with {Mode=mode,Ignore=all});
            Check(none.Rows.Count==original.Rows.Count && none.Rows.All(x=>x.Kind==ResultKind.Ignored
                && x.LengthA==null && x.LengthB==null && !x.IsExportable) && none.DifferenceCount==0
                && none.ExportableCount==0 && none.ErrorCount==0,mode+" skips all requested changes");
        }
        var modifiedOnly=await service.CompareAsync(repo,2,5,defaults with {Ignore=new(Extensions:".meta",
            IgnoreAdded:true,IgnoreDeleted:true,IgnoreProperties:true)});
        var expected=original.Rows.Where(x=>x.Kind==ResultKind.Modified && !x.Path.EndsWith(".meta")).Select(x=>x.Path).ToArray();
        Check(modifiedOnly.Rows.Where(x=>x.IsDifference).Select(x=>x.Path).SequenceEqual(expected)
            && modifiedOnly.ExportableCount==expected.Length,"change filters combine with extension patterns");
        Check(modifiedOnly.Rows.Single(x=>x.Path==Old).Detail=="变更类型 · 删除"
            && modifiedOnly.Rows.Single(x=>x.Path=="Assets/Legacy").Kind==ResultKind.Ignored,
            "deleted directories and files have a translated reason");
        Strings.Select("en-US");
        Check(modifiedOnly.Rows.Single(x=>x.Path==Added).Detail=="Change type · Added",
            "existing change-filter reason relocalizes without a new comparison");
        Strings.Select("zh-CN");
        var bundle=await export.ExportAsync(modifiedOnly,modifiedOnly.Rows,root,ExportMode.Both);
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(bundle.Folder,"manifest.json")));
        var entries=doc.RootElement.GetProperty("Entries").EnumerateArray().Select(x=>x.GetProperty("Path").GetString());
        Check(entries.SequenceEqual(expected) && bundle.Files==2*expected.Length &&
            !File.ReadAllText(Path.Combine(bundle.Folder,"changes.csv")).Contains(Added)
            && !File.Exists(Path.Combine(bundle.Folder,"B_r5",Added)),"ignored categories absent from files and manifests");
        var reversed=await service.CompareAsync(repo,5,2,defaults with {Ignore=new(IgnoreAdded:true)});
        Check(reversed.Rows.Single(x=>x.Path==Old).Kind==ResultKind.Ignored &&
            reversed.Rows.Single(x=>x.Path==Added).Kind==ResultKind.Deleted &&
            reversed.ExpandSelected(reversed.Rows.Where(x=>x.Path=="Assets/Legacy")).Length==0,
            "added and deleted follow A to B after swapping, including added directories");
        var additions=await service.CompareAsync(repo,2,5,defaults with {Ignore=new(IgnoreModified:true,IgnoreProperties:true)});
        Check(additions.Rows.Where(x=>x.IsExportable).All(x=>x.Kind==ResultKind.Added) && additions.ExportableCount>0
            && additions.Rows.Any(x=>x.Kind==ResultKind.Deleted), "only additions export when modifications and properties are ignored");
    }

    private static void TestLocal(string folder)
    {
        var matcher = new IgnoreMatcher(new("**/Test?.cs\n/root.ini", "Cache\nAssets/**/Temp", "meta\n*.tmp\ntar.gz"));
        bool Match(string path) => matcher.Match(new(path,false, ChangeKind.Modified)) != null;
        Check(Match("Assets/TesT1.cs") && Match("Test_.cs") && !Match("Test12.cs"), "glob ? and **");
        Check(Match("root.ini") && !Match("sub/root.ini"), "anchored path");
        Check(Match("sub/Cache/x") && !Match("OtherCache/x") && Match("Assets/Sub/Temp/file"), "folder boundaries");
        Check(Match("x.META") && Match("x.tmp") && Match("a.tar.gz") && !Match("x.gz"), "multi extension");
        var precise = new IgnoreMatcher(new("Test.cs", CaseSensitive:true));
        Check(precise.Match(new("test.cs",false,ChangeKind.Added)) == null, "case sensitive filter");
        string a = Path.Combine(folder,"a"), b = Path.Combine(folder,"b");
        File.WriteAllText(a,"123456789");
        Check(ContentComparer.Crc(a,default) == 0xCBF43926, "CRC-32 check vector");
        File.WriteAllBytes(a, new byte[131072]);
        File.WriteAllBytes(b, new byte[131073]);
        Check(ContentComparer.FirstDifference(a,b,default)==131072, "binary length boundary");
        var text = new ContentComparer(CompareOptions.Default with {Mode=ComparisonMode.Rules});
        var p = new PathChange("a.txt",false,ChangeKind.Modified);
        File.WriteAllText(a,"中文\r\n第二行",Encoding.Unicode);
        File.WriteAllText(b,"中文\n第二行",Encoding.Unicode);
        Check(text.Compare(p,a,b).Kind==ResultKind.Equal, "UTF-16");
        File.WriteAllText(b,"中文\n第二行");
        Check(text.Compare(p,a,b).Kind==ResultKind.Modified, "BOM/encoding differences retained");
        File.WriteAllText(a,"中文\r\n第二行",Encoding.GetEncoding("GB18030"));
        File.WriteAllText(b,"中文\n第二行",Encoding.GetEncoding("GB18030"));
        Check(text.Compare(p,a,b).Kind==ResultKind.Equal, "GB18030");
        foreach (var (code,content) in new (int,string)[]{(932,"日本語"),(949,"안녕하세요"),(950,"繁體中文"),(1252,"Résumé"),(1251,"Москва")})
        {
            var codec=Encoding.GetEncoding(code);
            File.WriteAllText(a,content+"\r\n",codec);
            File.WriteAllText(b,content+"\n",codec);
            var comparer=new ContentComparer(CompareOptions.Default with {Mode=ComparisonMode.Rules,Rules=new(LegacyCodePage:code)});
            var detected=TextFiles.Identify(a,"file.txt",code);
            Check(detected?.Encoding.CodePage==code && TextFiles.Lines(a,detected,new TextRules(new()),default).Single().Value==content &&
                comparer.Compare(p,a,b).Kind==ResultKind.Equal,"legacy encoding "+code);
        }
    }
}
