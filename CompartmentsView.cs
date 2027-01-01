// ============================================================
// CompartmentsView.cs — ЕКРАН «КОМПОНУВАННЯ» (відсіки ЛА).
// Зліва: ввід відсіків (перший — обов'язково «Двигун» з mдп1/mдп2),
// маси консолей крила й руля за типом конструкції, центри мас.
// Справа: візуалізація відсіків уздовж корпусу з маркерами
// центрів мас для повного та нульового запасу палива.
// ============================================================
using System.Drawing.Drawing2D;

namespace LA_Viewer;

public class CompartmentsView : UserControl
{
    private readonly CompartmentsModel _model = new();
    private Dictionary<string, string> _finalValues = new();
    private MissileGeometry? _geo;

    private readonly DataGridView _grid = new();
    private readonly NumericUpDown _count = new();
    private readonly Button _createButton = new();
    private readonly Button _plusButton = new();
    private readonly Button _minusButton = new();
    private readonly Button _loadButton = new();
    private readonly ComboBox _wingType = new();
    private readonly ComboBox _ctrlType = new();
    private readonly TextBox _wingThickness = new();
    private readonly TextBox _wingDensity = new();
    private readonly TextBox _ctrlThickness = new();
    private readonly TextBox _ctrlDensity = new();
    private readonly Label _wingMass = new();
    private readonly Label _ctrlMass = new();
    private readonly Label _cmFull = new();
    private readonly Label _cmEmpty = new();
    private readonly Button _saveButton = new();
    private readonly DrawingPanel _drawing = new();
    private readonly ToolTip _toolTip = new()
    {
        InitialDelay = 400,
        AutoPopDelay = 20000,
        ReshowDelay = 100
    };

    // Прохання до головного вікна зберегти компонування у файл проєкту
    public event EventHandler? SaveRequested;

    // Дані змінилися — головне вікно може автоматично зберегти їх у проєкт
    public event EventHandler? DataChanged;

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }

    public CompartmentsView()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(235, 238, 242);
        BuildUi();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(10),
            BackColor = Color.FromArgb(235, 238, 242)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));   // ліва панель — 1/3 вікна
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66.66f));

        // ---------- Ліва панель ----------
        var leftPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.White,
            Padding = new Padding(12),
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 8, 0)
        };
        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Padding = new Padding(4)
        };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var header = new Label
        {
            Text = "Компонування відсіків ЛА",
            Dock = DockStyle.Left,
            AutoSize = true,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59),
            Margin = new Padding(0, 0, 0, 6)
        };

        // Кнопка «Завантажити компонування» справа зверху
        _loadButton.Text = "Завантажити компонування...";
        _loadButton.Dock = DockStyle.Right;
        _loadButton.AutoSize = true;
        _loadButton.FlatStyle = FlatStyle.Flat;
        _loadButton.BackColor = Color.FromArgb(226, 232, 240);
        _loadButton.ForeColor = Color.FromArgb(30, 41, 59);
        _loadButton.Cursor = Cursors.Hand;
        _loadButton.Click += (_, _) => LoadFromFile();
        _toolTip.SetToolTip(_loadButton, "Відкрити файл зі збереженим компонуванням (Компонування.txt)");

        var headerRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 30,
            Margin = new Padding(0, 0, 0, 4)
        };
        headerRow.Controls.Add(_loadButton);
        headerRow.Controls.Add(header);

        left.Controls.Add(headerRow, 0, 0);

        // Рядок: кількість відсіків + «Створити» + «+» + «−»
        var countRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 6)
        };
        countRow.Controls.Add(new Label
        {
            Text = "Кількість відсіків:", AutoSize = true, Margin = new Padding(0, 5, 8, 0)
        });
        _count.Minimum = 1;
        _count.Maximum = 20;
        _count.Value = 3;
        _count.Width = 60;
        _count.Margin = new Padding(0, 0, 8, 0);
        countRow.Controls.Add(_count);

        StyleButton(_createButton, "Створити відсіки");
        _createButton.Click += (_, _) => CreateCompartments();
        _toolTip.SetToolTip(_createButton, "Створити новий набір відсіків (перший — обов'язково «Двигун»)");
        countRow.Controls.Add(_createButton);

        StyleSmallButton(_plusButton, "+");
        _plusButton.Click += (_, _) => AddCompartment();
        _toolTip.SetToolTip(_plusButton, "Додати відсік у кінець списку");
        countRow.Controls.Add(_plusButton);

        StyleSmallButton(_minusButton, "−");
        _minusButton.Click += (_, _) => RemoveCompartment();
        _toolTip.SetToolTip(_minusButton, "Видалити вибраний відсік (двигун видалити не можна)");
        countRow.Controls.Add(_minusButton);

        left.Controls.Add(countRow, 0, 1);

        // Таблиця відсіків
        ConfigureGrid();
        _grid.Height = 250;
        _grid.Margin = new Padding(0, 0, 0, 10);
        left.Controls.Add(_grid, 0, 2);

        // Консолі крила та руля
        _wingType.Items.AddRange(new object[] { "Цільнометалева", "Лонжеронна", "З сотовим наповнювачем" });
        _ctrlType.Items.AddRange(new object[] { "Цільнометалева", "Лонжеронна", "З сотовим наповнювачем" });
        _wingType.SelectedIndex = 0;
        _ctrlType.SelectedIndex = 0;
        _wingType.DropDownStyle = ComboBoxStyle.DropDownList;
        _ctrlType.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (var box in new[] { _wingThickness, _wingDensity, _ctrlThickness, _ctrlDensity })
        {
            box.BorderStyle = BorderStyle.FixedSingle;
            box.TextChanged += (_, _) => Recalculate();
        }
        _wingType.SelectedIndexChanged += (_, _) => Recalculate();
        _ctrlType.SelectedIndexChanged += (_, _) => Recalculate();

        int r = 3;
        left.Controls.Add(SectionLabel("Консолі крила — розрахунок маси"), 0, r++);
        left.Controls.Add(InputRow("Конструкція крила:", _wingType), 0, r++);
        left.Controls.Add(InputRow("Товщина крила s1, м:", _wingThickness), 0, r++);
        left.Controls.Add(InputRow("Густина матеріалу ρм, кг/м³:", _wingDensity), 0, r++);
        _wingMass.AutoSize = true;
        _wingMass.Margin = new Padding(4, 2, 4, 6);
        left.Controls.Add(_wingMass, 0, r++);

        left.Controls.Add(SectionLabel("Консолі руля — розрахунок маси"), 0, r++);
        left.Controls.Add(InputRow("Конструкція руля:", _ctrlType), 0, r++);
        left.Controls.Add(InputRow("Товщина руля s1, м:", _ctrlThickness), 0, r++);
        left.Controls.Add(InputRow("Густина матеріалу ρм, кг/м³:", _ctrlDensity), 0, r++);
        _ctrlMass.AutoSize = true;
        _ctrlMass.Margin = new Padding(4, 2, 4, 10);
        left.Controls.Add(_ctrlMass, 0, r++);

        // Центри мас
        left.Controls.Add(SectionLabel("Центри мас (xц.м = Σ(m·X) / Σm)"), 0, r++);
        _cmFull.AutoSize = true;
        _cmFull.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _cmFull.ForeColor = Color.FromArgb(185, 28, 28);
        _cmFull.Margin = new Padding(4, 2, 4, 2);
        left.Controls.Add(_cmFull, 0, r++);
        _cmEmpty.AutoSize = true;
        _cmEmpty.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _cmEmpty.ForeColor = Color.FromArgb(29, 78, 216);
        _cmEmpty.Margin = new Padding(4, 2, 4, 10);
        left.Controls.Add(_cmEmpty, 0, r++);

        // Збереження
        _saveButton.Text = "Зберегти компонування";
        _saveButton.AutoSize = true;
        _saveButton.Anchor = AnchorStyles.Left;
        _saveButton.FlatStyle = FlatStyle.Flat;
        _saveButton.BackColor = Color.FromArgb(37, 99, 235);
        _saveButton.ForeColor = Color.White;
        _saveButton.Cursor = Cursors.Hand;
        _saveButton.Click += (_, _) => SaveRequested?.Invoke(this, EventArgs.Empty);
        left.Controls.Add(_saveButton, 0, r);

        leftPanel.Controls.Add(left);

        // ---------- Права частина: візуалізація ----------
        var rightHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0)
        };
        var rightHeader = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            Text = "Візуалізація відсіків",
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 0, 0)
        };
        _drawing.Dock = DockStyle.Fill;
        rightHost.Controls.Add(_drawing);
        rightHost.Controls.Add(rightHeader);

        root.Controls.Add(leftPanel, 0, 0);
        root.Controls.Add(rightHost, 1, 0);
        Controls.Add(root);
    }

    private static void StyleButton(Button b, string text)
    {
        b.Text = text;
        b.AutoSize = true;
        b.FlatStyle = FlatStyle.Flat;
        b.BackColor = Color.FromArgb(37, 99, 235);
        b.ForeColor = Color.White;
        b.Cursor = Cursors.Hand;
        b.Margin = new Padding(0, 0, 8, 0);
    }

    private static void StyleSmallButton(Button b, string text)
    {
        b.Text = text;
        b.Width = 34;
        b.Height = 28;
        b.TextAlign = ContentAlignment.MiddleCenter;   // знак рівно по центру кнопки
        b.Padding = new Padding(0);
        b.FlatStyle = FlatStyle.Flat;
        b.BackColor = Color.FromArgb(226, 232, 240);
        b.ForeColor = Color.FromArgb(30, 41, 59);
        b.Cursor = Cursors.Hand;
        b.Margin = new Padding(0, 0, 8, 0);
        b.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
    }

    private static Panel GroupPanel(string title, params Control[] rows)
    {
        var panel = new Panel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(10),
            Margin = new Padding(4)
        };
        var t = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Margin = new Padding(0)
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.Controls.Add(SectionLabel(title), 0, 0);
        for (int i = 0; i < rows.Length; i++)
            t.Controls.Add(rows[i], 0, i + 1);
        panel.Controls.Add(t);
        return panel;
    }

    private static Label SectionLabel(string text) => new()
    {
        Text = text, AutoSize = true, Margin = new Padding(0, 0, 0, 6),
        Font = new Font("Segoe UI", 10F, FontStyle.Bold),
        ForeColor = Color.FromArgb(55, 65, 81)
    };

    private static Control InputRow(string label, Control input)
    {
        var row = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 1, 0, 1) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var lbl = new Label
        {
            Text = label, AutoSize = true, Anchor = AnchorStyles.Left,
            TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 5, 4, 0)
        };
        input.Width = 110;
        input.Anchor = AnchorStyles.Left;
        row.Controls.Add(lbl, 0, 0);
        row.Controls.Add(input, 1, 0);
        return row;
    }

    private void ConfigureGrid()
    {
        _grid.Dock = DockStyle.Top;
        _grid.Margin = new Padding(0);
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.BackgroundColor = Color.White;
        _grid.BorderStyle = BorderStyle.FixedSingle;
        _grid.EnableHeadersVisualStyles = false;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;   // введення з одного кліку
        _grid.ColumnHeadersHeight = 30;
        _grid.RowTemplate.Height = 28;
        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 9.5F),
            SelectionBackColor = Color.FromArgb(219, 234, 254),
            SelectionForeColor = Color.FromArgb(15, 23, 42)
        };
        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(35, 55, 75),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Alignment = DataGridViewContentAlignment.MiddleCenter,
            WrapMode = DataGridViewTriState.True
        };
        _grid.Columns.Clear();
        _grid.Columns.Add("n", "№");
        _grid.Columns["n"].Width = 30;
        _grid.Columns["n"].ReadOnly = true;
        _grid.Columns.Add("name", "Назва відсіку");
        _grid.Columns["name"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _grid.Columns["name"].MinimumWidth = 120;
        _grid.Columns.Add("m1", "Маса m1, кг");
        _grid.Columns["m1"].Width = 90;
        _grid.Columns.Add("m2", "Маса m2, кг");
        _grid.Columns["m2"].Width = 90;
        _grid.Columns.Add("len", "Довжина, мм");
        _grid.Columns["len"].Width = 90;
        _grid.Columns.Add("x", "Координата центру, мм");
        _grid.Columns["x"].Width = 130;
        _grid.Columns.Add("auto", "Авто m2");
        _grid.Columns["auto"].Width = 60;

        _grid.CellEndEdit += (_, e) => OnGridEdited(e.RowIndex, e.ColumnIndex);
        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty && _grid.CurrentCell is DataGridViewCheckBoxCell)
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _grid.Columns["n"].ToolTipText = "Номер відсіку";
        _grid.Columns["name"].ToolTipText = "Назва відсіку (наприклад, «Двигун», «Бойова частина», «Бак пального»)";
        _grid.Columns["m1"].ToolTipText = "Маса з повним запасом палива, кг (для двигуна — mдп1)";
        _grid.Columns["m2"].ToolTipText = "Маса з нульовим запасом палива, кг (для двигуна — mдп2; для інших = m1)";
        _grid.Columns["len"].ToolTipText = "Довжина відсіку, мм (використовується для розмірів блоку на схемі)";
        _grid.Columns["x"].ToolTipText = "Координата центра мас відсіку від носка ЛА, мм";
        _grid.Columns["auto"].ToolTipText = "Автоматичний розрахунок mдп2 = mдп1 · 0,3 (лише для двигуна)";
    }

    // ---------- Робота з моделлю ----------

    // Завантажити компонування з вибраного файлу (кнопка справа зверху)
    private void LoadFromFile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Завантажити компонування",
            Filter = "Файли компонування (*.txt)|*.txt|Усі файли (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var loaded = CompartmentsModel.LoadFromFile(dlg.FileName);
        if (loaded == null)
        {
            MessageBox.Show(this, "Не вдалося прочитати файл компонування.",
                "Завантаження", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _model.Items.Clear();
        _model.Items.AddRange(loaded.Items);
        _model.WingType = loaded.WingType;
        _model.WingThickness = loaded.WingThickness;
        _model.WingDensity = loaded.WingDensity;
        _model.CtrlType = loaded.CtrlType;
        _model.CtrlThickness = loaded.CtrlThickness;
        _model.CtrlDensity = loaded.CtrlDensity;

        _wingType.SelectedIndex = Math.Clamp(_model.WingType, 0, 2);
        _ctrlType.SelectedIndex = Math.Clamp(_model.CtrlType, 0, 2);
        _wingThickness.Text = _model.WingThickness;
        _wingDensity.Text = _model.WingDensity;
        _ctrlThickness.Text = _model.CtrlThickness;
        _ctrlDensity.Text = _model.CtrlDensity;

        FillGridFromModel();
        Recalculate();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AddCompartment()
    {
        if (_model.Items.Count == 0)
        {
            // Якщо відсіків ще немає — спершу автоматично створюємо обов'язковий «Двигун»
            _model.Items.Add(new Compartment
            {
                Name = "Двигун",
                IsEngine = true,
                AutoM2 = true
            });
        }
        else
        {
            int n = _model.Items.Count + 1;
            _model.Items.Add(new Compartment
            {
                Name = $"Відсік {n}",
                IsEngine = false,
                AutoM2 = false
            });
        }
        FillGridFromModel();
        Recalculate();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RemoveCompartment()
    {
        if (_model.Items.Count <= 1) return;   // видаляти більше нема чого

        // Видаляємо вибраний відсік; якщо нічого не вибрано — останній
        int sel = _grid.CurrentRow?.Index ?? -1;
        if (sel < 0 || sel >= _model.Items.Count) sel = _model.Items.Count - 1;

        if (_model.Items[sel].IsEngine)
        {
            MessageBox.Show(this,
                "Двигун — обов'язковий перший відсік, його видалити не можна.",
                "Видалення відсіку", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _model.Items.RemoveAt(sel);
        FillGridFromModel();
        Recalculate();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    private void CreateCompartments()
    {
        int n = (int)_count.Value;
        var answer = MessageBox.Show(this,
            $"Перший відсік буде «Двигун» (обов'язковий за завданням).\nСтворити {n} відсіків?",
            "Створення відсіків", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
        if (answer != DialogResult.OK) return;

        _model.Items.Clear();
        for (int i = 0; i < n; i++)
            _model.Items.Add(new Compartment
            {
                Name = i == 0 ? "Двигун" : $"Відсік {i + 1}",
                IsEngine = i == 0,
                AutoM2 = i == 0
            });
        FillGridFromModel();
        Recalculate();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetProject(AverageData data)
    {
        UpdateValues(data);

        var loaded = data.ProjectPath != null ? CompartmentsModel.Load(data.ProjectPath) : null;
        _model.Items.Clear();
        if (loaded != null)
        {
            _model.Items.AddRange(loaded.Items);
            _model.WingType = loaded.WingType;
            _model.WingThickness = loaded.WingThickness;
            _model.WingDensity = loaded.WingDensity;
            _model.CtrlType = loaded.CtrlType;
            _model.CtrlThickness = loaded.CtrlThickness;
            _model.CtrlDensity = loaded.CtrlDensity;
        }
        _wingType.SelectedIndex = Math.Clamp(_model.WingType, 0, 2);
        _ctrlType.SelectedIndex = Math.Clamp(_model.CtrlType, 0, 2);
        _wingThickness.Text = _model.WingThickness;
        _wingDensity.Text = _model.WingDensity;
        _ctrlThickness.Text = _model.CtrlThickness;
        _ctrlDensity.Text = _model.CtrlDensity;

        FillGridFromModel();
        Recalculate();
    }

    // Оновлення лише значень середнього ЛА (без перезавантаження відсіків)
    public void UpdateValues(AverageData data)
    {
        _finalValues = data.FinalValues;
        _geo = SchemeGeometry.Build(_finalValues);
        Recalculate();
    }

    private void FillGridFromModel()
    {
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        for (int i = 0; i < _model.Items.Count; i++)
        {
            var c = _model.Items[i];
            int r = _grid.Rows.Add(i + 1, c.Name, c.M1, c.M2, c.Length, c.X, c.AutoM2);
            _grid.Rows[r].Cells["n"].Value = i + 1;
            if (c.IsEngine)
            {
                _grid.Rows[r].DefaultCellStyle.BackColor = Color.FromArgb(255, 244, 229);
                _grid.Rows[r].Cells["m2"].ReadOnly = c.AutoM2;
            }
            else
            {
                _grid.Rows[r].Cells["m2"].ReadOnly = true;
                _grid.Rows[r].Cells["auto"].ReadOnly = true;
            }
        }
        _minusButton.Enabled = _model.Items.Count > 1;
        _grid.ResumeLayout();
    }

    private void OnGridEdited(int rowIndex, int columnIndex)
    {
        if (rowIndex < 0 || rowIndex >= _model.Items.Count) return;
        var c = _model.Items[rowIndex];
        var row = _grid.Rows[rowIndex];
        string col = _grid.Columns[columnIndex].Name;

        c.Name = row.Cells["name"].Value as string ?? "";
        c.M1 = row.Cells["m1"].Value as string ?? "";
        c.X = row.Cells["x"].Value as string ?? "";
        c.Length = row.Cells["len"].Value as string ?? "";
        c.AutoM2 = row.Cells["auto"].Value as bool? ?? false;

        if (c.IsEngine)
        {
            row.Cells["m2"].ReadOnly = c.AutoM2;
            c.M2 = c.AutoM2
                ? AutoEngineM2(c.M1)
                : (row.Cells["m2"].Value as string ?? "");
        }
        else
        {
            c.M2 = c.M1;   // маса постійна для обох випадків
        }
        row.Cells["m2"].Value = c.M2;
        Recalculate();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string AutoEngineM2(string m1) =>
        AverageCalculator.TryNumber(m1, out var m) ? (m * CompartmentCalc.EngineMassFactor).ToString("0.###") : "";

    public void Recalculate()
    {
        _model.WingType = Math.Clamp(_wingType.SelectedIndex, 0, 2);
        _model.CtrlType = Math.Clamp(_ctrlType.SelectedIndex, 0, 2);
        _model.WingThickness = _wingThickness.Text.Trim();
        _model.WingDensity = _wingDensity.Text.Trim();
        _model.CtrlThickness = _ctrlThickness.Text.Trim();
        _model.CtrlDensity = _ctrlDensity.Text.Trim();

        _model.Recalculate(_finalValues);

        _wingMass.Text = "Маса 4 консолей крила: " + _model.MassText(_model.WingConsoleMass);
        _wingMass.ForeColor = _model.WingConsoleMass.HasValue ? Color.FromArgb(22, 101, 52) : Color.FromArgb(190, 90, 0);
        _ctrlMass.Text = "Маса 4 консолей руля: " + _model.MassText(_model.CtrlConsoleMass);
        _ctrlMass.ForeColor = _model.CtrlConsoleMass.HasValue ? Color.FromArgb(22, 101, 52) : Color.FromArgb(190, 90, 0);

        double? lengthM = null;
        if (_finalValues.TryGetValue(CaptionOf("Довжина корпусу ЛА"), out var lv) &&
            AverageCalculator.TryNumber(lv, out var lm)) lengthM = lm;

        _cmFull.Text = CmText("Центр мас (повний запас палива)", _model.XcmFull, lengthM);        _cmEmpty.Text = CmText("Центр мас (нульовий запас палива)", _model.XcmEmpty, lengthM);

        _drawing.SetData(_geo, _model, lengthM);
    }

    private static string CaptionOf(string name) =>
        ParameterDefinitions.General.Concat(ParameterDefinitions.Geometry)
            .Concat(ParameterDefinitions.Mass).First(d => d.Name == name).Caption;

    private static string CmText(string title, double? xmm, double? lengthM)
    {
        if (!xmm.HasValue) return $"{title}: — (введіть маси та координати)";
        string pct = lengthM is > 0 ? $" ({xmm.Value / (lengthM.Value * 1000) * 100:0.#}% довжини)" : "";
        return $"{title}: {xmm.Value:0.#} мм{pct}";
    }

    public void SaveData(string projectPath) => _model.Save(projectPath);

    // ============================================================
    // Візуалізація відсіків
    // ============================================================
    private sealed class DrawingPanel : Panel
    {
        private MissileGeometry? _geo;
        private CompartmentsModel? _model;
        private double? _lengthM;
        private double _zoom = 1.0;
        private bool _panning;
        private Point _panStart;
        private Point _panScrollStart;

        public DrawingPanel()
        {
            BackColor = Color.White;
            DoubleBuffered = true;
            ResizeRedraw = true;
            AutoScroll = true;
        }

        public void SetData(MissileGeometry? geo, CompartmentsModel model, double? lengthM)
        {
            _geo = geo; _model = model; _lengthM = lengthM;
            UpdateSize();
            Invalidate();
        }

        private void UpdateSize()
        {
            var geo = _geo;
            if (geo == null || !geo.IsDrawable)
            {
                AutoScrollMinSize = new Size(0, 0);
                return;
            }
            double scale = Math.Max(20, (ClientSize.Width - 2 * 50 - 80) / geo.Length) * _zoom;
            int w = (int)(50 + geo.Length * scale + 50 + 160);
            int h = 70 + (int)(geo.HalfHeight * 2 * scale) + 110;
            AutoScrollMinSize = new Size(w, Math.Max(h, ClientSize.Height));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateSize();
        }

        // ---------- Масштаб колесом (приближає до курсора) і переміщення схемою ----------
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (_geo == null || !_geo.IsDrawable)
            {
                base.OnMouseWheel(e);
                return;
            }
            var geo = _geo;
            double factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
            double newZoom = Math.Clamp(_zoom * factor, 0.35, 3.5);
            if (Math.Abs(newZoom - _zoom) < 1e-9) return;

            const int edge = 50;
            const int top = 70;

            // Точка вмісту під курсором ДО збільшення
            var s0 = AutoScrollPosition;
            var (ox0, oy0) = CenterOffsets(edge, top, geo);
            float px = e.X - s0.X - ox0;
            float py = e.Y - s0.Y - oy0;

            double scale0 = Math.Max(20, (ClientSize.Width - 2 * edge - 80) / geo.Length) * _zoom;
            double axisY0 = top + geo.HalfHeight * scale0;
            double wX = (px - edge) / scale0;
            double wY = (axisY0 - py) / scale0;

            _zoom = newZoom;
            UpdateSize();

            double scale1 = Math.Max(20, (ClientSize.Width - 2 * edge - 80) / geo.Length) * _zoom;
            double axisY1 = top + geo.HalfHeight * scale1;
            double px1 = edge + wX * scale1;
            double py1 = axisY1 - wY * scale1;
            var (ox1, oy1) = CenterOffsets(edge, top, geo);

            AutoScrollPosition = new Point(
                Math.Max(0, (int)Math.Round(px1 + ox1 - e.X)),
                Math.Max(0, (int)Math.Round(py1 + oy1 - e.Y)));
            Invalidate();
        }

        private (float OX, float OY) CenterOffsets(int edge, int top, MissileGeometry geo)
        {
            double scale = Math.Max(20, (ClientSize.Width - 2 * edge - 80) / geo.Length) * _zoom;
            float contentW = (float)(edge + geo.Length * scale + edge + 160);
            float contentH = (float)(top + geo.HalfHeight * 2 * scale + 110);
            float ox = Math.Max(0, (ClientSize.Width - contentW) / 2f);
            float oy = Math.Max(0, (ClientSize.Height - contentH) / 2f);
            return (ox, oy);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            bool shift = (Control.ModifierKeys & Keys.Shift) == Keys.Shift;
            bool panButton = e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && shift);
            if (!panButton) return;
            _panning = true;
            _panStart = e.Location;
            _panScrollStart = AutoScrollPosition;
            Cursor = Cursors.SizeAll;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_panning) return;
            int dx = e.X - _panStart.X;
            int dy = e.Y - _panStart.Y;
            // Зміст тягнеться за мишею (ЛА рухається разом із курсором)
            AutoScrollPosition = new Point(
                Math.Max(0, -_panScrollStart.X - dx),
                Math.Max(0, -_panScrollStart.Y - dy));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _panning = false;
            Cursor = Cursors.Default;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var infoFont = new Font("Segoe UI", 9F);
            using var boldFont = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            using var gray = new SolidBrush(Color.FromArgb(110, 110, 110));
            using var outline = new Pen(Color.Black, 1.8f) { LineJoin = LineJoin.Round };
            using var edgeOn = new Pen(Color.FromArgb(90, 90, 90), 1.6f);
            using var fullPen = new Pen(Color.FromArgb(185, 28, 28), 1.6f) { DashStyle = DashStyle.Dash };
            using var emptyPen = new Pen(Color.FromArgb(29, 78, 216), 1.6f) { DashStyle = DashStyle.Dash };
            using var fullBrush = new SolidBrush(Color.FromArgb(185, 28, 28));
            using var emptyBrush = new SolidBrush(Color.FromArgb(29, 78, 216));
            using var center = new StringFormat { Alignment = StringAlignment.Center };

            var geo = _geo;
            var model = _model;
            if (geo == null || !geo.IsDrawable || model == null || model.Items.Count == 0)
            {
                g.DrawString("Введіть дані середнього ЛА та створіть відсіки, щоб побачити візуалізацію.",
                    infoFont, gray, 20, 20);
                return;
            }

            const int edge = 50;
            const int top = 70;
            double L = geo.Length;
            double scale = Math.Max(20, (ClientSize.Width - 2 * edge - 80) / L) * _zoom;

            // Центрування схеми у вікні, коли вміст менший за вікно
            float contentW = (float)(edge + L * scale + edge + 160);
            float contentH = (float)(top + geo.HalfHeight * 2 * scale + 110);
            float ox = Math.Max(0, (ClientSize.Width - contentW) / 2f);
            float oy = Math.Max(0, (ClientSize.Height - contentH) / 2f);
            g.TranslateTransform(AutoScrollPosition.X + ox, AutoScrollPosition.Y + oy);

            float axisY = top + (float)(geo.HalfHeight * scale);
            float X(double x) => edge + (float)(x * scale);
            float Y(double y) => axisY - (float)(y * scale);
            PointF P(Pt p) => new(X(p.X), Y(p.Y));

            // Повна схема ЛА: консолі (крила й рулі), корпус, ребра консолей
            foreach (var fin in geo.Fins)
            {
                var pts = fin.Select(P).ToArray();
                g.FillPolygon(Brushes.White, pts);
                g.DrawPolygon(outline, pts);
            }
            var body = geo.Body.Select(P).ToArray();
            g.FillPolygon(Brushes.White, body);
            g.DrawPolygon(outline, body);
            foreach (var (a, b) in geo.EdgeOnLines)
                g.DrawLine(edgeOn, P(a), P(b));

            // Відсіки: ширина блоку — за введеною довжиною відсіку (мм),
            // якщо її немає — рівномірний розподіл
            float halfH = (float)(geo.HalfHeight * scale);
            var palette = new[]
            {
                Color.FromArgb(120, 226, 232, 240), Color.FromArgb(120, 254, 243, 199),
                Color.FromArgb(120, 187, 247, 208), Color.FromArgb(120, 251, 207, 232),
                Color.FromArgb(120, 221, 214, 254), Color.FromArgb(120, 186, 230, 253)
            };
            for (int i = 0; i < model.Items.Count; i++)
            {
                var c = model.Items[i];
                if (!AverageCalculator.TryNumber(c.X, out var xc)) continue;
                double xm = xc / 1000.0;
                float bx = X(xm);

                double blockWpx;
                if (AverageCalculator.TryNumber(c.Length, out var cl) && cl > 0)
                    blockWpx = cl / 1000.0 * scale;           // довжина відсіку, мм -> пікселі
                else
                    blockWpx = L / model.Items.Count * scale * 0.5;   // запасний варіант
                blockWpx = Math.Max(6, blockWpx);

                var rect = new RectangleF(bx - (float)blockWpx / 2, axisY - halfH, (float)blockWpx, halfH * 2);
                using var fill = new SolidBrush(palette[i % palette.Length]);
                g.FillRectangle(fill, rect);
                g.DrawRectangle(Pens.Gray, rect.X, rect.Y, rect.Width, rect.Height);

                string mass = c.IsEngine
                    ? $"mдп1 = {c.M1} кг\nmдп2 = {c.M2} кг"
                    : $"m = {c.M1} кг";
                string lenText = AverageCalculator.TryNumber(c.Length, out var cl2) && cl2 > 0
                    ? $"\nl = {cl2:0.#} мм"
                    : "";
                g.DrawString($"{i + 1}. {c.Name}\n{mass}{lenText}", boldFont, Brushes.Black,
                    new RectangleF(bx - (float)blockWpx / 2, axisY - halfH - 2, (float)blockWpx, halfH + 8), center);

                // маркер центру відсіку
                g.DrawLine(Pens.Black, bx, axisY - 5, bx, axisY + 5);
                g.FillPolygon(Brushes.Black, new[]
                {
                    new PointF(bx, axisY + 5), new PointF(bx - 4, axisY + 11), new PointF(bx + 4, axisY + 11)
                });
            }

            // Осі: 0 і L
            g.DrawString("0", infoFont, gray, X(0) - 6, axisY + 14, center);
            g.DrawString($"{L:0.###} м", infoFont, gray, X(L) + 6, axisY + 14, center);

            // Центри мас
            float yCm = axisY + halfH + 34;
            if (model.XcmFull.HasValue)
            {
                float fx = X(model.XcmFull.Value / 1000.0);
                g.DrawLine(fullPen, fx, axisY - halfH - 8, fx, yCm + 14);
                g.DrawString($"ЦМ повний = {model.XcmFull.Value:0.#} мм", boldFont, fullBrush,
                    new RectangleF(fx - 80, yCm, 160, 16), center);
            }
            if (model.XcmEmpty.HasValue)
            {
                float ex = X(model.XcmEmpty.Value / 1000.0);
                g.DrawLine(emptyPen, ex, axisY - halfH - 8, ex, yCm + 34);
                g.DrawString($"ЦМ нульовий = {model.XcmEmpty.Value:0.#} мм", boldFont, emptyBrush,
                    new RectangleF(ex - 80, yCm + 20, 160, 16), center);
            }
        }
    }
}
