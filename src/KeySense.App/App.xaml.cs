using System.IO;
using System.Windows;
using KeySense.Core;
using KeySense.Engine;
using KeySense.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace KeySense.App;

// Give the off-screen smoke lesson reproducible key intervals without sleeping.
internal sealed class SmokeClock : TimeProvider
{
    public long Milliseconds { get; set; }
    public override long TimestampFrequency => 1000;
    public override long GetTimestamp() => Milliseconds;
}

public partial class App : Application
{
    SingleInstance? instance;

    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string root;
        if(e.Args.Contains("--smoke")) root=Path.Combine(Path.GetTempPath(),"ks-demo-"+Guid.NewGuid());
        else
        {
            instance = new SingleInstance();
            bool prepare = e.Args.Contains("--prepare-data");
            if (!instance.Enter(e.Args.Contains("--restart"), prepare))
            {
                Shutdown(prepare ? 3 : 0);
                return;
            }
            while(true)
            {
                try
                {
                    var app=AppContext.BaseDirectory;
                    if(File.Exists(Path.Combine(app,"KeySense.install.ini")) &&
                       !File.Exists(Path.Combine(app,"KeySense.data-ready")) && OtherInstanceRunning())
                    {
                        if(e.Args.Contains("--prepare-data")) { Shutdown(3); return; }
                        if(MessageBox.Show("请先正常退出旧版 KeySense，以便迁移最后一轮记录。关闭后点击确定重试。",
                            "KeySense",MessageBoxButton.OKCancel)==MessageBoxResult.OK) continue;
                        Shutdown(); return;
                    }
                    root=DataLocation.InstalledRoot(app);
                    if(e.Args.Contains("--prepare-data")) { Shutdown(0); return; }
                    break;
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or Microsoft.Data.Sqlite.SqliteException)
                {
                    if(e.Args.Contains("--prepare-data")) { Shutdown(4); return; }
                    var choice=MessageBox.Show("无法打开指定的训练库。为避免记录分散，已停止写入。\n\n是  ·  重新连接磁盘后重试\n否  ·  选择已有数据目录\n取消  ·  退出",
                        "KeySense",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning);
                    if(choice==MessageBoxResult.Cancel) { Shutdown(); return; }
                    if(choice!=MessageBoxResult.No) continue;
                    var dialog=new Microsoft.Win32.OpenFolderDialog {Title="选择包含 Database 的 KeySense 数据目录"};
                    if(dialog.ShowDialog()!=true) continue;
                    try
                    {
                        DataLocation.SelectExisting(dialog.FolderName,appDir:AppContext.BaseDirectory);
                        if(File.Exists(Path.Combine(AppContext.BaseDirectory,"KeySense.install.ini")))
                            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"KeySense.data-ready"),"1");
                    }
                    catch(Exception error) { MessageBox.Show(error.Message,"无法切换训练库"); }
                }
            }
        }
        try
        {
            var version=typeof(App).Assembly.GetName().Version?.ToString(3)??"0.0.0";
            var smokeClock=e.Args.Contains("--smoke")?new SmokeClock():null;
            var services=new ServiceCollection().AddSingleton(smokeClock??TimeProvider.System)
                .AddSingleton<IStore>(sp=>new Store(root,sp.GetRequiredService<TimeProvider>()))
                .AddSingleton<IUpdater>(_=>new GitHubUpdater(root,version))
                .AddSingleton<ITrainer,Trainer>()
                .AddSingleton<PracticeModel>().AddSingleton<MainWindow>().BuildServiceProvider();
            var view=services.GetRequiredService<MainWindow>();
            if(smokeClock!=null)
            {
                view.ShowActivated=false;
                view.ShowInTaskbar=false;
                view.WindowStartupLocation=WindowStartupLocation.Manual;
                view.Left=-15000;
                view.Loaded+=async (_,_)=>await view.Probe(smokeClock);
            }
            view.Show();
            instance?.Listen(view);
        }
        catch(Exception ex)
        {
            if(e.Args.Contains("--smoke")) throw;
            MessageBox.Show("无法打开本地训练库。请检查数据目录权限或软件版本。\n"+ex.GetType().Name,"KeySense");
            Shutdown(1);
        }
    }

    static bool OtherInstanceRunning()
    {
        using var current=System.Diagnostics.Process.GetCurrentProcess();
        return System.Diagnostics.Process.GetProcessesByName(current.ProcessName).Any(p=>p.Id!=current.Id);
    }
}
