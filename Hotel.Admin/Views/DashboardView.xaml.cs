using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hotel.Admin.Services;
using WPath = System.Windows.Shapes.Path;

namespace Hotel.Admin.Views;

public partial class DashboardView : UserControl
{
    private static readonly CultureInfo Fr = new("fr-FR");
    private static readonly string[] PiePalette = { "#13244A", "#D4A24C", "#4C6FA8", "#8A5A2B", "#10B981", "#9CA3AF" };

    // Données de la courbe (dessinée à nouveau quand la taille change)
    private List<(string Label, int Value)> _series = new();

    public DashboardView()
    {
        InitializeComponent();
        Reload();
    }

    private void Reload()
    {
        // Cree les nouvelles alertes (arrivee demain, depart aujourd'hui, solde impaye)
        AlerteService.Generate();

        using var db = Db.Create();
        var today = DateTime.Today;

        // ----- En-tête -----
        var prenom = AuthService.CurrentUser?.Prenom ?? "";
        Greeting.Text = $"Bonjour {prenom}";
        var date = today.ToString("dddd d MMMM yyyy", Fr);
        DateText.Text = char.ToUpper(date[0]) + date.Substring(1);

        // ----- Chiffres -----
        int totalChambres = db.Chambres.Count();
        int utilisables = db.Chambres.Count(c => c.Statut != "Maintenance");
        int occupees = db.Chambres.Count(c => c.Statut != "Maintenance"
            && c.Reservations.Any(r => (r.Statut == "EnAttente" || r.Statut == "Confirmee")
                                       && r.DateArrivee <= today && r.DateDepart > today));
        int disponibles = utilisables - occupees;
        double taux = utilisables == 0 ? 0 : occupees * 100.0 / utilisables;

        int actives = db.Reservations.Count(r => (r.Statut == "EnAttente" || r.Statut == "Confirmee")
                                                 && r.DateDepart >= today);
        int arriveesAujourdhui = db.Reservations.Count(r => (r.Statut == "EnAttente" || r.Statut == "Confirmee")
                                                            && r.DateArrivee == today);
        int clients = db.Clients.Count();
        int aValider = db.Reservations.Count(r => r.Source == "FrontOffice" && r.Statut == "EnAttente");
        decimal revenus = db.Paiements.Where(p => p.Statut == "Valide").Sum(p => (decimal?)p.Montant) ?? 0;

        CardsPanel.Children.Clear();
        CardsPanel.Children.Add(Card("À valider (web)", aValider.ToString(), "IconClock",
            aValider > 0 ? "#FEE2E2" : "#F3F4F6", aValider > 0 ? "#DC2626" : "#6B7280", null, aValider > 0 ? "#DC2626" : null));
        CardsPanel.Children.Add(Card("Chambres totales", totalChambres.ToString(), "IconBed", "#E8ECF6", "#13244A"));
        CardsPanel.Children.Add(Card("Chambres occupées", occupees.ToString(), "IconCheck", "#DCFCE7", "#16A34A", $"{taux:0}%"));
        CardsPanel.Children.Add(Card("Disponibles", disponibles.ToString(), "IconKey", "#FBF3E2", "#BF8D38"));
        CardsPanel.Children.Add(Card("Réservations actives", actives.ToString(), "IconCalendar", "#E8ECF6", "#13244A"));
        CardsPanel.Children.Add(Card("Arrivées aujourd'hui", arriveesAujourdhui.ToString(), "IconLogIn", "#FBF3E2", "#BF8D38"));
        CardsPanel.Children.Add(Card("Clients", clients.ToString(), "IconUsers", "#E8ECF6", "#13244A"));
        CardsPanel.Children.Add(Card("Revenus encaissés", $"{revenus:N0} DH", "IconDollar", "#FBF3E2", "#BF8D38"));

        // ----- Donut d'occupation -----
        DrawDonut(taux);
        DonutPct.Text = $"{taux:0}%";
        OccText.Text = $"Occupées : {occupees}";
        DispoText.Text = $"Disponibles : {disponibles}";
        TotalText.Text = $"Total : {totalChambres}";

        // ----- Courbe : réservations créées par jour (7 derniers jours) -----
        var start = today.AddDays(-6);
        var created = db.Reservations.Where(r => r.DateCreation >= start).Select(r => r.DateCreation).ToList();
        _series = Enumerable.Range(0, 7).Select(i =>
        {
            var d = today.AddDays(-6 + i);
            var label = d.ToString("ddd", Fr).TrimEnd('.');
            label = char.ToUpper(label[0]) + label.Substring(1);
            return (label, created.Count(c => c.Date == d));
        }).ToList();
        DrawLine();

        // ----- Camembert : chambres par type -----
        var types = db.Chambres
            .GroupBy(c => c.TypeChambre!.Libelle)
            .Select(g => new { Nom = g.Key, N = g.Count() })
            .OrderByDescending(x => x.N)
            .ToList();
        DrawPie(types.Select(t => (t.Nom, t.N)).ToList());

        // ----- Alertes + dernières réservations -----
        var alertes = db.Alertes.Where(a => !a.Lue).OrderByDescending(a => a.DateCreation).ToList();
        AlertList.ItemsSource = alertes;
        AlertTitle.Text = alertes.Count == 0 ? "Alertes (aucune)" : $"Alertes ({alertes.Count})";

        RecentGrid.ItemsSource = db.Reservations
            .OrderByDescending(r => r.DateCreation)
            .Take(5)
            .Select(r => new ReservationRow
            {
                Id = r.Id,
                Reference = r.Reference,
                Client = r.Client!.Prenom + " " + r.Client.Nom,
                Chambre = r.Chambre!.Numero,
                Arrivee = r.DateArrivee,
                Depart = r.DateDepart,
                Montant = r.MontantTotal,
                Statut = r.Statut
            })
            .ToList();
    }

    private static Brush Hex(string color) => (Brush)new BrushConverter().ConvertFromString(color)!;

    // ================== CARTES ==================
    // Carte : pastille d'icône colorée, titre gris, valeur en grand, pastille de pourcentage optionnelle
    private static Border Card(string title, string value, string icon, // icon = nom de la ressource (Themes/Icons.xaml)
                                string iconBg, string iconFg,
                               string? badge = null, string? valueColor = null)
    {
        var iconBox = new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(14),
            Background = Hex(iconBg),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new WPath
            {
                Data = (Geometry)Application.Current.FindResource(icon),
                Stroke = Hex(iconFg),
                StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 24,
                Height = 24,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        var valueRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        valueRow.Children.Add(new TextBlock
        {
            Text = value,
            FontSize = 24,
            FontWeight = FontWeights.Bold,
            Foreground = valueColor == null ? Hex("#111827") : Hex(valueColor)
        });
        if (badge != null)
        {
            valueRow.Children.Add(new Border
            {
                Background = Hex("#DCFCE7"),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = badge,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Hex("#15803D")
                }
            });
        }

        var text = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, FontSize = 13, Foreground = Hex("#4B5563"), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = title });
        text.Children.Add(valueRow);

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(iconBox);
        row.Children.Add(text);

        return new Border
        {
            Child = row,
            Margin = new Thickness(0, 0, 16, 16),
            Padding = new Thickness(18, 16, 18, 16),
            Background = Brushes.White,
            BorderBrush = Hex("#E5E7EB"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Effect = new DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 1,
                Opacity = 0.06,
                Color = Colors.Black
            }
        };
    }

    // ================== GRAPHIQUES (dessinés avec des formes WPF) ==================
    private static Point OnCircle(double cx, double cy, double r, double angleDeg)
    {
        var a = angleDeg * Math.PI / 180.0;
        return new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a));
    }

    // Anneau : fond clair (disponibles) + arc foncé (occupées), départ en haut
    private void DrawDonut(double percent)
    {
        DonutCanvas.Children.Clear();
        const double cx = 75, cy = 75, r = 61, thick = 24;

        // Une Ellipse dessine son trait vers l'intérieur : on ajoute l'épaisseur pour que le rayon corresponde à l'arc
        var bg = new Ellipse { Width = 2 * r + thick, Height = 2 * r + thick, Stroke = Hex("#E6CFA0"), StrokeThickness = thick };
        Canvas.SetLeft(bg, cx - r - thick / 2);
        Canvas.SetTop(bg, cy - r - thick / 2);
        DonutCanvas.Children.Add(bg);

        if (percent <= 0) return;

        if (percent >= 99.99)
        {
            var full = new Ellipse { Width = 2 * r + thick, Height = 2 * r + thick, Stroke = Hex("#13244A"), StrokeThickness = thick };
            Canvas.SetLeft(full, cx - r - thick / 2);
            Canvas.SetTop(full, cy - r - thick / 2);
            DonutCanvas.Children.Add(full);
            return;
        }

        var sweep = 360.0 * percent / 100.0;
        var startPt = OnCircle(cx, cy, r, -90);
        var endPt = OnCircle(cx, cy, r, -90 + sweep);
        var fig = new PathFigure { StartPoint = startPt };
        fig.Segments.Add(new ArcSegment(endPt, new Size(r, r), 0, sweep > 180, SweepDirection.Clockwise, true));
        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        DonutCanvas.Children.Add(new WPath { Data = geo, Stroke = Hex("#13244A"), StrokeThickness = thick });
    }

    // Camembert plein + légende
    private void DrawPie(List<(string Nom, int N)> data)
    {
        PieCanvas.Children.Clear();
        PieLegend.Children.Clear();
        const double cx = 75, cy = 75, r = 72;
        int total = data.Sum(d => d.N);

        if (total == 0)
        {
            var empty = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = Hex("#E5E7EB") };
            Canvas.SetLeft(empty, cx - r);
            Canvas.SetTop(empty, cy - r);
            PieCanvas.Children.Add(empty);
            PieLegend.Children.Add(new TextBlock { Text = "Aucune chambre", Foreground = Hex("#6B7280") });
            return;
        }

        double angle = -90;
        for (int i = 0; i < data.Count; i++)
        {
            var color = Hex(PiePalette[i % PiePalette.Length]);
            double sweep = 360.0 * data[i].N / total;

            if (data.Count == 1)
            {
                var full = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = color };
                Canvas.SetLeft(full, cx - r);
                Canvas.SetTop(full, cy - r);
                PieCanvas.Children.Add(full);
            }
            else
            {
                var fig = new PathFigure { StartPoint = new Point(cx, cy), IsClosed = true };
                fig.Segments.Add(new LineSegment(OnCircle(cx, cy, r, angle), true));
                fig.Segments.Add(new ArcSegment(OnCircle(cx, cy, r, angle + sweep), new Size(r, r), 0,
                    sweep > 180, SweepDirection.Clockwise, true));
                var geo = new PathGeometry();
                geo.Figures.Add(fig);
                PieCanvas.Children.Add(new WPath { Data = geo, Fill = color, Stroke = Brushes.White, StrokeThickness = 2 });
            }
            angle += sweep;

            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            line.Children.Add(new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(3),
                Background = color,
                VerticalAlignment = VerticalAlignment.Center
            });
            line.Children.Add(new TextBlock
            {
                Text = $"{data[i].Nom} : {data[i].N} ({data[i].N * 100.0 / total:0}%)",
                Margin = new Thickness(8, 0, 0, 0)
            });
            PieLegend.Children.Add(line);
        }
    }

    private void LineCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawLine();

    // Courbe avec zone colorée, points, grille et axes
    private void DrawLine()
    {
        LineCanvas.Children.Clear();
        double w = LineCanvas.ActualWidth, h = LineCanvas.ActualHeight;
        if (w < 80 || h < 60 || _series.Count == 0) return;

        const double left = 30, right = 12, top = 10, bottom = 24;
        double plotW = w - left - right, plotH = h - top - bottom;

        int max = _series.Max(s => s.Value);
        int yMax = Math.Max(4, max % 2 == 0 ? max : max + 1);
        int steps = 4;

        // grille + libellés de l'axe vertical
        for (int i = 0; i <= steps; i++)
        {
            double y = top + plotH - plotH * i / steps;
            LineCanvas.Children.Add(new Line
            {
                X1 = left, X2 = left + plotW, Y1 = y, Y2 = y,
                Stroke = Hex("#E5E7EB"), StrokeThickness = 1
            });
            var lbl = new TextBlock
            {
                Text = (yMax * i / steps).ToString(),
                FontSize = 11,
                Foreground = Hex("#6B7280")
            };
            Canvas.SetLeft(lbl, 6);
            Canvas.SetTop(lbl, y - 8);
            LineCanvas.Children.Add(lbl);
        }

        int n = _series.Count;
        var pts = new List<Point>();
        for (int i = 0; i < n; i++)
        {
            double x = left + plotW * i / (n - 1);
            double y = top + plotH - plotH * _series[i].Value / yMax;
            pts.Add(new Point(x, y));

            var xl = new TextBlock { Text = _series[i].Label, FontSize = 11, Foreground = Hex("#6B7280") };
            xl.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(xl, x - xl.DesiredSize.Width / 2);
            Canvas.SetTop(xl, h - bottom + 5);
            LineCanvas.Children.Add(xl);
        }

        // zone sous la courbe
        var area = new Polygon { Fill = new SolidColorBrush(Color.FromArgb(40, 19, 36, 74)) };
        area.Points.Add(new Point(pts[0].X, top + plotH));
        foreach (var p in pts) area.Points.Add(p);
        area.Points.Add(new Point(pts[^1].X, top + plotH));
        LineCanvas.Children.Add(area);

        // courbe
        var poly = new Polyline
        {
            Stroke = Hex("#13244A"),
            StrokeThickness = 2.5,
            StrokeLineJoin = PenLineJoin.Round
        };
        foreach (var p in pts) poly.Points.Add(p);
        LineCanvas.Children.Add(poly);

        // points
        for (int i = 0; i < n; i++)
        {
            var dot = new Ellipse
            {
                Width = 9, Height = 9,
                Fill = Brushes.White,
                Stroke = Hex("#13244A"),
                StrokeThickness = 2,
                ToolTip = $"{_series[i].Label} : {_series[i].Value} réservation(s)"
            };
            Canvas.SetLeft(dot, pts[i].X - 4.5);
            Canvas.SetTop(dot, pts[i].Y - 4.5);
            LineCanvas.Children.Add(dot);
        }
    }

    // ================== ÉVÉNEMENTS ==================
    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        Reload();
        (Window.GetWindow(this) as MainWindow)?.RefreshBell();
    }

    private void MarkRead_Click(object sender, RoutedEventArgs e)
    {
        AlerteService.MarkAllRead();
        Reload();
        (Window.GetWindow(this) as MainWindow)?.RefreshBell();
    }

    // Actions rapides et "Voir toutes" : le Tag contient le nom du module à ouvrir
    private void Quick_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag)
            (Window.GetWindow(this) as MainWindow)?.GoTo(tag);
    }

    // Le tableau ne défile pas tout seul : la molette fait défiler toute la page
    private void Grid_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        MainScroll.ScrollToVerticalOffset(MainScroll.VerticalOffset - e.Delta);
        e.Handled = true;
    }
}
