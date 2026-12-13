using System.Drawing.Drawing2D;
using System.Drawing.Text;
using TournamentManager.Models;

namespace TournamentManager.UI.Controls;

/// <summary>
/// Визуальный интерактивный компонент отрисовки турнирной сетки (Single Elimination) на GDI+.
/// Поддерживает клик по карточке матча для ввода/редактирования счёта, подсветку при наведении,
/// отображение матча за 3-е место и экспорт всей сетки в PNG.
/// </summary>
public class BracketCanvasControl : ScrollableControl
{
    private const int CardWidth = 236;
    private const int CardHeight = 76;
    private const int HeaderBarHeight = 20;
    private const int PlayerRowHeight = 28;
    private const int ScoreBoxWidth = 38;

    private const int HorizontalGap = 64;
    private const int Round1VerticalGap = 24;
    private const int LeftPadding = 28;
    private const int TopHeaderHeight = 56;
    private const int BottomPadding = 36;

    private List<Match> _matches = new();
    private readonly Dictionary<int, Rectangle> _cardBounds = new();
    private int? _hoveredMatchId;
    private Size _canvasSize = new(600, 400);

    public event EventHandler<Match>? MatchClicked;

    public BracketCanvasControl()
    {
        DoubleBuffered = true;
        AutoScroll = true;
        BackColor = Color.FromArgb(248, 250, 252);
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
    }

    public void SetMatches(IEnumerable<Match> matches)
    {
        _matches = matches?.ToList() ?? new List<Match>();
        _hoveredMatchId = null;
        RecalculateLayout();
        Invalidate();
    }

    private void RecalculateLayout()
    {
        _cardBounds.Clear();
        var mainMatches = _matches.Where(m => !m.IsThirdPlaceMatch).ToList();
        if (mainMatches.Count == 0)
        {
            _canvasSize = new Size(600, 320);
            AutoScrollMinSize = _canvasSize;
            return;
        }

        int totalRounds = mainMatches.Max(m => m.RoundNumber);

        // 1-й раунд задаёт базовую вертикальную сетку
        var round1 = mainMatches
            .Where(m => m.RoundNumber == 1)
            .OrderBy(m => m.MatchOrder)
            .ToList();

        for (int i = 0; i < round1.Count; i++)
        {
            int x = LeftPadding;
            int y = TopHeaderHeight + i * (CardHeight + Round1VerticalGap);
            _cardBounds[round1[i].Id] = new Rectangle(x, y, CardWidth, CardHeight);
        }

        // Последующие раунды центрируются ровно посередине между парой дочерних матчей
        for (int round = 2; round <= totalRounds; round++)
        {
            int x = LeftPadding + (round - 1) * (CardWidth + HorizontalGap);
            var prevRound = mainMatches
                .Where(m => m.RoundNumber == round - 1)
                .OrderBy(m => m.MatchOrder)
                .ToList();
            var currRound = mainMatches
                .Where(m => m.RoundNumber == round)
                .OrderBy(m => m.MatchOrder)
                .ToList();

            for (int i = 0; i < currRound.Count; i++)
            {
                int childIdx1 = i * 2;
                int childIdx2 = i * 2 + 1;

                int y;
                if (childIdx2 < prevRound.Count &&
                    _cardBounds.TryGetValue(prevRound[childIdx1].Id, out var r1) &&
                    _cardBounds.TryGetValue(prevRound[childIdx2].Id, out var r2))
                {
                    int midY = (r1.Top + r1.Height / 2 + r2.Top + r2.Height / 2) / 2;
                    y = midY - CardHeight / 2;
                }
                else
                {
                    y = TopHeaderHeight + i * (CardHeight + Round1VerticalGap);
                }

                _cardBounds[currRound[i].Id] = new Rectangle(x, y, CardWidth, CardHeight);
            }
        }

        // Матч за 3-е место размещается под карточкой Финала
        var thirdPlace = _matches.FirstOrDefault(m => m.IsThirdPlaceMatch);
        if (thirdPlace != null)
        {
            var finalMatch = mainMatches.FirstOrDefault(m => m.RoundNumber == totalRounds);
            int x = LeftPadding + (totalRounds - 1) * (CardWidth + HorizontalGap);
            int y = TopHeaderHeight + CardHeight + 60;

            if (finalMatch != null && _cardBounds.TryGetValue(finalMatch.Id, out var finalRect))
            {
                int minBottom = _cardBounds.Values.Max(r => r.Bottom);
                int candidateY = finalRect.Bottom + 56;
                // Если сетка маленькая (например 4 участника), опустим ниже нижней границы, чтобы не перекрывать линии
                y = Math.Max(candidateY, Math.Min(minBottom + 36, finalRect.Bottom + 70));
            }

            _cardBounds[thirdPlace.Id] = new Rectangle(x, y, CardWidth, CardHeight);
        }

        int maxRight = _cardBounds.Values.Max(r => r.Right) + LeftPadding;
        int maxBottom = _cardBounds.Values.Max(r => r.Bottom) + BottomPadding;
        _canvasSize = new Size(Math.Max(600, maxRight), Math.Max(360, maxBottom));
        AutoScrollMinSize = _canvasSize;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);

        RenderBracket(g, new Size(Math.Max(ClientSize.Width, _canvasSize.Width), Math.Max(ClientSize.Height, _canvasSize.Height)));
    }

    /// <summary>
    /// Экспортирует всю турнирную сетку в PNG-изображение высокого качества.
    /// </summary>
    public void ExportToPng(string filePath)
    {
        int width = Math.Max(800, _canvasSize.Width);
        int height = Math.Max(450, _canvasSize.Height);

        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        int? savedHover = _hoveredMatchId;
        _hoveredMatchId = null;
        RenderBracket(g, new Size(width, height));
        _hoveredMatchId = savedHover;

        bmp.Save(filePath, System.Drawing.Imaging.ImageFormat.Png);
    }

    private void RenderBracket(Graphics g, Size surfaceSize)
    {
        var mainMatches = _matches.Where(m => !m.IsThirdPlaceMatch).ToList();
        if (mainMatches.Count == 0)
        {
            DrawEmptyPlaceholder(g, surfaceSize);
            return;
        }

        int totalRounds = mainMatches.Max(m => m.RoundNumber);

        // 1. Заголовки стадий над колонками
        using var headerBgBrush = new SolidBrush(Color.FromArgb(226, 232, 240));
        using var headerTextBrush = new SolidBrush(AppTheme.TextPrimary);
        var centerFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        for (int round = 1; round <= totalRounds; round++)
        {
            int x = LeftPadding + (round - 1) * (CardWidth + HorizontalGap);
            var pillRect = new Rectangle(x, 14, CardWidth, 28);
            FillRoundedRectangle(g, headerBgBrush, pillRect, 6);
            string title = Match.GetRoundTitle(round, totalRounds, isThirdPlaceMatch: false);
            g.DrawString(title, AppTheme.BoldFont, headerTextBrush, pillRect, centerFmt);
        }

        // Заголовок над матчем за 3-е место
        var thirdPlace = _matches.FirstOrDefault(m => m.IsThirdPlaceMatch);
        if (thirdPlace != null && _cardBounds.TryGetValue(thirdPlace.Id, out var thirdRect))
        {
            using var bronzeBg = new SolidBrush(Color.FromArgb(254, 243, 199));
            using var bronzeText = new SolidBrush(Color.FromArgb(146, 64, 14));
            var badgeRect = new Rectangle(thirdRect.X, thirdRect.Y - 30, CardWidth, 24);
            FillRoundedRectangle(g, bronzeBg, badgeRect, 6);
            g.DrawString("Матч за 3-е место", AppTheme.SmallBoldFont, bronzeText, badgeRect, centerFmt);
        }

        // 2. Соединительные линии между раундами
        using var normalLinePen = new Pen(Color.FromArgb(148, 163, 184), 2f);
        using var activeLinePen = new Pen(Color.FromArgb(37, 99, 235), 2.2f);

        foreach (var match in mainMatches)
        {
            if (!match.NextMatchId.HasValue || !match.NextMatchSlot.HasValue)
                continue;

            if (!_cardBounds.TryGetValue(match.Id, out var srcRect) ||
                !_cardBounds.TryGetValue(match.NextMatchId.Value, out var dstRect))
                continue;

            int startX = srcRect.Right;
            int startY = srcRect.Top + HeaderBarHeight + PlayerRowHeight; // середина между двумя слотами
            int midX = startX + HorizontalGap / 2;
            int endX = dstRect.Left;

            // Вход точно в соответствующий слот родительского матча (1 = верхний игрок, 2 = нижний игрок)
            int slotOffsetY = match.NextMatchSlot.Value == 1
                ? HeaderBarHeight + PlayerRowHeight / 2
                : HeaderBarHeight + PlayerRowHeight + PlayerRowHeight / 2;
            int endY = dstRect.Top + slotOffsetY;

            var pen = match.WinnerId.HasValue ? activeLinePen : normalLinePen;
            g.DrawLine(pen, startX, startY, midX, startY);
            g.DrawLine(pen, midX, startY, midX, endY);
            g.DrawLine(pen, midX, endY, endX, endY);
        }

        // 3. Карточки матчей
        foreach (var match in _matches)
        {
            if (_cardBounds.TryGetValue(match.Id, out var rect))
            {
                DrawMatchCard(g, match, rect, match.Id == _hoveredMatchId);
            }
        }
    }

    private static void DrawEmptyPlaceholder(Graphics g, Size size)
    {
        string msg = "Турнирная сетка ещё не сформирована.\nДобавьте минимум 2 участников и нажмите «Сформировать сетку и начать турнир».";
        using var brush = new SolidBrush(AppTheme.TextMuted);
        var fmt = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(msg, AppTheme.SectionFont, brush, new RectangleF(20, 20, size.Width - 40, size.Height - 40), fmt);
    }

    private static void DrawMatchCard(Graphics g, Match m, Rectangle rect, bool isHovered)
    {
        // Тень карточки
        var shadowRect = new Rectangle(rect.X + 2, rect.Y + 3, rect.Width, rect.Height);
        using (var shadowBrush = new SolidBrush(Color.FromArgb(18, 15, 23, 42)))
        {
            FillRoundedRectangle(g, shadowBrush, shadowRect, 6);
        }

        // Основной фон карточки
        Color cardBg = m.Status == MatchStatus.Bye
            ? Color.FromArgb(248, 250, 252)
            : Color.White;

        using (var bgBrush = new SolidBrush(cardBg))
        {
            FillRoundedRectangle(g, bgBrush, rect, 6);
        }

        // Верхняя полоска статуса матча
        var (headerBg, headerFg, statusLabel) = GetStatusColors(m.Status);
        var headerRect = new Rectangle(rect.X, rect.Y, rect.Width, HeaderBarHeight);
        using (var hBrush = new SolidBrush(headerBg))
        {
            g.FillRectangle(hBrush, headerRect);
        }

        var leftFmt = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        var rightFmt = new StringFormat
        {
            Alignment = StringAlignment.Far,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };
        var centerFmt = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };

        string matchLabel = m.IsThirdPlaceMatch ? "Бронза" : $"Матч #{m.MatchOrder}";
        using (var hTextBrush = new SolidBrush(headerFg))
        {
            g.DrawString(matchLabel, AppTheme.SmallBoldFont, hTextBrush,
                new RectangleF(rect.X + 8, rect.Y, 95, HeaderBarHeight), leftFmt);
            g.DrawString(statusLabel, AppTheme.SmallFont, hTextBrush,
                new RectangleF(rect.X + 95, rect.Y, rect.Width - 103, HeaderBarHeight), rightFmt);
        }

        // Строки двух игроков
        var row1Rect = new Rectangle(rect.X, rect.Y + HeaderBarHeight, rect.Width, PlayerRowHeight);
        var row2Rect = new Rectangle(rect.X, rect.Y + HeaderBarHeight + PlayerRowHeight, rect.Width, PlayerRowHeight);

        bool p1Won = m.WinnerId.HasValue && m.Player1Id == m.WinnerId;
        bool p2Won = m.WinnerId.HasValue && m.Player2Id == m.WinnerId;

        DrawPlayerSlot(g, row1Rect, m.GetPlayer1Label(shortFormat: true),
            m.Status == MatchStatus.Completed ? (m.Score1?.ToString() ?? "0") : (m.Status == MatchStatus.Bye && p1Won ? "✓" : "—"),
            isWinner: p1Won, isPlaceholder: !m.Player1Id.HasValue, leftFmt, centerFmt);

        DrawPlayerSlot(g, row2Rect, m.GetPlayer2Label(shortFormat: true),
            m.Status == MatchStatus.Completed ? (m.Score2?.ToString() ?? "0") : (m.Status == MatchStatus.Bye && p2Won ? "✓" : "—"),
            isWinner: p2Won, isPlaceholder: !m.Player2Id.HasValue, leftFmt, centerFmt);

        // Разделительная линия между игроками и блоком счёта
        using (var sepPen = new Pen(Color.FromArgb(226, 232, 240), 1f))
        {
            g.DrawLine(sepPen, rect.Left, row2Rect.Top, rect.Right, row2Rect.Top);
            g.DrawLine(sepPen, rect.Right - ScoreBoxWidth, rect.Y + HeaderBarHeight, rect.Right - ScoreBoxWidth, rect.Bottom);
        }

        // Рамка карточки (подсветка при наведении или когда матч готов к вводу счёта)
        Color borderColor = isHovered
            ? AppTheme.Primary
            : m.Status == MatchStatus.Ready
                ? Color.FromArgb(96, 165, 250)
                : AppTheme.BorderColor;

        float borderWidth = isHovered ? 2.2f : (m.Status == MatchStatus.Ready ? 1.5f : 1f);
        using var borderPen = new Pen(borderColor, borderWidth);
        DrawRoundedRectangle(g, borderPen, rect, 6);
    }

    private static void DrawPlayerSlot(
        Graphics g,
        Rectangle rowRect,
        string nameText,
        string scoreText,
        bool isWinner,
        bool isPlaceholder,
        StringFormat leftFmt,
        StringFormat centerFmt)
    {
        if (isWinner)
        {
            using var winBg = new SolidBrush(Color.FromArgb(236, 253, 245));
            g.FillRectangle(winBg, rowRect.X + 1, rowRect.Y + 1, rowRect.Width - 2, rowRect.Height - 1);
        }

        var scoreRect = new Rectangle(rowRect.Right - ScoreBoxWidth, rowRect.Y, ScoreBoxWidth, rowRect.Height);
        using (var scoreBg = new SolidBrush(isWinner ? Color.FromArgb(209, 250, 229) : Color.FromArgb(248, 250, 252)))
        {
            g.FillRectangle(scoreBg, scoreRect);
        }

        var nameFont = isWinner ? AppTheme.BoldFont : AppTheme.RegularFont;
        var nameColor = isPlaceholder
            ? AppTheme.TextMuted
            : isWinner
                ? Color.FromArgb(6, 95, 70)
                : AppTheme.TextPrimary;

        using var textBrush = new SolidBrush(nameColor);
        var nameRect = new RectangleF(rowRect.X + 8, rowRect.Y, rowRect.Width - ScoreBoxWidth - 12, rowRect.Height);
        g.DrawString(nameText, nameFont, textBrush, nameRect, leftFmt);

        using var scoreBrush = new SolidBrush(isWinner ? Color.FromArgb(6, 95, 70) : AppTheme.TextSecondary);
        g.DrawString(scoreText, isWinner ? AppTheme.BoldFont : AppTheme.RegularFont, scoreBrush, scoreRect, centerFmt);
    }

    private static (Color Bg, Color Fg, string Label) GetStatusColors(MatchStatus status) => status switch
    {
        MatchStatus.Ready => (Color.FromArgb(219, 234, 254), Color.FromArgb(30, 64, 175), "Ввести счёт"),
        MatchStatus.Completed => (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 101, 52), "Завершён"),
        MatchStatus.Bye => (Color.FromArgb(241, 245, 249), Color.FromArgb(100, 116, 139), "Автопроход"),
        _ => (Color.FromArgb(241, 245, 249), Color.FromArgb(100, 116, 139), "Ожидание")
    };

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point canvasPt = new(e.X - AutoScrollPosition.X, e.Y - AutoScrollPosition.Y);
        int? hitId = FindInteractiveMatchAt(canvasPt);

        if (hitId != _hoveredMatchId)
        {
            _hoveredMatchId = hitId;
            Cursor = hitId.HasValue ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredMatchId.HasValue)
        {
            _hoveredMatchId = null;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left)
            return;

        Point canvasPt = new(e.X - AutoScrollPosition.X, e.Y - AutoScrollPosition.Y);
        int? hitId = FindInteractiveMatchAt(canvasPt);
        if (hitId.HasValue)
        {
            var match = _matches.FirstOrDefault(m => m.Id == hitId.Value);
            if (match != null)
            {
                MatchClicked?.Invoke(this, match);
            }
        }
    }

    private int? FindInteractiveMatchAt(Point canvasPoint)
    {
        foreach (var kvp in _cardBounds)
        {
            if (kvp.Value.Contains(canvasPoint))
            {
                var m = _matches.FirstOrDefault(x => x.Id == kvp.Key);
                if (m != null && m.Status is MatchStatus.Ready or MatchStatus.Completed)
                    return kvp.Key;
            }
        }
        return null;
    }

    private static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void FillRoundedRectangle(Graphics g, Brush brush, Rectangle rect, int radius)
    {
        using var path = CreateRoundedPath(rect, radius);
        g.FillPath(brush, path);
    }

    private static void DrawRoundedRectangle(Graphics g, Pen pen, Rectangle rect, int radius)
    {
        using var path = CreateRoundedPath(rect, radius);
        g.DrawPath(pen, path);
    }
}
