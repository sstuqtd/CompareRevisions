using System.Diagnostics;
using System.Text;

namespace CompareRevisions.Checks;

/// <summary>Private file:// fixture. No remote checkout or user working copy is touched.</summary>
public sealed class Fixture : IDisposable
{
    private readonly DirectoryInfo _base = Directory.CreateTempSubdirectory("CR-fixture-");
    public string Base => _base.FullName;
    public string Wc => Path.Combine(Base, "DemoProject");
    public string Url => new Uri(Path.Combine(Base, "repo")).AbsoluteUri;
    public const string ChinesePath = "Assets/美术 #1/场景 a@2%#x.txt";
    public const string Localized = "Assets/语言_言語_언어/café_Москва_東京_서울.txt";
    public const string Greeting = "你好 · Hello · 日本語 · 한국어 · Español · Привет";
    public const string Code = "Assets/Scripts/RewardPanel.cs";
    public const string Binary = "Assets/Images/badge.bin";
    public const string Old = "Assets/Legacy/old.txt";
    public const string Added = "Assets/Scripts/PayService.cs";
    public const string Blank = "Assets/Config/locale.txt";
    public const string Eol = "Assets/Config/mode.ini";
    public const string Prop = "Assets/Config/sounds.ini";

    public void Create()
    {
        Run(Base, "svnadmin", "create", Path.Combine(Base, "repo"));
        Run(Base, "svn", "checkout", "-q", Url, Wc);
        Write(Code, CodeText(false));
        Write(Binary, new byte[] { 0, 1, 2, 3, 4, 5, 6, 255, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29 });
        Write(Eol, "mode = auto\r\nvolume = 3   \r\n");
        Write(Prop, "audio=on\n");
        Write(Blank, "Test = 中文\n\nbuild: 123\n");
        Write(ChinesePath, "签到奖励\n领取\n");
        Write(Localized,"Hello\n");
        Write("Library/cache/export.tmp", "abc");
        Write("Assets/Config/game.json.meta", "old guid");
        Write("Assets/Scripts/Local-only.cs", "private");
        Write(Old, "retired\n");
        Write("Assets/Config/fixed.txt", "unchanged");
        Write("=sample.txt", "before");
        Write("Assets/Config/zero.txt", "");
        Write("Assets/Config/items.csv", "name,amount\ncoin,100\n");
        Commit("初始化客户端目录与配置", "wei.lin");
        Svn("update", "-q");
        Write("README.md", "Demo files for integration testing");
        Commit("补充本地开发说明", "mei.chen");
        Write(Code, CodeText(true));
        Write(Added, "namespace Game;\npublic sealed class PayService { }\n");
        Write("Assets/Config/items.csv", "name,amount\ncoin,200\ngem,10\n");
        Write("Assets/Config/zero.txt", "start\n");
        Commit("修复奖励面板重复领取，补充商品配置", "kai.zhou");
        Svn("update", "-q");
        Svn("delete", "Assets/Legacy");
        Write(Eol, "mode = auto\nvolume = 3\n");
        Write(Blank, "test=中文\nbuild: 567\n");
        Write(ChinesePath, "连续签到奖励\n立即领取\n");
        Write(Localized,Greeting+"\n");
        Write("Library/cache/export.tmp", "changed");
        Write("Assets/Config/game.json.meta", "new guid");
        Write("Assets/Scripts/Local-only.cs", "private changed");
        Write("=sample.txt", "after");
        Svn("propset", "review:flag", "yes", Prop);
        Commit("调整活动文案，移除旧版配置\n" + Greeting, "mei.chen");
        Write(Binary, new byte[] { 0, 1, 2, 3, 255, 5, 6, 254, 16, 17, 18, 19, 20, 21, 22, 23, 44, 25, 26, 27, 28, 29 });
        Write("Assets/Images/banner.dat", new byte[] { 3, 1, 0, 2, 3 });
        Commit("更新大厅图标和活动资源", "wei.lin");
        Svn("update", "-q");
    }

    public void CreateCopy()
    {
        Svn("copy", "Assets", "Branch");
        Write("Branch/Config/items.csv", "new\n");
        Commit("创建独立分支", "kai.zhou");
        Svn("update", "-q");
    }

    private static string CodeText(bool after) => after ?
        """
        namespace Game.UI;

        public sealed class RewardPanel
        {
            private bool claimed;

            public void Claim(int amount)
            {
                if (claimed || amount <= 0)
                    return;

                claimed = true;
                Wallet.Add(amount);
                Refresh();
            }

            public void Reset()
            {
                claimed = false;
            }
        }
        """ :
        """
        namespace Game.UI;

        public sealed class RewardPanel
        {
            public void Claim(int amount)
            {
                if (amount < 0)
                    return;

                Wallet.Add(amount);
                Refresh();
            }
        }
        """;

    public void Write(string path, string content) => Write(path, Encoding.UTF8.GetBytes(content));
    public void Write(string path, byte[] content)
    {
        var file = Path.Combine(Wc, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, content);
    }

    public void Commit(string message, string user)
    {
        Svn("add", "--force", "-q", ".");
        string file = Path.Combine(Base, "message.txt");
        File.WriteAllText(file, message, new UTF8Encoding(false));
        Svn("commit", "-q", "--encoding", "UTF-8", "-F", file, "--username", user);
    }
    public void Svn(params string[] args) => Run(Wc, "svn", args);
    private static void Run(string dir, string program, params string[] args)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir,
            RedirectStandardError = true, RedirectStandardOutput = true
        };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException(program + " " + string.Join(' ', args) +
            "\n" + stdout.Result + "\n" + stderr.Result);
    }

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(Base, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        _base.Delete(true);
    }
}
