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
}
