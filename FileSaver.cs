// ============================================================
// FileSaver.cs — ЗАПИС І ЧИТАННЯ ФАЙЛІВ ЛА.
// Формат файлу: розділи у квадратних дужках і рядки "Назва: значення".
// ============================================================
using System.Text;

namespace LA_Viewer;

public static class FileSaver
{
    // Знаходить першу вільну назву в папці: ЛА_1.txt, ЛА_2.txt, ...
    public static string GetFreePath(string folder)
    {
        int n = 1;
        string path;
        do
        {
            path = Path.Combine(folder, $"ЛА_{n}.txt");
            n++;
        } while (File.Exists(path)); // якщо файл існує — пробуємо наступний номер
        return path;
    }

    // Записує дані у вказаний файл (існуючий буде перезаписано)
    public static void Save(string path, Dictionary<string, List<(string Name, string Value)>> sections)
    {
        var sb = new StringBuilder();
        foreach (var section in sections)
        {
            sb.AppendLine($"[{section.Key}]");
            foreach (var (name, value) in section.Value)
                sb.AppendLine($"{name}: {value}");
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    // Читає файл і повертає словник: підпис параметра -> значення
    public static Dictionary<string, string> Load(string path)
    {
        var result = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            // Пропускаємо порожні рядки та заголовки розділів "[...]"
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('[')) continue;

            int colon = line.IndexOf(':'); // перше двокрапка відділяє назву від значення
            if (colon < 0) continue;

            result[line[..colon].Trim()] = line[(colon + 1)..].Trim();
        }
        return result;
    }
}
