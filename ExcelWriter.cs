// ============================================================
// ExcelWriter.cs — ЗБЕРЕЖЕННЯ ПРОЄКТУ В EXCEL (.xlsx) БЕЗ ClosedXML.
// Пише мінімальний xlsx (ZIP + XML): таблиця середнього ЛА —
// Найменування | Середнє ЛА | Своє середнє | Середнє кінцеве.
// «Середнє кінцеве» записується формулою (як у першій програмі):
// власне значення, інакше середнє; розрахункові параметри — діленням.
// ============================================================
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace LA_Viewer;

public static class ExcelWriter
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rels =
        "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ORels =
        "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace ContentNs =
        "http://schemas.openxmlformats.org/package/2006/content-types";

    // Створює <папка проєкту>\<назва проєкту>.xlsx і повертає шлях
    public static string ExportAverage(string projectPath, AverageData data)
    {
        string name = Path.GetFileName(projectPath.TrimEnd('\\', '/'));
        string path = Path.Combine(projectPath, name + ".xlsx");

        // ---- sheet1.xml ----
        var sheet = new XElement(Ns + "worksheet",
            new XElement(Ns + "cols",
                new XElement(Ns + "col", new XAttribute("min", 1), new XAttribute("max", 1),
                    new XAttribute("width", 36), new XAttribute("customWidth", 1)),
                new XElement(Ns + "col", new XAttribute("min", 2), new XAttribute("max", 4),
                    new XAttribute("width", 18), new XAttribute("customWidth", 1))),
            new XElement(Ns + "sheetData"));

        var sheetData = sheet.Element(Ns + "sheetData")!;
        int row = 1;

        void AddCell(XElement rowEl, int col, int style, string? text = null, double? num = null,
            string? formula = null)
        {
            string refName = ColName(col) + row;
            var c = new XElement(Ns + "c", new XAttribute("r", refName), new XAttribute("s", style));
            if (formula != null)
            {
                c.Add(new XElement(Ns + "f", formula));
            }
            else if (num.HasValue)
            {
                c.Add(new XElement(Ns + "v", num.Value.ToString("0.#####", CultureInfo.InvariantCulture)));
            }
            else if (text != null)
            {
                c.Add(new XAttribute("t", "inlineStr"),
                    new XElement(Ns + "is", new XElement(Ns + "t", text)));
            }
            rowEl.Add(c);
        }

        void AddRow(params (int Style, object? Value)[] cells)
        {
            var r = new XElement(Ns + "row", new XAttribute("r", row));
            int col = 1;
            foreach (var (style, value) in cells)
            {
                switch (value)
                {
                    case double d: AddCell(r, col++, style, num: d); break;
                    case string s: AddCell(r, col++, style, text: s); break;
                    default: AddCell(r, col++, style); break;
                }
            }
            sheetData.Add(r);
            row++;
        }

        // Шапка (стиль 2 — жирний, сірий)
        AddRow((2, "Найменування"), (2, "Середнє ЛА"), (2, "Своє середнє"), (2, "Середнє кінцеве"));

        var sections = new (string Title, ParamDef[] Defs)[]
        {
            ("Характеристики ЛА", ParameterDefinitions.General),
            ("Геометричні характеристики", ParameterDefinitions.Geometry),
            ("Масові характеристики", ParameterDefinitions.Mass)
        };

        var rowByCaption = new Dictionary<string, int>();
        var rows = data.Rows.ToDictionary(r => r.Def.Caption, r => r);

        foreach (var (title, defs) in sections)
        {
            AddRow((2, title));
            foreach (var def in defs)
            {
                int dataRow = row;   // номер поточного рядка (AddRow його інкрементує)
                rowByCaption[def.Caption] = dataRow;
                var r = rows[def.Caption];

                double? avgNum = r.Average != "—" && AverageCalculator.TryNumber(r.Average, out var an) ? an : null;
                double? ownNum = r.Own.Length > 0 && AverageCalculator.TryNumber(r.Own, out var on) ? on : null;

                var cells = new List<(int, object?)> { (0, def.Caption) };
                cells.Add(avgNum.HasValue ? (0, (object?)avgNum.Value) : (0, (object?)r.Average));
                cells.Add(ownNum.HasValue ? (3, (object?)ownNum.Value)
                    : r.Own.Length > 0 ? (3, (object?)r.Own) : (3, (object?)null));
                AddRow(cells.ToArray());

                // Формула кінцевого значення
                string avgRef = ColName(2) + dataRow;
                string ownRef = ColName(3) + dataRow;
                string finalRef = ColName(4) + dataRow;
                var formula = ParameterDefinitions.Formulas.FirstOrDefault(f => f.Target == def.Name);
                string f;
                if (formula.Target != null &&
                    TryCaptionRow(formula.Numerator, rowByCaption, out int numRow) &&
                    TryCaptionRow(formula.Denominator, rowByCaption, out int denRow))
                {
                    // Кінцеві значення чисельника/знаменника (колонка D)
                    string numRef = ColName(4) + numRow;
                    string denRef = ColName(4) + denRow;
                    f = $"IF({ownRef}<>\"\",{ownRef},IF({denRef}=0,{avgRef},IFERROR({numRef}/{denRef},{avgRef})))";
                }
                else
                {
                    f = $"IF({ownRef}<>\"\",{ownRef},{avgRef})";
                }
                var cr = sheetData.Elements().Last();
                cr.Add(new XElement(Ns + "c", new XAttribute("r", finalRef), new XAttribute("s", 4),
                    new XElement(Ns + "f", f)));
                row++;
            }
        }

        // ---- інші частини пакета ----
        var contentTypes = new XDocument(new XElement(ContentNs + "Types",
            new XElement(ContentNs + "Default", new XAttribute("Extension", "rels"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
            new XElement(ContentNs + "Default", new XAttribute("Extension", "xml"),
                new XAttribute("ContentType", "application/xml")),
            new XElement(ContentNs + "Override", new XAttribute("PartName", "/xl/workbook.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
            new XElement(ContentNs + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")),
            new XElement(ContentNs + "Override", new XAttribute("PartName", "/xl/styles.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"))));

        var rootRels = new XDocument(new XElement(Rels + "Relationships",
            new XElement(Rels + "Relationship", new XAttribute("Id", "rId1"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                new XAttribute("Target", "xl/workbook.xml"))));

        var workbook = new XDocument(new XElement(Ns + "workbook",
            new XAttribute(XNamespace.Xmlns + "r", ORels),
            new XElement(Ns + "sheets",
                new XElement(Ns + "sheet", new XAttribute("name", "Статистика"),
                    new XAttribute("sheetId", 1), new XAttribute(XNamespace.Xmlns + "r" + "id", "rId1")))));

        var workbookRels = new XDocument(new XElement(Rels + "Relationships",
            new XElement(Rels + "Relationship", new XAttribute("Id", "rId1"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                new XAttribute("Target", "worksheets/sheet1.xml")),
            new XElement(Rels + "Relationship", new XAttribute("Id", "rId2"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"),
                new XAttribute("Target", "styles.xml"))));

        var styles = new XDocument(new XElement(Ns + "styleSheet",
            new XElement(Ns + "fonts", new XAttribute("count", 2),
                new XElement(Ns + "font", new XElement(Ns + "sz", new XAttribute("val", 11)), new XElement(Ns + "name", new XAttribute("val", "Calibri"))),
                new XElement(Ns + "font", new XElement(Ns + "b"), new XElement(Ns + "sz", new XAttribute("val", 11)), new XElement(Ns + "name", new XAttribute("val", "Calibri")))),
            new XElement(Ns + "fills", new XAttribute("count", 5),
                new XElement(Ns + "fill", new XElement(Ns + "patternFill", new XAttribute("patternType", "none"))),
                new XElement(Ns + "fill", new XElement(Ns + "patternFill", new XAttribute("patternType", "gray125"))),
                new XElement(Ns + "fill", new XElement(Ns + "patternFill", new XAttribute("patternType", "solid"),
                    new XElement(Ns + "fgColor", new XAttribute("rgb", "FFE2E8F0")), new XElement(Ns + "bgColor", new XAttribute("indexed", 64)))),
                new XElement(Ns + "fill", new XElement(Ns + "patternFill", new XAttribute("patternType", "solid"),
                    new XElement(Ns + "fgColor", new XAttribute("rgb", "FFFFFAE6")), new XElement(Ns + "bgColor", new XAttribute("indexed", 64)))),
                new XElement(Ns + "fill", new XElement(Ns + "patternFill", new XAttribute("patternType", "solid"),
                    new XElement(Ns + "fgColor", new XAttribute("rgb", "FFEEF4FD")), new XElement(Ns + "bgColor", new XAttribute("indexed", 64))))),
            new XElement(Ns + "borders", new XAttribute("count", 1), new XElement(Ns + "border")),
            new XElement(Ns + "cellStyleXfs", new XAttribute("count", 1),
                new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0),
                    new XAttribute("fillId", 0), new XAttribute("borderId", 0))),
            new XElement(Ns + "cellXfs", new XAttribute("count", 5),
                new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0)),
                new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 1), new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0), new XAttribute("applyFont", 1)),
                new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 1), new XAttribute("fillId", 2), new XAttribute("borderId", 0), new XAttribute("xfId", 0), new XAttribute("applyFont", 1), new XAttribute("applyFill", 1)),
                new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 3), new XAttribute("borderId", 0), new XAttribute("xfId", 0), new XAttribute("applyFill", 1)),
                new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 4), new XAttribute("borderId", 0), new XAttribute("xfId", 0), new XAttribute("applyFill", 1)))));

        // ---- запис ZIP ----
        if (File.Exists(path)) File.Delete(path);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            WriteEntry(zip, "[Content_Types].xml", contentTypes);
            WriteEntry(zip, "_rels/.rels", rootRels);
            WriteEntry(zip, "xl/workbook.xml", workbook);
            WriteEntry(zip, "xl/_rels/workbook.xml.rels", workbookRels);
            WriteEntry(zip, "xl/worksheets/sheet1.xml", new XDocument(sheet));
            WriteEntry(zip, "xl/styles.xml", styles);
        }
        return path;
    }

    private static void WriteEntry(ZipArchive zip, string name, XDocument content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var s = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        content.Save(s, SaveOptions.DisableFormatting);
    }

    private static string ColName(int col)
    {
        string s = "";
        while (col > 0)
        {
            s = (char)('A' + (col - 1) % 26) + s;
            col = (col - 1) / 26;
        }
        return s;
    }

    private static bool TryCaptionRow(string paramName, Dictionary<string, int> rowByCaption, out int rowIndex)
    {
        var def = ParameterDefinitions.General.Concat(ParameterDefinitions.Geometry)
            .Concat(ParameterDefinitions.Mass).FirstOrDefault(d => d.Name == paramName);
        if (def != null)
            return rowByCaption.TryGetValue(def.Caption, out rowIndex);
        rowIndex = 0;
        return false;
    }
}
