// ============================================================
// CompartmentData.cs — МОДЕЛЬ ВІДСІКІВ І РОЗРАХУНКИ.
// Відсіки: назва, маси (кг), координата центру (мм).
// Двигун (обов'язковий перший відсік): mдп1 (повний запас)
// та mдп2 (нульовий запас; автоматично mдп2 = mдп1 · 0,3
// або вручну). Консолі крила й руля: маса за типом
// конструкції. Центр мас: xц.м = Σ(m·X) / Σm для двох випадків.
// ============================================================
using System.Globalization;

namespace LA_Viewer;

public sealed class Compartment
{
    public string Name { get; set; } = "";
    public string M1 { get; set; } = "";   // повний запас палива (двигун) / маса (інші)
    public string M2 { get; set; } = "";   // нульовий запас (двигун)
    public string X { get; set; } = "";    // координата центру, мм
    public string Length { get; set; } = "";   // довжина відсіку, мм
    public bool IsEngine { get; init; }
    public bool AutoM2 { get; set; } = true;   // m2 = m1 · 0,3
}

public static class CompartmentCalc
{
    public const double EngineMassFactor = 0.3;   // mдп2 = mдп1 · 0,3

    // Коефіцієнт конструкції для маси консолі
    public static double TypeFactor(int type) => type switch
    {
        0 => 1.0,   // цільнометалева
        1 => 0.5,   // лонжеронна
        2 => 0.3,   // з сотовим наповнювачем
        _ => 1.0
    };

    public static bool TryNum(string? s, out double v) =>
        AverageCalculator.TryNumber(s, out v);

    private static string Caption(string name) =>
        ParameterDefinitions.General.Concat(ParameterDefinitions.Geometry)
            .Concat(ParameterDefinitions.Mass).First(d => d.Name == name).Caption;

    // Площа однієї консолі крила: S2кр/2, інакше (Sкр − d·b0)/2
    public static double? ConsoleAreaWing(IReadOnlyDictionary<string, string> values)
    {
        if (values.TryGetValue(Caption("Площа двох консолей"), out var s2) && TryNum(s2, out var n2))
            return n2 / 2;
        if (values.TryGetValue(Caption("Площа крила"), out var sk) && TryNum(sk, out var nk) &&
            values.TryGetValue(Caption("Діаметр корпусу"), out var sd) && TryNum(sd, out var nd) &&
            values.TryGetValue(Caption("Довжина хорди крила у точці кріплення до корпусу"), out var sb) && TryNum(sb, out var nb))
            return (nk - nd * nb) / 2;
        return null;
    }

    // Площа однієї консолі керуючої поверхні
    public static double? ConsoleAreaCtrl(IReadOnlyDictionary<string, string> values) =>
        values.TryGetValue(Caption("Площа консолі керуючої поверхні"), out var s) && TryNum(s, out var n) ? n : null;

    // Маса консолей: m = Sконс · s1 · ρм · k · 4 (консолей чотири)
    public static double? ConsoleMass(double? area, string thickness, string density, int type)
    {
        if (area is not > 0) return null;
        if (!TryNum(thickness, out var s1) || s1 <= 0) return null;
        if (!TryNum(density, out var rho) || rho <= 0) return null;
        return area.Value * s1 * rho * TypeFactor(type) * 4;
    }

    // Центр мас: повний запас (двигун — m1) та нульовий (двигун — m2)
    public static (double? Full, double? Empty) CenterOfMass(IEnumerable<Compartment> items)
    {
        double sumFull = 0, sumEmpty = 0, mxFull = 0, mxEmpty = 0;
        foreach (var c in items)
        {
            if (!TryNum(c.X, out var x)) continue;
            if (TryNum(c.M1, out var m1) && m1 > 0)
            {
                sumFull += m1; mxFull += m1 * x;
            }
            double m2 = c.IsEngine && TryNum(c.M2, out var v2) ? v2 : m1;
            if (m2 > 0)
            {
                sumEmpty += m2; mxEmpty += m2 * x;
            }
        }
        return (sumFull > 0 ? mxFull / sumFull : null, sumEmpty > 0 ? mxEmpty / sumEmpty : null);
    }
}

public sealed class CompartmentsModel
{
    public List<Compartment> Items { get; } = new();
    public int WingType { get; set; }
    public string WingThickness { get; set; } = "";
    public string WingDensity { get; set; } = "";
    public int CtrlType { get; set; }
    public string CtrlThickness { get; set; } = "";
    public string CtrlDensity { get; set; } = "";

    public double? WingConsoleMass { get; private set; }
    public double? CtrlConsoleMass { get; private set; }
    public double? XcmFull { get; private set; }   // мм
    public double? XcmEmpty { get; private set; }  // мм

    // Перерахунок мас консолей і центрів мас за кінцевими значеннями середнього ЛА
    public void Recalculate(IReadOnlyDictionary<string, string> finalValues)
    {
        WingConsoleMass = CompartmentCalc.ConsoleMass(
            CompartmentCalc.ConsoleAreaWing(finalValues), WingThickness, WingDensity, WingType);
        CtrlConsoleMass = CompartmentCalc.ConsoleMass(
            CompartmentCalc.ConsoleAreaCtrl(finalValues), CtrlThickness, CtrlDensity, CtrlType);
        (XcmFull, XcmEmpty) = CompartmentCalc.CenterOfMass(Items);
    }

    public string MassText(double? m) => m.HasValue
        ? m.Value.ToString("0.###", CultureInfo.InvariantCulture) + " кг"
        : "— (не вистачає даних)";

    // ---------- Збереження / завантаження ----------

    public void Save(string projectPath)
    {
        var lines = new List<string>();
        lines.Add("[Параметри]");
        lines.Add($"Тип крила: {WingType}");
        lines.Add($"Товщина крила: {WingThickness}");
        lines.Add($"Густина крила: {WingDensity}");
        lines.Add($"Тип руля: {CtrlType}");
        lines.Add($"Товщина руля: {CtrlThickness}");
        lines.Add($"Густина руля: {CtrlDensity}");
        for (int i = 0; i < Items.Count; i++)
        {
            var c = Items[i];
            lines.Add($"");
            lines.Add($"[Відсік {i + 1}]");
            lines.Add($"Назва: {c.Name}");
            lines.Add($"Маса1: {c.M1}");
            lines.Add($"Маса2: {c.M2}");
            lines.Add($"Авто маса2: {(c.AutoM2 ? 1 : 0)}");
            lines.Add($"Довжина: {c.Length}");
            lines.Add($"Координата: {c.X}");
        }
        File.WriteAllText(Path.Combine(projectPath, "Компонування.txt"),
            string.Join(Environment.NewLine, lines), System.Text.Encoding.UTF8);
    }

    public static CompartmentsModel? Load(string projectPath)
    {
        string path = Path.Combine(projectPath, "Компонування.txt");
        if (!File.Exists(path)) return null;
        return LoadFromFile(path);
    }

    // Завантаження компонування з довільного файлу (кнопка «Завантажити компонування»)
    public static CompartmentsModel? LoadFromFile(string path)
    {
        if (!File.Exists(path)) return null;

        var model = new CompartmentsModel();
        string? section = null;
        Compartment? current = null;

        foreach (var raw in File.ReadAllLines(path, System.Text.Encoding.UTF8))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith('['))
            {
                section = line.Trim('[', ']');
                if (section.StartsWith("Відсік"))
                {
                    // перший відсік завжди двигун (обов'язковий)
                    current = new Compartment { IsEngine = model.Items.Count == 0 };
                    model.Items.Add(current);
                }
                continue;
            }
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            string key = line[..colon].Trim();
            string value = line[(colon + 1)..].Trim();

            if (current != null)
            {
                switch (key)
                {
                    case "Назва": current.Name = value; break;
                    case "Маса1": current.M1 = value; break;
                    case "Маса2": current.M2 = value; break;
                    case "Авто маса2": current.AutoM2 = value == "1"; break;
                    case "Довжина": current.Length = value; break;
                    case "Координата": current.X = value; break;
                }
            }
            else
            {
                switch (key)
                {
                    case "Тип крила": int.TryParse(value, out var wt); model.WingType = wt; break;
                    case "Товщина крила": model.WingThickness = value; break;
                    case "Густина крила": model.WingDensity = value; break;
                    case "Тип руля": int.TryParse(value, out var ct); model.CtrlType = ct; break;
                    case "Товщина руля": model.CtrlThickness = value; break;
                    case "Густина руля": model.CtrlDensity = value; break;
                }
            }
        }
        return model;
    }
}
