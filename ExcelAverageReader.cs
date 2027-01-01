// ============================================================
// ExcelAverageReader.cs — ЧИТАННЯ СЕРЕДНІХ З .xlsx БЕЗ ClosedXML.
// Розбирає xlsx як ZIP/XML (sheet1.xml + sharedStrings.xml) і
// самостійно обчислює формули, які записує перша програма:
// AVERAGE(діапазон), IF(умова;a;b), IFERROR(a;b), посилання
// на клітинки та арифметика. Підтримує і старий формат
// («Середнє / найчастіше» + «Фінальне значення»), і новий.
// ============================================================
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace LA_Viewer;

public static class ExcelAverageReader
{
    private sealed class Cell
    {
        public string? Formula;
        public double? Number;
        public string? Text;
        public bool IsBlank => Formula == null && Number == null && Text == null;
    }

    // ---------- Читання xlsx ----------

    public static AverageData Read(string xlsxPath)
    {
        using var zip = ZipFile.OpenRead(xlsxPath);
        // sharedStrings може бути відсутнім (мінімальні файли без спільних рядків)
        var sst = zip.GetEntry("xl/sharedStrings.xml") is { } sstEntry
            ? ParseSharedStrings(ReadEntry(zip, "xl/sharedStrings.xml"))
            : new List<string>();
        var sheet = XDocument.Parse(ReadEntry(zip, "xl/worksheets/sheet1.xml")).Root!;
        var map = ParseSheet(sheet, sst);

        // Заголовки (рядок 1)
        var header = new Dictionary<int, string>();
        foreach (var ((row, col), cell) in map)
            if (row == 1 && cell.Text != null)
                header[col] = cell.Text;

        int paramCol = header.FirstOrDefault(kv => kv.Value.Contains("Найменування")).Key;
        if (paramCol == 0) paramCol = 1;

        int avgCol = FindHeader(header, "Середнє ЛА", "Середнє / найчастіше", "Середнє значення");
        bool oldFormat = false;
        int ownCol = FindHeader(header, "Своє середнє");
        if (ownCol == 0)
        {
            ownCol = FindHeader(header, "Фінальне значення", "Фінальне");
            oldFormat = ownCol != 0;
        }
        int finalCol = FindHeader(header, "Середнє кінцеве");

        var known = AverageCalculator.AllDefs().Select(d => d.Caption).ToHashSet();
        var rows = new List<AverageRow>();

        foreach (int rowNum in map.Keys.Select(k => k.Row).Where(r => r > 1).Distinct().OrderBy(r => r))
        {
            string? caption = CellText(map, rowNum, paramCol);
            if (caption == null || !known.Contains(caption)) continue;   // рядки-заголовки розділів

            var def = AverageCalculator.FindDef(caption)!;
            string avg = FormatValue(EvalCell(map, rowNum, avgCol));
            string own = FormatOwn(EvalCell(map, rowNum, ownCol));

            if (oldFormat)
            {
                // У старому форматі «Фінальне значення» дорівнювало середньому,
                // поки користувач не вписав своє — беремо лише відмінні значення
                if (own == avg) own = "";
            }

            string final = finalCol > 0
                ? FormatValue(EvalCell(map, rowNum, finalCol))
                : (own.Length > 0 ? own : avg);

            rows.Add(new AverageRow { Def = def, Average = avg, Own = own, Final = final });
        }

        // Параметри, яких не було в таблиці, додаємо порожніми
        foreach (var def in AverageCalculator.AllDefs())
            if (rows.All(r => r.Def != def))
                rows.Add(new AverageRow { Def = def, Average = "—", Own = "", Final = "—" });

        return new AverageData
        {
            ProjectPath = Path.GetDirectoryName(Path.GetFullPath(xlsxPath)),
            SourceName = Path.GetFileName(xlsxPath),
            Rows = rows
        };
    }

    private static string ReadEntry(ZipArchive zip, string name)
    {
        using var s = new StreamReader(zip.GetEntry(name)!.Open(), Encoding.UTF8);
        return s.ReadToEnd();
    }

    private static List<string> ParseSharedStrings(string xml)
    {
        var sst = XDocument.Parse(xml).Root!;
        return sst.Elements()
            .Select(e => string.Concat(e.Elements().Where(x => x.Name.LocalName == "t").Select(t => t.Value)))
            .ToList();
    }

    private static Dictionary<(int Row, int Col), Cell> ParseSheet(XElement sheet, List<string> sst)
    {
        var map = new Dictionary<(int, int), Cell>();
        foreach (var rowEl in sheet.Descendants().Where(e => e.Name.LocalName == "row"))
        {
            int row = int.Parse((string)rowEl.Attribute("r")!);
            foreach (var c in rowEl.Elements().Where(e => e.Name.LocalName == "c"))
            {
                string rf = (string)c.Attribute("r")!;
                int col = 0;
                foreach (char ch in rf.Where(char.IsLetter)) col = col * 26 + (ch - 'A' + 1);

                string t = (string?)c.Attribute("t") ?? "";
                string? f = c.Elements().FirstOrDefault(e => e.Name.LocalName == "f")?.Value;
                string? v = c.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value;

                var cell = new Cell { Formula = f };
                if (v != null)
                {
                    if (t == "s" && int.TryParse(v, out int idx) && idx < sst.Count) cell.Text = sst[idx];
                    else if (t == "str") cell.Text = v;
                    else if (t == "b") cell.Text = v == "1" ? "TRUE" : "FALSE";
                    else if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double num)) cell.Number = num;
                    else cell.Text = v;
                }
                else if (t == "inlineStr")
                {
                    // текст лежить у <is><t>...</t></is>
                    cell.Text = string.Concat(
                        c.Elements().Where(e => e.Name.LocalName == "is")
                            .Elements().Where(e => e.Name.LocalName == "t")
                            .Select(x => x.Value));
                }
                map[(row, col)] = cell;
            }
        }
        return map;
    }

    private static int FindHeader(Dictionary<int, string> header, params string[] names) =>
        header.Where(kv => names.Any(n => kv.Value.Trim().Equals(n, StringComparison.OrdinalIgnoreCase)))
            .Select(kv => kv.Key)
            .DefaultIfEmpty(0)
            .First();

    private static string? CellText(Dictionary<(int Row, int Col), Cell> map, int row, int col) =>
        map.TryGetValue((row, col), out var c) ? c.Text : null;

    private static string FormatValue(object? v) => v switch
    {
        null => "—",
        double d => d.ToString("0.###", CultureInfo.InvariantCulture),
        string s => s.Trim(),
        bool b => b ? "TRUE" : "FALSE",
        _ => v.ToString() ?? "—"
    };

    // Для «Своє середнє» порожня клітинка — порожній рядок (а не «—»)
    private static string FormatOwn(object? v) => v switch
    {
        null => "",
        double d => d.ToString("0.###", CultureInfo.InvariantCulture),
        string s => s.Trim(),
        bool b => b ? "TRUE" : "FALSE",
        _ => v.ToString() ?? ""
    };

    // ---------- Обчислення формул ----------

    private static object? EvalCell(Dictionary<(int Row, int Col), Cell> map, int row, int col) =>
        EvalCell(map, row, col, new HashSet<string>());

    private static object? EvalCell(Dictionary<(int Row, int Col), Cell> map, int row, int col,
        HashSet<string> visited)
    {
        if (col <= 0 || row <= 0) return null;
        if (!map.TryGetValue((row, col), out var cell) || cell.IsBlank) return null;
        if (cell.Number.HasValue) return cell.Number.Value;
        if (cell.Text != null) return cell.Text;
        if (cell.Formula == null) return null;

        string key = $"{row},{col}";
        if (!visited.Add(key)) return null;   // захист від циклів
        try { return new Parser(cell.Formula, map, visited).ParseExpr(); }
        finally { visited.Remove(key); }
    }

    private sealed class Parser
    {
        private readonly string _s;
        private readonly Dictionary<(int Row, int Col), Cell> _map;
        private readonly HashSet<string> _visited;
        private int _pos;

        public Parser(string s, Dictionary<(int Row, int Col), Cell> map, HashSet<string> visited)
        {
            _s = s.Trim(); _map = map; _visited = visited;
        }

        private char Cur => _pos < _s.Length ? _s[_pos] : '\0';
        private char Peek(int k) => _pos + k < _s.Length ? _s[_pos + k] : '\0';

        private void SkipWs() { while (Cur is ' ' or '\t') _pos++; }

        public object? ParseExpr()
        {
            object? left = ParseAdd();
            SkipWs();
            string? op = Cur switch
            {
                '=' when Peek(1) != '=' => "=",
                '<' when Peek(1) == '>' => "<>",
                '<' when Peek(1) == '=' => "<=",
                '>' when Peek(1) == '=' => ">=",
                '<' => "<",
                '>' => ">",
                _ => null
            };
            if (op == null) return left;
            _pos += op.Length;
            object? right = ParseAdd();
            return Compare(left, right, op);
        }

        private object? ParseAdd()
        {
            object? v = ParseMul();
            while (true)
            {
                SkipWs();
                if (Cur == '+') { _pos++; v = Arith(v, ParseMul(), '+'); }
                else if (Cur == '-') { _pos++; v = Arith(v, ParseMul(), '-'); }
                else return v;
            }
        }

        private object? ParseMul()
        {
            object? v = ParseUnary();
            while (true)
            {
                SkipWs();
                if (Cur == '*') { _pos++; v = Arith(v, ParseUnary(), '*'); }
                else if (Cur == '/') { _pos++; v = Arith(v, ParseUnary(), '/'); }
                else return v;
            }
        }

        private object? ParseUnary()
        {
            SkipWs();
            if (Cur == '-') { _pos++; object? v = ParseUnary(); return v is double d ? -d : v; }
            return ParsePrimary();
        }

        private object? ParsePrimary()
        {
            SkipWs();
            if (Cur == '(')
            {
                _pos++;
                object? v = ParseExpr();
                SkipWs();
                if (Cur == ')') _pos++;
                return v;
            }
            if (Cur == '"') return ParseString();
            if (char.IsDigit(Cur) || (Cur == '.' && char.IsDigit(Peek(1)))) return ParseNumber();

            if (char.IsLetter(Cur))
            {
                int save = _pos;
                string letters = "";
                while (char.IsLetter(Cur)) { letters += Cur; _pos++; }
                if (letters.Length is >= 1 and <= 3 && char.IsDigit(Cur))
                {
                    // посилання на клітинку: E3, D15, F11...
                    string digits = ReadDigits();
                    return EvalCell(_map, int.Parse(digits), ColOf(letters.ToUpperInvariant()), _visited);
                }
                _pos = save;
                string token = ReadIdentifier();
                if (Cur == '(') return Call(token);
                return null;
            }
            _pos++;
            return null;
        }

        private object? Call(string name)
        {
            _pos++; // '('
            var args = ReadArgs();
            switch (name.ToUpperInvariant())
            {
                case "AVERAGE":
                    return Average(args.Count > 0 ? args[0].Raw : "");
                case "IF":
                {
                    if (args.Count < 3) return null;
                    bool take = ToBool(args[0].Value);
                    return take ? args[1].Value : args[2].Value;
                }
                case "IFERROR":
                {
                    if (args.Count < 2) return null;
                    try { return args[0].Value ?? args[1].Value; }
                    catch { return args[1].Value; }
                }
                default:
                    return null;
            }
        }

        // Дужка вже відкрита — читаємо аргументи до закриваючої.
        // Raw — точний текст аргументу (для AVERAGE з діапазонами "B3:C3")
        private List<(string Raw, object? Value)> ReadArgs()
        {
            var args = new List<(string, object?)>();
            SkipWs();
            if (Cur == ')') { _pos++; return args; }

            while (true)
            {
                int start = _pos;
                object? value = ParseExpr();   // для діапазону "B3:C3" зупиниться на ':'
                while (Cur is not ',' and not ')' and not '\0') _pos++;   // доїдаємо залишок
                args.Add((_s[start.._pos].Trim(), value));

                SkipWs();
                if (Cur == ',') { _pos++; SkipWs(); continue; }
                if (Cur == ')') { _pos++; return args; }
                _pos++; // невідомий символ — пропускаємо
            }
        }

        private object? Average(object? arg)
        {
            if (arg is not string s) return null;
            var nums = new List<double>();
            if (TryRefRange(s, out (int Row, int Col) a, out (int Row, int Col) b))
            {
                for (int r = Math.Min(a.Row, b.Row); r <= Math.Max(a.Row, b.Row); r++)
                    for (int c = Math.Min(a.Col, b.Col); c <= Math.Max(a.Col, b.Col); c++)
                        if (EvalCell(_map, r, c, _visited) is double d)
                            nums.Add(d);
            }
            return nums.Count > 0 ? nums.Average() : null;
        }

        private static bool TryRefRange(string s, out (int Row, int Col) a, out (int Row, int Col) b)
        {
            a = b = default;
            int colon = s.IndexOf(':');
            if (colon <= 0) return false;
            if (!TryRef(s[..colon].Trim(), out a)) return false;
            if (!TryRef(s[(colon + 1)..].Trim(), out b)) return false;
            return true;
        }

        private static bool TryRef(string s, out (int Row, int Col) rc)
        {
            rc = default;
            int i = 0;
            int col = 0;
            while (i < s.Length && char.IsLetter(s[i])) { col = col * 26 + (char.ToUpperInvariant(s[i]) - 'A' + 1); i++; }
            if (col == 0 || i == 0 || i >= s.Length) return false;
            int row = 0;
            while (i < s.Length && char.IsDigit(s[i])) { row = row * 10 + (s[i] - '0'); i++; }
            if (row == 0 || i != s.Length) return false;
            rc = (row, col);
            return true;
        }

        private static int ColOf(string letters)
        {
            int col = 0;
            foreach (char ch in letters) col = col * 26 + (ch - 'A' + 1);
            return col;
        }

        private string ParseString()
        {
            _pos++; // відкриваюча лапка
            var sb = new StringBuilder();
            while (Cur != '"' && Cur != '\0') { sb.Append(Cur); _pos++; }
            if (Cur == '"') _pos++;
            return sb.ToString();
        }

        private double ParseNumber()
        {
            int start = _pos;
            while (char.IsDigit(Cur) || Cur == '.') _pos++;
            double.TryParse(_s[start.._pos], NumberStyles.Float, CultureInfo.InvariantCulture, out double n);
            return n;
        }

        private string ReadIdentifier()
        {
            int start = _pos;
            while (char.IsLetterOrDigit(Cur) || Cur is '_' or '.') _pos++;
            return _s[start.._pos];
        }

        private string ReadDigits()
        {
            int start = _pos;
            while (char.IsDigit(Cur)) _pos++;
            return _s[start.._pos];
        }

        private static bool ToBool(object? v) => v switch
        {
            bool b => b,
            double d => d != 0,
            string s => s.Length > 0,
            _ => false
        };

        private static object? Compare(object? l, object? r, string op)
        {
            // Порожня клітинка: 0 для чисел, "" для тексту (як в Excel)
            if (l is null) l = r is double ? 0.0 : "";
            if (r is null) r = l is double ? 0.0 : "";
            int cmp;
            if (l is double dl && r is double dr) cmp = dl.CompareTo(dr);
            else
            {
                string ls = l is null ? "" : l is double ? ((double)l).ToString("0.###", CultureInfo.InvariantCulture) : l.ToString()!;
                string rs = r is null ? "" : r is double ? ((double)r).ToString("0.###", CultureInfo.InvariantCulture) : r.ToString()!;
                cmp = string.CompareOrdinal(ls, rs);
            }
            return op switch
            {
                "=" => cmp == 0,
                "<>" => cmp != 0,
                "<" => cmp < 0,
                ">" => cmp > 0,
                "<=" => cmp <= 0,
                ">=" => cmp >= 0,
                _ => false
            };
        }

        private static object? Arith(object? l, object? r, char op)
        {
            if (l is double a && r is double b)
                return op switch
                {
                    '+' => a + b,
                    '-' => a - b,
                    '*' => a * b,
                    '/' => b == 0 ? null : a / b,
                    _ => null
                };
            return null;
        }
    }
}
