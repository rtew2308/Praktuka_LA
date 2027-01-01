// ============================================================
// ExcelExporter.cs — ЕКСПОРТ ПРОЄКТУ В EXCEL (.xlsx).
// Таблиця як у завданні: рядки — параметри, стовпці — ЛА_1, ЛА_2, ...
// В кінці додаються 3 стовпці, синхронізовані з вкладкою "Порівняння":
//   "Середнє ЛА"       — формула AVERAGE по всіх ЛА (текст — найчастіше значення);
//   "Своє середнє"     — власні значення, введені у вкладці "Порівняння"
//                        (читаються з файлу Середнє_ЛА.avg), поле для правок;
//   "Середнє кінцеве"  — формула: власне значення, якщо воно є, інакше "Середнє ЛА";
//                        розрахункові параметри — за формулами з кінцевих значень.
// Використовується бібліотека ClosedXML (підключена в LA_App.csproj).
// ============================================================
using ClosedXML.Excel;

namespace LA_App;

public static class ExcelExporter
{
    // Створює файл <папка проєкту>\<назва проєкту>.xlsx і повертає його шлях
    public static string Export(string projectPath, List<string> laFiles)
    {
        // Зчитуємо дані кожного ЛА
        var data = laFiles.Select(FileSaver.Load).ToList();

        // Власні середні ("Своє середнє"), введені у вкладці "Порівняння"
        string manualPath = Path.Combine(projectPath, "Середнє_ЛА.avg");
        var manual = File.Exists(manualPath)
            ? FileSaver.Load(manualPath)
            : new Dictionary<string, string>();

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Статистика");

        // Шапка: "Найменування ЛА" та назви файлів
        ws.Cell(1, 1).Value = "Найменування ЛА";
        for (int i = 0; i < laFiles.Count; i++)
            ws.Cell(1, i + 2).Value = Path.GetFileNameWithoutExtension(laFiles[i]);

        // Підсумкові стовпці, як у вкладці "Порівняння"
        int avgCol = laFiles.Count + 2;
        int ownCol = laFiles.Count + 3;
        int finalCol = laFiles.Count + 4;
        ws.Cell(1, avgCol).Value = "Середнє ЛА";
        ws.Cell(1, ownCol).Value = "Своє середнє";
        ws.Cell(1, finalCol).Value = "Середнє кінцеве";

        // Розділи таблиці з визначень параметрів
        var sections = new (string Title, ParamDef[] Defs)[]
        {
            ("Характеристики ЛА", ParameterDefinitions.General),
            ("Геометричні характеристики", ParameterDefinitions.Geometry),
            ("Масові характеристики", ParameterDefinitions.Mass)
        };

        // Підпис параметра -> номер рядка (для посилань у формулах)
        var rowByCaption = new Dictionary<string, int>();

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
                rowByCaption[def.Caption] = row;

                ws.Cell(row, 1).Value = def.Caption;
                bool hasNumbers = false; // чи є в рядку хоч одне число
                var texts = new List<string>();
                for (int i = 0; i < data.Count; i++)
                {
                    data[i].TryGetValue(def.Caption, out string? value);
                    value ??= "";

                    // Числа записуємо як числа, решту — як текст
                    if (def.Kind == FieldKind.Number && ComparisonStatistics.TryNumber(value, out double number))
                    {
                        ws.Cell(row, i + 2).Value = number;
                        hasNumbers = true;
                    }
                    else
                    {
                        ws.Cell(row, i + 2).Value = value;
                        if (!string.IsNullOrWhiteSpace(value)) texts.Add(value);
                    }
                }

                // "Середнє ЛА": AVERAGE ігнорує порожні клітинки; текст — найчастіше значення
                var avgCell = ws.Cell(row, avgCol);
                string? common = null;
                if (hasNumbers)
                {
                    string first = ws.Cell(row, 2).Address.ToStringRelative();
                    string last = ws.Cell(row, laFiles.Count + 1).Address.ToStringRelative();
                    avgCell.FormulaA1 = $"AVERAGE({first}:{last})";
                    avgCell.Style.NumberFormat.Format = "0.###";
                }
                else if (def.Kind != FieldKind.Number &&
                         ComparisonStatistics.MostCommon(texts) is string c)
                {
                    avgCell.Value = c;
                    common = c;
                }

                // "Своє середнє" — з файлу проєкту (жовте поле для правок)
                var ownCell = ws.Cell(row, ownCol);
                ownCell.Style.Fill.BackgroundColor = XLColor.FromArgb(255, 250, 230);
                bool ownSet = false;
                if (manual.TryGetValue(def.Caption, out var own) && !string.IsNullOrWhiteSpace(own))
                {
                    own = own.Trim();
                    if (ComparisonStatistics.TryNumber(own, out double ownNumber))
                        ownCell.Value = ownNumber;
                    else
                        ownCell.Value = own;
                    ownSet = true;
                }

                // "Середнє кінцеве": власне значення, інакше "Середнє ЛА";
                // розрахункові параметри — за формулами з кінцевих значень
                var finalCell = ws.Cell(row, finalCol);
                finalCell.Style.Fill.BackgroundColor = XLColor.FromArgb(238, 244, 253);
                string avgRef = avgCell.Address.ToStringRelative();
                string ownRef = ownCell.Address.ToStringRelative();

                var formula = ParameterDefinitions.Formulas.FirstOrDefault(f => f.Target == def.Name);
                if (formula.Target != null &&
                    TryGetCaptionRow(formula.Numerator, rowByCaption, out int numRow) &&
                    TryGetCaptionRow(formula.Denominator, rowByCaption, out int denRow))
                {
                    string numRef = ws.Cell(numRow, finalCol).Address.ToStringRelative();
                    string denRef = ws.Cell(denRow, finalCol).Address.ToStringRelative();
                    if (ownSet)
                        finalCell.FormulaA1 = $"IF({ownRef}<>\"\",{ownRef},IF({denRef}=0,{avgRef},IFERROR({numRef}/{denRef},{avgRef})))";
                    else
                        finalCell.FormulaA1 = $"IF({denRef}=0,{avgRef},IFERROR({numRef}/{denRef},{avgRef}))";
                    finalCell.Style.NumberFormat.Format = "0.###";
                }
                else if (ownSet && !hasNumbers && common == null)
                {
                    finalCell.FormulaA1 = $"{ownRef}";
                }
                else if (ownSet || hasNumbers || common != null)
                {
                    finalCell.FormulaA1 = $"IF({ownRef}<>\"\",{ownRef},{avgRef})";
                    if (def.Kind == FieldKind.Number)
                        finalCell.Style.NumberFormat.Format = "0.###";
                }

                row++;
            }
        }

        // Зовнішній вигляд: шапка жирна, закріплені перший рядок і стовпець
        ws.Row(1).Style.Font.Bold = true;
        ws.SheetView.FreezeRows(1);
        ws.SheetView.FreezeColumns(1);

        // Автопідбір ширини. Якщо вимірювання шрифтів недоступне
        // (наприклад, захищена папка C:\Windows\Fonts\Mysql) —
        // ставимо ширину приблизно за довжиною тексту.
        try
        {
            ws.Columns(1, laFiles.Count + 1).AdjustToContents();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            ws.Column(1).Width = 34;
            for (int i = 0; i < laFiles.Count; i++)
                ws.Column(i + 2).Width = Math.Max(12,
                    Path.GetFileNameWithoutExtension(laFiles[i]).Length + 3);
        }

        ws.Column(avgCol).Width = 18;
        ws.Column(ownCol).Width = 18;
        ws.Column(finalCol).Width = 18;
        ws.Range(1, avgCol, 1, finalCol).Style.Fill.BackgroundColor = XLColor.LightGray;

        string path = Path.Combine(projectPath, Path.GetFileName(projectPath) + ".xlsx");
        workbook.SaveAs(path); // якщо файл відкритий в Excel — буде IOException
        return path;
    }

    // Підпис параметра за його назвою -> номер рядка (для посилань у формулах)
    private static bool TryGetCaptionRow(string paramName, Dictionary<string, int> rowByCaption, out int rowIndex)
    {
        var def = ParameterDefinitions.General
            .Concat(ParameterDefinitions.Geometry)
            .Concat(ParameterDefinitions.Mass)
            .FirstOrDefault(d => d.Name == paramName);
        if (def != null)
            return rowByCaption.TryGetValue(def.Caption, out rowIndex);
        rowIndex = 0;
        return false;
    }
}
