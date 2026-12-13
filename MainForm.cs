// ============================================================
// MainForm.cs — ГОЛОВНЕ ВІКНО (оболонка програми).
// Зверху меню: "Створення проекту", "Характеристики", "Схема".
// Нижче робоча область, у якій показується один з екранів:
//   - CharacteristicsView (введення характеристик ЛА)
//   - сіра панель "Схема"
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
    private readonly Panel _scheme = new();                           // екран "Схема"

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
        _menu.Padding = new Padding(6, 3, 0, 3);
        _menu.Renderer = new ToolStripProfessionalRenderer(new DarkColors()) { RoundedEdges = false };

        // Верхні кнопки мають колір панелі, а не випадаючого списку
        foreach (var top in new[] { _projectMenu, _characteristicsMenu, _schemeMenu })
            top.BackColor = Color.FromArgb(51, 51, 51);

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
        _schemeMenu.Click += (_, _) => ShowView(_scheme);

        _menu.Items.AddRange(new ToolStripItem[] { _projectMenu, _characteristicsMenu, _schemeMenu });
    }

    // ---- Робоча область з екранами ----
    private void BuildContent()
    {
        _content.Dock = DockStyle.Fill;

        // "Схема": поки що просто світло-сірий фон
        _scheme.Dock = DockStyle.Fill;
        _scheme.BackColor = Color.FromArgb(220, 220, 220);

        // Спочатку нічого не показуємо — програма порожня
        _characteristics.Visible = false;
        _scheme.Visible = false;

        _content.Controls.Add(_characteristics);
        _content.Controls.Add(_scheme);

        // Події екрана "Характеристики"
        _characteristics.SaveRequested += (_, _) => SaveCurrentLa();
        _characteristics.SheetSelected += (_, name) => SelectSheet(name);
    }

    // Показати вибраний екран, сховати інший
    private void ShowView(Control view)
    {
        _characteristics.Visible = view == _characteristics;
        _scheme.Visible = view == _scheme;
    }

    // Вмикає/вимикає пункти меню залежно від стану проєкту
    private void UpdateMenuState()
    {
        _characteristicsMenu.Enabled = _project.HasProject;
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

    // "Створити проект": нова папка Проект_ЛА_N і порожня форма
    private void CreateProject()
    {
        _project.CreateProject();
        _currentLaPath = null;
        _characteristics.Clear();
        RefreshState();
        ShowView(_characteristics);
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
    private void SaveCurrentLa()
    {
        if (!_project.HasProject) return;

        string path = _currentLaPath ?? _project.GetFreeLaPath();
        FileSaver.Save(path, _characteristics.CollectAll());

        _currentLaPath = path;  // тепер ця форма відповідає збереженому файлу
        RefreshState();         // внизу з'являється аркуш ЛА_N
    }

    // Клік по аркушу внизу: name = null означає "+" (новий ЛА)
    private void SelectSheet(string? name)
    {
        if (name == null)
        {
            _currentLaPath = null;
            _characteristics.Clear();
        }
        else LoadLa(_project.PathFromName(name));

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
