// ============================================================
// SchemeView.cs — ЕКРАН "СХЕМА": малює контури ЛА проєкту.
//
// Для кожного збереженого ЛА проєкту малюється його вид збоку
// (корпус, крила, керуючі поверхні) з підписом-назвою під малюнком,
// як на зразку. Усі ЛА малюються в ОДНАКОВОМУ масштабі, тому їхні
// розміри можна порівнювати на око. Якщо ЛА багато — з'являється
// вертикальна прокрутка. Останнім малюється середній ЛА («Середнє ЛА»),
// побудований за стовпцем «Середнє кінцеве» вкладки «Порівняння» —
// він виділяється синім кольором.
//
// Координати контурів рахує SchemeGeometry.cs, тут лише відображення.
// ============================================================
using System.Drawing.Drawing2D;

namespace LA_App;

public class SchemeView : UserControl
{
    // Один ЛА на екрані: назва та готова геометрія.
    // IsAverage — середній ЛА, побудований за стовпцем "Середнє кінцеве".
    private sealed record Item(string Name, MissileGeometry Geometry, bool IsAverage);

    private List<Item> _items = new();

    private const int Edge = 30;       // відступ від країв, px
    private const int TopPad = 20;       // відступ над малюнком, px
    private const int CaptionH = 30;     // висота рядка з назвою, px
    private const int InfoH = 20;        // висота рядка з розмірами, px
    private const int WarnH = 18;        // висота одного попередження, px
    private const int RowGap = 36;       // проміжок між ЛА, px

    public SchemeView()
    {
        BackColor = Color.White;
        AutoScroll = true;
        DoubleBuffered = true;   // без мерехтіння
        ResizeRedraw = true;     // перемальовувати при зміні розміру
    }

    // Приймає дані всіх ЛА проєкту: назва + словник "підпис параметра -> значення".
    // Останнім передається середній ЛА (IsAverage = true) — він виділяється синім.
    public void SetData(IEnumerable<(string Name, Dictionary<string, string> Values, bool IsAverage)> data)
    {
        _items = data
            .Select(d => new Item(d.Name, SchemeGeometry.Build(d.Values), d.IsAverage))
            .ToList();
        UpdateScroll();
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateScroll();
    }

    // ---------- Розкладка ----------

    // Спільний масштаб: найдовший ЛА займає всю ширину вікна (пікселів на метр)
    private double PixelsPerMeter()
    {
        double maxL = _items.Where(i => i.Geometry.IsDrawable)
                            .Select(i => i.Geometry.Length)
                            .DefaultIfEmpty(0).Max();
        if (maxL <= 0) return 0;
        return Math.Max(100, ClientSize.Width - 2 * Edge) / maxL;
    }

    // Висота рядка одного ЛА
    private static int RowHeight(Item item, double scale)
    {
        var g = item.Geometry;
        int drawing = g.IsDrawable ? (int)Math.Ceiling(2 * g.HalfHeight * scale) : 0;
        int info = g.IsDrawable ? InfoH : 0;
        return TopPad + drawing + CaptionH + info + g.Warnings.Count * WarnH + RowGap;
    }

    // Повна висота вмісту — щоб працювала прокрутка
    private void UpdateScroll()
    {
        double scale = PixelsPerMeter();
        int total = _items.Sum(i => RowHeight(i, scale)) + Edge;
        AutoScrollMinSize = new Size(0, Math.Max(total, 1));
    }

    // ---------- Малювання ----------

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);   // прокрутка

        using var captionFont = new Font("Cambria", 13F, FontStyle.Italic);
        using var avgCaptionFont = new Font("Cambria", 13F, FontStyle.Italic | FontStyle.Bold);
        using var infoFont = new Font("Segoe UI", 9F);
        using var warnFont = new Font("Segoe UI", 9F);
        using var infoBrush = new SolidBrush(Color.FromArgb(110, 110, 110));
        using var warnBrush = new SolidBrush(Color.FromArgb(190, 90, 0));
        using var avgBrush = new SolidBrush(Color.FromArgb(29, 78, 216));
        using var outline = new Pen(Color.Black, 2.2f) { LineJoin = LineJoin.Round };
        using var avgOutline = new Pen(Color.FromArgb(29, 78, 216), 2.6f) { LineJoin = LineJoin.Round };
        using var edgeOn = new Pen(Color.FromArgb(90, 90, 90), 2f);
        using var center = new StringFormat { Alignment = StringAlignment.Center };

        if (_items.Count == 0)
        {
            g.DrawString("У проєкті немає збережених ЛА.\nСтворіть ЛА на вкладці «Характеристики».",
                infoFont, infoBrush, Edge, Edge);
            return;
        }

        double scale = PixelsPerMeter();
        float y = Edge;

        foreach (var item in _items)
        {
            var geo = item.Geometry;
            float rowTop = y + TopPad;

            // Середній ЛА виділяємо синім кольором і жирним підписом
            Pen pen = item.IsAverage ? avgOutline : outline;
            Font capFont = item.IsAverage ? avgCaptionFont : captionFont;
            Brush capBrush = item.IsAverage ? avgBrush : Brushes.Black;

            if (geo.IsDrawable)
            {
                float axisY = rowTop + (float)(geo.HalfHeight * scale);   // вісь ЛА (Y = 0)

                // Перетворення метрів у пікселі: X вправо, Y вгору
                PointF P(Pt p) => new(Edge + (float)(p.X * scale), axisY - (float)(p.Y * scale));

                // 1) Консолі (спершу, щоб корпус перекрив їхні корені)
                foreach (var fin in geo.Fins)
                {
                    var pts = fin.Select(P).ToArray();
                    g.FillPolygon(Brushes.White, pts);
                    g.DrawPolygon(pen, pts);
                }
                // 2) Корпус із носовою частиною
                var body = geo.Body.Select(P).ToArray();
                g.FillPolygon(Brushes.White, body);
                g.DrawPolygon(pen, body);

                // 3) Консолі, повернуті ребром до глядача (тонка лінія вздовж осі)
                foreach (var (a, b) in geo.EdgeOnLines)
                    g.DrawLine(edgeOn, P(a), P(b));

                float textY = axisY + (float)(geo.HalfHeight * scale) + 8;

                // Назва під малюнком, по центру корпусу
                float cx = Edge + (float)(geo.Length * scale / 2);
                g.DrawString(item.Name, capFont, capBrush, cx, textY, center);
                textY += CaptionH;

                // Рядок з основними розмірами
                string info = $"L = {geo.Length:0.###} м,  d = {geo.Diameter:0.###} м";
                if (geo.WingSpan.HasValue) info += $",  розмах крила = {geo.WingSpan.Value:0.###} м";
                if (geo.ControlSpan.HasValue) info += $",  розмах керуючих = {geo.ControlSpan.Value:0.###} м";
                g.DrawString(info, infoFont, infoBrush, cx, textY, center);
                textY += InfoH;

                // Попередження (суперечливі або неповні дані)
                foreach (var w in geo.Warnings)
                {
                    g.DrawString("⚠ " + w, warnFont, warnBrush, Edge, textY);
                    textY += WarnH;
                }
            }
            else
            {
                // Малювати нічого — показуємо назву й причину
                g.DrawString(item.Name, capFont, capBrush, Edge, rowTop);
                float textY = rowTop + CaptionH;
                foreach (var w in geo.Warnings)
                {
                    g.DrawString("⚠ " + w, warnFont, warnBrush, Edge, textY);
                    textY += WarnH;
                }
            }

            y += RowHeight(item, scale);
        }
    }
}
