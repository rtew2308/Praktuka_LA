// ============================================================
// LegendPanel.cs — ВІКОНЦЕ «ПОЗНАЧЕННЯ НА СХЕМІ» (внизу справа
// поверх схеми): список позначень, їхніх значень і пояснень,
// що це таке. Значення беруться зі стовпця «Середнє кінцеве».
// ============================================================
namespace LA_Viewer;

public class LegendPanel : Panel
{
    private readonly Label _header = new();
    private readonly DataGridView _grid = new();

    public LegendPanel()
    {
        BackColor = Color.FromArgb(250, 251, 253);
        BorderStyle = BorderStyle.FixedSingle;
        Padding = new Padding(6);

        _header.Dock = DockStyle.Top;
        _header.Height = 28;
        _header.Text = "Позначення на схемі";
        _header.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        _header.ForeColor = Color.FromArgb(30, 41, 59);
        _header.TextAlign = ContentAlignment.MiddleLeft;

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.BackgroundColor = Color.White;
        _grid.BorderStyle = BorderStyle.None;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersHeight = 26;
        _grid.RowTemplate.Height = 26;
        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 9F),
            SelectionBackColor = Color.FromArgb(219, 234, 254),
            SelectionForeColor = Color.FromArgb(15, 23, 42)
        };
        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(35, 55, 75),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Alignment = DataGridViewContentAlignment.MiddleCenter
        };

        Controls.Add(_grid);
        Controls.Add(_header);
    }

    // Запис: символ, назва параметра (або null для обчислюваних), пояснення
    private static readonly (string Symbol, string? Param, string Explain)[] Entries =
    {
        ("L", "Довжина корпусу ЛА", "Довжина корпусу від носка до хвостового зрізу"),
        ("Lн", "Довжина носової частини", "Довжина носової оживальної частини"),
        ("d", "Діаметр корпусу", "Діаметр циліндричної частини корпусу"),
        ("lкр", "Розмах крила", "Повний розмах крила"),
        ("lрул", null, "Повний розмах керуючих поверхонь (за схемою)"),
        ("b0кр", "Довжина хорди крила у точці кріплення до корпусу", "Коренева хорда крила"),
        ("bккр", "Довжина кінцевої хорди крила", "Кінцева хорда крила"),
        ("b0рул", "Довжина хорди керуючої поверхні у точці кріплення до корпусу", "Коренева хорда керуючої поверхні"),
        ("bкрул", "Довжина кінцевої хорди керуючої поверхні", "Кінцева хорда керуючої поверхні"),
        ("χпк", "Кут стріловидності по передній кромці", "Кут стріловидності передньої кромки крила"),
        ("χзк", "Кут стріловидності по задній кромці", "Кут стріловидності задньої кромки крила"),
        ("Xкр", "Координата X крила", "Відстань від носка до кореневої передньої кромки крила"),
        ("Xрул", "Координата X керуючої поверхні", "Відстань від носка до кореневої передньої кромки керуючої поверхні"),
        ("Sкр", "Площа крила", "Площа крила разом із підкорпусною частиною"),
        ("S2кр", "Площа двох консолей", "Сумарна площа двох консолей крила"),
        ("Sконс.кр", null, "Площа однієї консолі крила (S2кр / 2)"),
        ("Sконс.рул", "Площа консолі керуючої поверхні", "Площа однієї консолі керуючої поверхні"),
        ("λкр", "Подовження крила", "Подовження крила (розмах² / площа)"),
        ("λрул", "Подовження керуючої поверхні", "Подовження керуючої поверхні"),
        ("ηкр", "Звуження крила", "Звуження крила (b0 / bк)"),
        ("ηрул", "Звуження керуючої поверхні", "Звуження керуючої поверхні (b0 / bк)"),
        ("m0", "Стартова маса", "Стартова маса ЛА"),
        ("mпн", "Маса корисного навантаження", "Маса корисного навантаження"),
        ("ρкомп", "Щільність компоновки", "Щільність компоновки ЛА"),
        ("pкр", "Навантаження на крило", "Навантаження на крило"),
        ("Dmax", "Максимальна дальність D", "Максимальна дальність польоту"),
        ("Vmax", "Максимальна швидкість", "Максимальна швидкість, число Маха"),
        ("H", "Діапазон висоти", "Діапазон висот застосування"),
        ("Клас", "Клас ЛА", "Категорія ЛА за призначенням"),
        ("Схема", "Аеродинамічна схема", "Аеродинамічна схема ЛА"),
        ("Крила", "Схема розташування крил", "Схема розташування крил (+-+ або X-X)"),
        ("Рулі", "Схема розташування керуючих поверхонь", "Схема розташування керуючих поверхонь"),
    };

    private static string CaptionOf(string name) =>
        ParameterDefinitions.General.Concat(ParameterDefinitions.Geometry)
            .Concat(ParameterDefinitions.Mass).First(d => d.Name == name).Caption;

    public void Update(IReadOnlyDictionary<string, string> values, MissileGeometry? geo)
    {
        _grid.SuspendLayout();
        _grid.Columns.Clear();
        _grid.Rows.Clear();

        _grid.Columns.Add("symbol", "Позн.");
        _grid.Columns["symbol"].Width = 70;
        _grid.Columns.Add("value", "Значення");
        _grid.Columns["value"].Width = 150;
        _grid.Columns.Add("explain", "Пояснення");
        _grid.Columns["explain"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;   // на всю ширину вікна

        foreach (var (symbol, param, explain) in Entries)
        {
            string? v = param != null ? values.GetValueOrDefault(CaptionOf(param)) : null;
            if (param == null && symbol == "lрул" && geo?.Control != null)
                v = (geo.ControlSpan ?? 2 * geo.Control.SemiSpan + geo.Diameter).ToString("0.###") + " м";
            if (param == null && symbol == "Sконс.кр")
            {
                if (values.TryGetValue(CaptionOf("Площа двох консолей"), out var s2) &&
                    AverageCalculator.TryNumber(s2, out var n2))
                    v = (n2 / 2).ToString("0.###") + " м²";
                else if (values.TryGetValue(CaptionOf("Площа крила"), out var sk) &&
                         values.TryGetValue(CaptionOf("Діаметр корпусу"), out var sd) &&
                         values.TryGetValue(CaptionOf("Довжина хорди крила у точці кріплення до корпусу"), out var sb) &&
                         AverageCalculator.TryNumber(sk, out var nk) &&
                         AverageCalculator.TryNumber(sd, out var nd) &&
                         AverageCalculator.TryNumber(sb, out var nb))
                    v = ((nk - nd * nb) / 2).ToString("0.###") + " м²";
            }
            string text = v is null or "" or "—" ? "—" : v;
            _grid.Rows.Add(symbol, text, explain);
        }

        _grid.ResumeLayout();
    }
}
