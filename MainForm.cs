// ============================================================
// MainForm.cs — ГОЛОВНЕ ВІКНО (оболонка програми).
// Зверху меню: "Створення проекту", "Характеристики", "Схема".
// Нижче робоча область, у якій показується один з екранів:
//   - CharacteristicsView (введення характеристик ЛА)
//   - SchemeView (малюнок ЛА за характеристиками)
//   - таблиця порівняння всіх ЛА ("Своє середнє" / "Середнє кінцеве" / "Середнє ЛА")
// Також тут керування проєктом: створення, відкриття, збереження ЛА, Excel.
// ============================================================
using System.Diagnostics;

namespace LA_App;

public class MainForm : Form
{
    private readonly ProjectManager _project = new();   // активний проєкт
    private string? _currentLaPath;                     // файл ЛА, що редагується (null = новий)

    // ---- Меню ----
    private readonly MenuStrip _menu = new();
    private readonly ToolStripMenuItem _projectMenu = Item("Створення проекту");
    private readonly ToolStripMenuItem _characteristicsMenu = Item("Характеристики");
    private readonly ToolStripMenuItem _schemeMenu = Item("Схема");
    private readonly ToolStripMenuItem _createItem = Item("Створити проект");
    private readonly ToolStripMenuItem _openFolderItem = Item("Відкрити проект з папки");
    private readonly ToolStripMenuItem _openExcelItem = Item("Відкрити проект в Excel");

    // ---- Екрани ----
    private readonly Panel _content = new();                          // робоча область
    private readonly CharacteristicsView _characteristics = new();    // екран "Характеристики"
    private readonly SchemeView _scheme = new();                       // екран "Схема" (малюнок ЛА)
    private readonly Panel _comparisonPanel = new();                   // екран "Порівняння" (таблиця)
    private readonly DataGridView _comparison = new();
    private readonly ToolStripMenuItem _comparisonMenu = Item("Порівняння");
    private readonly ToolStripMenuItem _saveProject = Item("Зберегти проєкт");

    // Пряма синхронізація з другою програмою (LA_Viewer):
    // стежимо за файлом Середнє_ЛА.avg у папці проєкту
    private FileSystemWatcher? _avgWatcher;
    private readonly System.Windows.Forms.Timer _avgReload = new() { Interval = 300 };
    private DateTime _lastOwnAvgWrite = DateTime.MinValue;

    public MainForm()
    {
        Text = "Статистика характеристик ЛА";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(800, 500);
        BackColor = Color.FromArgb(235, 238, 242);
        Font = new Font("Segoe UI", 10F);

        BuildMenu();
        BuildContent();

        // Порядок важливий: спочатку Fill (робоча область), потім Top (меню)
        Controls.Add(_content);
        Controls.Add(_menu);
        MainMenuStrip = _menu;

        UpdateMenuState();
        _avgReload.Tick += (_, _) => OnAvgFileChanged();
        FormClosing += (_, e) => { if (!SaveCurrentLa()) e.Cancel = true; };
    }

    // Створення елемента меню зі світлим текстом (для темної панелі)
    private static ToolStripMenuItem Item(string text) => new(text)
    {
        ForeColor = Color.White,
        BackColor = Color.FromArgb(37, 37, 38)
    };

    // ---- Побудова меню ----
    private void BuildMenu()
    {
        // Темний вигляд, як у VS Code
        _menu.BackColor = Color.FromArgb(51, 51, 51);
        _menu.ForeColor = Color.White;
        _menu.Padding = new Padding(6, 5, 6, 5);
        _menu.Font = new Font("Segoe UI", 12F);
        _menu.Renderer = new ToolStripProfessionalRenderer(new DarkColors()) { RoundedEdges = false };

        // Верхні кнопки мають колір панелі, а не випадаючого списку
        foreach (var top in new[] { _projectMenu, _characteristicsMenu, _comparisonMenu, _schemeMenu, _saveProject })
        {
            top.BackColor = Color.FromArgb(51, 51, 51);
            top.Padding = new Padding(10, 5, 10, 5);
        }

        // Пункти, що випадають з "Створення проекту"
        _projectMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            _createItem, _openFolderItem, _openExcelItem
        });

        // Випадаючий список з'являється при наведенні мишки (без кліку)
        _projectMenu.MouseEnter += (_, _) => _projectMenu.ShowDropDown();
        // Перед показом списку оновлюємо доступність "Відкрити в Excel"
        _projectMenu.DropDownOpening += (_, _) => UpdateMenuState();

        _createItem.Click += (_, _) => CreateProject();
        _openFolderItem.Click += (_, _) => OpenProjectFromFolder();
        _openExcelItem.Click += (_, _) => OpenInExcel();

        _characteristicsMenu.Click += (_, _) => ShowView(_characteristics);
        // Перед показом зберігаємо поточний ЛА, щоб малюнок побудувався за свіжими даними
        _schemeMenu.Click += (_, _) => { if (SaveCurrentLa()) { RefreshScheme(); ShowView(_scheme); } };

        _comparisonMenu.Click += (_, _) => { if (SaveCurrentLa()) { RefreshComparison(); ShowView(_comparisonPanel); } };
        _saveProject.Alignment = ToolStripItemAlignment.Right;
        _saveProject.BackColor = Color.FromArgb(45, 100, 65);
        _saveProject.Click += (_, _) => OnSaveProjectClick();
        _menu.Items.AddRange(new ToolStripItem[] { _projectMenu, _characteristicsMenu, _comparisonMenu, _schemeMenu, _saveProject });
    }

    // ---- Робоча область з екранами ----
    private void BuildContent()
    {
        _content.Dock = DockStyle.Fill;

        // "Схема": малюнок ЛА, будується з характеристик (див. SchemeView.cs)
        _scheme.Dock = DockStyle.Fill;

        // Спочатку нічого не показуємо — програма порожня
        _characteristics.Visible = false;
        _scheme.Visible = false;

        _content.Controls.Add(_characteristics);
        _content.Controls.Add(_scheme);

        // "Порівняння": заголовок, підказка та стилізована таблиця
        BuildComparisonScreen();
        _content.Controls.Add(_comparisonPanel);

        // Події екрана "Характеристики"
        _characteristics.SaveRequested += (_, _) => SaveCurrentLa();
        _characteristics.SheetSelected += (_, name) => SelectSheet(name);
    }

    // ---- Екран "Порівняння": заголовок, підказка та таблиця ----
    private void BuildComparisonScreen()
    {
        _comparisonPanel.Dock = DockStyle.Fill;
        _comparisonPanel.Visible = false;
        _comparisonPanel.BackColor = Color.FromArgb(235, 238, 242);
        _comparisonPanel.Padding = new Padding(16, 14, 16, 16);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0),
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var title = new Label
        {
            Text = "Порівняння характеристик ЛА",
            AutoSize = true,
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59),
            Margin = new Padding(0, 0, 0, 8)
        };

        var hint = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Font = new Font("Segoe UI", 10F),
            ForeColor = Color.FromArgb(100, 116, 139),
            Text = "«Середнє ЛА» — середнє за даними всіх ЛА. У «Своє середнє» можна вписати власне значення — воно замінить середнє у «Середнє кінцеве». Розрахункові параметри «Середнє кінцеве» обчислює за формулами програми, і саме за цим стовпцем будується схема середнього ЛА на вкладці «Схема».",
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 0, 10)
        };

        ConfigureComparisonGrid();

        // Рамка навколо таблиці
        var gridHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0)
        };
        gridHost.Controls.Add(_comparison);

        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(hint, 0, 1);
        layout.Controls.Add(gridHost, 0, 2);
        _comparisonPanel.Controls.Add(layout);
    }

    // Загальний вигляд таблиці порівняння (дані заповнює RefreshComparison)
    private void ConfigureComparisonGrid()
    {
        _comparison.Dock = DockStyle.Fill;
        _comparison.AllowUserToAddRows = false;
        _comparison.AllowUserToDeleteRows = false;
        _comparison.AllowUserToResizeRows = false;
        _comparison.RowHeadersVisible = false;
        _comparison.BackgroundColor = Color.White;
        _comparison.BorderStyle = BorderStyle.None;
        _comparison.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _comparison.GridColor = Color.FromArgb(229, 231, 235);
        _comparison.EnableHeadersVisualStyles = false;
        _comparison.MultiSelect = false;
        _comparison.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _comparison.EditMode = DataGridViewEditMode.EditOnEnter;   // введення «Своє середнє» з одного кліку
        _comparison.RowTemplate.Height = 30;
        _comparison.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.EnableResizing;
        _comparison.ColumnHeadersHeight = 46;
        _comparison.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        _comparison.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 10F),
            Padding = new Padding(6, 0, 6, 0),
            SelectionBackColor = Color.FromArgb(219, 234, 254),
            SelectionForeColor = Color.FromArgb(15, 23, 42)
        };
        _comparison.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(35, 55, 75),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Alignment = DataGridViewContentAlignment.MiddleCenter,
            WrapMode = DataGridViewTriState.True,
            SelectionBackColor = Color.FromArgb(35, 55, 75),
            SelectionForeColor = Color.White
        };

        // Після редагування "Своє середнє" перераховуємо "Середнє кінцеве" та зберігаємо значення
        _comparison.CellEndEdit += (_, e) => OnOwnAverageEdited(e.RowIndex, e.ColumnIndex);
    }

    // Показати вибраний екран, сховати інший
    private void ShowView(Control view)
    {
        _characteristics.Visible = view == _characteristics;
        _scheme.Visible = view == _scheme;
        _comparisonPanel.Visible = view == _comparisonPanel;
        view.BringToFront();
    }

    // Вмикає/вимикає пункти меню залежно від стану проєкту
    private void UpdateMenuState()
    {
        _characteristicsMenu.Enabled = _project.HasProject;
        _comparisonMenu.Enabled = _project.HasProject;
        _schemeMenu.Enabled = _project.HasProject;
        _saveProject.Enabled = _project.HasProject;
        // Excel доступний, коли в активному проєкті є 2 або більше збережених ЛА
        _openExcelItem.Enabled = _project.HasProject && _project.GetLaFiles().Count >= 2;
    }

    // Оновлює аркуші внизу, заголовок вікна та меню
    private void RefreshState()
    {
        string? active = _currentLaPath == null
            ? null
            : Path.GetFileNameWithoutExtension(_currentLaPath);

        var names = _project.GetLaFiles().Select(f => Path.GetFileNameWithoutExtension(f));
        _characteristics.SetSheets(names, active);

        Text = _project.HasProject
            ? $"Статистика характеристик ЛА — {_project.ProjectName}"
            : "Статистика характеристик ЛА";

        UpdateMenuState();
    }

    // ---- Дії меню ----

    // Створення проєкту: дві назви, потім папка і перший запис.
    private void CreateProject()
    {
        string? projectName = AskName(
            "Створення проєкту", "Назва проєкту", "Далі",
            ProjectManager.ProjectNameAvailable,
            "Введіть допустиму унікальну назву проєкту.");
        if (projectName == null) return;

        string? laName = AskName(
            "Додавання першого ЛА", "Назва першого ЛА", "Створити",
            ProjectManager.IsValidName,
            "Введіть допустиму назву ЛА.");
        if (laName == null) return;

        // До підтвердження обох вікон новий проєкт не створюється.
        if (!SaveCurrentLa()) return;

        try
        {
            string path = _project.CreateProject(projectName, laName);
            _currentLaPath = path;
            _characteristics.Clear();
            RefreshState();
            WatchAverageFile(_project.ProjectPath!);
            ShowView(_characteristics);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Помилка створення проєкту",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // Спільний діалог введення назви — перевіряє її перед закриттям.
    private string? AskName(string title, string label, string action,
        Func<string, bool> isValid, string validationMessage)
    {
        using var dialog = new Form
        {
            Text = title, ClientSize = new Size(420, 155),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            Font = Font
        };
        var input = new TextBox { Left = 15, Top = 38, Width = 390, MaxLength = 100 };
        var ok = new Button { Text = action, Left = 195, Top = 101, Width = 100, Height = 32 };
        var cancel = new Button { Text = "Скасувати", Left = 305, Top = 101,
            Width = 100, Height = 32, DialogResult = DialogResult.Cancel };
        dialog.Controls.AddRange(new Control[]
        {
            new Label { Text = label, Left = 15, Top = 12, AutoSize = true },
            input, ok, cancel
        });
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        dialog.ActiveControl = input;

        ok.Click += (_, _) =>
        {
            if (!isValid(input.Text.Trim()))
            {
                MessageBox.Show(dialog, validationMessage, "Перевірте назву",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                input.Focus();
                input.SelectAll();
                return;
            }
            dialog.DialogResult = DialogResult.OK;
        };
        return dialog.ShowDialog(this) == DialogResult.OK ? input.Text.Trim() : null;
    }

    // "Відкрити проект з папки": вибір папки та завантаження її ЛА
    private void OpenProjectFromFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Оберіть папку проєкту",
            SelectedPath = Directory.Exists(ProjectManager.RootFolder) ? ProjectManager.RootFolder : ""
        };
        if (dialog.ShowDialog() != DialogResult.OK) return;

        if (!SaveCurrentLa()) return;
        _project.OpenProject(dialog.SelectedPath);

        // Якщо в папці вже є ЛА — відкриваємо перший, інакше порожня форма
        var files = _project.GetLaFiles();
        if (files.Count > 0) LoadLa(files[0]);
        else
        {
            _currentLaPath = null;
            _characteristics.Clear();
        }
        RefreshState();
        WatchAverageFile(_project.ProjectPath!);
        ShowView(_characteristics);
    }

    // "Відкрити проект в Excel": експорт у .xlsx і відкриття в Excel
    private void OpenInExcel()
    {
        if (!SaveCurrentLa()) return;
        try
        {
            string path = ExcelExporter.Export(_project.ProjectPath!, _project.GetLaFiles());
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (IOException)
        {
            MessageBox.Show("Не вдалося записати файл Excel. Можливо, він уже відкритий — закрийте його й повторіть.",
                "Помилка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ---- Робота з ЛА ----

    // Збереження: новий ЛА -> новий файл у папці проєкту, відкритий -> перезапис
    private bool SaveCurrentLa()
    {
        if (!_project.HasProject) return true;
        var data = _characteristics.CollectAll();
        if (_currentLaPath == null && data.Values.SelectMany(x => x).All(x => string.IsNullOrWhiteSpace(x.Item2))) return true;
        string path = _currentLaPath ?? _project.GetFreeLaPath();
        try { FileSaver.Save(path, data); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { MessageBox.Show(ex.Message, "Помилка збереження"); return false; }
        _currentLaPath = path;
        RefreshState();
        return true;
    }

    // Кнопка "Зберегти проєкт": зберігає поточний ЛА, оновлює екрани та
    // автоматично створює/оновлює Excel-таблицю в папці проєкту
    private void OnSaveProjectClick()
    {
        if (!SaveCurrentLa()) return;

        if (_comparisonPanel.Visible) RefreshComparison();
        if (_scheme.Visible) RefreshScheme();

        // Автоматичне оновлення таблиці Excel у папці проєкту
        string? excelError = null;
        bool excelSaved = false;
        if (_project.HasProject)
        {
            var files = _project.GetLaFiles();
            if (files.Count > 0)
            {
                try
                {
                    ExcelExporter.Export(_project.ProjectPath!, files);
                    excelSaved = true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    excelError = ex.Message;
                }
            }
        }

        if (excelError == null)
        {
            MessageBox.Show(excelSaved
                    ? "Проєкт збережено. Таблиця Excel оновлена в папці проєкту."
                    : "Проєкт збережено.",
                "Збереження", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            MessageBox.Show("Проєкт збережено, але не вдалося оновити таблицю Excel.\n" +
                            "Можливо, файл відкритий в Excel — закрийте його та повторіть збереження.\n\n" + excelError,
                "Збереження", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // Передає схемі всі ЛА активного проєкту (назва файлу + його дані),
    // а в кінці — середній ЛА, побудований за стовпцем "Середнє кінцеве"
    private void RefreshScheme()
    {
        var items = _project.GetLaFiles()
            .Select(f => (Name: Path.GetFileNameWithoutExtension(f), Values: FileSaver.Load(f), IsAverage: false))
            .ToList();

        if (items.Count > 0)
        {
            var average = ComparisonStatistics.BuildAverage(
                items.Select(i => i.Values).ToList(), LoadManualAverage());
            items.Add(("Середнє ЛА", average, true));
        }
        _scheme.SetData(items);
    }

    // Таблиця порівняння: рядки — параметри, стовпці — ЛА,
    // далі "Середнє ЛА", "Своє середнє" (для правок) і "Середнє кінцеве"
    private void RefreshComparison()
    {
        var files = _project.GetLaFiles();
        var data = files.Select(FileSaver.Load).ToList();
        var manual = LoadManualAverage();
        // Той самий розрахунок, що будує схему середнього ЛА:
        // "Середнє кінцеве" = "Своє середнє", інакше "Середнє ЛА",
        // а розрахункові параметри — за формулами програми.
        var finalValues = ComparisonStatistics.BuildAverage(data, manual);

        _comparison.SuspendLayout();
        _comparison.Columns.Clear();
        _comparison.Rows.Clear();

        var nameCol = NewComparisonColumn("parameter", "Найменування",
            DataGridViewContentAlignment.MiddleLeft, 300);
        _comparison.Columns.Add(nameCol);
        nameCol.Frozen = true;

        for (int i = 0; i < files.Count; i++)
        {
            string header = Path.GetFileNameWithoutExtension(files[i]);
            int width = Math.Clamp(
                TextRenderer.MeasureText(header, _comparison.Font).Width + 34, 110, 240);
            _comparison.Columns.Add(NewComparisonColumn("record" + i, header,
                DataGridViewContentAlignment.MiddleCenter, width));
        }

        _comparison.Columns.Add(NewComparisonColumn("average", "Середнє ЛА",
            DataGridViewContentAlignment.MiddleCenter, 132,
            tooltip: "Середнє значення за всіма ЛА проєкту (для текстових параметрів — найчастіше значення).",
            back: Color.FromArgb(247, 248, 250)));
        _comparison.Columns.Add(NewComparisonColumn("own", "Своє середнє",
            DataGridViewContentAlignment.MiddleCenter, 132, readOnly: false,
            tooltip: "Власне значення середнього. Якщо заповнене — воно потрапляє у «Середнє кінцеве» замість «Середнє ЛА».",
            back: Color.FromArgb(255, 250, 230)));
        _comparison.Columns.Add(NewComparisonColumn("final", "Середнє кінцеве",
            DataGridViewContentAlignment.MiddleCenter, 132,
            tooltip: "Формула: значення зі «Своє середнє», а якщо воно порожнє — зі стовпця «Середнє ЛА». Розрахункові параметри обчислюються за формулами. За цим стовпцем будується схема середнього ЛА.",
            back: Color.FromArgb(238, 244, 253)));

        var sections = new (string Title, ParamDef[] Defs)[]
        {
            ("Характеристики ЛА", ParameterDefinitions.General),
            ("Геометричні характеристики ЛА", ParameterDefinitions.Geometry),
            ("Масові характеристики ЛА", ParameterDefinitions.Mass)
        };

        int dataRow = 0;
        foreach (var (title, defs) in sections)
        {
            AddComparisonSection(title);

            foreach (var def in defs)
            {
                var values = data.Select(d => d.GetValueOrDefault(def.Caption, "")).ToList();
                string average = def.Kind == FieldKind.Number
                    ? (ComparisonStatistics.NumericAverage(values) ?? "—")
                    : (ComparisonStatistics.MostCommon(values) ?? "—");
                string own = manual.TryGetValue(def.Caption, out var ownValue) ? ownValue ?? "" : "";
                string final = finalValues.GetValueOrDefault(def.Caption, "—");

                var cells = new List<object?> { def.Caption };
                cells.AddRange(values.Cast<object?>());
                cells.Add(average);
                cells.Add(own);
                cells.Add(final);
                int rowIndex = _comparison.Rows.Add(cells.ToArray());

                // "Зебра" тільки для стовпців ЛА (кольорові підсумкові стовпці не зачіпаємо)
                if (dataRow++ % 2 == 1)
                {
                    var row = _comparison.Rows[rowIndex];
                    for (int c = 0; c <= files.Count; c++)
                        row.Cells[c].Style.BackColor = Color.FromArgb(247, 249, 250);
                }
            }
        }

        _comparison.ResumeLayout();
    }

    // Сірий рядок-заголовок розділу в таблиці порівняння
    private void AddComparisonSection(string title)
    {
        int index = _comparison.Rows.Add();
        var row = _comparison.Rows[index];
        row.Height = 34;
        row.ReadOnly = true;
        row.Cells["parameter"].Value = title;

        var style = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(226, 232, 240),
            ForeColor = Color.FromArgb(30, 41, 59),
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            SelectionBackColor = Color.FromArgb(226, 232, 240),
            SelectionForeColor = Color.FromArgb(30, 41, 59)
        };
        foreach (DataGridViewCell cell in row.Cells)
            cell.Style = style;
    }

    // Створення стовпця таблиці порівняння зі спільним виглядом
    private static DataGridViewTextBoxColumn NewComparisonColumn(string name, string header,
        DataGridViewContentAlignment align, int width, bool readOnly = true,
        string? tooltip = null, Color? back = null)
    {
        var column = new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = header,
            Width = width,
            ReadOnly = readOnly,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            ToolTipText = tooltip,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = align,
                NullValue = "",
                BackColor = back ?? Color.White,
                ForeColor = Color.FromArgb(31, 41, 55)
            }
        };
        column.HeaderCell.Style.WrapMode = DataGridViewTriState.True;
        return column;
    }

    // Редагування "Своє середнє": зберігаємо власне значення та
    // перераховуємо весь стовпець "Середнє кінцеве" за формулами
    private void OnOwnAverageEdited(int rowIndex, int columnIndex)
    {
        if (_comparison.Columns[columnIndex].Name != "own") return;

        var row = _comparison.Rows[rowIndex];
        var ownCell = row.Cells["own"];
        string own = (ownCell.Value as string ?? "").Trim();
        if (own.Length > 0) ownCell.Value = own;   // прибираємо зайві пробіли

        string caption = row.Cells["parameter"].Value as string ?? "";
        if (caption.Length == 0) return;

        var manual = LoadManualAverage();
        if (own.Length > 0) manual[caption] = own;
        else manual.Remove(caption);
        _lastOwnAvgWrite = DateTime.Now;   // власний запис — щоб не реагувати на нього
        SaveManualAverage(manual);

        // Перераховуємо "Середнє кінцеве" для всіх рядків тим самим розрахунком,
        // що будує схему середнього ЛА (з формулами для розрахункових параметрів)
        var data = _project.GetLaFiles().Select(FileSaver.Load).ToList();
        var finalValues = ComparisonStatistics.BuildAverage(data, manual);
        foreach (DataGridViewRow r in _comparison.Rows)
        {
            if (r.ReadOnly) continue;   // рядки-заголовки розділів не чіпаємо
            string cap = r.Cells["parameter"].Value as string ?? "";
            string avg = r.Cells["average"].Value as string ?? "—";
            r.Cells["final"].Value = finalValues.GetValueOrDefault(cap, avg);
        }
    }

    // ---- Збереження власних середніх ("Своє середнє") ----

    // Файл із власними середніми в папці проєкту. Розширення не .txt,
    // щоб файл не вважався ще одним ЛА і не потрапляв у списки та експорт.
    private string ManualAveragePath => Path.Combine(_project.ProjectPath!, "Середнє_ЛА.avg");

    // ---------- Пряма синхронізація з другою програмою (LA_Viewer) ----------

    // Стежимо за Середнє_ЛА.avg у папці відкритого проєкту:
    // коли друга програма змінює «Своє середнє» — миттєво оновлюємо екрани
    private void WatchAverageFile(string projectPath)
    {
        _avgWatcher?.Dispose();
        _avgWatcher = null;
        try
        {
            _avgWatcher = new FileSystemWatcher(projectPath, "Середнє_ЛА.avg")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };
            _avgWatcher.Changed += (_, _) => ScheduleAvgReload();
            _avgWatcher.Created += (_, _) => ScheduleAvgReload();
            _avgWatcher.Deleted += (_, _) => ScheduleAvgReload();
            _avgWatcher.Renamed += (_, _) => ScheduleAvgReload();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // папка недоступна — синхронізація просто не працюватиме
        }
    }

    private void ScheduleAvgReload()
    {
        if ((DateTime.Now - _lastOwnAvgWrite).TotalMilliseconds < 700) return;   // власний запис
        _avgReload.Stop();
        _avgReload.Start();
    }

    private void OnAvgFileChanged()
    {
        _avgReload.Stop();
        if (_comparisonPanel.Visible) RefreshComparison();
        if (_scheme.Visible) RefreshScheme();
    }

    private Dictionary<string, string> LoadManualAverage()
    {
        string path = ManualAveragePath;
        return File.Exists(path) ? FileSaver.Load(path) : new Dictionary<string, string>();
    }

    private void SaveManualAverage(Dictionary<string, string> manual)
    {
        string path = ManualAveragePath;
        var entries = manual
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
            .Select(kv => (kv.Key, kv.Value.Trim()))
            .ToList();

        if (entries.Count == 0)
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }

        FileSaver.Save(path, new Dictionary<string, List<(string, string)>>
        {
            ["Своє середнє"] = entries
        });
    }

    // Клік по аркушу внизу: name = null означає "+" (новий ЛА).
    private void SelectSheet(string? name)
    {
        if (name == null)
        {
            string? title = AskName("Додавання нового ЛА", "Назва ЛА", "Додати",
                _project.LaNameAvailable, "Введіть унікальну допустиму назву ЛА.");
            if (title == null || !SaveCurrentLa()) return;

            try
            {
                string path = _project.CreateLa(title);
                _currentLaPath = path;
                _characteristics.Clear();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, ex.Message, "Помилка створення ЛА",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        else
        {
            if (!SaveCurrentLa()) return;
            LoadLa(_project.PathFromName(name));
        }

        RefreshState();
    }

    // Завантаження збереженого ЛА у форму
    private void LoadLa(string path)
    {
        _currentLaPath = path;
        _characteristics.LoadValues(FileSaver.Load(path));
        WatchAverageFile(Path.GetDirectoryName(path)!);   // синхронізація .avg
    }

    // Кольори темного меню (випадаючі списки та підсвітка при наведенні)
    private class DarkColors : ProfessionalColorTable
    {
        private static readonly Color Back = Color.FromArgb(37, 37, 38);
        private static readonly Color Hover = Color.FromArgb(70, 70, 74);

        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemPressedGradientBegin => Hover;
        public override Color MenuItemPressedGradientEnd => Hover;
        public override Color MenuItemBorder => Hover;
        public override Color MenuBorder => Color.FromArgb(69, 69, 69);
        public override Color ToolStripDropDownBackground => Back;
        public override Color ImageMarginGradientBegin => Back;
        public override Color ImageMarginGradientMiddle => Back;
        public override Color ImageMarginGradientEnd => Back;
        public override Color MenuStripGradientBegin => Color.FromArgb(51, 51, 51);
        public override Color MenuStripGradientEnd => Color.FromArgb(51, 51, 51);
    }
}
