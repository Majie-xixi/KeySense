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
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeySense");
        if(e.Args.Contains("--smoke")) root=Path.Combine(Path.GetTempPath(),"ks-demo-"+Guid.NewGuid());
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
