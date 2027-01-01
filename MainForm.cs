// ============================================================
// MainForm.cs — ГОЛОВНЕ ВІКНО ДРУГОЇ ПРОГРАМИ «LA_Viewer».
// Два екрани: «Середнє ЛА» (таблиця Середнє ЛА / Своє середнє /
// Середнє кінцеве + схема з розмірами + віконце позначень) та
// «Компонування» (відсіки, маси консолей, центри мас).
//
// Синхронізація з першою програмою — стеженням за файлами:
// якщо LA_App запущена, стежимо за її найсвіжішим проєктом
// у папці Projects; інакше зверху доступні вкладки проєкту.
// При першому запуску пропонується вибрати .exe першої програми.
// ============================================================
namespace LA_Viewer;

public class MainForm : Form
{
    // ---- Меню ----
    private readonly MenuStrip _menu = new();
    private readonly ToolStripMenuItem _projectMenu = new("Проєкт");
    private readonly ToolStripMenuItem _createItem = new("Створити новий проєкт");
    private readonly ToolStripMenuItem _openFolderItem = new("Відкрити проєкт з папки");
    private readonly ToolStripMenuItem _openExcelItem = new("Відкрити проєкт з Excel");
    private readonly ToolStripMenuItem _syncItem = new("Синхронізувати");
    private readonly ToolStripMenuItem _saveItem = new("Зберегти проєкт");
    private readonly ToolStripMenuItem _linkItem = new("Підключення до LA_App...");
    private readonly ToolStripMenuItem _modeAvg = new("Середнє ЛА");
    private readonly ToolStripMenuItem _modeCmp = new("Компонування");

    // ---- Екрани ----
    private readonly Panel _content = new();
    private readonly Panel _averageScreen = new();
    private readonly SplitContainer _split = new();
    private readonly DataGridView _grid = new();
    private readonly AverageSchemeView _scheme = new();
    private readonly LegendPanel _legend = new();
    private readonly CompartmentsView _compartments = new();

    // ---- Стан ----
    private AverageData? _current;
    private FileSystemWatcher? _watcher;
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _reload = new() { Interval = 300 };
    private string? _syncedProject;
    private bool _wasRunning;
    private bool _savingOwn;                 // щоб не реагувати на власні записи (.avg, Компонування.txt)
    private string? _watchedSourcePath;      // папка або xlsx, за якими стежимо
    private bool _watchedIsExcel;            // true — стежимо за файлом Excel
    private readonly Dictionary<int, int> _rowToData = new();   // рядок таблиці -> індекс AverageRow
    private readonly Dictionary<int, int> _dataToRow = new();   // індекс AverageRow -> рядок таблиці
    private readonly StatusStrip _statusBar = new();
    private readonly ToolStripStatusLabel _status = new();

    public MainForm()
    {
        Text = "Візуалізація середнього ЛА";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(900, 600);
        BackColor = Color.FromArgb(235, 238, 242);
        Font = new Font("Segoe UI", 10F);

        BuildMenu();
        BuildScreens();

        Controls.Add(_content);
        Controls.Add(_statusBar);
        Controls.Add(_menu);
        MainMenuStrip = _menu;

        _reload.Tick += (_, _) => ReloadWatchedProject();
        _tick.Tick += (_, _) => SyncTick();
        _tick.Start();

        _compartments.SaveRequested += (_, _) => SaveCompartments();
        // Автозбереження компонування при будь-якій зміні даних
        _compartments.DataChanged += (_, _) => SaveCurrentCompartments();

        ProjectLink.LoadConfig();
        _wasRunning = ProjectLink.IsFirstAppRunning;
        UpdateStatus();
        ShowScreen(_averageScreen);

        // При закритті — зберегти компонування та власні середні
        FormClosing += (_, _) =>
        {
            SaveCurrentCompartments();
            if (_current?.ProjectPath != null)
                AverageLoader.SaveManual(_current.ProjectPath,
                    _current.Rows.Where(r => r.Own.Length > 0)
                        .ToDictionary(r => r.Def.Caption, r => r.Own));
        };

        Shown += (_, _) =>
        {
            SetupSplitLimits();
            EnsureFirstAppConfig();
            if (_wasRunning) FollowLatestProject();
        };
    }

    // Мінімальні ширини панелей після того, як вікно отримало реальний розмір.
    // Порядок важливий: спочатку мінімум лівої панелі, потім позиція розділювача,
    // потім мінімум правої (SplitContainer перевіряє межі при кожному кроці).
    private void SetupSplitLimits()
    {
        int w = _split.Width;
        int p1 = Math.Min(420, Math.Max(180, w - 480));
        int p2 = Math.Min(480, Math.Max(180, w - p1));
        _split.FixedPanel = FixedPanel.Panel1;
        _split.Panel1MinSize = p1;
        _split.SplitterDistance = Math.Clamp(_split.SplitterDistance, p1, w - p2);
        _split.Panel2MinSize = p2;
    }

    // ---------- Меню ----------

    private void BuildMenu()
    {
        _menu.BackColor = Color.FromArgb(51, 51, 51);
        _menu.ForeColor = Color.White;
        _menu.Font = new Font("Segoe UI", 12F);
        _menu.Renderer = new ToolStripProfessionalRenderer(new MainFormColors()) { RoundedEdges = false };

        // Верхні пункти: «Проєкт», «Середнє ЛА», «Компонування» та «Зберегти проєкт» справа
        foreach (var top in new[] { _projectMenu, _modeAvg, _modeCmp, _saveItem })
        {
            top.ForeColor = Color.White;
            top.BackColor = Color.FromArgb(51, 51, 51);
            top.Padding = new Padding(10, 5, 10, 5);
        }
        foreach (ToolStripItem item in new ToolStripItem[]
                 { _createItem, _openFolderItem, _openExcelItem, _syncItem, _linkItem })
        {
            item.ForeColor = Color.White;
            item.BackColor = Color.FromArgb(37, 37, 38);
        }

        _projectMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            _createItem, _openFolderItem, _openExcelItem,
            new ToolStripSeparator { BackColor = Color.FromArgb(37, 37, 38) },
            _syncItem,
            new ToolStripSeparator { BackColor = Color.FromArgb(37, 37, 38) },
            _linkItem
        });
        _projectMenu.MouseEnter += (_, _) => _projectMenu.ShowDropDown();
        _createItem.Click += (_, _) => CreateProject();
        _openFolderItem.Click += (_, _) => OpenProjectFromFolder();
        _openExcelItem.Click += (_, _) => OpenProjectFromExcel();
        _syncItem.Click += (_, _) => SyncNow();
        _linkItem.Click += (_, _) => ChooseFirstApp();

        // Режими — окремі пункти меню; активний підсвічується
        _modeAvg.Click += (_, _) => SetMode(avg: true);
        _modeCmp.Click += (_, _) => SetMode(avg: false);
        SetMode(avg: true);

        // «Зберегти проєкт» — справа зверху, зеленим, як у першій програмі
        _saveItem.Alignment = ToolStripItemAlignment.Right;
        _saveItem.BackColor = Color.FromArgb(45, 100, 65);
        _saveItem.Click += (_, _) => SaveProject();

        _menu.Items.AddRange(new ToolStripItem[] { _projectMenu, _modeAvg, _modeCmp, _saveItem });

        // Статус-бар
        _statusBar.BackColor = Color.FromArgb(37, 37, 38);
        _status.ForeColor = Color.FromArgb(200, 200, 200);
        _statusBar.Items.Add(_status);
    }

    private void BuildScreens()
    {
        _content.Dock = DockStyle.Fill;

        // ---------- Екран «Середнє ЛА» ----------
        _averageScreen.Dock = DockStyle.Fill;
        _averageScreen.BackColor = Color.FromArgb(235, 238, 242);
        _averageScreen.Padding = new Padding(10);

        // Мінімальні розміри панелей задаємо в OnShown (тут контейнер ще вузький —
        // SplitContainer кидає виняток, якщо мінімуми не вміщаються в поточну ширину)
        _split.Dock = DockStyle.Fill;
        _split.Orientation = Orientation.Vertical;
        _split.BackColor = Color.FromArgb(235, 238, 242);

        ConfigureGrid();

        // Ліва частина: таблиця середніх зверху, «Позначення на схемі» — самостійна таблиця знизу
        var leftHost = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0),
            BackColor = Color.FromArgb(235, 238, 242)
        };
        leftHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        leftHost.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        leftHost.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        _grid.Margin = new Padding(0, 0, 0, 6);
        leftHost.Controls.Add(_grid, 0, 0);
        _legend.Dock = DockStyle.Fill;
        leftHost.Controls.Add(_legend, 0, 1);
        _split.Panel1.Controls.Add(leftHost);

        // Права частина: схема на всю висоту (без вікна позначень)
        var rightHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle
        };
        _scheme.Dock = DockStyle.Fill;
        rightHost.Controls.Add(_scheme);
        _split.Panel2.Controls.Add(rightHost);

        _averageScreen.Controls.Add(_split);
        _content.Controls.Add(_averageScreen);

        // ---------- Екран «Компонування» ----------
        _compartments.Visible = false;
        _content.Controls.Add(_compartments);
    }

    private void ConfigureGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.BackgroundColor = Color.White;
        _grid.BorderStyle = BorderStyle.None;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.GridColor = Color.FromArgb(229, 231, 235);
        _grid.EnableHeadersVisualStyles = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;   // введення з одного кліку
        _grid.RowTemplate.Height = 28;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.EnableResizing;
        _grid.ColumnHeadersHeight = 42;
        _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 9.5F),
            Padding = new Padding(6, 0, 6, 0),
            SelectionBackColor = Color.FromArgb(219, 234, 254),
            SelectionForeColor = Color.FromArgb(15, 23, 42)
        };
        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(35, 55, 75),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Alignment = DataGridViewContentAlignment.MiddleCenter,
            WrapMode = DataGridViewTriState.True,
            SelectionBackColor = Color.FromArgb(35, 55, 75),
            SelectionForeColor = Color.White
        };
        _grid.CellEndEdit += (_, e) => OnOwnEdited(e.RowIndex, e.ColumnIndex);
    }

    private void ShowScreen(Control screen)
    {
        _averageScreen.Visible = screen == _averageScreen;
        _compartments.Visible = screen == _compartments;
        screen.BringToFront();
    }

    // Перемикання режимів «Середнє ЛА» / «Компонування» (окремі пункти меню)
    private void SetMode(bool avg)
    {
        var active = Color.FromArgb(35, 55, 75);
        var idle = Color.FromArgb(51, 51, 51);
        _modeAvg.BackColor = avg ? active : idle;
        _modeCmp.BackColor = avg ? idle : active;
        ShowScreen(avg ? _averageScreen : _compartments);
    }

    // ---------- Перший запуск: вибір .exe першої програми ----------

    private void EnsureFirstAppConfig()
    {
        if (ProjectLink.FirstAppExe != null) return;

        var answer = MessageBox.Show(this,
            "Бажаєте підключити першу програму (LA_App) для синхронізації?\n\n" +
            "«Так» — оберіть файл LA_App.exe.\n«Ні» — працювати автономно (підключити можна пізніше через меню «Проєкт»).",
            "Підключення до першої програми", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer == DialogResult.Yes)
            ChooseFirstApp();
        _wasRunning = ProjectLink.IsFirstAppRunning;
        UpdateStatus();
    }

    private void ChooseFirstApp()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Оберіть LA_App.exe першої програми",
            Filter = "LA_App.exe|LA_App.exe|Програма (*.exe)|*.exe",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        if (!Path.GetFileNameWithoutExtension(dlg.FileName)
                .Equals("LA_App", StringComparison.OrdinalIgnoreCase))
        {
            var confirm = MessageBox.Show(this,
                "Вибрано файл, назва якого не LA_App.exe. Використати його як першу програму?",
                "Підтвердження", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;
        }

        ProjectLink.SaveConfig(dlg.FileName);
        _wasRunning = ProjectLink.IsFirstAppRunning;
        UpdateStatus();
        if (_wasRunning)
        {
            _syncedProject = null;
            FollowLatestProject();
        }
    }

    // ---------- Синхронізація ----------

    private void SyncTick()
    {
        bool running = ProjectLink.IsFirstAppRunning;
        if (running != _wasRunning)
        {
            _wasRunning = running;
            UpdateStatus();
        }

        // Підхоплюємо проєкт лише тоді, коли:
        // 1) LA_App запущена і в ній фактично ВІДКРИТО проєкт (назва в заголовку вікна), і
        // 2) у LA_Viewer ще не вибрано жодного проєкту.
        if (running && _current?.ProjectPath == null)
        {
            string? name = ProjectLink.GetFirstAppProjectName();
            if (name != null && name != Path.GetFileName(_syncedProject ?? ""))
            {
                var root = ProjectLink.FirstProjectsRoot;
                string? folder = root != null ? Path.Combine(root, name) : null;
                if (folder != null && Directory.Exists(folder))
                {
                    _syncedProject = folder;
                    LoadProjectFromFolder(folder);
                    UpdateStatus();
                }
            }
        }
    }

    // Ручна синхронізація з проєктом першої програми (меню «Проєкт → Синхронізувати»)
    private void SyncNow()
    {
        if (!ProjectLink.IsFirstAppRunning)
        {
            MessageBox.Show(this, "LA_App не запущена — синхронізація недоступна.",
                "Синхронізація", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _syncedProject = null;
        FollowLatestProject();
        if (_syncedProject == null)
        {
            MessageBox.Show(this, "У папці проєктів LA_App не знайдено проєктів.",
                "Синхронізація", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        UpdateStatus();
    }

    private void FollowLatestProject()
    {
        var root = ProjectLink.FirstProjectsRoot;
        var latest = root != null ? ProjectLink.FindLatestProject(root) : null;
        if (latest == null || latest == _syncedProject) return;

        _syncedProject = latest;
        LoadProjectFromFolder(latest);   // усередині також увімкне стеження за папкою
        UpdateStatus();
    }

    // Стеження за папкою проєкту (оновлення при змінах з будь-якої програми)
    private void WatchFolder(string folder)
    {
        _watchedSourcePath = folder;
        _watchedIsExcel = false;
        _watcher?.Dispose();
        _watcher = new FileSystemWatcher(folder)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
            Filter = "*.*",
            EnableRaisingEvents = true
        };
        _watcher.Changed += (_, _) => ScheduleReload();
        _watcher.Created += (_, _) => ScheduleReload();
        _watcher.Deleted += (_, _) => ScheduleReload();
        _watcher.Renamed += (_, _) => ScheduleReload();
    }

    // Стеження за файлом Excel (оновлення при змінах файлу)
    private void WatchExcelFile(string xlsxPath)
    {
        _watchedSourcePath = xlsxPath;
        _watchedIsExcel = true;
        _watcher?.Dispose();
        _watcher = new FileSystemWatcher(Path.GetDirectoryName(xlsxPath)!, Path.GetFileName(xlsxPath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            EnableRaisingEvents = true
        };
        _watcher.Changed += (_, _) => ScheduleReload();
        _watcher.Created += (_, _) => ScheduleReload();
        _watcher.Renamed += (_, _) => ScheduleReload();
    }

    private void ScheduleReload()
    {
        if (_savingOwn) return;
        _reload.Stop();
        _reload.Start();
    }

    private void ReloadWatchedProject()
    {
        _reload.Stop();
        if (_watchedSourcePath == null) return;
        if (_watchedIsExcel)
        {
            if (!File.Exists(_watchedSourcePath)) return;
            try { ApplyData(AverageLoader.FromExcel(_watchedSourcePath)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { /* файл міг бути відкритим */ }
        }
        else
        {
            if (!Directory.Exists(_watchedSourcePath)) return;
            try { ApplyData(AverageLoader.FromFolder(_watchedSourcePath)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private void StopWatching()
    {
        _watcher?.Dispose();
        _watcher = null;
        _watchedSourcePath = null;
        _syncedProject = null;
        _reload.Stop();
    }

    // ---------- Дії проєкту ----------

    private void CreateProject()
    {
        string? name = AskName("Створення проєкту", "Назва проєкту");
        if (name == null) return;

        string root = ProjectLink.FirstProjectsRoot ?? ProjectLink.OwnProjectsRoot;
        Directory.CreateDirectory(root);
        string folder = Path.Combine(root, name);
        if (Directory.Exists(folder) || File.Exists(folder))
        {
            MessageBox.Show(this, "Такий проєкт уже існує.", "Помилка",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Directory.CreateDirectory(folder);
        ApplyData(AverageLoader.Empty(folder, name));
        WatchFolder(folder);
        UpdateStatus();
    }

    private void OpenProjectFromFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Оберіть папку проєкту (беруться лише середні значення)",
            SelectedPath = Directory.Exists(ProjectLink.OwnProjectsRoot) ? ProjectLink.OwnProjectsRoot : ""
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        LoadProjectFromFolder(dlg.SelectedPath);
        UpdateStatus();
    }

    private void LoadProjectFromFolder(string folder)
    {
        AverageData data;
        try { data = AverageLoader.FromFolder(folder); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Помилка читання проєкту",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        ApplyData(data);
        WatchFolder(folder);   // автоматична синхронізація, якщо проєкт відкритий в обох програмах
    }

    private void OpenProjectFromExcel()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Відкрити проєкт з Excel",
            Filter = "Таблиці Excel (*.xlsx)|*.xlsx",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        AverageData data;
        try { data = AverageLoader.FromExcel(dlg.FileName); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(this, "Не вдалося прочитати файл Excel:\n" + ex.Message,
                "Помилка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        ApplyData(data);
        WatchExcelFile(dlg.FileName);
        UpdateStatus();
    }

    private void ApplyData(AverageData data)
    {
        // Перед заміною проєкту — зберегти компонування попереднього
        if (_current?.ProjectPath != null && _current.ProjectPath != data.ProjectPath)
            SaveCurrentCompartments();

        _current = data;

        _grid.SuspendLayout();
        _grid.Columns.Clear();
        _grid.Rows.Clear();

        var nameCol = new DataGridViewTextBoxColumn
        {
            Name = "parameter", HeaderText = "Найменування", Width = 260, ReadOnly = true,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleLeft, NullValue = "" }
        };
        _grid.Columns.Add(nameCol);
        nameCol.Frozen = true;

        _grid.Columns.Add(NewColumn("average", "Середнє ЛА", 120, readOnly: true,
            "Середнє значення за всіма ЛА проєкту (для тексту — найчастіше).", Color.FromArgb(247, 248, 250)));
        _grid.Columns.Add(NewColumn("own", "Своє середнє", 120, readOnly: false,
            "Власне значення: якщо заповнене — воно потрапляє у «Середнє кінцеве».", Color.FromArgb(255, 250, 230)));
        _grid.Columns.Add(NewColumn("final", "Середнє кінцеве", 120, readOnly: true,
            "Своє значення або середнє; розрахункові параметри — за формулами. За цим стовпцем будуються схема та розрахунки.",
            Color.FromArgb(238, 244, 253)));

        // Розділи, як у першій програмі
        var sections = new (string Title, ParamDef[] Defs)[]
        {
            ("Характеристики ЛА", ParameterDefinitions.General),
            ("Геометричні характеристики", ParameterDefinitions.Geometry),
            ("Масові характеристики", ParameterDefinitions.Mass)
        };

        _rowToData.Clear();
        _dataToRow.Clear();
        int di = 0;
        foreach (var (title, defs) in sections)
        {
            int sIdx = _grid.Rows.Add();
            var sRow = _grid.Rows[sIdx];
            sRow.Height = 30;
            sRow.ReadOnly = true;
            sRow.Cells["parameter"].Value = title;
            var sStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                SelectionBackColor = Color.FromArgb(226, 232, 240),
                SelectionForeColor = Color.FromArgb(30, 41, 59)
            };
            foreach (DataGridViewCell cell in sRow.Cells)
                cell.Style = sStyle;

            foreach (var def in defs)
            {
                var row = data.Rows[di];
                int idx = _grid.Rows.Add(row.Def.Caption, row.Average, row.Own, row.Final);
                _rowToData[idx] = di;
                _dataToRow[di] = idx;

                // Міні-пояснення при наведенні на значення
                string? hint = ValueHints.ForCaption(row.Def.Caption);
                _grid.Rows[idx].Cells["parameter"].ToolTipText = hint ?? "Характеристика середнього ЛА";
                _grid.Rows[idx].Cells["average"].ToolTipText = ValueHints.ColumnHint("average");
                _grid.Rows[idx].Cells["own"].ToolTipText = ValueHints.ColumnHint("own");
                _grid.Rows[idx].Cells["final"].ToolTipText = ValueHints.ColumnHint("final");
                di++;
            }
        }
        _grid.ResumeLayout();

        RefreshSchemeAndLegend();
        _compartments.SetProject(data);
    }

    private static DataGridViewTextBoxColumn NewColumn(string name, string header, int width,
        bool readOnly, string tooltip, Color back)
    {
        var col = new DataGridViewTextBoxColumn
        {
            Name = name, HeaderText = header, Width = width, ReadOnly = readOnly,
            SortMode = DataGridViewColumnSortMode.NotSortable, ToolTipText = tooltip,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleCenter,
                NullValue = "", BackColor = back,
                ForeColor = Color.FromArgb(31, 41, 55)
            }
        };
        col.HeaderCell.Style.WrapMode = DataGridViewTriState.True;
        return col;
    }

    private void OnOwnEdited(int rowIndex, int columnIndex)
    {
        if (_current == null || _grid.Columns[columnIndex].Name != "own") return;
        if (!_rowToData.TryGetValue(rowIndex, out int di)) return;   // рядок-заголовок розділу

        var row = _grid.Rows[rowIndex];
        var def = _current.Rows[di].Def;
        string own = (row.Cells["own"].Value as string ?? "").Trim();
        if (own.Length > 0) row.Cells["own"].Value = own;
        _current.Rows[di].Own = own;

        RecomputeFinals();
        if (_current.ProjectPath != null)
        {
            _savingOwn = true;
            try
            {
                AverageLoader.SaveManual(_current.ProjectPath,
                    _current.Rows.Where(r => r.Own.Length > 0).ToDictionary(r => r.Def.Caption, r => r.Own));
            }
            finally { _savingOwn = false; }
        }
        RefreshSchemeAndLegend();
        _compartments.UpdateValues(_current);
    }

    // Перерахунок стовпця «Середнє кінцеве» за формулами
    private void RecomputeFinals()
    {
        if (_current == null) return;
        var manual = _current.Rows.Where(r => r.Own.Length > 0)
            .ToDictionary(r => r.Def.Caption, r => r.Own);
        var avgDict = _current.Rows
            .Where(r => r.Average != "—" && r.Average.Length > 0)
            .ToDictionary(r => r.Def.Caption, r => r.Average);
        var final = AverageCalculator.BuildAverage(new List<Dictionary<string, string>> { avgDict }, manual);

        for (int i = 0; i < _current.Rows.Count; i++)
        {
            var r = _current.Rows[i];
            r.Final = final.GetValueOrDefault(r.Def.Caption, "—");
            if (_dataToRow.TryGetValue(i, out int gIdx))
                _grid.Rows[gIdx].Cells["final"].Value = r.Final;
        }
    }

    private void RefreshSchemeAndLegend()
    {
        if (_current == null) return;
        var geo = SchemeGeometry.Build(_current.FinalValues);
        _scheme.SetData(geo, _current.SourceName);
        _legend.Update(_current.FinalValues, geo);
    }

    // ---------- Компонування ----------

    // Тихе автозбереження компонування у файл проєкту (без повідомлень)
    private void SaveCurrentCompartments()
    {
        if (_current?.ProjectPath == null) return;
        _savingOwn = true;
        try
        {
            _compartments.SaveData(_current.ProjectPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // файл зайнятий — наступного разу збережеться
        }
        finally
        {
            _savingOwn = false;
        }
    }

    private void SaveCompartments()
    {
        if (_current?.ProjectPath == null)
        {
            MessageBox.Show(this, "Спочатку відкрийте або створіть проєкт.",
                "Збереження компонування", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try
        {
            _savingOwn = true;
            _compartments.SaveData(_current.ProjectPath);
            _savingOwn = false;
            MessageBox.Show(this, "Компонування збережено у файл проєкту.",
                "Збереження", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _savingOwn = false;
            MessageBox.Show(this, ex.Message, "Помилка збереження",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // «Зберегти проєкт»: власні середні (.avg) + компонування (.txt) + таблиця Excel (.xlsx)
    private void SaveProject()
    {
        if (_current?.ProjectPath == null)
        {
            MessageBox.Show(this, "Спочатку відкрийте або створіть проєкт.",
                "Збереження проєкту", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _savingOwn = true;
        try
        {
            var manual = _current.Rows.Where(r => r.Own.Length > 0)
                .ToDictionary(r => r.Def.Caption, r => r.Own);
            AverageLoader.SaveManual(_current.ProjectPath, manual);                 // Середнє_ЛА.avg
            _compartments.SaveData(_current.ProjectPath);                           // Компонування.txt
            string xlsx = ExcelWriter.ExportAverage(_current.ProjectPath, _current); // <проєкт>.xlsx

            MessageBox.Show(this,
                "Проєкт збережено у папці:\n" + _current.ProjectPath +
                "\n\n• " + Path.GetFileName(xlsx) + " (таблиця Excel)" +
                "\n• Середнє_ЛА.avg (власні середні)" +
                "\n• Компонування.txt (відсіки)",
                "Збереження проєкту", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Не вдалося зберегти проєкт:\n" + ex.Message +
                "\n\nМожливо, файл відкритий в Excel — закрийте його та повторіть.",
                "Помилка збереження", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _savingOwn = false;
        }
    }

    // ---------- Стан ----------

    private void UpdateStatus()
    {
        if (ProjectLink.FirstAppExe == null)
        {
            _status.Text = "  Підключення до LA_App не налаштовано — оберіть .exe через меню «Проєкт».";
            return;
        }
        if (_wasRunning)
        {
            if (_current?.ProjectPath == null)
            {
                _status.Text = "  LA_App запущена — очікування, поки в ній відкриють проєкт (підхопиться автоматично).";
            }
            else if (_syncedProject != null)
            {
                _status.Text = $"  Синхронізовано з LA_App — проєкт «{Path.GetFileName(_syncedProject)}» (автоматичне оновлення увімкнено).";
            }
            else
            {
                _status.Text = $"  LA_App запущена — проєкт «{_current.SourceName}» (якщо LA_App працює з цим самим проєктом, дані синхронізуються автоматично).";
            }
        }
        else
        {
            _status.Text = _current?.ProjectPath != null
                ? $"  Автономний режим — проєкт «{_current.SourceName}» ({_current.ProjectPath})."
                : "  Автономний режим — LA_App не запущена. Відкрийте проєкт через меню «Проєкт».";
        }
    }

    private string? AskName(string title, string label)
    {
        using var dlg = new Form
        {
            Text = title, ClientSize = new Size(420, 150),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            Font = Font
        };
        var input = new TextBox { Left = 15, Top = 40, Width = 390, MaxLength = 100 };
        var ok = new Button { Text = "Створити", Left = 195, Top = 100, Width = 100, Height = 32 };
        var cancel = new Button { Text = "Скасувати", Left = 305, Top = 100, Width = 100, Height = 32, DialogResult = DialogResult.Cancel };
        dlg.Controls.AddRange(new Control[]
        {
            new Label { Text = label, Left = 15, Top = 12, AutoSize = true },
            input, ok, cancel
        });
        dlg.AcceptButton = ok;
        dlg.CancelButton = cancel;
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(input.Text))
            {
                MessageBox.Show(dlg, "Введіть назву проєкту.", "Перевірте назву",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            dlg.DialogResult = DialogResult.OK;
        };
        return dlg.ShowDialog(this) == DialogResult.OK ? input.Text.Trim() : null;
    }

    // Кольори темного меню
    private sealed class MainFormColors : ProfessionalColorTable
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
