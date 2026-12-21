// ============================================================
// SchemeGeometry.cs — ГЕОМЕТРІЯ СХЕМИ ЛА (вид збоку).
//
// Цей файл ПЕРЕТВОРЮЄ введені характеристики на координати контурів
// (корпус, крила, керуючі поверхні). Тут немає жодного малювання:
// ним займається SchemeView.cs. Усі формули з поясненнями
// також описані у файлі Формули_схеми.md.
//
// Система координат (усі розміри в метрах):
//   X — вздовж осі ЛА, від кінчика носа до хвоста (вправо);
//   Y — від осі ЛА вгору (вниз — від'ємні значення).
// ============================================================
namespace LA_App;

// Точка контуру
public readonly record struct Pt(double X, double Y);

// Одна консоль крила або керуючої поверхні у формі трапеції:
//
//     корінь (біля корпусу)            кінець
//     LE ●───────────────────────────● LE      LE — передня кромка
//        \                            |        TE — задня кромка
//         \     SemiSpan = l          |
//          ●────────────────────────● TE
//     b0 — коренева хорда, bk — кінцева хорда
public class ConsoleShape
{
    public string Title { get; init; } = "";
    public double SemiSpan { get; init; }    // l  — виступ консолі від корпусу, м
    public double RootChord { get; init; }   // b0 — хорда біля корпусу, м
    public double TipChord { get; init; }    // bk — хорда на кінці, м
    public double TanLE { get; init; }       // tg(кута стріловидності по передній кромці)

    // Формула 4: задня кромка. tg(χзк) = tg(χпк) − (b0 − bk) / l
    public double TanTE => TanLE - (RootChord - TipChord) / SemiSpan;

    public double SweepLEDeg => Math.Atan(TanLE) * 180.0 / Math.PI;
    public double SweepTEDeg => Math.Atan(TanTE) * 180.0 / Math.PI;

    // Формула 1: площа однієї консолі = півсума хорд × виступ
    public double Area => (RootChord + TipChord) / 2.0 * SemiSpan;
}

// Результат побудови: готові контури у метрах
public class MissileGeometry
{
    public double Length, Diameter, NoseLength;

    public List<Pt> Body { get; } = new();                    // замкнений контур корпусу
    public List<List<Pt>> Fins { get; } = new();              // трапеції (малюються ПІД корпусом)
    public List<(Pt A, Pt B)> EdgeOnLines { get; } = new();   // ребра консолей, повернутих ребром до глядача
    public List<string> Warnings { get; } = new();            // попередження для користувача

    public ConsoleShape? Wing { get; set; }
    public ConsoleShape? Control { get; set; }
    public double? WingSpan { get; set; }      // повний розмах крила, м
    public double? ControlSpan { get; set; }   // повний розмах керуючої поверхні, м

    public double HalfHeight { get; set; }     // найбільше віддалення від осі, м (для масштабу)
    public bool IsDrawable => Body.Count > 0;
}

public static class SchemeGeometry
{
    // ---------- Вхідні дані однієї консолі (усе необов'язкове, null = не введено) ----------
    private class ConsoleInput
    {
        public string Title = "";
        public double? SemiSpan;     // l
        public double? AreaOne;      // S1  — площа однієї консолі
        public double? AreaTwo;      // S2  — площа двох консолей
        public double? RootChord;    // b0
        public double? TipChord;     // bk
        public double? Taper;        // η = b0 / bk
        public double? Lambda2;      // λ   — подовження двох консолей
        public double? SweepLE;      // χпк, градуси
        public double? SweepTE;      // χзк, градуси
        public double? WingArea;     // Sкр — площа крила (лише для крила)

        public bool HasAnyData =>
            SemiSpan.HasValue || AreaOne.HasValue || AreaTwo.HasValue || RootChord.HasValue ||
            TipChord.HasValue || Taper.HasValue || Lambda2.HasValue || SweepLE.HasValue ||
            SweepTE.HasValue;
    }

    // ---------- Доступ до значень за назвою параметра (як у ParameterDefinitions) ----------
    // values: словник "підпис параметра" -> текст, його повертає FileSaver.Load
    private sealed class Source
    {
        private static readonly Dictionary<string, string> Captions =
            ParameterDefinitions.General
                .Concat(ParameterDefinitions.Geometry)
                .Concat(ParameterDefinitions.Mass)
                .ToDictionary(d => d.Name, d => d.Caption);

        private readonly IReadOnlyDictionary<string, string> _values;
        public Source(IReadOnlyDictionary<string, string> values) => _values = values;

        public string? Text(string name)
        {
            string caption = Captions.TryGetValue(name, out var c)
                ? c : throw new ArgumentException($"Невідомий параметр: {name}");
            return _values.TryGetValue(caption, out var t) && !string.IsNullOrWhiteSpace(t) ? t.Trim() : null;
        }

        public double? Num(string name)
        {
            string? t = Text(name);
            return t != null && ComparisonStatistics.TryNumber(t, out double n) ? n : null;
        }
    }

    private static double? Tan(double? deg) =>
        deg.HasValue && Math.Abs(deg.Value) < 89 ? Math.Tan(deg.Value * Math.PI / 180.0) : null;

    private static double Deg(double tan) => Math.Atan(tan) * 180.0 / Math.PI;

    // =====================================================================
    //  ГОЛОВНИЙ МЕТОД: характеристики -> контури
    // =====================================================================
    public static MissileGeometry Build(IReadOnlyDictionary<string, string> values)
    {
        var g = new MissileGeometry();
        var v = new Source(values);

        // ---- 1. Корпус: потрібні довжина та діаметр ----
        double? lengthIn = v.Num("Довжина корпусу ЛА");
        double? diameterIn = v.Num("Діаметр корпусу");
        if (lengthIn is not > 0 || diameterIn is not > 0)
        {
            g.Warnings.Add("Для малюнка введіть довжину та діаметр корпусу.");
            return g;
        }
        double L = lengthIn.Value, d = diameterIn.Value, R = d / 2.0;
        if (d >= L)
        {
            g.Warnings.Add("Діаметр корпусу має бути меншим за довжину.");
            return g;
        }

        // Носова частина: якщо не введена — беремо 1 діаметр (типове значення)
        double ln = v.Num("Довжина носової частини") ?? d;
        if (ln <= 0) ln = d;
        if (ln > 0.9 * L)
        {
            g.Warnings.Add("Носова частина задовга — обмежено до 90% довжини корпусу.");
            ln = 0.9 * L;
        }
        g.Length = L; g.Diameter = d; g.NoseLength = ln;
        BuildBody(g, L, R, ln);
        g.HalfHeight = R;

        // ---- 2. Аеродинамічна схема та розташування консолей ----
        string aero = v.Text("Аеродинамічна схема") ?? "";
        if (aero == "")
        {
            g.Warnings.Add("Не вибрано аеродинамічну схему — прийнято «Нормальна».");
            aero = "Нормальна";
        }
        string wingScheme = v.Text("Схема розташування крил") ?? "+-+";
        string ctrlScheme = v.Text("Схема розташування керуючих поверхонь") ?? "+-+";

        // ---- 3. Крило ----
        double? span = v.Num("Розмах крила");
        if (span.HasValue && span.Value <= d)
        {
            g.Warnings.Add("Розмах крила має бути більшим за діаметр корпусу — крило не намальовано.");
            span = null;
        }
        var wingIn = new ConsoleInput
        {
            Title = "Крило",
            // Формула 2: виступ консолі l = (розмах − діаметр) / 2
            SemiSpan = span.HasValue ? (span.Value - d) / 2.0 : null,
            AreaTwo = v.Num("Площа двох консолей"),
            RootChord = v.Num("Довжина хорди крила у точці кріплення до корпусу"),
            TipChord = v.Num("Довжина кінцевої хорди крила"),
            Taper = v.Num("Звуження консолі крила"),
            Lambda2 = v.Num("Подовження двох консолей крила"),
            SweepLE = v.Num("Кут стріловидності по передній кромці"),
            SweepTE = v.Num("Кут стріловидності по задній кромці"),
            WingArea = v.Num("Площа крила")
        };

        // ---- 4. Керуюча поверхня ----
        var ctrlIn = new ConsoleInput
        {
            Title = "Керуюча поверхня",
            AreaOne = v.Num("Площа консолі керуючої поверхні"),
            AreaTwo = v.Num("Площа двох консолей керуючих поверхонь"),
            RootChord = v.Num("Довжина хорди керуючої поверхні у точці кріплення до корпусу"),
            TipChord = v.Num("Довжина кінцевої хорди керуючої поверхні"),
            Taper = v.Num("Звуження керуючої поверхні"),
            Lambda2 = v.Num("Подовження керуючої поверхні"),
            SweepLE = v.Num("Кут стріловидності керуючої поверхні по передній кромці"),
            SweepTE = v.Num("Кут стріловидності керуючої поверхні по задній кромці")
        };

        var wing = wingIn.HasAnyData ? Resolve(wingIn, d, g.Warnings) : null;
        var ctrl = ctrlIn.HasAnyData ? Resolve(ctrlIn, d, g.Warnings) : null;
        g.Wing = wing; g.Control = ctrl;

        // ---- 5. Положення вздовж корпусу (координата X кореневої передньої кромки) ----
        if (wing != null)
        {
            double x0 = v.Num("Координата X крила") ?? DefaultWingX(aero, L, wing.RootChord);
            AddConsole(g, wing, x0, wingScheme, R, L);
            g.WingSpan = d + 2 * wing.SemiSpan;
        }
        if (ctrl != null)
        {
            double x0 = v.Num("Координата X керуючої поверхні") ?? DefaultControlX(aero, L, ln, ctrl.RootChord);
            AddConsole(g, ctrl, x0, ctrlScheme, R, L);
            g.ControlSpan = d + 2 * ctrl.SemiSpan;
        }
        return g;
    }

    // =====================================================================
    //  КОРПУС
    // =====================================================================
    // Формула 5 (носова частина — дотична оживальна форма):
    //   ρ = (R² + Ln²) / (2R)                    — радіус дуги оживала
    //   y(x) = √(ρ² − (Ln − x)²) + R − ρ ,  0 ≤ x ≤ Ln
    // де R — радіус корпусу, Ln — довжина носової частини.
    //   Ln = R  -> півсфера (тупий ніс, як у AIM-9B);
    //   Ln >> R -> гострий видовжений ніс (як у AIM-9C).
    // Далі корпус — циліндр радіуса R до x = L.
    private static void BuildBody(MissileGeometry g, double L, double R, double ln)
    {
        const int N = 48;
        double rho = (R * R + ln * ln) / (2 * R);

        var top = new List<Pt>();
        for (int i = 0; i <= N; i++)
        {
            double x = ln * i / N;
            double y = Math.Sqrt(Math.Max(0, rho * rho - (ln - x) * (ln - x))) + R - rho;
            top.Add(new Pt(x, Math.Max(0, y)));
        }
        top.Add(new Pt(L, R));                       // циліндр до хвоста

        g.Body.AddRange(top);                        // верхня половина: ніс -> хвіст
        for (int i = top.Count - 1; i >= 0; i--)     // нижня половина: хвіст -> ніс (дзеркально)
            g.Body.Add(new Pt(top[i].X, -top[i].Y));
    }

    // =====================================================================
    //  ТИПОВЕ ПОЛОЖЕННЯ КОНСОЛЕЙ (коли користувач не ввів координату X)
    // =====================================================================
    // Крило: «Качка» — позаду (задня кромка біля кінця корпусу);
    //        «Нормальна» / «Поворотне крило» — центр кореневої хорди на 45% довжини.
    private static double DefaultWingX(string aero, double L, double b0) =>
        aero == "Качка" ? L - b0 : 0.45 * L - b0 / 2.0;

    // Керуюча поверхня: «Качка» — одразу за носовою частиною;
    //                   інші схеми — на хвості (задня кромка біля кінця корпусу).
    private static double DefaultControlX(string aero, double L, double ln, double b0) =>
        aero == "Качка" ? ln : L - b0;

    // =====================================================================
    //  КОНСОЛЬ -> КОНТУР
    // =====================================================================
    // Вид збоку (на аркуші видно площину X–Y):
    //   «+-+» — одна пара консолей лежить у площині малюнка (видна повністю, зверху й знизу),
    //           друга пара повернута ребром до глядача і виглядає як тонка лінія вздовж осі.
    //   «X-X» — усі консолі під 45° до площини малюнка, тому видно їх проєкцію:
    //           Y зменшується в k = cos45° ≈ 0,707 разів (X не змінюється).
    private static void AddConsole(MissileGeometry g, ConsoleShape s, double x0,
                                   string scheme, double R, double L)
    {
        bool plus = scheme == "+-+";
        double k = plus ? 1.0 : Math.Cos(Math.PI / 4);   // Формула 6: коефіцієнт проєкції

        double yRoot = R * k;                  // де консоль починається (біля корпусу)
        double yTip = (R + s.SemiSpan) * k;    // де консоль закінчується (кінець)

        // Формула 3: зсув кінця передньої кромки назад = l · tg(χпк)
        double xTipLE = x0 + s.SemiSpan * s.TanLE;

        var upper = new List<Pt>
        {
            new(x0, yRoot),                          // корінь, передня кромка
            new(xTipLE, yTip),                       // кінець, передня кромка
            new(xTipLE + s.TipChord, yTip),          // кінець, задня кромка
            new(x0 + s.RootChord, yRoot)             // корінь, задня кромка
        };
        g.Fins.Add(upper);
        g.Fins.Add(upper.Select(p => new Pt(p.X, -p.Y)).ToList());   // дзеркально вниз

        if (plus)   // друга пара — ребром: лінія від початку до кінця кореневої хорди
            g.EdgeOnLines.Add((new Pt(x0, 0), new Pt(x0 + s.RootChord, 0)));

        g.HalfHeight = Math.Max(g.HalfHeight, yTip);

        if (x0 < -1e-6 || x0 + s.RootChord > L + 1e-6)
            g.Warnings.Add($"{s.Title}: коренева хорда виходить за межі корпусу (X = {x0:0.###} м) — перевірте координату X.");
    }

    // =====================================================================
    //  ВИЗНАЧЕННЯ РОЗМІРІВ КОНСОЛІ ЗА ТИМ, ЩО ВВЕВ КОРИСТУВАЧ
    // =====================================================================
    // Невідомих чотири: l, b0, bk та tg(χпк). Зв'язки між ними:
    //   (R1) S1 = (b0 + bk)/2 · l                  — площа консолі
    //   (R2) η  = b0 / bk                          — звуження
    //   (R3) λ  = (2l)² / S2 = 2l² / S1            — подовження двох консолей (S2 = 2·S1)
    //   (R4) tg χпк − tg χзк = (b0 − bk) / l       — кути стріловидності
    // Вводиться зазвичай більше даних, ніж потрібно, тому діє порядок пріоритету:
    //   1) числа, введені напряму (l, b0, bk, χпк), мають найвищий пріоритет;
    //   2) відсутні величини обчислюються з R1–R4 у порядку, наведеному нижче;
    //   3) усе, що ввели «зайвим» і воно не збігається з розрахунком, дає попередження.
    private static ConsoleShape? Resolve(ConsoleInput c, double d, List<string> warnings)
    {
        string t = c.Title;
        double? l = c.SemiSpan, b0 = c.RootChord, bk = c.TipChord;
        double? s1 = c.AreaOne ?? (c.AreaTwo.HasValue ? c.AreaTwo.Value / 2.0 : null);
        double? eta = c.Taper is > 0 ? c.Taper : null;
        double? tanLE = Tan(c.SweepLE), tanTE = Tan(c.SweepTE);

        // Крок 0 (лише крило): площа крила включає й частину під корпусом (d × b0):
        //   Sкр = S2 + d · b0   =>   b0 = (Sкр − 2·S1) / d
        if (!b0.HasValue && c.WingArea.HasValue && s1.HasValue)
        {
            double cand = (c.WingArea.Value - 2 * s1.Value) / d;
            if (cand > 0) b0 = cand;
        }

        // Крок 1: виступ консолі l
        if (!l.HasValue)
        {
            if (b0.HasValue && bk.HasValue && s1.HasValue && b0.Value + bk.Value > 0)
                l = 2 * s1.Value / (b0.Value + bk.Value);                  // з R1
            else if (c.Lambda2 is > 0 && s1.HasValue)
                l = Math.Sqrt(c.Lambda2.Value * s1.Value / 2.0);           // з R3
            else if (b0.HasValue && bk.HasValue && tanLE.HasValue && tanTE.HasValue &&
                     Math.Abs(tanLE.Value - tanTE.Value) > 1e-9)
                l = (b0.Value - bk.Value) / (tanLE.Value - tanTE.Value);   // з R4
        }
        if (l is not > 0)
        {
            warnings.Add($"{t}: недостатньо даних для розмаху консолі — не намальовано. " +
                         "Введіть площу консолі разом із подовженням або хордами.");
            return null;
        }
        double L1 = l.Value;

        // Крок 2: хорди b0 та bk
        if (!b0.HasValue && !bk.HasValue)
        {
            if (s1.HasValue && eta.HasValue)
            {
                bk = 2 * s1.Value / (L1 * (1 + eta.Value));                // R1 + R2
                b0 = eta.Value * bk.Value;
            }
            else if (s1.HasValue && tanLE.HasValue && tanTE.HasValue)
            {
                double sum = 2 * s1.Value / L1;                            // R1: b0 + bk
                double diff = L1 * (tanLE.Value - tanTE.Value);            // R4: b0 − bk
                b0 = (sum + diff) / 2; bk = (sum - diff) / 2;
            }
        }
        else if (b0.HasValue && !bk.HasValue)
        {
            if (s1.HasValue) bk = 2 * s1.Value / L1 - b0.Value;                           // R1
            else if (eta.HasValue) bk = b0.Value / eta.Value;                             // R2
            else if (tanLE.HasValue && tanTE.HasValue) bk = b0.Value - L1 * (tanLE.Value - tanTE.Value); // R4
        }
        else if (!b0.HasValue && bk.HasValue)
        {
            if (s1.HasValue) b0 = 2 * s1.Value / L1 - bk.Value;                           // R1
            else if (eta.HasValue) b0 = eta.Value * bk.Value;                             // R2
            else if (tanLE.HasValue && tanTE.HasValue) b0 = bk.Value + L1 * (tanLE.Value - tanTE.Value); // R4
        }

        if (!b0.HasValue || !bk.HasValue)
        {
            warnings.Add($"{t}: недостатньо даних для хорд — не намальовано. " +
                         "Введіть хорди (кореневу й кінцеву) або площу разом зі звуженням.");
            return null;
        }
        if (b0.Value <= 0 || bk.Value < 0)
        {
            warnings.Add($"{t}: за введеними даними хорди вийшли некоректними " +
                         $"(b0 = {b0.Value:0.###} м, bk = {bk.Value:0.###} м) — перевірте суперечливі значення.");
            return null;
        }

        // Крок 3: стріловидність по передній кромці
        //   є χпк — беремо її; немає, але є χзк — з R4; немає жодної — задня кромка прямовисна (χзк = 0)
        double tle = tanLE
                     ?? (tanTE.HasValue ? tanTE.Value + (b0.Value - bk.Value) / L1 : (b0.Value - bk.Value) / L1);

        var shape = new ConsoleShape
        {
            Title = t, SemiSpan = L1, RootChord = b0.Value, TipChord = bk.Value, TanLE = tle
        };

        // Крок 4: перевірка узгодженості — що введено, а що вийшло
        if (c.SweepTE.HasValue && Math.Abs(shape.SweepTEDeg - c.SweepTE.Value) > 2.0)
            warnings.Add($"{t}: введено кут по задній кромці {c.SweepTE.Value:0.#}°, але за хордами й " +
                         $"передньою кромкою виходить {shape.SweepTEDeg:0.#}° — на малюнку взято розрахований.");
        if (s1.HasValue && Math.Abs(shape.Area - s1.Value) / s1.Value > 0.05)
            warnings.Add($"{t}: введена площа консолі {s1.Value:0.####} м², а за розмірами виходить " +
                         $"{shape.Area:0.####} м² (різниця понад 5%).");
        if (eta.HasValue && shape.TipChord > 0 &&
            Math.Abs(shape.RootChord / shape.TipChord - eta.Value) / eta.Value > 0.05)
            warnings.Add($"{t}: введене звуження {eta.Value:0.###}, а за хордами виходить " +
                         $"{shape.RootChord / shape.TipChord:0.###} (різниця понад 5%).");

        return shape;
    }
}
