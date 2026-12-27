using System.Globalization;

namespace LA_App;

// Спільні правила статистики каталогу для таблиці та Excel.
internal static class ComparisonStatistics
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

    // Числове середнє рядка параметра; null, якщо жодного числа не введено.
    // Формат "0.###" з крапкою — як у решті програми.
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

    // Значення середнього ЛА: для параметрів з власним значенням
    // ("Своє середнє") береться воно, для решти — середнє або найчастіше.
    // Розрахункові параметри (див. ParameterDefinitions.Formulas) перераховуються
    // за формулами з кінцевих значень — так само, як у вкладці "Характеристики".
    // Саме за цим словником будується схема середнього ЛА.
    public static Dictionary<string, string> BuildAverage(
        IReadOnlyCollection<Dictionary<string, string>> data,
        IReadOnlyDictionary<string, string> manual)
    {
        var result = new Dictionary<string, string>();
        foreach (var def in ParameterDefinitions.General
                     .Concat(ParameterDefinitions.Geometry)
                     .Concat(ParameterDefinitions.Mass))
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

        // Формули: розрахункові параметри обчислюються з кінцевих значень.
        // Ручне значення в "Своє середнє" має пріоритет і не перераховується.
        var captions = ParameterDefinitions.General
            .Concat(ParameterDefinitions.Geometry)
            .Concat(ParameterDefinitions.Mass)
            .ToDictionary(d => d.Name, d => d.Caption);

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
            // якщо обчислити неможливо — залишається середнє значення (або параметр відсутній)
        }

        return result;
    }
}
