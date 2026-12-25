using static KeySense.Core.I18n;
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
        string? token = Environment.GetEnvironmentVariable("KEYSENSE_UPDATE_TOKEN");
        Environment.SetEnvironmentVariable("KEYSENSE_UPDATE_TOKEN",null);
        bool trial = Guid.TryParseExact(token,"N",out _);
        if(e.Args.Contains("--smoke")) root=Path.Combine(Path.GetTempPath(),"ks-demo-"+Guid.NewGuid());
        else
        {
            bool prepare = e.Args.Contains("--prepare-data");
            try
            {
                LoadLanguages(null, InstallLayout.Root);
                if (!prepare && !trial && InstallLayout.ShouldRelaunch(AppContext.BaseDirectory))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        Path.Combine(InstallLayout.Root,"KeySense.exe")) { UseShellExecute=false });
                    Shutdown();
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                MessageBox.Show(T("startup.entry"),"KeySense");
                Shutdown(1);
                return;
            }
            instance = new SingleInstance();
            if (!instance.Enter(e.Args.Contains("--restart"), prepare))
            {
                Shutdown(prepare ? 3 : 0);
                return;
            }
            while(true)
            {
                try
                {
                    var app=InstallLayout.Root;
                    if(File.Exists(Path.Combine(app,"KeySense.install.ini")) &&
                       !File.Exists(Path.Combine(app,"KeySense.data-ready")) && OtherInstanceRunning())
                    {
                        if(prepare || trial) { Shutdown(3); return; }
                        if(MessageBox.Show(T("startup.migrate"),
                            "KeySense",MessageBoxButton.OKCancel)==MessageBoxResult.OK) continue;
                        Shutdown(); return;
                    }
                    if (trial)
                    {
                        root = DataLocation.ResolveRoot();
                        if (!DataLocation.HasExistingDatabase(root)) { Shutdown(4); return; }
                    }
                    else root=DataLocation.InstalledRoot(app);
                    if(prepare)
                    {
                        _ = new Store(root);
                        Shutdown(0);
                        return;
                    }
                    break;
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or Microsoft.Data.Sqlite.SqliteException)
                {
                    if(prepare || trial) { Shutdown(4); return; }
                    var choice=MessageBox.Show(T("startup.missing"),
                        "KeySense",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning);
                    if(choice==MessageBoxResult.Cancel) { Shutdown(); return; }
                    if(choice!=MessageBoxResult.No) continue;
                    var dialog=new Microsoft.Win32.OpenFolderDialog {Title=T("startup.select")};
                    if(dialog.ShowDialog()!=true) continue;
                    try
                    {
                        DataLocation.SelectExisting(dialog.FolderName,appDir:InstallLayout.Root);
                        if(File.Exists(Path.Combine(InstallLayout.Root,"KeySense.install.ini")))
                            File.WriteAllText(Path.Combine(InstallLayout.Root,"KeySense.data-ready"),"1");
                    }
                    catch(Exception error) { MessageBox.Show(error.Message,T("startup.switchFailed")); }
                }
            }
        }
        try
        {
            LoadLanguages(root, e.Args.Contains("--smoke") ? null : InstallLayout.Root);
            var version=typeof(App).Assembly.GetName().Version?.ToString(3)??"0.0.0";
            var smokeClock=e.Args.Contains("--smoke")?new SmokeClock():null;
            var services=new ServiceCollection().AddSingleton(smokeClock??TimeProvider.System)
                .AddSingleton<IStore>(sp=>new Store(root,sp.GetRequiredService<TimeProvider>()))
                .AddSingleton<IUpdater>(_=>new GitHubUpdater(InstallLayout.Root,version))
                .AddSingleton<ITrainer,Trainer>()
                .AddSingleton<PracticeModel>().AddSingleton<MainWindow>().BuildServiceProvider();
            var view=services.GetRequiredService<MainWindow>();
            if(smokeClock!=null)
            {
                view.ShowActivated=false;
                view.ShowInTaskbar=false;
                view.WindowStartupLocation=WindowStartupLocation.Manual;
                view.Left=-15000;
            }
            view.Show();
            // Shell COM calls may dispatch Loaded during SourceInitialized.
            // Run the probe only after window initialization has returned.
            if (smokeClock != null)
                _ = view.Dispatcher.InvokeAsync(() => view.Probe(smokeClock), System.Windows.Threading.DispatcherPriority.Loaded);
            if (trial)
            {
                // No input is dispatched until the launcher has committed current.json.
                string name = @"Local\KeySense-Update-" + token;
                using var ready = EventWaitHandle.OpenExisting(name+"-ready");
                using var commit = EventWaitHandle.OpenExisting(name+"-commit");
                ready.Set();
                if (!commit.WaitOne(TimeSpan.FromSeconds(10))) { Shutdown(5); return; }
            }
            instance?.Listen(view);
        }
        catch(Exception ex)
        {
            if(e.Args.Contains("--smoke")) throw;
            if(trial) { Shutdown(1); return; }
            MessageBox.Show(T("startup.failed")+ex.GetType().Name,"KeySense");
            Shutdown(1);
        }
    }

    static bool OtherInstanceRunning()
    {
        using var current=System.Diagnostics.Process.GetCurrentProcess();
        return System.Diagnostics.Process.GetProcessesByName(current.ProcessName).Any(p=>p.Id!=current.Id);
    }
}
