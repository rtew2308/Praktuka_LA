// ============================================================
// ExcelExporter.cs — ЕКСПОРТ ПРОЄКТУ В EXCEL (.xlsx).
// Таблиця як у завданні: рядки — параметри, стовпці — ЛА_1, ЛА_2, ...
// В кінці додаються 2 стовпці: "Середнє значення" (формула) і "Фінальне значення" (для правок).
// Використовується бібліотека ClosedXML (підключена в LA_App.csproj).
// ============================================================
using System.Globalization;
using ClosedXML.Excel;

namespace LA_App;

public static class ExcelExporter
{
    // Створює файл <папка проєкту>\<назва проєкту>.xlsx і повертає його шлях
    public static string Export(string projectPath, List<string> laFiles)
    {
        // Зчитуємо дані кожного ЛА
        var data = laFiles.Select(FileSaver.Load).ToList();

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Статистика");

        // Шапка: "Найменування ЛА" та назви файлів
        ws.Cell(1, 1).Value = "Найменування ЛА";
        for (int i = 0; i < laFiles.Count; i++)
            ws.Cell(1, i + 2).Value = Path.GetFileNameWithoutExtension(laFiles[i]);

        // Два додаткових стовпці в кінці: середнє та фінальне значення
        int avgCol = laFiles.Count + 2;
        int finalCol = laFiles.Count + 3;
        ws.Cell(1, avgCol).Value = "Середнє значення";
        ws.Cell(1, finalCol).Value = "Фінальне значення";

        // Розділи таблиці з визначень параметрів
        var sections = new (string Title, ParamDef[] Defs)[]
        {
            ("Характеристики ЛА", ParameterDefinitions.General),
            ("Геометричні характеристики", ParameterDefinitions.Geometry),
            ("Масові характеристики", ParameterDefinitions.Mass)
        };

        int row = 2;
        foreach (var (title, defs) in sections)
        {
            // Рядок-заголовок розділу
            ws.Cell(row, 1).Value = title;
            ws.Range(row, 1, row, finalCol).Style.Font.Bold = true;
            ws.Range(row, 1, row, finalCol).Style.Fill.BackgroundColor = XLColor.LightGray;
            row++;

            foreach (var def in defs)
            {
                ws.Cell(row, 1).Value = def.Caption;
                bool hasNumbers = false; // чи є в рядку хоч одне число
                var texts = new List<string>(); // непорожні текстові значення рядка
                for (int i = 0; i < data.Count; i++)
                {
                    data[i].TryGetValue(def.Caption, out string? value);
                    value ??= "";

                    // Числа записуємо як числа, решту — як текст
                    if (double.TryParse(value.Replace(',', '.'), NumberStyles.Float,
                            CultureInfo.InvariantCulture, out double number))
                    {
                        ws.Cell(row, i + 2).Value = number;
                        hasNumbers = true;
                    }
                    else
                    {
                        ws.Cell(row, i + 2).Value = value;
                        if (value != "") texts.Add(value);
                    }
                }

                // Фінальне значення виділяємо кольором — це стовпець для правок
                ws.Cell(row, finalCol).Style.Fill.BackgroundColor = XLColor.LightYellow;

                // Середнє — лише для числових параметрів. Це формула, тому при зміні
                // значень у таблиці вона перераховується. AVERAGE ігнорує порожні клітинки.
                if (hasNumbers)
                {
                    string first = ws.Cell(row, 2).Address.ToStringRelative();
                    string last = ws.Cell(row, laFiles.Count + 1).Address.ToStringRelative();
                    ws.Cell(row, avgCol).FormulaA1 = $"AVERAGE({first}:{last})";
                    ws.Cell(row, avgCol).Style.NumberFormat.Format = "0.###";

                    // Фінальне спочатку дорівнює середньому; користувач може
                    // вписати своє число, а середнє при цьому залишається поруч
                    string avg = ws.Cell(row, avgCol).Address.ToStringRelative();
                    ws.Cell(row, finalCol).FormulaA1 = avg;
                    ws.Cell(row, finalCol).Style.NumberFormat.Format = "0.###";
                }
                else if (texts.Count > 0)
                {
                    // Якісні параметри (списки, текст): обираємо значення, якого більше всього.
                    // GroupBy зберігає порядок появи, тому при рівній кількості
                    // береться те, що зустрілось першим (ЛА з меншим номером).
                    string winner = texts
                        .GroupBy(t => t)
                        .OrderByDescending(g => g.Count())
                        .First().Key;

                    ws.Cell(row, avgCol).Value = winner;

                    // Фінальне значення — посилання на вибране
                    ws.Cell(row, finalCol).FormulaA1 = ws.Cell(row, avgCol).Address.ToStringRelative();
                }
                row++;
            }
        }

        // Зовнішній вигляд: шапка жирна, закріплені перший рядок і стовпець
        ws.Row(1).Style.Font.Bold = true;
        ws.SheetView.FreezeRows(1);
        ws.SheetView.FreezeColumns(1);
        ws.Columns(1, laFiles.Count + 1).AdjustToContents();
        ws.Column(avgCol).Width = 20;
        ws.Column(finalCol).Width = 20;
        ws.Range(1, avgCol, 1, finalCol).Style.Fill.BackgroundColor = XLColor.LightGray;

        string path = Path.Combine(projectPath, Path.GetFileName(projectPath) + ".xlsx");
        workbook.SaveAs(path); // якщо файл відкритий в Excel — буде IOException
        return path;
    }
}
