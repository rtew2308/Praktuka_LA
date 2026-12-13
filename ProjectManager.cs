// ============================================================
// ProjectManager.cs — РОБОТА З ПРОЄКТОМ.
// Проєкт = папка "Проект_ЛА_N" з файлами ЛА_1.txt, ЛА_2.txt, ...
// ============================================================
namespace LA_App;

public class ProjectManager
{
    private const string ProjectPrefix = "Проект_ЛА_";

    // Папка Saves, де створюються проєкти. Вона лежить поруч із файлами коду
    // (там, де LA_App.csproj): ...\LA_App\Saves\Проект_ЛА_1 тощо.
    public static string RootFolder => Path.Combine(FindProjectFolder(), "Saves");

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

    // Створює нову папку Проект_ЛА_1, Проект_ЛА_2, ... і робить її активною
    public void CreateProject()
    {
        Directory.CreateDirectory(RootFolder);
        int n = 1;
        string path;
        do
        {
            path = Path.Combine(RootFolder, $"{ProjectPrefix}{n}");
            n++;
        } while (Directory.Exists(path));

        Directory.CreateDirectory(path);
        ProjectPath = path;
    }

    // Робить активним проєкт з існуючої папки
    public void OpenProject(string folder) => ProjectPath = folder;

    // Список файлів ЛА активного проєкту, відсортований за номером (ЛА_2 перед ЛА_10)
    public List<string> GetLaFiles()
    {
        if (ProjectPath == null) return new List<string>();

        return Directory.GetFiles(ProjectPath, "ЛА_*.txt")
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
