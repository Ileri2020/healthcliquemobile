using EEE;
using EEE.Components.Utility;

namespace EEE.ClientApp.Pages;

public sealed class AppStartupPage : ContentPage
{
    private readonly Func<AppShell> _createShell;
    private readonly ActivityIndicator _activityIndicator;
    private readonly Label _statusLabel;
    private readonly Button _retryButton;
    private bool _isStarting;

    public AppStartupPage(Func<AppShell> createShell)
    {
        _createShell = createShell;
        LogStartupStage("Startup page created");
        BackgroundColor = Color.FromArgb("#F8FAFC");

        _activityIndicator = new ActivityIndicator
        {
            IsRunning = true,
            Color = Color.FromArgb("#0073E6"),
            WidthRequest = 36,
            HeightRequest = 36,
        };
        _statusLabel = new Label
        {
            Text = "Starting HealthClique...",
            TextColor = Color.FromArgb("#0D1726"),
            HorizontalTextAlignment = TextAlignment.Center,
        };
        _retryButton = new Button
        {
            Text = "Retry",
            IsVisible = false,
        };
        _retryButton.Clicked += async (_, _) => await StartShellAsync();

        Content = new Grid
        {
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 16,
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new Label
                        {
                            Text = "HealthClique",
                            FontSize = 26,
                            FontAttributes = FontAttributes.Bold,
                            TextColor = Color.FromArgb("#0073E6"),
                            HorizontalTextAlignment = TextAlignment.Center,
                        },
                        _activityIndicator,
                        _statusLabel,
                        _retryButton,
                    },
                },
            },
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await StartShellAsync();
    }

    private async Task StartShellAsync()
    {
        if (_isStarting)
            return;

        _isStarting = true;
        _retryButton.IsVisible = false;
        _activityIndicator.IsRunning = true;
        _statusLabel.Text = "Starting HealthClique...";

        try
        {
            LogStartupStage("Resolving app shell");
            await Task.Yield();
            await Task.Delay(75);

            var window = Application.Current?.Windows
                .FirstOrDefault(candidate => ReferenceEquals(candidate.Page, this))
                ?? throw new InvalidOperationException("The startup page is not attached to an application window.");
#if WINDOWS
            if (DesktopSessionDefaults.Enabled
                && CommerceSessionState.CurrentUser is null
                && !CommerceSessionState.HasCheckedSession)
                CommerceSessionState.CurrentUser = DesktopSessionDefaults.CreateStaffUser();
#endif
            var shell = _createShell();
            LogStartupStage("App shell created; attaching to window");
            window.Page = shell;
            LogStartupStage("App shell attached");
        }
        catch (Exception exception)
        {
            LogStartupFailure(exception);
            _statusLabel.Text = $"HealthClique could not finish starting: {exception.Message}";
            _activityIndicator.IsRunning = false;
            _retryButton.IsVisible = true;
            _isStarting = false;
        }
    }

    private static void LogStartupFailure(Exception exception)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HealthClique");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "startup-crash.log"),
                $"[{DateTimeOffset.Now:O}] {exception}\n---\n");
        }
        catch
        {
            // Diagnostics must not prevent the startup page from showing the error.
        }
    }

    private static void LogStartupStage(string stage)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HealthClique");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "startup-crash.log"),
                $"[{DateTimeOffset.Now:O}] {stage}{Environment.NewLine}");
        }
        catch
        {
            // Diagnostics must not prevent startup.
        }
    }
}
