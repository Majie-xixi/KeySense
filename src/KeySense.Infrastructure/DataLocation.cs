using Microsoft.Data.Sqlite;

namespace KeySense.Infrastructure;

public static class DataLocation
{
    public static string DefaultRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeySense");

    public static string DefaultPointerFile => Path.Combine(DefaultRoot, "data-root.txt");

    public static bool IsInsideGitRepo(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string? dir;
        try { dir = Path.GetFullPath(path); }
        catch { return false; }

        while (!string.IsNullOrEmpty(dir))
        {
            string git = Path.Combine(dir, ".git");
            if (Directory.Exists(git) || File.Exists(git))
                return true;
            dir = Directory.GetParent(dir)?.FullName;
        }
        return false;
    }

    public static string ResolveRoot(string? defaultRoot = null, string? pointerFile = null)
    {
        string fallback = defaultRoot ?? DefaultRoot;
        string pointer = pointerFile ?? DefaultPointerFile;
        string raw;
        try { raw = File.ReadAllText(pointer).Trim(); }
        catch (FileNotFoundException) { return fallback; }
        catch (DirectoryNotFoundException) { return fallback; }
        if (!Path.IsPathFullyQualified(raw))
            throw new IOException("数据目录配置无效。");
        string full = Path.GetFullPath(raw);
        if (IsInsideGitRepo(full) || !HasExistingDatabase(full))
            throw new IOException("无法访问已配置的训练库，或该目录位于 Git 仓库内。");
        return full;
    }

    public static string InstalledRoot(string appDir, string? defaultRoot = null, string? pointerFile = null)
    {
        var app = Path.GetFullPath(appDir);
        var target = Path.Combine(app, "Data");
        var current = ResolveRoot(defaultRoot, pointerFile);
        if (!File.Exists(Path.Combine(app, "KeySense.install.ini"))) return current;
        if (IsInsideGitRepo(app)) throw new IOException("安装目录不能在 Git 仓库内。");
        var marker = Path.Combine(app, "KeySense.data-ready");
        if (File.Exists(marker) && File.Exists(pointerFile ?? DefaultPointerFile)) return current;
        if (HasExistingDatabase(target))
        {
            if (!HasExistingDatabase(current) || NormalizeDir(current).Equals(NormalizeDir(target), StringComparison.OrdinalIgnoreCase))
                SelectExisting(target, pointerFile, app);
            // A different, explicitly selected live database takes precedence over a stale copy.
        }
        else
        {
            if (Overlaps(app, current) || Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
                throw new IOException("安装目录与训练库重叠或 Data 目录已有文件，已停止迁移。");
            if (Directory.Exists(target)) Directory.Delete(target, false);
            var staging = Path.Combine(app, ".data-" + Guid.NewGuid().ToString("N"));
            if (OperatingSystem.IsWindows())
            {
                var acl = new System.Security.AccessControl.DirectorySecurity();
                acl.SetAccessRuleProtection(true, false);
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
                    identity.User!, System.Security.AccessControl.FileSystemRights.FullControl,
                    System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit,
                    System.Security.AccessControl.PropagationFlags.None, System.Security.AccessControl.AccessControlType.Allow));
                new DirectoryInfo(staging).Create(acl);
            }
            if (HasExistingDatabase(current)) CopyData(current, staging);
            else _ = new Store(staging);
            Directory.Move(staging, target);
            SelectExisting(target, pointerFile, app);
        }
        File.WriteAllText(marker, "1");
        return ResolveRoot(defaultRoot, pointerFile);
    }

    static bool ReservedDataDir(string path, string appDir) =>
        File.Exists(Path.Combine(appDir, "KeySense.install.ini")) &&
        NormalizeDir(path).Equals(NormalizeDir(Path.Combine(appDir, "Data")), StringComparison.OrdinalIgnoreCase);

    static string NormalizeDir(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    static bool Overlaps(string a, string b)
    {
        string na = NormalizeDir(a);
        string nb = NormalizeDir(b);
        return na.Equals(nb, StringComparison.OrdinalIgnoreCase)
            || na.StartsWith(nb + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || nb.StartsWith(na + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static void ValidateTarget(string currentRoot, string newRoot, string? appDir = null)
    {
        if (string.IsNullOrWhiteSpace(newRoot) || !Path.IsPathRooted(newRoot))
            throw new InvalidDataException("请选择有效的本地绝对路径");

        string fullNew = NormalizeDir(newRoot);
        string fullCurrent = NormalizeDir(currentRoot);

        if (fullNew.Equals(fullCurrent, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("已是当前数据目录");

        if (Overlaps(fullNew, fullCurrent))
            throw new InvalidDataException("新目录不能与当前数据目录互相嵌套");

        if (IsInsideGitRepo(fullNew))
            throw new InvalidDataException("为保护隐私，数据目录不能放在 Git 代码仓库内部，请选择仓库以外的目录");

        if (!string.IsNullOrWhiteSpace(appDir) && Overlaps(fullNew, appDir) && !ReservedDataDir(fullNew, appDir))
            throw new InvalidDataException("数据目录不能位于程序安装目录内，请另选独立文件夹");

        Directory.CreateDirectory(fullNew);
        string probe = Path.Combine(fullNew, $".keysense-write-test-{Guid.NewGuid():N}");
        File.WriteAllText(probe, "ok");
        File.Delete(probe);
    }

    public static bool HasExistingDatabase(string dir) =>
        File.Exists(Path.Combine(dir, "Database", "keysense.db"));

    public static void Migrate(string currentRoot, string newRoot, bool useExistingTarget = false,
        string? pointerFile = null, string? appDir = null)
    {
        ValidateTarget(currentRoot, newRoot, appDir);

        string srcRoot = NormalizeDir(currentRoot);
        string dstRoot = NormalizeDir(newRoot);

        if (!useExistingTarget) CopyData(srcRoot, dstRoot);
        SelectExisting(dstRoot, pointerFile, appDir);
    }

    static void CopyData(string srcRoot, string dstRoot)
    {
        foreach (var sub in new[] { "Database", "Config", "AI", "Reports", "Backups",
            Path.Combine("Logs", "training"), Path.Combine("Logs", "application") })
        {
            Directory.CreateDirectory(Path.Combine(dstRoot, sub));
        }

        string srcDb = Path.Combine(srcRoot, "Database", "keysense.db");
        string dstDb = Path.Combine(dstRoot, "Database", "keysense.db");
        if (File.Exists(srcDb))
        {
            var srcConnStr = new SqliteConnectionStringBuilder { DataSource = srcDb, Pooling = false, Mode = SqliteOpenMode.ReadOnly }.ToString();
            var dstConnStr = new SqliteConnectionStringBuilder { DataSource = dstDb, Pooling = false }.ToString();
            using var src = new SqliteConnection(srcConnStr);
            using var dst = new SqliteConnection(dstConnStr);
            src.Open();
            dst.Open();
            src.BackupDatabase(dst);
        }

        foreach (var sub in new[] { "Config", "AI", "Reports", "Logs", "Backups" })
        {
            string srcSub = Path.Combine(srcRoot, sub);
            if (!Directory.Exists(srcSub)) continue;
            foreach (string file in Directory.GetFiles(srcSub, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(srcSub, file);
                string target = Path.Combine(dstRoot, sub, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, overwrite: true);
            }
        }
    }

    public static void SelectExisting(string path, string? pointerFile = null, string? appDir = null)
    {
        var dstRoot = Path.GetFullPath(path);
        if (!HasExistingDatabase(dstRoot) || IsInsideGitRepo(dstRoot) ||
            (appDir != null && Overlaps(dstRoot, appDir) && !ReservedDataDir(dstRoot, appDir)))
            throw new IOException("请在安装目录和 Git 仓库之外选择已有的 KeySense 数据目录。");
        using (var check = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = Path.Combine(dstRoot, "Database", "keysense.db"),
            Pooling = false, Mode = SqliteOpenMode.ReadWrite }.ToString()))
        {
            check.Open();
            using var query = check.CreateCommand();
            query.CommandText = "SELECT payload FROM rounds LIMIT 0";
            query.ExecuteNonQuery();
        }
        string pointer = pointerFile ?? DefaultPointerFile;
        Directory.CreateDirectory(Path.GetDirectoryName(pointer)!);
        string temp = pointer + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp, dstRoot);
        File.Move(temp, pointer, overwrite: true);
    }
}
