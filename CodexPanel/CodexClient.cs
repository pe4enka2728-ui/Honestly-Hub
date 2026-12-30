using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace VpnZapretSwitch;

internal sealed record Profile(string Id, string Home)
{
    internal static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HonestlyTUN","CodexHomes");
    internal static Profile Default => new("default", Environment.GetEnvironmentVariable("CODEX_HOME") is {Length: > 0} home ?
        Path.GetFullPath(home) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"));
    internal static IEnumerable<Profile> All()
    {
        yield return Default;
        if (!Directory.Exists(Root)) yield break;
        foreach (var dir in new DirectoryInfo(Root).EnumerateDirectories().OrderBy(d => d.CreationTimeUtc))
            if (Guid.TryParseExact(dir.Name,"N",out _) && !dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                yield return new(dir.Name,dir.FullName);
    }
    internal static Profile Create()
    {
        string id=Guid.NewGuid().ToString("N");
        return new(id, Directory.CreateDirectory(Path.Combine(Root,id)).FullName);
    }
}

internal sealed record Snapshot(string? Email, string? Plan, CodexUsage Usage);
internal static class CodexClient
{
    internal static string? CustomCli;
    internal static string? CustomDesktop;
    static string Cli()
    {
        if (File.Exists(CustomCli)) return CustomCli;
        var bin = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAI","Codex","bin"));
        if (bin.Exists)
            foreach(var dir in bin.EnumerateDirectories().OrderByDescending(x=>x.LastWriteTimeUtc))
            {
                string exe=Path.Combine(dir.FullName,"codex.exe");
                if(File.Exists(exe)) return exe;
            }
        throw new FileNotFoundException("Укажите codex.exe кнопкой «Путь к CLI».");
    }

    static ProcessStartInfo StartInfo(Profile p, string exe)
    {
        Directory.CreateDirectory(p.Home);
        var info = new ProcessStartInfo(exe) { UseShellExecute=false, WorkingDirectory=p.Home };
        info.Environment["CODEX_HOME"]=p.Home;
        return info;
    }

    internal static void OpenCli(Profile profile, string projectFolder)
    {
        if (!Directory.Exists(projectFolder))
            throw new ApplicationException("Папка проекта недоступна. Выберите другую папку.");

        var start = StartInfo(profile, Cli());
        start.WorkingDirectory = projectFolder;
        start.CreateNoWindow = false;
        // Keep the selected ChatGPT login independent of API keys inherited from the desktop.
        foreach (string key in new[] { "OPENAI_API_KEY", "CODEX_API_KEY", "OPENAI_BASE_URL" })
            start.Environment.Remove(key);
        start.ArgumentList.Add("--cd");
        start.ArgumentList.Add(projectFolder);
        using var session = Process.Start(start) ?? throw new IOException("Не удалось открыть терминал Codex.");
    }

    internal static void Open(Profile p)
    {
        var packages = new Windows.Management.Deployment.PackageManager();
        string? desktop=CustomDesktop;
        if(!File.Exists(desktop))
        {
            desktop=packages.FindPackagesForUser(string.Empty)
                .Where(x=>x.Id.FamilyName=="OpenAI.Codex_2p2nqsd0c76g0")
                .SelectMany(x=>new[]{"ChatGPT.exe","Codex.exe"}.Select(file=>Path.Combine(x.InstalledLocation.Path,"app",file)))
                .FirstOrDefault(File.Exists);
        }
        if(string.IsNullOrEmpty(desktop)) throw new FileNotFoundException("Укажите приложение кнопкой «Путь к клиенту».");
        foreach(var name in new[]{"ChatGPT","Codex"})
        foreach(var proc in Process.GetProcessesByName(name))
        {
            using(proc)
            try
            {
                if(!proc.HasExited && (proc.MainWindowHandle!=IntPtr.Zero ||
                    string.Equals(proc.MainModule?.FileName,desktop,StringComparison.OrdinalIgnoreCase)))
                    throw new ApplicationException("Закройте настольный Codex, включая значок в трее, и повторите.");
            }
            catch(System.ComponentModel.Win32Exception) { }
            catch(InvalidOperationException) { }
        }
        using var child=Process.Start(StartInfo(p,desktop)) ?? throw new IOException();
    }

    internal static async Task StartWindow(Profile profile, CancellationToken stop)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(75));
        string folder = Directory.CreateTempSubdirectory("HonestlyCodex-").FullName;
        try
        {
            var start = StartInfo(profile, Cli());
            start.WorkingDirectory = folder;
            start.CreateNoWindow = true;
            start.RedirectStandardInput = start.RedirectStandardOutput = start.RedirectStandardError = true;
            foreach (var key in new[] { "OPENAI_API_KEY", "CODEX_API_KEY", "OPENAI_BASE_URL" })
                start.Environment.Remove(key);
            foreach (var arg in new[] { "exec", "--ephemeral", "--skip-git-repo-check",
                "--ignore-user-config", "--sandbox", "read-only", "-c", "model_reasoning_effort=\"low\"",
                "Reply with OK only. Do not use any tools." })
                start.ArgumentList.Add(arg);
            using var child = Process.Start(start) ?? throw new IOException();
            try
            {
                child.StandardInput.Close();
                child.BeginOutputReadLine();
                child.BeginErrorReadLine();
                await child.WaitForExitAsync(timeout.Token);
                if (child.ExitCode != 0) throw new ApplicationException("CLI не подтвердил запрос. Проверьте лимиты.");
            }
            finally
            {
                if (!child.HasExited) child.Kill(entireProcessTree: true);
            }
        }
        finally
        {
            try { Directory.Delete(folder, recursive:false); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static async Task<Snapshot> Read(Profile p, bool login, CancellationToken stop, bool identityOnly = false)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop);
        deadline.CancelAfter(TimeSpan.FromSeconds(login ? 240 : 25));
        var ct=deadline.Token;
        var start=StartInfo(p,Cli());
        start.ArgumentList.Add("app-server");
        start.CreateNoWindow=true;
        start.RedirectStandardInput=start.RedirectStandardOutput=start.RedirectStandardError=true;
        start.StandardInputEncoding=new UTF8Encoding(false);
        start.StandardOutputEncoding=Encoding.UTF8;
        using var child=Process.Start(start) ?? throw new IOException();
        child.BeginErrorReadLine();
        try
        {
            async Task Send(object msg) => await child.StandardInput.WriteLineAsync(JsonSerializer.Serialize(msg).AsMemory(),ct);
            async Task<JsonElement> Wait(int id,string? loginId=null)
            {
                while(true)
                {
                    var line=await child.StandardOutput.ReadLineAsync(ct) ?? throw new IOException();
                    if(string.IsNullOrWhiteSpace(line)) continue;
                    using var doc=JsonDocument.Parse(line);
                    var root=doc.RootElement;
                    if(loginId!=null)
                    {
                        if(Text(root,"method")!="account/login/completed" || !root.TryGetProperty("params",out var args) ||
                           Text(args,"loginId")!=loginId) continue;
                        if(!args.GetProperty("success").GetBoolean()) throw new ApplicationException("Вход не завершён.");
                        return default;
                    }
                    if(!root.TryGetProperty("id",out var num)||num.ValueKind!=JsonValueKind.Number||!num.TryGetInt32(out int n)||n!=id) continue;
                    if(root.TryGetProperty("error",out _)) throw new ApplicationException(id==4 ? "Лимиты временно недоступны." : "Обновите Codex CLI или повторите вход.");
                    return root.GetProperty("result").Clone();
                }
            }
            await Send(new {id=1,method="initialize",@params=new {clientInfo=new {name="honestly_tun",title="Honestly TUN",version="2.8.8"}}});
            await Wait(1);
            await Send(new {method="initialized"});
            if(login)
            {
                await Send(new {id=2,method="account/login/start",@params=new {type="chatgpt"}});
                var result=await Wait(2);
                var loginId=Text(result,"loginId") ?? throw new IOException();
                if(!Uri.TryCreate(Text(result,"authUrl"),UriKind.Absolute,out var url) || url.Scheme!="https" ||
                    url.Host!="auth.openai.com" || !url.IsDefaultPort || url.UserInfo.Length!=0) throw new ApplicationException("Неожиданный адрес входа. Обновите Codex CLI.");
                using var browser=Process.Start(new ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true});
                await Wait(0,loginId);
            }
            await Send(new {id=3,method="account/read",@params=new {refreshToken=false}});
            var account=(await Wait(3)).GetProperty("account");
            if(Text(account,"type")!="chatgpt") return new(null,null,new([],DateTimeOffset.Now,"Войдите через ChatGPT"));
            string? email=Text(account,"email"), plan=Text(account,"planType");
            if (identityOnly) return new(email,plan,new([],DateTimeOffset.Now));
            try
            {
                await Send(new {id=4,method="account/rateLimits/read",@params=new {}});
                var limits=CodexLimits.Parse(await Wait(4));
                return new(email,plan,new(limits,DateTimeOffset.Now,limits.Count==0 ? "Codex не вернул лимиты" : null));
            }
            catch(ApplicationException e){return new(email,plan,new([],DateTimeOffset.Now,e.Message));}
        }
        finally
        {
            try { child.StandardInput.Close(); if(!child.WaitForExit(300)) child.Kill(); }
            catch(Exception e) when(e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        }
    }
    static string? Text(JsonElement obj,string key) => obj.ValueKind==JsonValueKind.Object && obj.TryGetProperty(key,out var v)
        && v.ValueKind==JsonValueKind.String ? v.GetString() : null;
}
