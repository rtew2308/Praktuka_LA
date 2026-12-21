// ============================================================
// MainForm.cs — ГОЛОВНЕ ВІКНО (оболонка програми).
// Зверху меню: "Створення проекту", "Характеристики", "Схема".
// Нижче робоча область, у якій показується один з екранів:
//   - CharacteristicsView (введення характеристик ЛА)
//   - SchemeView (малюнок ЛА за характеристиками)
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
    private readonly DataGridView _comparison = new();
    private readonly ToolStripMenuItem _comparisonMenu = Item("Порівняння");
    private readonly ToolStripMenuItem _saveProject = Item("Зберегти проєкт");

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

        _comparisonMenu.Click += (_, _) => { if (SaveCurrentLa()) { RefreshComparison(); ShowView(_comparison); } };
        _saveProject.Alignment = ToolStripItemAlignment.Right;
        _saveProject.BackColor = Color.FromArgb(45, 100, 65);
        _saveProject.Click += (_, _) => { if (SaveCurrentLa()) { if (_comparison.Visible) RefreshComparison(); if (_scheme.Visible) RefreshScheme(); MessageBox.Show("Проєкт збережено."); } };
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
        _comparison.Dock = DockStyle.Fill;
        _comparison.Visible = false;
        _comparison.ReadOnly = true;
        _comparison.AllowUserToAddRows = false;
        _comparison.AllowUserToDeleteRows = false;
        _comparison.RowHeadersVisible = false;
        _comparison.BackgroundColor = Color.White;
        _content.Controls.Add(_comparison);

        // Події екрана "Характеристики"
        _characteristics.SaveRequested += (_, _) => SaveCurrentLa();
        _characteristics.SheetSelected += (_, name) => SelectSheet(name);
    }

    // Показати вибраний екран, сховати інший
    private void ShowView(Control view)
    {
        _characteristics.Visible = view == _characteristics;
        _scheme.Visible = view == _scheme;
        _comparison.Visible = view == _comparison;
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

    // Передає схемі всі ЛА активного проєкту (назва файлу + його дані)
    private void RefreshScheme()
    {
        var items = _project.GetLaFiles()
            .Select(f => (Path.GetFileNameWithoutExtension(f), FileSaver.Load(f)))
            .ToList();
        _scheme.SetData(items);
    }

    private void RefreshComparison()
    {
        var files = _project.GetLaFiles();
        var data = files.Select(FileSaver.Load).ToList();
        _comparison.Columns.Clear();
        _comparison.Rows.Clear();
        _comparison.Columns.Add("parameter", "Найменування");
        _comparison.Columns[0].Width = 300;
        _comparison.Columns[0].Frozen = true;
        for (int i = 0; i < files.Count; i++)
            _comparison.Columns.Add("record" + i, Path.GetFileNameWithoutExtension(files[i]));
        _comparison.Columns.Add("average", "Середнє / найчастіше");
        foreach (var def in ParameterDefinitions.General.Concat(ParameterDefinitions.Geometry).Concat(ParameterDefinitions.Mass))
        {
            var values = data.Select(d => d.GetValueOrDefault(def.Caption, "")).ToList();
            var numbers = values.Select(v => ComparisonStatistics.TryNumber(v, out var n) ? (double?)n : null)
                .Where(n => n.HasValue).Select(n => n!.Value).ToList();
            var row = new List<object> { def.Caption };
            row.AddRange(values.Cast<object>());
            row.Add(def.Kind == FieldKind.Number
                ? (numbers.Count > 0 ? numbers.Average().ToString("0.###") : "—")
                : (ComparisonStatistics.MostCommon(values) ?? "—"));
            _comparison.Rows.Add(row.ToArray());
        }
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
