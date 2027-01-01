// ============================================================
// AverageSchemeView.cs — СХЕМАТИЧНИЙ МАКЕТ СЕРЕДНЬОГО ЛА.
// Контур ЛА з розмірними лініями та підписами значень.
// - масштабування колесом миші (приближення/віддалення);
// - підписи можна ПЕРЕТЯГУВАТИ мишею; значення, що не мають
//   власних стрілок (кути), при переміщенні прикріплюються до
//   схеми пунктирним лідером зі стрілкою;
// - лінії значень не накладаються на контур ЛА;
// - до розмірів зі стрілками ведуть пунктирні виносні лінії.
// ============================================================
using System.Drawing.Drawing2D;

namespace LA_Viewer;

public class AverageSchemeView : UserControl
{
    private sealed class LabelInfo
    {
        public string Id = "";
        public string Text = "";
        public PointF Anchor;      // точка кріплення до лінії/схеми (логічні координати)
        public RectangleF Rect;    // прямокутник підпису
        public char Axis;          // 'v' — лише вертикаль, 'h' — лише горизонталь, 'f' — вільно
    }

    private MissileGeometry? _geo;
    private string _title = "";
    private double _zoom = 1.0;
    private string _lastKey = "";

    private readonly List<LabelInfo> _labels = new();
    private readonly Dictionary<string, PointF> _offsets = new();   // перетягнуті підписи: Id -> зміщення
    private int _dragIndex = -1;
    private char _dragAxis = 'f';
    private Point _dragStart;
    private PointF _dragOffsetStart;
    private bool _panning;                  // вільне переміщення схеми
    private Point _panStart;
    private Point _panScrollStart;

    private const int Edge = 40;          // відступ від країв малюнка
    private const int LeftReserve = 150;  // місце зліва для d та розмаху руля
    private const int RightReserve = 150; // місце справа для розмаху крила та підписів
    private const int TopPad = 55;        // місце для розміру Lн зверху

    public AverageSchemeView()
    {
        BackColor = Color.White;
        DoubleBuffered = true;
        ResizeRedraw = true;
        AutoScroll = true;
    }

    public void SetData(MissileGeometry geo, string title)
    {
        // При зміні самої геометрії скидаємо перетягнуті підписи,
        // при простому оновленні даних — зберігаємо
        string key = geo.IsDrawable
            ? $"{geo.Length:0.#####}|{geo.Diameter:0.#####}|{geo.HalfHeight:0.#####}|{title}"
            : "";
        if (key != _lastKey)
        {
            _offsets.Clear();
            _lastKey = key;
        }
        _geo = geo;
        _title = title;
        UpdateScroll();
        Invalidate();
    }

    private double Scale()
    {
        var geo = _geo;
        if (geo == null || !geo.IsDrawable || geo.Length <= 0) return 0;
        // Ракета не займає бічні резерви — значення зліва/справа завжди в межах вікна
        return Math.Max(20, (ClientSize.Width - 2 * Edge - LeftReserve - RightReserve) / geo.Length) * _zoom;
    }

    // Зміщення центрування схеми у вікні (коли вміст менший за вікно).
    // Використовується і для малювання, і для хіт-тесту підписів.
    private (float OX, float OY) CenterOffsets()
    {
        var geo = _geo;
        if (geo == null || !geo.IsDrawable) return (0, 0);
        double scale = Scale();
        float halfHpx = (float)(geo.HalfHeight * scale);
        double contentW = Edge + LeftReserve + geo.Length * scale + RightReserve + Edge + 250;
        float contentTop = TopPad - 60;
        float contentBottom = TopPad + halfHpx * 2 + 22 + 18 * 3 + 55;
        float ox = Math.Max(0, (ClientSize.Width - (float)contentW) / 2f);
        float oy = Math.Max(0, (ClientSize.Height - (contentBottom - contentTop)) / 2f);
        return (ox, oy);
    }

    private void UpdateScroll()
    {
        if (_geo == null || !_geo.IsDrawable)
        {
            AutoScrollMinSize = new Size(0, 0);
            return;
        }
        var geo = _geo;
        int needW = (int)(Edge + LeftReserve + geo.Length * Scale() + RightReserve + Edge + 250);
        int needH = TopPad + (int)(geo.HalfHeight * 2 * Scale()) + 24 + 18 * 3 + 3 * 20 + 60;
        AutoScrollMinSize = new Size(needW, Math.Max(needH, ClientSize.Height));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateScroll();
    }

    // ---------- Масштаб колесом миші (приближає до курсора) ----------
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

        // Точка вмісту під курсором ДО збільшення
        var (ox0, oy0) = CenterOffsets();
        var s0 = AutoScrollPosition;
        float px = e.X - s0.X - ox0;
        float py = e.Y - s0.Y - oy0;

        double scale0 = Scale();
        double axisY0 = TopPad + geo.HalfHeight * scale0;
        double wX = (px - Edge - LeftReserve) / scale0;   // світові координати точки
        double wY = (axisY0 - py) / scale0;

        _zoom = newZoom;
        UpdateScroll();

        // Де опиниться та сама точка після збільшення — і компенсуємо прокруткою
        double scale1 = Scale();
        double axisY1 = TopPad + geo.HalfHeight * scale1;
        double px1 = Edge + LeftReserve + wX * scale1;
        double py1 = axisY1 - wY * scale1;
        var (ox1, oy1) = CenterOffsets();

        AutoScrollPosition = new Point(
            Math.Max(0, (int)Math.Round(px1 + ox1 - e.X)),
            Math.Max(0, (int)Math.Round(py1 + oy1 - e.Y)));
        Invalidate();
    }

    // Координати миші в логічних координатах вмісту (з урахуванням прокрутки та центрування)
    private PointF ToLogical(Point screen)
    {
        var (ox, oy) = CenterOffsets();
        return new PointF(screen.X - AutoScrollPosition.X - ox, screen.Y - AutoScrollPosition.Y - oy);
    }

    // ---------- Перетягування підписів і вільне переміщення схеми ----------
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        bool shift = (Control.ModifierKeys & Keys.Shift) == Keys.Shift;

        if (e.Button == MouseButtons.Left && !shift)
        {
            // Звичайне ЛКМ — переміщення значень (підписів)
            var p = ToLogical(e.Location);
            for (int i = _labels.Count - 1; i >= 0; i--)
            {
                if (_labels[i].Rect.Contains(p))
                {
                    _dragIndex = i;
                    _dragAxis = _labels[i].Axis;
                    _dragStart = e.Location;
                    _dragOffsetStart = _offsets.TryGetValue(_labels[i].Id, out var o) ? o : PointF.Empty;
                    Cursor = Cursors.SizeAll;
                    return;
                }
            }
            return;   // на порожньому місці без Shift — нічого не робимо
        }

        // Shift+ЛКМ або середня кнопка — вільне переміщення всієї схеми
        if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && shift))
        {
            _panning = true;
            _panStart = e.Location;
            _panScrollStart = AutoScrollPosition;
            Cursor = Cursors.SizeAll;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragIndex >= 0)
        {
            var delta = new PointF(e.X - _dragStart.X, e.Y - _dragStart.Y);
            // Обмеження осі: 'v' — лише вертикаль, 'h' — лише горизонталь
            if (_dragAxis == 'v') delta.X = 0;
            if (_dragAxis == 'h') delta.Y = 0;
            var id = _labels[_dragIndex].Id;
            _offsets[id] = new PointF(_dragOffsetStart.X + delta.X, _dragOffsetStart.Y + delta.Y);
            Invalidate();
        }
        else if (_panning)
        {
            int dx = e.X - _panStart.X;
            int dy = e.Y - _panStart.Y;
            // Зміст тягнеться за мишею: новий зсув прокрутки = попередній мінус зміщення
            AutoScrollPosition = new Point(
                Math.Max(0, -_panScrollStart.X - dx),
                Math.Max(0, -_panScrollStart.Y - dy));
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragIndex = -1;
        _panning = false;
        Cursor = Cursors.Default;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left) return;
        var p = ToLogical(e.Location);
        foreach (var label in _labels)
        {
            if (label.Rect.Contains(p))
            {
                _offsets.Remove(label.Id);
                Invalidate();
                return;
            }
        }
        // Подвійний клік по фону — повернути схему у вихідне положення
        AutoScrollPosition = new Point(0, 0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using var infoFont = new Font("Segoe UI", 9F);
        using var titleFont = new Font("Cambria", 14F, FontStyle.Italic | FontStyle.Bold);
        using var gray = new SolidBrush(Color.FromArgb(110, 110, 110));
        using var dimPen = new Pen(Color.FromArgb(29, 78, 216), 1f);
        using var dimBrush = new SolidBrush(Color.FromArgb(29, 78, 216));
        using var dimText = new SolidBrush(Color.FromArgb(30, 41, 59));
        using var outline = new Pen(Color.Black, 2.2f) { LineJoin = LineJoin.Round };
        using var edgeOn = new Pen(Color.FromArgb(90, 90, 90), 2f);
        using var dash = new Pen(Color.FromArgb(170, 170, 170), 1f) { DashStyle = DashStyle.Dash };
        using var leader = new Pen(Color.FromArgb(120, 120, 130), 1f) { DashStyle = DashStyle.Dash };
        using var labelBack = new SolidBrush(Color.FromArgb(255, 253, 245));
        using var center = new StringFormat { Alignment = StringAlignment.Center };
        using var left = new StringFormat { Alignment = StringAlignment.Near };

        var geo = _geo;
        if (geo == null || !geo.IsDrawable)
        {
            g.DrawString(string.Join("\n", geo?.Warnings ?? new List<string> { "Немає даних для схеми." }),
                infoFont, gray, Edge, TopPad);
            return;
        }

        double scale = Scale();
        float halfHpx = (float)(geo.HalfHeight * scale);

        // Центрування схеми у вікні, коли вміст менший за вікно
        var (ox, oy) = CenterOffsets();
        g.TranslateTransform(AutoScrollPosition.X + ox, AutoScrollPosition.Y + oy);

        float axisY = TopPad + halfHpx;

        // X з урахуванням лівого резерву (місце для d та розмаху руля)
        float Xpix(double x) => Edge + LeftReserve + (float)(x * scale);
        float Ypix(double y) => axisY - (float)(y * scale);
        PointF P(Pt p) => new(Xpix(p.X), Ypix(p.Y));
        string F(double v) => v.ToString("0.###");

        _labels.Clear();

        // ---------- Контур ЛА ----------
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

        // Межа носової частини
        g.DrawLine(dash, P(new Pt(geo.NoseLength, geo.Diameter / 2)), P(new Pt(geo.NoseLength, -geo.Diameter / 2)));

        // ---------- Допоміжні функції ----------
        void ArrowH(float x, float y, int dir) =>
            g.FillPolygon(dimBrush, new[]
            {
                new PointF(x + dir * 7, y), new PointF(x + dir * 2, y - 3.5f), new PointF(x + dir * 2, y + 3.5f)
            });

        void ArrowV(float x, float y, int dir) =>
            g.FillPolygon(dimBrush, new[]
            {
                new PointF(x, y + dir * 7), new PointF(x - 3.5f, y + dir * 2), new PointF(x + 3.5f, y + dir * 2)
            });

        // Стрілка біля якоря, вістрям до нього
        void ArrowAt(PointF tip, PointF from, float size = 9f)
        {
            using var abrush = new SolidBrush(Color.FromArgb(120, 120, 130));
            float ang = MathF.Atan2(from.Y - tip.Y, from.X - tip.X);
            float a1 = ang + 0.45f, a2 = ang - 0.45f;
            g.FillPolygon(abrush, new[]
            {
                tip,
                new PointF(tip.X + MathF.Cos(a1) * size, tip.Y + MathF.Sin(a1) * size),
                new PointF(tip.X + MathF.Cos(a2) * size, tip.Y + MathF.Sin(a2) * size)
            });
        }

        // Єдиний спосіб малювання підписів: з підтримкою перетягування та лідерів.
        // axis: 'v' — рух лише по вертикалі (горизонтальні розміри),
        //       'h' — лише по горизонталі (вертикальні розміри), 'f' — вільно.
        void PutLabel(string id, string text, PointF anchor, float defX, float defY,
            StringAlignment align, char axis)
        {
            var sz = g.MeasureString(text, infoFont);
            var pos = new PointF(defX, defY);
            if (_offsets.TryGetValue(id, out var off))
                pos = new PointF(defX + off.X, defY + off.Y);
            var rect = new RectangleF(pos.X, pos.Y, sz.Width + 8, sz.Height + 3);
            _labels.Add(new LabelInfo
            {
                Id = id,
                Text = text,
                Anchor = anchor,
                Rect = rect,
                Axis = axis
            });

            // Перетягнутий підпис прикріплюється до своєї лінії пунктиром зі стрілкою
            if (_offsets.ContainsKey(id))
            {
                var from = LeaderStart(rect, anchor);
                g.DrawLine(leader, from, anchor);
                ArrowAt(anchor, from);
            }

            g.FillRectangle(labelBack, rect);
            g.DrawString(text, infoFont, dimText,
                new RectangleF(rect.X + 4, rect.Y + 1.5f, rect.Width, rect.Height),
                align == StringAlignment.Center ? center : left);
        }

        // Горизонтальна розмірна лінія зі стрілками та пунктирними виносними до ЛА
        (float A, float B, float Y) DimH(double x1, double x2, float yPix, float ext1Y, float ext2Y)
        {
            float a = Xpix(x1), b = Xpix(x2);
            g.DrawLine(dimPen, a, yPix, b, yPix);
            ArrowH(a, yPix, +1);
            ArrowH(b, yPix, -1);
            g.DrawLine(dash, a, ext1Y, a, yPix);
            g.DrawLine(dash, b, ext2Y, b, yPix);
            return (a, b, yPix);
        }

        // Вертикальний розмір розмаху: сегменти зовні корпусу + пунктирні виносні
        void SpanDimV(float xPix, double tipY, double rY, double tipX, double tipSideX)
        {
            float top = Ypix(tipY), bot = Ypix(-tipY);
            float rTop = Ypix(rY), rBot = Ypix(-rY);
            g.DrawLine(dimPen, xPix, rTop, xPix, top);
            g.DrawLine(dimPen, xPix, rBot, xPix, bot);
            ArrowV(xPix, top, -1);
            ArrowV(xPix, bot, +1);
            // пунктирні виносні від кінців консолі до розмірної лінії
            float tx = Xpix(tipSideX);
            g.DrawLine(dash, tx, top, xPix, top);
            g.DrawLine(dash, tx, bot, xPix, bot);
        }

        double L = geo.Length, R = geo.Diameter / 2.0, Ln = geo.NoseLength;
        float bottomBase = axisY + (float)(geo.HalfHeight * scale);

        // ---------- Горизонтальні розміри знизу: Xрул (найближче), Xкр, L ----------
        double? wingX = geo.Fins.Count > 0 ? geo.Fins[0].First().X : null;
        double? ctrlX = geo.Fins.Count > 2 ? geo.Fins[2].First().X : null;
        double wingRootY = geo.Fins.Count > 0 ? geo.Fins[0].First().Y : R;
        double ctrlRootY = geo.Fins.Count > 2 ? geo.Fins[2].First().Y : R;

        float y = bottomBase + 22;
        if (ctrlX.HasValue)
        {
            var (aC, bC, yC) = DimH(0, ctrlX.Value, y, axisY, Ypix(-ctrlRootY));
            PutLabel("Xрул", $"Xрул = {F(ctrlX.Value)} м", new PointF((aC + bC) / 2, yC),
                (aC + bC) / 2 - 55, yC - 17, StringAlignment.Center, 'f');
            y += 18;
        }
        if (wingX.HasValue)
        {
            var (aW, bW, yW) = DimH(0, wingX.Value, y, axisY, Ypix(-wingRootY));
            PutLabel("Xкр", $"Xкр = {F(wingX.Value)} м", new PointF((aW + bW) / 2, yW),
                (aW + bW) / 2 - 55, yW - 17, StringAlignment.Center, 'f');
            y += 18;
        }
        var (aL, bL, yL) = DimH(0, L, y, axisY, Ypix(-R));   // виносні: від носка та хвоста
        PutLabel("L", $"L = {F(L)} м", new PointF((aL + bL) / 2, yL), (aL + bL) / 2 - 50, yL - 17,
            StringAlignment.Center, 'f');
        y += 18;

        // Носова частина зверху (виносні: від носка та початку циліндра)
        float topY = axisY - (float)(geo.HalfHeight * scale) - 24;
        var (aLn, bLn, yLn) = DimH(0, Ln, topY, axisY, Ypix(R));
        PutLabel("Lн", $"Lн = {F(Ln)} м", new PointF((aLn + bLn) / 2, yLn),
            (aLn + bLn) / 2 - 48, yLn - 17, StringAlignment.Center, 'f');

        // ---------- Діаметр: зліва від носка з пунктирними виносними ----------
        float xD = Xpix(0) - 46;
        float rTopY = Ypix(R), rBotY = Ypix(-R);
        g.DrawLine(dimPen, xD, rTopY, xD, rBotY);
        ArrowV(xD, rTopY, -1);
        ArrowV(xD, rBotY, +1);
        float xExt = Xpix(Ln);
        g.DrawLine(dash, xExt, rTopY, xD, rTopY);
        g.DrawLine(dash, xExt, rBotY, xD, rBotY);
        PutLabel("d", $"d = {F(geo.Diameter)} м", new PointF(xD, axisY),
            xD - 78, axisY - 10, StringAlignment.Near, 'f');

        // ---------- Розмахи: крило справа, руль зліва; лінії не перетинають корпус ----------
        if (geo.Wing != null && wingX.HasValue)
        {
            var w = geo.Wing;
            var fin = geo.Fins[0];
            var finRoot = fin.First();
            var finTip = fin.MaxBy(p => p.Y);

            // позначки хорд b0, bк — назовні від консолі (не по схемі) + значення на лініях
            float bx0 = Xpix(finRoot.X), bxk = Xpix(finTip.X);
            float by = Ypix(finTip.Y);
            g.DrawLine(dimPen, bx0, Ypix(finRoot.Y), bx0, Ypix(finRoot.Y) - 12);
            g.DrawLine(dimPen, bxk, by, bxk, by - 12);
            PutLabel("b0кр", $"b0кр = {F(w.RootChord)} м", new PointF(Xpix(finRoot.X), Ypix(finRoot.Y)),
                bx0 - 55, Ypix(finRoot.Y) - 32, StringAlignment.Center, 'f');
            PutLabel("bккр", $"bккр = {F(w.TipChord)} м", new PointF(Xpix(finTip.X), Ypix(finTip.Y)),
                bxk - 55, by - 32, StringAlignment.Center, 'f');

            double maxX = fin.Max(p => p.X);
            // Розмірна лінія розмаху крила — праворуч від кінця консолі
            float spanX = Xpix(maxX) + 12;
            SpanDimV(spanX, finTip.Y, R, maxX, maxX);
            PutLabel("розмахкр", $"розмах кр = {F(geo.WingSpan ?? 2 * w.SemiSpan + geo.Diameter)} м",
                new PointF(spanX, (Ypix(R) + Ypix(finTip.Y)) / 2), spanX + 8, (Ypix(R) + Ypix(finTip.Y)) / 2 - 10,
                StringAlignment.Near, 'f');

            // Кут стріловидності — значення на ЛА, при перетягуванні — зі стрілкою
            DrawSweep(g, dimPen, Xpix(finRoot.X), Ypix(finRoot.Y), Xpix(finTip.X), Ypix(finTip.Y));
            PutLabel("χкр", $"χпк кр = {F(w.SweepLEDeg)}°;  χзк кр = {F(w.SweepTEDeg)}°",
                new PointF(Xpix(finRoot.X), Ypix(R)), Xpix(finRoot.X) + 22, Ypix(R) + 12,
                StringAlignment.Center, 'f');
        }

        // Керуюча поверхня
        if (geo.Control != null && ctrlX.HasValue && geo.Fins.Count > 2)
        {
            var c = geo.Control;
            var fin = geo.Fins[2];
            var finRoot = fin.First();
            var finTip = fin.MaxBy(p => p.Y);

            float bx0 = Xpix(finRoot.X), bxk = Xpix(finTip.X);
            float by = Ypix(finTip.Y);
            g.DrawLine(dimPen, bx0, Ypix(finRoot.Y), bx0, Ypix(finRoot.Y) - 12);
            g.DrawLine(dimPen, bxk, by, bxk, by - 12);
            PutLabel("b0рул", $"b0рул = {F(c.RootChord)} м", new PointF(Xpix(finRoot.X), Ypix(finRoot.Y)),
                bx0 - 55, Ypix(finRoot.Y) - 32, StringAlignment.Center, 'f');
            PutLabel("bкрул", $"bкрул = {F(c.TipChord)} м", new PointF(Xpix(finTip.X), Ypix(finTip.Y)),
                bxk - 55, by - 32, StringAlignment.Center, 'f');

            // Розмірна лінія розмаху руля — за межами схеми, праворуч від хвоста
            float spanX = Xpix(L) + 62;
            SpanDimV(spanX, finTip.Y, R, finTip.X, finTip.X);
            PutLabel("розмахрул", $"розмах рул = {F(geo.ControlSpan ?? 2 * c.SemiSpan + geo.Diameter)} м",
                new PointF(spanX, (Ypix(R) + Ypix(finTip.Y)) / 2), spanX + 8, (Ypix(R) + Ypix(finTip.Y)) / 2 - 10,
                StringAlignment.Near, 'f');

            DrawSweep(g, dimPen, Xpix(finRoot.X), Ypix(finRoot.Y), Xpix(finTip.X), Ypix(finTip.Y));
            PutLabel("χрул", $"χпк рул = {F(c.SweepLEDeg)}°;  χзк рул = {F(c.SweepTEDeg)}°",
                new PointF(Xpix(finRoot.X), Ypix(R)), Xpix(finRoot.X) + 22, Ypix(R) + 12,
                StringAlignment.Center, 'f');
        }

        // Назва (усі значення тепер прив'язані до своїх ліній на схемі)
        if (_title.Length > 0)
            g.DrawString(_title, titleFont, Brushes.Black, Xpix(L / 2), y + 14, center);

        // Індикатор масштабу (у фактичних координатах вікна, без прокрутки)
        g.ResetTransform();
        g.DrawString($"Масштаб {_zoom * 100:0}% (колесо миші) · Shift+ЛКМ — рух схеми · ЛКМ — значення", infoFont, gray,
            ClientSize.Width - 430, 8);
    }

    // Початкова точка лідера на краю прямокутника підпису (найближча до якоря)
    private static PointF LeaderStart(RectangleF r, PointF a)
    {
        float mx = r.Left + r.Width / 2, my = r.Top + r.Height / 2;
        float dx = mx - a.X, dy = my - a.Y;
        float t = float.MaxValue;
        if (Math.Abs(dx) > 1e-3) t = Math.Min(t, (dx > 0 ? r.Right - a.X : r.Left - a.X) / dx);
        if (Math.Abs(dy) > 1e-3) t = Math.Min(t, (dy > 0 ? r.Bottom - a.Y : r.Top - a.Y) / dy);
        t = Math.Max(0, t);
        return new PointF(a.X + dx * t, a.Y + dy * t);
    }

    // Дуга кута стріловидності (без підпису — підпис окремо через PutLabel)
    private static void DrawSweep(Graphics g, Pen pen, float x0, float y0, float x1, float y1)
    {
        double ang = Math.Atan2(y1 - y0, x1 - x0);
        float r = 16f;
        var rect = new RectangleF(x0 - r, y0 - r, 2 * r, 2 * r);
        g.DrawArc(pen, rect, 0, (float)(ang * 180.0 / Math.PI));
    }
}
