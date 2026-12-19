using EEE.Components.UI;

namespace EEE.ClientApp.Pages;

public partial class AboutPage : ContentPage
{
    // Growth chart data (Jan–Jul, prescriptions processed)
    private static readonly int[] ChartValues = [400, 600, 1000, 1400, 2500, 4000, 7200];
    private CancellationTokenSource? _statsAnimationCancellation;

    public AboutPage()
    {
        InitializeComponent();
        BuildChartBars();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        InstagramTap.Tapped += async (_, _) =>
            await Launcher.Default.OpenAsync("https://www.instagram.com/healthclique_specialties?utm_source=qr");
        EmailTap.Tapped += async (_, _) =>
            await Launcher.Default.OpenAsync("mailto:healthcliquespecialties@gmail.com");
    }

    private async void OnLoaded(object? sender, EventArgs e)
    {
        var cancellation = new CancellationTokenSource();
        _statsAnimationCancellation?.Cancel();
        _statsAnimationCancellation?.Dispose();
        _statsAnimationCancellation = cancellation;
        try
        {
            await AnimateStatsAsync(cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_statsAnimationCancellation, cancellation))
                _statsAnimationCancellation = null;
            cancellation.Dispose();
        }
    }

    private void OnUnloaded(object? sender, EventArgs e) =>
        _statsAnimationCancellation?.Cancel();

    // ─── Stat countup animation ──────────────────────────────────────────────
    private async Task AnimateStatsAsync(CancellationToken cancellationToken)
    {
        (int target, Microsoft.Maui.Controls.Label lbl)[] stats =
        [
            (15400, Stat0Label),
            (120,   Stat1Label),
            (50,    Stat2Label),
            (98,    Stat3Label),
        ];

        const int durationMs = 1800;
        const int steps = 60;
        int stepMs = durationMs / steps;

        for (int i = 0; i <= steps; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            double t = (double)i / steps;
            // Ease-out cubic
            double ease = 1 - Math.Pow(1 - t, 3);
            foreach (var (target, lbl) in stats)
            {
                int current = (int)(target * ease);
                lbl.Text = current >= 1000
                    ? current.ToString("N0")  // "15,400"
                    : current.ToString();
            }
            await Task.Delay(stepMs, cancellationToken);
        }
        cancellationToken.ThrowIfCancellationRequested();
        // Ensure final values are exact
        foreach (var (target, lbl) in stats)
            lbl.Text = target >= 1000 ? target.ToString("N0") : target.ToString();
    }

    // ─── Simple bar chart ────────────────────────────────────────────────────
    private void BuildChartBars()
    {
        int max = ChartValues.Max();
        double chartHeight = TailwindScale.Space(30);
        var barColor = Colors.Green;
        var isDarkTheme = Application.Current is { } currentApp
            && (currentApp.UserAppTheme == AppTheme.Dark
                || (currentApp.UserAppTheme == AppTheme.Unspecified && currentApp.RequestedTheme == AppTheme.Dark));
        var chartResourceKey = isDarkTheme ? "ThemeSuccessDark" : "ThemeSuccessLight";
        if (Application.Current is { } app
            && app.Resources.TryGetValue(chartResourceKey, out var chartColor)
            && chartColor is Color themeColor)
            barColor = themeColor;

        for (int col = 0; col < ChartValues.Length; col++)
        {
            double ratio = (double)ChartValues[col] / max;
            double barHeight = Math.Max(4, chartHeight * ratio);

            var bar = new Border
            {
                BackgroundColor = barColor,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(4, 4, 0, 0) },
                Stroke = Colors.Transparent,
                HeightRequest = barHeight,
                VerticalOptions = LayoutOptions.End,
                HorizontalOptions = LayoutOptions.Fill,
            };

            Grid.SetColumn(bar, col);
            ChartGrid.Add(bar);
        }
    }
}
