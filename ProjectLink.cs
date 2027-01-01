// ============================================================
// ProjectLink.cs — ЗВ'ЯЗОК ІЗ ПЕРШОЮ ПРОГРАМОЮ (LA_App).
// Зберігає шлях до її .exe (вибір при першому запуску),
// визначає, чи вона запущена, знаходить її папку Projects
// і найсвіжіший проєкт. Синхронізація — лише стеженням
// за файлами: першу програму ми не змінюємо.
// ============================================================
namespace LA_Viewer;

public static class ProjectLink
{
    private static readonly string ConfigDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LA_Viewer");

    private static readonly string ConfigPath = Path.Combine(ConfigDir, "config.txt");

    // Шлях до .exe першої програми (null — не вибрано)
    public static string? FirstAppExe { get; private set; }

    public static void LoadConfig()
    {
        FirstAppExe = null;
        if (File.Exists(ConfigPath))
        {
            foreach (var line in File.ReadAllLines(ConfigPath))
            {
                string t = line.Trim();
                if (t.Length > 0 && File.Exists(t)) { FirstAppExe = t; break; }
            }
        }
    }

    public static void SaveConfig(string exePath)
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(ConfigPath, exePath);
        FirstAppExe = exePath;
    }

    // Наша власна папка проєктів (поруч із кодом LA_Viewer)
    public static string OwnProjectsRoot =>
        Path.Combine(FindCodeFolder() ?? AppContext.BaseDirectory, "Projects");

    // Папка Projects першої програми: якщо .exe лежить поруч із кодом
    // (є .csproj вище по дереву) — це <корінь коду>\Projects,
    // інакше (інстальована копія) — папка .exe\Projects
    public static string? FirstProjectsRoot
    {
        get
        {
            if (FirstAppExe == null || !File.Exists(FirstAppExe)) return null;
            var dir = Path.GetDirectoryName(FirstAppExe);
            var up = FindCodeFolder(Path.GetDirectoryName(FirstAppExe)!);
            string? baseDir = up ?? dir;
            return Path.Combine(baseDir!, "Projects");
        }
    }

    // Чи запущена перша програма зараз
    public static bool IsFirstAppRunning
    {
        get
        {
            if (FirstAppExe == null || !File.Exists(FirstAppExe)) return false;
            string name = Path.GetFileNameWithoutExtension(FirstAppExe);
            return System.Diagnostics.Process.GetProcessesByName(name).Length > 0;
        }
    }

    // Назва проєкту, відкритого зараз у першій програмі
    // (з заголовка її вікна: «Статистика характеристик ЛА — НазваПроєкту»).
    // null — проєкт ще не відкрито або заголовок недоступний.
    public static string? GetFirstAppProjectName()
    {
        if (FirstAppExe == null || !File.Exists(FirstAppExe)) return null;
        string procName = Path.GetFileNameWithoutExtension(FirstAppExe);
        try
        {
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(procName))
            {
                string title = p.MainWindowTitle;
                if (string.IsNullOrEmpty(title)) continue;
                int idx = title.IndexOf(" — ");
                if (idx >= 0 && idx + 3 < title.Length)
                    return title[(idx + 3)..].Trim();
            }
        }
        catch { /* процес міг завершитися */ }
        return null;
    }

    // Найсвіжіший проєкт у папці Projects (за останньою зміною файлів)
    public static string? FindLatestProject(string projectsRoot)
    {
        if (!Directory.Exists(projectsRoot)) return null;
        return Directory.GetDirectories(projectsRoot)
            .Select(d => (Path: d, Time: LatestWrite(d)))
            .OrderByDescending(x => x.Time)
            .Select(x => x.Path)
            .FirstOrDefault();
    }

    public static DateTime LatestWrite(string folder)
    {
        DateTime t = Directory.GetLastWriteTime(folder);
        try
        {
            foreach (var f in Directory.GetFiles(folder))
                t = MaxTime(t, File.GetLastWriteTime(f));
        }
        catch { /* папка може зникнути */ }
        return t;
    }

    private static DateTime MaxTime(DateTime a, DateTime b) => a > b ? a : b;

    // Шукає папку з .csproj вгору від вказаної (для розташування "поруч із кодом")
    private static string? FindCodeFolder(string? start = null)
    {
        var dir = start != null ? new DirectoryInfo(start) : new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            try
            {
                if (dir.GetFiles("*.csproj").Length > 0) return dir.FullName;
            }
            catch { return null; }
            dir = dir.Parent;
        }
        return null;
    }
}
