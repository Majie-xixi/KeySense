using System.IO;
using System.Windows;
using KeySense.Core;
using KeySense.Engine;
using KeySense.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace KeySense.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string root;
        if(e.Args.Contains("--smoke")) root=Path.Combine(Path.GetTempPath(),"ks-demo-"+Guid.NewGuid());
        else
        {
            while(true)
            {
                try { root=DataLocation.ResolveRoot(); break; }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    var choice=MessageBox.Show("无法打开指定的训练库。为避免记录分散，已停止写入。\n\n是  ·  重新连接磁盘后重试\n否  ·  选择已有数据目录\n取消  ·  退出",
                        "KeySense",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning);
                    if(choice==MessageBoxResult.Cancel) { Shutdown(); return; }
                    if(choice!=MessageBoxResult.No) continue;
                    var dialog=new Microsoft.Win32.OpenFolderDialog {Title="选择包含 Database 的 KeySense 数据目录"};
                    if(dialog.ShowDialog()!=true) continue;
                    try { DataLocation.SelectExisting(dialog.FolderName,appDir:AppContext.BaseDirectory); }
                    catch(Exception error) { MessageBox.Show(error.Message,"无法切换训练库"); }
                }
            }
        }
        try
        {
            var version=typeof(App).Assembly.GetName().Version?.ToString(3)??"0.0.0";
            var services=new ServiceCollection().AddSingleton(TimeProvider.System)
                .AddSingleton<IStore>(sp=>new Store(root,sp.GetRequiredService<TimeProvider>()))
                .AddSingleton<IUpdater>(_=>new GitHubUpdater(root,version))
                .AddSingleton<ITrainer,Trainer>()
                .AddSingleton<PracticeModel>().AddSingleton<MainWindow>().BuildServiceProvider();
            var view=services.GetRequiredService<MainWindow>();
            if(e.Args.Contains("--smoke"))
            {
                view.ShowActivated=false;
                view.ShowInTaskbar=false;
                view.WindowStartupLocation=WindowStartupLocation.Manual;
                view.Left=-15000;
                view.Loaded+=async (_,_)=>await view.Probe();
            }
            view.Show();
        }
        catch(Exception ex)
        {
            if(e.Args.Contains("--smoke")) throw;
            MessageBox.Show("无法打开本地训练库。请检查数据目录权限或软件版本。\n"+ex.GetType().Name,"KeySense");
            Shutdown(1);
        }
    }
}
