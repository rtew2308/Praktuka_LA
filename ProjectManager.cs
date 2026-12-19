// ============================================================
// ProjectManager.cs — РОБОТА З ПРОЄКТОМ.
// Проєкт = папка "Проект_ЛА_N" з файлами ЛА_1.txt, ЛА_2.txt, ...
// ============================================================
namespace LA_App;

public class ProjectManager
{
    // Папка Projects, де створюються проєкти. Вона лежить поруч із файлами коду
    // (там, де LA_App.csproj): ...\LA_App\Projects\Проект_ЛА_1 тощо.
    public static string RootFolder => Path.Combine(FindProjectFolder(), "Projects");

    // Шукає папку з файлом LA_App.csproj, піднімаючись вгору від папки запуску
    // (програма запускається з bin\Debug\..., а нам потрібна папка проєкту).
    // Якщо .csproj не знайдено (наприклад, програму скопіювали окремо) —
    // використовується папка, з якої запущено програму.
    private static string FindProjectFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (dir.GetFiles("*.csproj").Length > 0)
                return dir.FullName;
            dir = dir.Parent;
        }
        return AppContext.BaseDirectory;
    }

    // Шлях до активного проєкту (null — проєкт ще не відкрито)
    public string? ProjectPath { get; private set; }

    public bool HasProject => ProjectPath != null;

    // Назва активного проєкту (ім'я папки)
    public string ProjectName => ProjectPath == null ? "" : Path.GetFileName(ProjectPath);

    // Перевірка назв, які використовуються як імена файлів / папок Windows.
    public static bool IsValidName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 ||
            name.EndsWith('.') || name.EndsWith(' ') ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name is "." or "..")
            return false;

        // Windows також не дозволяє зарезервовані імена пристроїв.
        string stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        return !System.Text.RegularExpressions.Regex.IsMatch(
            stem, @"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³])$");
    }

    public static bool ProjectNameAvailable(string name)
    {
        if (!IsValidName(name)) return false;
        string path = Path.Combine(RootFolder, name);
        return !Directory.Exists(path) && !File.Exists(path);
    }

    public bool LaNameAvailable(string name)
    {
        if (!HasProject || !IsValidName(name)) return false;
        string path = PathFromName(name);
        return !File.Exists(path) && !Directory.Exists(path);
    }

    // Створює папку проєкту та перший порожній запис. Поточний
    // проєкт змінюється тільки після успішного створення обох.
    public string CreateProject(string projectName, string firstLaName)
    {
        if (!ProjectNameAvailable(projectName) || !IsValidName(firstLaName))
            throw new IOException("Назва недопустима або проєкт уже існує.");

        string folder = Path.Combine(RootFolder, projectName);
        string firstPath = Path.Combine(folder, firstLaName + ".txt");
        Directory.CreateDirectory(RootFolder);
        Directory.CreateDirectory(folder);
        try
        {
            // CreateNew захищає наявний файл від перезапису.
            using (File.Open(firstPath, FileMode.CreateNew, FileAccess.Write)) { }
        }
        catch
        {
            // Не видаляємо папку з чужими файлами, якщо створення не вдалось.
            try { Directory.Delete(folder, recursive: false); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            throw;
        }

        ProjectPath = folder;
        return firstPath;
    }

    // Створює новий порожній запис в існуючому проєкті.
    public string CreateLa(string name)
    {
        if (!LaNameAvailable(name))
            throw new IOException("Назва недопустима або запис уже існує.");
        string path = PathFromName(name);
        using (File.Open(path, FileMode.CreateNew, FileAccess.Write)) { }
        return path;
    }

    // Робить активним проєкт з існуючої папки
    public void OpenProject(string folder) => ProjectPath = folder;

    // Список файлів ЛА активного проєкту, відсортований за номером (ЛА_2 перед ЛА_10)
    public List<string> GetLaFiles()
    {
        if (ProjectPath == null) return new List<string>();

        return Directory.GetFiles(ProjectPath, "*.txt")
            .OrderBy(f => int.TryParse(
                Path.GetFileNameWithoutExtension(f).Replace("ЛА_", ""), out int n) ? n : int.MaxValue)
            .ThenBy(f => f)
            .ToList();
    }

    // Вільна назва для нового файлу ЛА в активному проєкті
    public string GetFreeLaPath() => FileSaver.GetFreePath(ProjectPath!);

    // Повний шлях до файлу за назвою аркуша ("ЛА_3" -> ...\ЛА_3.txt)
    public string PathFromName(string name) => Path.Combine(ProjectPath!, name + ".txt");
}
