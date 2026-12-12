// ============================================================
// FileSaver.cs — ЗБЕРЕЖЕННЯ У ФАЙЛ.
// Підбирає вільну назву ЛА_1.txt, ЛА_2.txt, ... і записує дані.
// ============================================================
using System.Text;

namespace LA_App;

public static class FileSaver
{
    // Папка для файлів: "SavedLA" поруч із програмою
    public static string SaveFolder =>
        Path.Combine(AppContext.BaseDirectory, "SavedLA");

    // Знаходить першу назву, якої ще не існує: ЛА_1, ЛА_2, ЛА_3...
    public static string GetFreePath()
    {
        Directory.CreateDirectory(SaveFolder); // створити папку, якщо її немає
        int n = 1;
        string path;
        do
        {
            path = Path.Combine(SaveFolder, $"ЛА_{n}.txt");
            n++;
        } while (File.Exists(path));           // якщо файл є — пробуємо наступний номер
        return path;
    }

    // Записує всі параметри у файл формату "Назва: значення".
    // sections: назва розділу -> список (назва параметра, значення)
    public static string Save(Dictionary<string, List<(string Name, string Value)>> sections)
    {
        string path = GetFreePath();
        var sb = new StringBuilder();
        foreach (var section in sections)
        {
            sb.AppendLine($"[{section.Key}]");
            foreach (var (name, value) in section.Value)
                sb.AppendLine($"{name}: {value}");
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
