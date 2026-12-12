// ============================================================
// MainForm.cs — ГОЛОВНЕ ВІКНО.
// Праворуч білий прямокутник (~1/4 ширини вікна) з трьома вкладками.
// Кнопка "Зберегти" з'являється, коли заповнено вкладку "Масові".
// ============================================================
using System.Globalization;

namespace LA_App;

public class MainForm : Form
{
    // ---- Елементи інтерфейсу ----
    private readonly Panel _leftPanel = new();     // білий прямокутник справа
    private readonly TabControl _tabs = new();      // перемикач вкладок
    private readonly Panel _bottomBar = new();      // нижня смужка для кнопки
    private readonly Button _saveButton = new();    // кнопка "Зберегти"

    // Усі поля введення: ім'я параметра -> елемент керування (TextBox або ComboBox)
    private readonly Dictionary<string, Control> _inputs = new();
    // Параметри вкладки "Масові" (для перевірки, що все заповнено)
    private readonly List<Control> _massInputs = new();
    // Які розрахункові поля користувач змінив вручну (вони мають пріоритет)
    private readonly HashSet<string> _manual = new();
    private bool _updating; // true, коли поле змінює програма (а не користувач)

    public MainForm()
    {
        Text = "Статистика характеристик ЛА";
        WindowState = FormWindowState.Maximized;   // на весь екран
        BackColor = Color.FromArgb(235, 238, 242); // світло-сірий фон

        BuildLeftPanel();
        Resize += (_, _) => UpdatePanelWidth();    // при зміні розміру тримаємо 1/4
        UpdatePanelWidth();
    }

    // Ширина панелі = чверть ширини вікна (але не менше 360 px, щоб було зручно)
    private void UpdatePanelWidth() =>
        _leftPanel.Width = Math.Max(360, ClientSize.Width / 4);

    // ---- Побудова лівої панелі ----
    private void BuildLeftPanel()
    {
        _leftPanel.Dock = DockStyle.Left;   // притиснута до лівого краю
        _leftPanel.BackColor = Color.White;  // білий колір
        _leftPanel.Padding = new Padding(8);

        // Нижня смужка з кнопкою
        _bottomBar.Dock = DockStyle.Bottom;
        _bottomBar.Height = 48;
        _bottomBar.BackColor = Color.White;

        _saveButton.Text = "Зберегти";
        _saveButton.Size = new Size(120, 34);
        _saveButton.Anchor = AnchorStyles.Right | AnchorStyles.Bottom; // тримається справа знизу
        _saveButton.Location = new Point(_bottomBar.Width - 128, 8);
        _saveButton.Visible = false;          // спочатку прихована
        _saveButton.Click += OnSaveClick;
        _bottomBar.Controls.Add(_saveButton);
        _bottomBar.Resize += (_, _) =>
            _saveButton.Location = new Point(_bottomBar.Width - _saveButton.Width - 8, 8);

        // Вкладки
        _tabs.Dock = DockStyle.Fill;
        _tabs.Controls.Add(BuildTab("Характеристики ЛА", ParameterDefinitions.General, false));
        _tabs.Controls.Add(BuildTab("Геометричні характеристики ЛА", ParameterDefinitions.Geometry, false));
        _tabs.Controls.Add(BuildTab("Масові характеристики ЛА", ParameterDefinitions.Mass, true));

        // Порядок додавання важливий: спочатку Fill, потім Bottom
        _leftPanel.Controls.Add(_tabs);
        _leftPanel.Controls.Add(_bottomBar);
        Controls.Add(_leftPanel);
    }

    // ---- Побудова однієї вкладки за списком параметрів ----
    private TabPage BuildTab(string title, ParamDef[] defs, bool isMass)
    {
        var page = new TabPage(title) { BackColor = Color.White, AutoScroll = true };

        // Таблиця: ліворуч підпис, праворуч поле введення
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(4)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        foreach (var def in defs)
        {
            var label = new Label
            {
                Text = def.Caption,
                Dock = DockStyle.Fill,
                AutoSize = true,
                MaximumSize = new Size(1000, 0),
                Padding = new Padding(0, 6, 4, 6)
            };

            Control input = CreateInput(def);
            input.Dock = DockStyle.Fill;
            input.Margin = new Padding(3, 3, 3, 6);

            _inputs[def.Name] = input;
            if (isMass) _massInputs.Add(input);

            table.RowCount++;
            table.Controls.Add(label);
            table.Controls.Add(input);
        }
        page.Controls.Add(table);
        return page;
    }

    // Створює потрібний елемент: випадаючий список або текстове поле
    private Control CreateInput(ParamDef def)
    {
        if (def.Kind == FieldKind.Combo)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            combo.Items.AddRange(def.Options);
            combo.SelectedIndexChanged += (_, _) => UpdateSaveButton();
            // Тут пізніше можна показувати пораду системи залежно від вибору
            return combo;
        }

        var box = new TextBox();
        if (def.Kind == FieldKind.Number)
            box.KeyPress += NumberKeyPress; // дозволяємо лише цифри

        box.TextChanged += (_, _) => OnTextChanged(def.Name, box);
        return box;
    }

    // Фільтр введення: цифри, кома, крапка, мінус, Backspace
    private static void NumberKeyPress(object? sender, KeyPressEventArgs e)
    {
        e.Handled = !(char.IsDigit(e.KeyChar) || char.IsControl(e.KeyChar)
                      || e.KeyChar == ',' || e.KeyChar == '.' || e.KeyChar == '-');
    }

    // Реакція на зміну тексту в полі
    private void OnTextChanged(string name, TextBox box)
    {
        if (!_updating)
        {
            // Користувач змінив поле вручну.
            // Якщо це розрахункове поле — помічаємо як ручне (пріоритет),
            // а якщо його очистили — знову вмикаємо автоматичний розрахунок.
            bool isCalculated = ParameterDefinitions.Formulas.Any(f => f.Target == name);
            if (isCalculated)
            {
                if (string.IsNullOrWhiteSpace(box.Text)) _manual.Remove(name);
                else _manual.Add(name);
            }
        }
        Recalculate();
        UpdateSaveButton();
    }

    // ---- Автоматичні розрахунки ----
    private void Recalculate()
    {
        _updating = true; // щоб програмні зміни не вважались ручними
        foreach (var (target, num, den) in ParameterDefinitions.Formulas)
        {
            if (_manual.Contains(target)) continue; // ручне значення не чіпаємо

            var box = (TextBox)_inputs[target];
            if (TryParse(_inputs[num].Text, out double a) &&
                TryParse(_inputs[den].Text, out double b) && b != 0)
                box.Text = (a / b).ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',');
            else
                box.Text = ""; // даних недостатньо
        }
        _updating = false;
    }

    // Розбір числа з комою або крапкою
    private static bool TryParse(string s, out double v) =>
        double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

    // ---- Кнопка "Зберегти": видима, коли вся вкладка "Масові" заповнена ----
    private void UpdateSaveButton() =>
        _saveButton.Visible = _massInputs.All(c => !string.IsNullOrWhiteSpace(c.Text));

    // ---- Збереження у файл ЛА_N ----
    private void OnSaveClick(object? sender, EventArgs e)
    {
        var data = new Dictionary<string, List<(string, string)>>
        {
            ["Характеристики ЛА"] = Collect(ParameterDefinitions.General),
            ["Геометричні характеристики ЛА"] = Collect(ParameterDefinitions.Geometry),
            ["Масові характеристики ЛА"] = Collect(ParameterDefinitions.Mass),
        };
        string path = FileSaver.Save(data);
        MessageBox.Show($"Збережено: {path}", "Готово");
    }

    // Збирає значення полів для групи параметрів
    private List<(string, string)> Collect(ParamDef[] defs) =>
        defs.Select(d => (d.Caption, _inputs[d.Name].Text)).ToList();
}
