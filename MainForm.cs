
using System.Globalization;

namespace LA_App;

public class MainForm : Form
{
    // Основні контейнери для розміщення елементів інтерфейсу
    private readonly TableLayoutPanel _mainLayout = new();
    private readonly TableLayoutPanel _leftLayout = new();

    // Нижня панель та кнопка збереження
    private readonly Panel _bottomBar = new();
    private readonly Button _saveButton = new();

    // Словник усіх полів введення за назвою параметра
    private readonly Dictionary<string, Control> _inputs = new();

    // Список полів масових характеристик
    private readonly List<Control> _massInputs = new();

    // Розрахункові параметри, які користувач змінив вручну
    private readonly HashSet<string> _manual = new();

    // Ознака виконання автоматичного розрахунку
    private bool _updating;

    // Налаштування головного вікна програми
    public MainForm()
    {
        Text = "Статистика характеристик ЛА";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(800, 500);
        BackColor = Color.FromArgb(235, 238, 242);
        Font = new Font("Segoe UI", 10F);
        StartPosition = FormStartPosition.CenterScreen;

        BuildInterface();
        UpdateSaveButton();
    }

    // Формування структури головного вікна
    private void BuildInterface()
    {
        // Головний контейнер: робоча область та нижня панель
        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(10)
        };

        rootLayout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100));

        rootLayout.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100));

        rootLayout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 60));

        // Поділ робочої області на дві рівні частини
        _mainLayout.Dock = DockStyle.Fill;
        _mainLayout.ColumnCount = 2;
        _mainLayout.RowCount = 1;
        _mainLayout.Margin = new Padding(0);

        _mainLayout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 50));

        _mainLayout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 50));

        _mainLayout.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100));

        // Поділ лівої частини на верхню та нижню області
        _leftLayout.Dock = DockStyle.Fill;
        _leftLayout.ColumnCount = 1;
        _leftLayout.RowCount = 2;
        _leftLayout.Margin = new Padding(0);

        _leftLayout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100));

        _leftLayout.RowStyles.Add(
            new RowStyle(SizeType.Percent, 50));

        _leftLayout.RowStyles.Add(
            new RowStyle(SizeType.Percent, 50));

        // Створення секцій на основі визначених параметрів
        var generalSection = BuildSection(
            "Характеристики ЛА",
            ParameterDefinitions.General,
            false
        );

        var massSection = BuildSection(
            "Масові характеристики ЛА",
            ParameterDefinitions.Mass,
            true
        );

        var geometrySection = BuildSection(
            "Геометричні характеристики ЛА",
            ParameterDefinitions.Geometry,
            false
        );

        // Розміщення загальних та масових характеристик ліворуч
        _leftLayout.Controls.Add(generalSection, 0, 0);
        _leftLayout.Controls.Add(massSection, 0, 1);

        // Розміщення геометричних характеристик праворуч
        _mainLayout.Controls.Add(_leftLayout, 0, 0);
        _mainLayout.Controls.Add(geometrySection, 1, 0);

        BuildBottomBar();

        // Додавання робочої області та нижньої панелі до вікна
        rootLayout.Controls.Add(_mainLayout, 0, 0);
        rootLayout.Controls.Add(_bottomBar, 0, 1);

        Controls.Add(rootLayout);
    }

    // Створення окремої секції характеристик ЛА
    private Panel BuildSection(
        string title,
        ParamDef[] defs,
        bool isMass)
    {
        // Зовнішня панель секції
        var section = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = new Padding(5),
            Padding = new Padding(10),
            BorderStyle = BorderStyle.FixedSingle
        };

        // Контейнер для заголовка та області введення
        var sectionLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };

        sectionLayout.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100));

        sectionLayout.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 45));

        sectionLayout.RowStyles.Add(
            new RowStyle(SizeType.Percent, 100));

        // Оформлення заголовка секції
        var header = new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = Color.FromArgb(35, 55, 75),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(5, 0, 0, 0)
        };

        // Панель із незалежною вертикальною прокруткою
        var scrollPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.White,
            Margin = new Padding(0)
        };

        // Таблиця з назвами параметрів та полями введення
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 0,
            Padding = new Padding(5)
        };

        table.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 60));

        table.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 40));

        // Формування елементів для кожного параметра
        foreach (var def in defs)
        {
            var label = new Label
            {
                Text = def.Caption,
                Dock = DockStyle.Fill,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 6, 4, 6),
                ForeColor = Color.FromArgb(45, 55, 65)
            };

            Control input = CreateInput(def);

            input.Dock = DockStyle.Fill;
            input.Margin = new Padding(5);

            // Збереження посилання на поле для подальшої обробки
            _inputs[def.Name] = input;

            if (isMass)
                _massInputs.Add(input);

            int row = table.RowCount++;

            table.RowStyles.Add(
                new RowStyle(SizeType.AutoSize));

            table.Controls.Add(label, 0, row);
            table.Controls.Add(input, 1, row);
        }

        // Об'єднання елементів секції
        scrollPanel.Controls.Add(table);

        sectionLayout.Controls.Add(header, 0, 0);
        sectionLayout.Controls.Add(scrollPanel, 0, 1);

        section.Controls.Add(sectionLayout);

        return section;
    }

    // Створення нижньої панелі з кнопкою збереження
    private void BuildBottomBar()
    {
        _bottomBar.Dock = DockStyle.Fill;
        _bottomBar.BackColor = Color.White;
        _bottomBar.Margin = new Padding(5);
        _bottomBar.Padding = new Padding(8);

        // Налаштування зовнішнього вигляду кнопки
        _saveButton.Text = "Зберегти";
        _saveButton.Size = new Size(150, 36);
        _saveButton.BackColor = Color.FromArgb(37, 99, 235);
        _saveButton.ForeColor = Color.White;
        _saveButton.FlatStyle = FlatStyle.Flat;
        _saveButton.FlatAppearance.BorderSize = 0;
        _saveButton.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _saveButton.Cursor = Cursors.Hand;
        _saveButton.Dock = DockStyle.Right;

        // Кнопка прихована до заповнення масових характеристик
        _saveButton.Visible = false;
        _saveButton.Click += OnSaveClick;

        _bottomBar.Controls.Add(_saveButton);
    }

    // Створення поля введення відповідно до типу параметра
    private Control CreateInput(ParamDef def)
    {
        // Для параметрів із готовими варіантами створюється список
        if (def.Kind == FieldKind.Combo)
        {
            var combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Standard
            };

            combo.Items.AddRange(def.Options);

            combo.SelectedIndexChanged += (_, _) =>
                UpdateSaveButton();

            return combo;
        }

        // Для інших параметрів створюється текстове поле
        var box = new TextBox
        {
            BorderStyle = BorderStyle.FixedSingle
        };

        if (def.Kind == FieldKind.Number)
            box.KeyPress += NumberKeyPress;

        box.TextChanged += (_, _) =>
            OnTextChanged(def.Name, box);

        return box;
    }

    // Обмеження введення сторонніх символів у числових полях
    private static void NumberKeyPress(
        object? sender,
        KeyPressEventArgs e)
    {
        e.Handled = !(
            char.IsDigit(e.KeyChar) ||
            char.IsControl(e.KeyChar) ||
            e.KeyChar == ',' ||
            e.KeyChar == '.' ||
            e.KeyChar == '-'
        );
    }

    // Обробка зміни значення параметра
    private void OnTextChanged(string name, TextBox box)
    {
        // Ігнорування змін, виконаних автоматичним розрахунком
        if (_updating)
            return;

        bool isCalculated = ParameterDefinitions.Formulas
            .Any(f => f.Target == name);

        // Ручне значення має пріоритет над автоматичним
        if (isCalculated)
        {
            if (string.IsNullOrWhiteSpace(box.Text))
                _manual.Remove(name);
            else
                _manual.Add(name);
        }

        Recalculate();
        UpdateSaveButton();
    }

    // Автоматичний розрахунок залежних характеристик ЛА
    private void Recalculate()
    {
        if (_updating)
            return;

        _updating = true;

        try
        {
            foreach (var (target, num, den)
                     in ParameterDefinitions.Formulas)
            {
                // Пропуск параметрів, введених користувачем вручну
                if (_manual.Contains(target))
                    continue;

                var box = (TextBox)_inputs[target];

                // Перевірка наявності числових даних та ділення на нуль
                if (TryParse(_inputs[num].Text, out double a) &&
                    TryParse(_inputs[den].Text, out double b) &&
                    b != 0)
                {
                    box.Text = (a / b)
                        .ToString(
                            "0.###",
                            CultureInfo.InvariantCulture)
                        .Replace('.', ',');
                }
                else
                {
                    // Очищення результату за відсутності даних
                    box.Text = "";
                }
            }
        }
        finally
        {
            _updating = false;
        }
    }

    // Перетворення текстового значення на число
    // Підтримується введення через кому або крапку
    private static bool TryParse(string s, out double v)
    {
        return double.TryParse(
            s.Replace(',', '.'),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out v
        );
    }

    // Відображення кнопки після заповнення всіх масових параметрів
    private void UpdateSaveButton()
    {
        _saveButton.Visible =
            _massInputs.Count > 0 &&
            _massInputs.All(c =>
                !string.IsNullOrWhiteSpace(c.Text));
    }

    // Обробка натискання кнопки збереження
    private void OnSaveClick(object? sender, EventArgs e)
    {
        // Групування введених даних за категоріями
        var data = new Dictionary<string, List<(string, string)>>
        {
            ["Характеристики ЛА"] =
                Collect(ParameterDefinitions.General),

            ["Геометричні характеристики ЛА"] =
                Collect(ParameterDefinitions.Geometry),

            ["Масові характеристики ЛА"] =
                Collect(ParameterDefinitions.Mass)
        };

        // Передавання даних до модуля збереження файлів
        string path = FileSaver.Save(data);

        MessageBox.Show(
            $"Збережено: {path}",
            "Готово",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information
        );
    }

    // Збір назв параметрів та відповідних введених значень
    private List<(string, string)> Collect(ParamDef[] defs)
    {
        return defs
            .Select(d => (d.Caption, _inputs[d.Name].Text))
            .ToList();
    }
}
