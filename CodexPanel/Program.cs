using System.Security.Principal;

namespace VpnZapretSwitch;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        int queueIndex = Array.IndexOf(args, "--usage-queue");
        string? queue = null;
        if (queueIndex >= 0)
        {
            if (args.Length != queueIndex+2 || !Guid.TryParseExact(args[queueIndex+1],"N",out var queueId)) return 5;
            queue = queueId.ToString("N");
        }
        var launch = CliFromCard.Parse(args);
        if (args.Contains("--open-cli") && launch is null) return 5;
        using var id=WindowsIdentity.GetCurrent();
        if(new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator))
        {
            bool probe = args.Contains("--check-rights");
            if (!args.Contains("--limited"))
            {
                try { return StandardLaunch.Start(probe, launch, queue); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
                {
                    if (!probe) MessageBox.Show("Не удалось запустить панель с обычными правами. " + ex.Message,"Honestly TUN");
                    return 2;
                }
            }
            if (!probe) MessageBox.Show("Windows сохранила права администратора при запуске панели.","Honestly TUN");
            return 3;
        }
        if (args.Contains("--check-rights"))
        {
            int index=Array.IndexOf(args,"--check-rights");
            if (index+1 < args.Length && Guid.TryParseExact(args[index+1], "N", out var check) &&
                (launch == null || launch.Key == check.ToString("N")) &&
                args[index+1] is { } key &&
                EventWaitHandle.TryOpenExisting(@"Local\HonestlyCodex.Check." + key, out var ready))
                using (ready) ready.Set();
            return 0;
        }
        if (queue != null) return UsageQueue.Run(queue).GetAwaiter().GetResult();
        if (launch != null) return launch.Run();
        using var single=new Mutex(true,@"Local\HonestlyTUN.CodexProfiles",out bool first);
        if(!first){ MessageBox.Show("Окно Codex уже открыто.","Honestly TUN"); return 0; }
        AstraThemes.Load();
        using var form=new Form { Text="Codex · Honestly TUN", StartPosition=FormStartPosition.CenterScreen,
            BackColor=Astra.Background, ForeColor=Astra.Text, Font=new Font("Segoe UI",10),
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath), ClientSize=new Size(850,700),
            MinimumSize=new Size(620,480), Padding=new Padding(24), AutoScaleMode=AutoScaleMode.Dpi };
        var page=new CodexAccountsPage();
        form.Controls.Add(page);
        form.Shown+=(_,_)=>page.Start();
        Application.Run(form);
        return 0;
    }
}

internal sealed partial class CodexAccountsPage : Panel
{
    private readonly AstraCanvas canvas=new(){BackColor=Astra.Background};
    private readonly AstraFlowPanel actions=new(){WrapContents=true,Margin=Padding.Empty};
    private readonly AstraCanvas profiles=new(){BackColor=Astra.Background};
    private readonly Label state=Astra.Label("Остаток лимитов · обновление каждые 5 минут",10,Astra.Muted);
    private readonly Label message=Astra.Label("Для переключения закройте настольный Codex. Каждый профиль хранит свои настройки и историю.",10,Astra.Muted);
    private readonly Label empty=Astra.Label("Загрузка…",11,Astra.Muted);
    private sealed record Row(Profile Profile,AstraPanel Panel,Label Name, Label Detail,AstraFlowPanel Buttons,CodexUsageView Meter);
    private readonly List<Row> rows=[];
    private readonly System.Windows.Forms.Timer refresh=new(){Interval=15000};
    private readonly CancellationTokenSource stop=new();
    private readonly AstraButton cancel;
    private CancellationTokenSource? active;
    private DateTimeOffset next;
    private bool arranging;
    internal CodexAccountsPage()
    {
        Dock=DockStyle.Fill;
        canvas.Controls.Add(Astra.Label("Codex",23,style:FontStyle.Bold));
        message.AutoSize=state.AutoSize=false;
        canvas.Controls.AddRange([state,actions,message,profiles]);
        profiles.Controls.Add(empty);
        actions.Controls.Add(Button("Добавить аккаунт",175,async ()=>
        {
            var row=Add(Profile.Create());
            await LoadRows(row,true);
        },ButtonKind.Primary));
        actions.Controls.Add(Button("Обновить лимиты",172,()=>LoadRows()));
        actions.Controls.Add(Button("Запустить 5 ч",150,StartWindows,ButtonKind.Tinted));
        actions.Controls.Add(Button("Путь к CLI",112,()=>Choose(false),ButtonKind.Quiet));
        actions.Controls.Add(Button("Путь к клиенту",149,()=>Choose(true),ButtonKind.Quiet));
        cancel=new AstraButton {Text="Отмена",Height=36,Width=102,Visible=false};
        cancel.Click+=(_,_)=>active?.Cancel();
        actions.Controls.Add(cancel);
        Controls.Add(new AstraScrollHost(canvas,Astra.Background));
        canvas.SizeChanged+=(_,_)=>Arrange();
        DpiChangedAfterParent+=(_,_)=>Arrange();
        refresh.Tick+=async (_,_)=>{
            foreach(var r in rows) r.Meter.Invalidate();
            if(active==null && DateTimeOffset.Now>=next && FindForm()?.WindowState!=FormWindowState.Minimized) await LoadRows();
        };
    }
    internal async void Start()
    {
        try
        {
            foreach(var profile in Profile.All()) Add(profile);
            refresh.Start();
            await LoadRows();
        }
        catch(Exception ex){Notice(Explain(ex));}
    }
    private void Notice(string text){message.Text=text;Arrange();}
    private static string Explain(Exception ex)=>ex switch
    {
        ApplicationException or FileNotFoundException => ex.Message,
        OperationCanceledException => "Проверка отменена или истекло время ожидания.",
        UnauthorizedAccessException => "Нет доступа к папке Codex.",
        _=>"Не удалось связаться с Codex. Проверьте путь и версию клиента."
    };
    private Task Choose(bool desktop)
    {
        using var dialog=new OpenFileDialog{Filter=desktop?"Codex Desktop|ChatGPT.exe;Codex.exe":"Codex CLI|codex.exe",CheckFileExists=true};
        if(dialog.ShowDialog(this)!=DialogResult.OK) return Task.CompletedTask;
        if(desktop) CodexClient.CustomDesktop=dialog.FileName;
        else CodexClient.CustomCli=dialog.FileName;
        Notice("Путь выбран для этого окна.");
        return desktop?Task.CompletedTask:LoadRows();
    }
    private AstraButton Button(string text,int width,Func<Task> run,ButtonKind kind=ButtonKind.Secondary)
    {
        var b=new AstraButton {Text=text,Width=width,Height=36,Kind=kind,Margin=new Padding(0,0,10,10)};
        b.Click+=async (_,_)=>{
            if(active!=null) return;
            try{await run();}catch(Exception e){if(!IsDisposed)Notice(Explain(e));}
        };
        return b;
    }
    private Row Add(Profile profile)
    {
        bool main=profile.Id=="default";
        var card=new AstraPanel {Radius=16};
        var name=Astra.Label(main?"Основной профиль":$"Профиль {rows.Count}",12,Astra.Text,FontStyle.Bold);
        var detail=Astra.Label(main?"Стандартная папка Codex":"Отдельный профиль",9,Astra.Muted);
        name.AutoSize=detail.AutoSize=false;
        name.AutoEllipsis=detail.AutoEllipsis=true;
        name.UseMnemonic=false;
        var buttons=new AstraFlowPanel{WrapContents=true,BackColor=Astra.Surface};
        var meter=new CodexUsageView();
        var row=new Row(profile,card,name,detail,buttons,meter);
        buttons.Controls.Add(Button("Переключить",150,()=>{
            CodexClient.Open(profile);
            foreach(var r in rows)
            {
                r.Panel.Fill=r==row?Astra.ActiveSurface:Astra.Surface;
                r.Buttons.BackColor=r.Panel.Fill;
                r.Panel.Invalidate(true);
            }
            Notice("Запрошен запуск с профилем «"+name.Text+"». Проверьте аккаунт в клиенте. Запуск через ярлык Windows использует основной профиль.");
            return Task.CompletedTask;
        },ButtonKind.Primary));
        buttons.Controls.Add(Button("Войти",100,()=>LoadRows(row,true)));
        buttons.Controls.Add(Button("Обновить",115,()=>LoadRows(row)));
        card.Controls.AddRange([name,detail,meter,buttons]);
        profiles.Controls.Add(card);
        rows.Add(row);
        empty.Visible=false;
        Arrange();
        return row;
    }
    private Task StartWindows()
    {
        var consent = MessageBox.Show(this,
            $"Проверить все профили ({rows.Count}) и отправить по одному запросу «Ответь OK» через Codex CLI для каждого свободного окна 5 ч?\n\n" +
            "Запрос расходует лимиты и может использовать платные кредиты. Активные окна и профили без данных будут пропущены. Отмена остановит очередь.",
            "Запуск пятичасовых окон", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        return consent == DialogResult.Yes ? LoadRows(startWindows:true) : Task.CompletedTask;
    }

    private static QuotaWindow? FiveHours(Snapshot snap) => snap.Usage.Windows.FirstOrDefault(w=>w.FiveHours);

    private async Task LoadRows(Row? only=null,bool login=false,bool startWindows=false)
    {
        if(active!=null || IsDisposed) return;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int sent = 0, confirmed = 0, skipped = 0, failed = 0;
        using var request=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        active=request;
        cancel.Visible=true;
        foreach(Control b in actions.Controls) b.Enabled=b==cancel;
        foreach(var r in rows) r.Buttons.Enabled=false;
        if(login) Notice("Завершите вход в браузере. Для другого аккаунта выберите его на странице OpenAI.");
        try
        {
            foreach(var row in rows.Where(r=>only==null || r==only))
            {
                if(request.IsCancellationRequested) break;
                row.Meter.Loading=true;
                row.Meter.Invalidate();
                Arrange();
                try
                {
                    var snap=await CodexClient.Read(row.Profile,login,request.Token);
                    if(IsDisposed) return;
                    string status = "";
                    if (startWindows)
                    {
                        var before = FiveHours(snap);
                        status = UsageQueue.SkipReason(snap, seen, DateTimeOffset.Now);
                        if (status.Length > 0) skipped++;
                        else
                        {
                            Notice($"Запрос для {snap.Email} · профиль {rows.IndexOf(row)+1} из {rows.Count}");
                            await CodexClient.StartWindow(row.Profile,request.Token);
                            sent++;
                            status = "Запрос выполнен, запуск пока не подтверждён";
                            for (int attempt=0; attempt<2; attempt++)
                            {
                                await Task.Delay(attempt==0 ? 1500 : 3500,request.Token);
                                snap=await CodexClient.Read(row.Profile,false,request.Token);
                                if (IsDisposed) return;
                                var after=FiveHours(snap);
                                if (after is { Reset: { } reset } && reset > DateTimeOffset.Now &&
                                    (after.Remaining < 100 || reset != before!.Reset))
                                {
                                    status = "Окно активно";
                                    confirmed++;
                                    break;
                                }
                            }
                        }
                    }
                    string kind=row.Profile.Id=="default"?"Основной":"Отдельный";
                    row.Name.Text=snap.Email??kind+" профиль";
                    row.Detail.Text=kind+" профиль"+(snap.Plan==null?"":"   ·   "+snap.Plan);
                    if (status.Length>0) row.Detail.Text+="   ·   "+status;
                    row.Meter.Data=snap.Usage;
                    if(login) Notice(snap.Email==null?"Вход не подтверждён.":"Вход выполнен. Для запуска нажмите «Переключить».");
                }
                catch(Exception e)
                {
                    if(IsDisposed) return;
                    row.Meter.Data=(row.Meter.Data??new([],DateTimeOffset.Now)) with {Error=Explain(e)};
                    if(login)Notice(Explain(e));
                    if(startWindows) failed++;
                }
                finally{if(!IsDisposed){row.Meter.Loading=false;row.Meter.Invalidate();Arrange();}}
            }
        }
        finally
        {
            active=null;
            if(only==null) next=DateTimeOffset.Now.AddMinutes(5);
            if(!IsDisposed)
            {
                cancel.Visible=false;
                if(startWindows) Notice((request.IsCancellationRequested ? "Остановлено. " : "") +
                    $"Выполнено запросов {sent} · подтверждено окон {confirmed} · пропущено {skipped} · ошибок {failed}");
                foreach(Control b in actions.Controls)b.Enabled=true;
                foreach(var r in rows)r.Buttons.Enabled=true;
                Arrange();
            }
        }
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){refresh.Dispose();stop.Cancel();stop.Dispose();}
        base.Dispose(disposing);
    }
}
