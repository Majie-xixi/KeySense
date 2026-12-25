using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Windows.Forms;

namespace KeySense.Deployment;

[DataContract]
internal sealed class Versions
{
    [DataMember(Name="current", IsRequired=true)] public string Current = "";
    [DataMember(Name="previous")] public string? Previous;
}

internal static class Program
{
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Apps = Path.Combine(Root, "Application");
    static readonly string Updates = Path.Combine(Root, "Updates");
    static readonly string Pointer = Path.Combine(Updates, "current.json");
    static readonly string Backup = Path.Combine(Updates, "previous.json");
    static readonly DataContractJsonSerializer Json = new(typeof(Versions));

    static string Folder(string version)
    {
        if (!Package.IsVersion(version)) throw new InvalidDataException("无效的版本号。");
        return Path.Combine(Apps,version);
    }

    static string Entry(string version) => Path.Combine(Folder(version), Package.Exe);

    static void Log(string message)
    {
        try { File.AppendAllText(Path.Combine(Updates,"update.log"), DateTime.UtcNow.ToString("s")+"Z "+message+Environment.NewLine); }
        catch (Exception) { /* Logging must not prevent recovery on a read-only volume. */ }
    }

    static Versions Read(string path)
    {
        using var file = File.OpenRead(path);
        var state = (Versions)Json.ReadObject(file)!;
        if (state == null || !Package.IsVersion(state.Current) ||
            (state.Previous != null && !Package.IsVersion(state.Previous)))
            throw new InvalidDataException("无效的版本记录。");
        return state;
    }

    static void Write(Versions state, bool keepBackup = true)
    {
        string temp = Pointer + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                Json.WriteObject(file,state);
                file.Flush(true);
            }
            if (File.Exists(Pointer)) File.Replace(temp, Pointer, keepBackup ? Backup : null);
            else File.Move(temp,Pointer);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static Versions Active()
    {
        Versions? state = null;
        try
        {
            state = Read(Pointer);
            if (File.Exists(Entry(state.Current))) return state;
        }
        catch (Exception ex) { Log("Pointer unavailable: " + ex.GetType().Name); }
        string fallback = state?.Previous ?? Read(Backup).Current;
        Package.Validate(Folder(fallback),fallback);
        var recovered = new Versions { Current = fallback };
        Write(recovered, false);
        Log("Recovered " + fallback);
        return recovered;
    }

    static Process Start(string version, string args = "", string? token = null)
    {
        Package.CheckDirectory(Folder(version));
        var start = new ProcessStartInfo(Entry(version),args) { WorkingDirectory=Root, UseShellExecute=false };
        if (token != null) start.EnvironmentVariables["KEYSENSE_UPDATE_TOKEN"] = token;
        else start.EnvironmentVariables.Remove("KEYSENSE_UPDATE_TOKEN");
        return Process.Start(start) ?? throw new IOException("启动失败。");
    }

    static int RunAndWait(string version, string command)
    {
        using var app = Start(version, command);
        app.WaitForExit();
        return app.ExitCode;
    }

    static bool Retire(string? version)
    {
        if (version == null || !Directory.Exists(Folder(version))) return true;
        try { Package.Retire(Folder(version)); return true; }
        catch (Exception ex) { Log("Retain " + version + ": " + ex.GetType().Name); return false; }
    }

    // Written before moving a candidate. After a crash, current.json determines
    // which side of the transaction won. Only retire versions we explicitly own.
    static void Track(string? version)
    {
        if (version == null) return;
        using var file = new FileStream(Path.Combine(Updates,"pending-"+version), FileMode.OpenOrCreate, FileAccess.Write);
        file.Flush(true);
    }

    static void Recover(Versions? active)
    {
        try
        {
            foreach (string path in Directory.GetFiles(Updates,"pending-*"))
            {
                string version = Path.GetFileName(path).Substring("pending-".Length);
                if (!Package.IsVersion(version) || new FileInfo(path).Length != 0) continue;
                if (version == active?.Current || version == active?.Previous || Retire(version))
                    File.Delete(path);
            }
        }
        catch (Exception ex) { Log("Cleanup deferred: " + ex.GetType().Name); }
    }

    static void ClearStage(string staging)
    {
        // Never walk an arbitrary staging-* tree, including junctions. Limit
        // cleanup to the downloader's generated names and verified payloads.
        string name = Path.GetFileName(staging);
        if (!name.StartsWith("staging-",StringComparison.Ordinal) ||
            !Guid.TryParseExact(name.Substring(8),"N",out _)) return;
        try
        {
            Package.CheckDirectory(staging);
            File.Delete(Path.Combine(staging,"package.zip"));
            string extracted = Path.Combine(staging,"extracted");
            string apps = Path.Combine(extracted,"Application");
            if (Directory.Exists(extracted))
            {
                Package.CheckDirectory(extracted);
                if (Directory.Exists(apps))
                {
                    Package.CheckDirectory(apps);
                    foreach (var dir in Directory.GetDirectories(apps))
                        if (Package.IsVersion(Path.GetFileName(dir))) Package.Retire(dir);
                    Directory.Delete(apps);
                }
                Directory.Delete(extracted);
            }
            Directory.Delete(staging);
        }
        catch (Exception ex) { Log("Staging retained: " + ex.GetType().Name); }
    }

    static int Uninstall()
    {
        if (!File.Exists(Path.Combine(Root,"KeySense.install.ini"))) return 3;
        if (!Directory.Exists(Updates)) return 0;
        Package.CheckDirectory(Updates);
        if (Directory.Exists(Apps)) Package.CheckDirectory(Apps);
        // A failed first activation has pending markers but no active pointer.
        // Do not attempt startup recovery or rewrite a damaged pointer here.
        Recover(null);
        foreach (string path in new[]{Pointer,Backup})
        {
            if (!File.Exists(path)) continue;
            try
            {
                var state = Read(path);
                Retire(state.Previous);
                Retire(state.Current);
            }
            catch (Exception ex) when (ex is SerializationException or InvalidDataException)
            { Log("Invalid uninstall pointer"); }
            File.Delete(path);
        }
        foreach (var stage in Directory.GetDirectories(Updates,"staging-*")) ClearStage(stage);
        File.Delete(Path.Combine(Updates,"update.log"));
        return 0;
    }

    static Versions? BeforeInstall(string version)
    {
        if (!File.Exists(Pointer) && !File.Exists(Backup)) return null;
        try { return Active(); }
        catch (Exception ex) when (ex is IOException || ex is SerializationException || ex is InvalidDataException)
        {
            // A damaged first installation has no previous.json. Allow Setup to
            // repair it, but never replace a potentially newer installation.
            foreach (string dir in Directory.GetDirectories(Apps))
            {
                string name = Path.GetFileName(dir);
                if (Package.IsVersion(name) && Version.Parse(name) > Version.Parse(version) && File.Exists(Entry(name)))
                    throw new InvalidDataException("已存在较高版本。");
            }
            Log("Repairing version pointer");
            return null;
        }
    }

    static int Install(string version)
    {
        var old = BeforeInstall(version);
        if (old != null && Version.Parse(old.Current) > Version.Parse(version)) return 5;
        Package.Validate(Folder(version),version);
        if (old?.Current != version) Track(version);
        int result = RunAndWait(version,"--prepare-data");
        if (result != 0) return result;
        if (old?.Current != version)
        {
            Track(old?.Previous);
            Write(new Versions { Current=version, Previous=old?.Current },old != null);
        }
        Log("Installed " + version);
        Recover(Active());
        try { Package.CleanLegacy(Root, Folder(version)); }
        catch (Exception ex) { Log("Legacy cleanup deferred: " + ex.GetType().Name); }
        return 0;
    }

    // The previous pointer remains authoritative until the trial owns the instance
    // mutex, opens the training database and displays its first window.
    static int Apply(int pid, string version, string id)
    {
        var old = Active();
        Process? trial = null;
        bool switched = false;
        bool committed = false;
        try
        {
            try
            {
                using var parent = Process.GetProcessById(pid);
                if (!parent.WaitForExit(30000)) return 3;
            }
            catch (ArgumentException) { /* parent has exited */ }
            if (Version.Parse(version) <= Version.Parse(old.Current)) throw new InvalidDataException();
            string staging = Path.Combine(Updates,"staging-"+Guid.ParseExact(id,"N").ToString("N"));
            string source = Path.Combine(staging,"extracted","Application",version);
            foreach (string dir in new[]{staging,Path.Combine(staging,"extracted"),Path.Combine(staging,"extracted","Application")})
                Package.CheckDirectory(dir);
            Package.Validate(source,version);
            string dest = Folder(version);
            if (Directory.Exists(dest))
            {
                // A crash before commit may leave a complete, inactive candidate.
                Package.Validate(dest,version);
                if (File.ReadAllText(Path.Combine(source,Package.Manifest)) != File.ReadAllText(Path.Combine(dest,Package.Manifest)))
                    throw new InvalidDataException("同版本程序内容不同，请使用安装包修复。");
            }
            else
            {
                Track(version);
                Directory.Move(source,dest);
            }
            ClearStage(staging);

            string token = Guid.NewGuid().ToString("N");
            string name = @"Local\KeySense-Update-" + token;
            using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, name+"-ready");
            using var commit = new EventWaitHandle(false, EventResetMode.ManualReset, name+"-commit");
            trial = Start(version, "--restart",token);
            var timer = Stopwatch.StartNew();
            while (!ready.WaitOne(100))
            {
                if (trial.HasExited) throw new IOException("新版启动未完成。");
                if (timer.ElapsedMilliseconds > 45000) throw new TimeoutException();
            }
            if (trial.HasExited) throw new IOException();
            Track(old.Previous);
            Write(new Versions { Current=version, Previous=old.Current });
            switched = true;
            commit.Set();
            committed = true;
            Log("Activated " + version);
            Recover(new Versions { Current=version, Previous=old.Current });
            return 0;
        }
        catch (Exception ex)
        {
            Log("Activation failed " + version + ": " + ex.GetType().Name);
            if (committed) return 0;
            // Dispose alone does not release the child's mutex or DLL handles.
            // Only stop the trial that has not been permitted to accept input.
            if (trial != null && !trial.HasExited)
            {
                try { trial.Kill(); }
                catch (InvalidOperationException) when (trial.HasExited) { }
                catch (System.ComponentModel.Win32Exception) { Log("Waiting for trial to exit"); }
                if (!trial.WaitForExit(15000))
                {
                    Log("Trial still running. Recovery deferred until next launch.");
                    return 1;
                }
            }
            if (switched) Write(old, false);
            var active = Active();
            Recover(active);
            using var restored = Start(active.Current, "--restart");
            return 1;
        }
        finally { trial?.Dispose(); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            using var gate = new Mutex(false, @"Local\KeySense-Deployment");
            try { if (!gate.WaitOne(60000)) return 3; }
            catch (AbandonedMutexException) { }
            try
            {
                if (args.Length == 1 && args[0]=="--uninstall") return Uninstall();
                Package.CheckDirectory(Apps);
                if (args.Length == 2 && args[0]=="--install") Directory.CreateDirectory(Updates);
                Package.CheckDirectory(Updates);
                if (args.Length == 2 && args[0]=="--can-install")
                {
                    var installed = BeforeInstall(args[1]);
                    return installed != null && Version.Parse(installed.Current) > Version.Parse(args[1]) ? 5 : 0;
                }
                if (args.Length == 2 && args[0]=="--verify")
                {
                    Package.Validate(Folder(args[1]),args[1]);
                    return 0;
                }
                if (args.Length == 2 && args[0]=="--install") return Install(args[1]);
                if (args.Length == 4 && args[0]=="--apply" && Package.IsVersion(args[2]))
                    return Apply(int.Parse(args[1]),args[2],args[3]);
                var active = Active();
                Recover(active);
                if (args.Length == 1 && (args[0]=="--smoke" || args[0]=="--prepare-data"))
                    return RunAndWait(active.Current,args[0]);
                using var process = Start(active.Current, args.Length==1 && args[0]=="--restart" ? "--restart" : "");
                return 0;
            }
            finally { gate.ReleaseMutex(); }
        }
        catch (Exception ex)
        {
            Log("Launch failed: " + ex.GetType().Name);
            if (args.Length == 0)
            {
                // The app and its language packs may be unavailable during recovery.
                using var message = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("KeySense.Recovery")!);
                MessageBox.Show(message.ReadToEnd(), "KeySense");
            }
            return 1;
        }
    }
}
