// ============================================================
// AverageCalculator.cs — ДАНІ «СЕРЕДНЬОГО ЛА».
// Спільні правила статистики (як у першій програмі):
// середнє чисел, найчастіше значення, формули розрахункових
// параметрів. Плюс рядки таблиці «Середнє ЛА / Своє середнє /
// Середнє кінцеве» та завантаження проєкту з папки / Excel.
// ============================================================
using System.Globalization;

namespace LA_Viewer;

public static class AverageCalculator
{
    public static bool TryNumber(string? value, out double number)
    {
        return double.TryParse(value?.Replace(',', '.'), NumberStyles.Float,
                   CultureInfo.InvariantCulture, out number) && double.IsFinite(number);
    }

    public static string? MostCommon(IEnumerable<string?> values)
    {
        return values.Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .GroupBy(x => x, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.First())
            .FirstOrDefault();
    }

    public static string? NumericAverage(IEnumerable<string?> values)
    {
        var numbers = values
            .Select(v => TryNumber(v, out var n) ? (double?)n : null)
            .Where(n => n.HasValue).Select(n => n!.Value)
            .ToList();
        return numbers.Count > 0
            ? numbers.Average().ToString("0.###", CultureInfo.InvariantCulture)
            : null;
    }

    // Значення середнього ЛА: «Своє середнє» має пріоритет,
    // для решти — середнє / найчастіше; розрахункові параметри — за формулами.
    public static Dictionary<string, string> BuildAverage(
        IReadOnlyCollection<Dictionary<string, string>> data,
        IReadOnlyDictionary<string, string> manual)
    {
        var result = new Dictionary<string, string>();
        foreach (var def in AllDefs())
        {
            if (manual.TryGetValue(def.Caption, out var own) && !string.IsNullOrWhiteSpace(own))
            {
                result[def.Caption] = own.Trim();
                continue;
            }

            var values = data.Select(d => d.GetValueOrDefault(def.Caption, "")).ToList();
            string? value = def.Kind == FieldKind.Number
                ? NumericAverage(values)
                : MostCommon(values);
            if (!string.IsNullOrEmpty(value))
                result[def.Caption] = value;
        }

        var captions = AllDefs().ToDictionary(d => d.Name, d => d.Caption);
        foreach (var (target, numerator, denominator) in ParameterDefinitions.Formulas)
        {
            string caption = captions[target];
            if (manual.TryGetValue(caption, out var own) && !string.IsNullOrWhiteSpace(own))
                continue;

            if (result.TryGetValue(captions[numerator], out var numText) &&
                result.TryGetValue(captions[denominator], out var denText) &&
                TryNumber(numText, out var a) && TryNumber(denText, out var b) && b != 0)
            {
                result[caption] = (a / b).ToString("0.###", CultureInfo.InvariantCulture);
            }
        }
        return result;
    }

    public static IEnumerable<ParamDef> AllDefs() =>
        ParameterDefinitions.General
            .Concat(ParameterDefinitions.Geometry)
            .Concat(ParameterDefinitions.Mass);

    public static ParamDef? FindDef(string caption) =>
        AllDefs().FirstOrDefault(d => d.Caption == caption);
}

// Один рядок таблиці середніх
public sealed class AverageRow
{
    public required ParamDef Def { get; init; }
    public string Average { get; set; } = "—";    // «Середнє ЛА»
    public string Own { get; set; } = "";         // «Своє середнє» (для правок)
    public string Final { get; set; } = "—";      // «Середнє кінцеве»
}

// Набір даних середнього ЛА поточного проєкту
public sealed class AverageData
{
    public string? ProjectPath { get; init; }     // папка проєкту (null — нічого не відкрито)
    public string SourceName { get; init; } = ""; // назва джерела для статусу
    public List<AverageRow> Rows { get; init; } = new();

    // Кінцеві значення (стовпець «Середнє кінцеве») для схеми та розрахунків
    public Dictionary<string, string> FinalValues =>
        Rows.Where(r => r.Final != "—" && r.Final.Length > 0)
            .ToDictionary(r => r.Def.Caption, r => r.Final);

    public string? FinalOf(string paramName)
    {
        var def = AverageCalculator.AllDefs().FirstOrDefault(d => d.Name == paramName);
        if (def == null) return null;
        return FinalValues.GetValueOrDefault(def.Caption);
    }

    public double? FinalNumber(string paramName) =>
        FinalOf(paramName) is { } s && AverageCalculator.TryNumber(s, out var n) ? n : null;
}

public static class AverageLoader
{
    // Список файлів ЛА у папці проєкту (ЛА_1, ЛА_2, ... — як у першій програмі)
    public static List<string> GetLaFiles(string projectPath) =>
        Directory.Exists(projectPath)
            ? Directory.GetFiles(projectPath, "*.txt")
                .OrderBy(f => int.TryParse(Path.GetFileNameWithoutExtension(f).Replace("ЛА_", ""), out int n) ? n : int.MaxValue)
                .ThenBy(f => f)
                .ToList()
            : new List<string>();

    public static Dictionary<string, string> LoadManual(string projectPath)
    {
        string path = Path.Combine(projectPath, "Середнє_ЛА.avg");
        return File.Exists(path) ? FileSaver.Load(path) : new Dictionary<string, string>();
    }

    public static void SaveManual(string projectPath, IReadOnlyDictionary<string, string> manual)
    {
        string path = Path.Combine(projectPath, "Середнє_ЛА.avg");
        var entries = manual
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
            .Select(kv => (kv.Key, kv.Value.Trim()))
            .ToList();
        if (entries.Count == 0)
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        FileSaver.Save(path, new Dictionary<string, List<(string, string)>>
        {
            ["Своє середнє"] = entries
        });
    }

    // Завантаження середніх із папки проєкту: ЛА_*.txt + Середнє_ЛА.avg
    public static AverageData FromFolder(string projectPath)
    {
        var files = GetLaFiles(projectPath);
        var data = files.Select(FileSaver.Load).ToList();
        var manual = LoadManual(projectPath);
        var final = AverageCalculator.BuildAverage(data, manual);

        var rows = new List<AverageRow>();
        foreach (var def in AverageCalculator.AllDefs())
        {
            var values = data.Select(d => d.GetValueOrDefault(def.Caption, "")).ToList();
            string average = def.Kind == FieldKind.Number
                ? (AverageCalculator.NumericAverage(values) ?? "—")
                : (AverageCalculator.MostCommon(values) ?? "—");
            string own = manual.TryGetValue(def.Caption, out var v) ? v : "";
            rows.Add(new AverageRow
            {
                Def = def,
                Average = average,
                Own = own,
                Final = final.GetValueOrDefault(def.Caption, "—")
            });
        }
        return new AverageData
        {
            ProjectPath = projectPath,
            SourceName = Path.GetFileName(projectPath.TrimEnd('\\', '/')),
            Rows = rows
        };
    }

    // Порожній набір для «Створити проєкт» / ручного вводу нових даних
    public static AverageData Empty(string projectPath, string sourceName) =>
        new()
        {
            ProjectPath = projectPath,
            SourceName = sourceName,
            Rows = AverageCalculator.AllDefs()
                .Select(d => new AverageRow { Def = d, Average = "—", Own = "", Final = "—" })
                .ToList()
        };

    // Завантаження середніх з Excel-файлу (стовпці «Середнє ЛА» / «Своє середнє» / «Середнє кінцеве»)
    public static AverageData FromExcel(string xlsxPath) =>
        ExcelAverageReader.Read(xlsxPath);
}
