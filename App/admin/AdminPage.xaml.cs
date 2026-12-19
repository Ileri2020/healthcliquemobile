using EEE.Components.Utility;
using Microsoft.Maui.Layouts;
using TailwindScale = EEE.Components.UI.TailwindScale;
using MauiButton = Microsoft.Maui.Controls.Button;

namespace EEE.ClientApp.Pages;

public partial class AdminPage : ContentPage
{
    public AdminPage()
    {
        InitializeComponent();
        PageLayout.NavigationFailed += async (_, exception) =>
            await DisplayAlertAsync("Navigation unavailable", exception.Message, "OK");
        Loaded += async (_, _) => await RenderAsync();
    }

    private async Task RenderAsync()
    {
        Workspace.Children.Clear();
        AddLabel("Administration", TailwindScale.Text("3xl"), true);
        AddLabel("Manage users and operational workflows using the HealthClique service.");
        try
        {
            var user = CommerceSessionState.CurrentUser ?? await UtilityApi.GetSignedInUserAsync(PageLayout.ApiBaseUrl);
            if (user is not null) CommerceSessionState.CurrentUser = user;
            if (!string.Equals(user?.Role, "admin", StringComparison.OrdinalIgnoreCase))
            {
                AddLabel("Administrator access is required.", TailwindScale.Text("base"), true, true);
                Workspace.Children.Add(CreateButton("Open my account", async () => await PageLayout.NavigateToAsync("/account")));
                return;
            }

            var links = new[]
            {
                ("Analytics", "/admin/analytics"),
                ("Data sheet", "/sheet"),
                ("Register customer", "/staff"),
                ("Vitals", "/vitals"),
                ("Sales", "/sales"),
                ("Stock", "/stock"),
                ("Count", "/count"),
                ("Expenses", "/expenses")
            };
            var navigation = new FlexLayout { Direction = FlexDirection.Row, Wrap = FlexWrap.Wrap };
            foreach (var (title, route) in links)
            {
                var button = CreateButton(title, async () => await PageLayout.NavigateToAsync(route), outline: true);
                button.WidthRequest = TailwindScale.Space(36);
                button.Margin = new Thickness(TailwindScale.Space(1));
                navigation.Children.Add(button);
            }
            Workspace.Children.Add(navigation);

            Workspace.Children.Add(new Label
            {
                Text = "Database operations",
                FontSize = TailwindScale.Text("xl"),
                FontAttributes = FontAttributes.Bold
            });
            Workspace.Children.Add(new Label
            {
                Text = "Use the data sheet for product, category, stock, brand, ingredient, concern, bulk-price, and user records.",
            });
            Workspace.Children.Add(CreateButton("Open database sheet", async () => await PageLayout.NavigateToAsync("/sheet")));

            var dashboard = new Dashboard { ApiBaseUrl = PageLayout.ApiBaseUrl };
            Workspace.Children.Add(dashboard);

            var users = new AdminUserManager { ApiBaseUrl = PageLayout.ApiBaseUrl, IsAdmin = true };
            users.OperationFailed += async (_, exception) =>
                await DisplayAlertAsync("User management failed", exception.Message, "OK");
            Workspace.Children.Add(users);
            users.RefreshCommand.Execute(null);

            var bulk = new AdminBulkManager { ApiBaseUrl = PageLayout.ApiBaseUrl, IsAdmin = true };
            bulk.OperationFailed += async (_, exception) =>
                await DisplayAlertAsync("Bulk operation failed", exception.Message, "OK");
            Workspace.Children.Add(bulk);

            var publisher = new PostButton
            {
                ApiBaseUrl = PageLayout.ApiBaseUrl,
                AuthorId = user!.Id,
                IsAdmin = true
            };
            publisher.PublishFailed += async (_, exception) =>
                await DisplayAlertAsync("Post could not be published", exception.Message, "OK");
            Workspace.Children.Add(publisher);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or TaskCanceledException)
        {
            AddLabel($"Administration service unavailable: {exception.Message}", error: true);
        }
    }

    private void AddLabel(string text, double size = 14, bool bold = false, bool error = false) =>
        Workspace.Children.Add(new Label
        {
            Text = text,
            FontSize = size,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            TextColor = ThemeColor(error ? "ThemeDestructiveLight" : "ThemeForegroundLight", error ? Colors.Red : Colors.Black)
        });

    private static MauiButton CreateButton(string text, Func<Task> onClick, bool outline = false)
    {
        var button = new MauiButton
        {
            Text = text,
            Style = Application.Current?.Resources[outline ? "ThemeButtonOutline" : "ThemeButtonPrimary"] as Style,
            FontSize = TailwindScale.Text("sm"),
            Padding = new Thickness(TailwindScale.Space(4), TailwindScale.Space(2.5))
        };
        button.Clicked += async (_, _) => await onClick();
        return button;
    }

    private static Color ThemeColor(string key, Color fallback)
    {
        var dark = Application.Current is { } themeApp
            && (themeApp.UserAppTheme == AppTheme.Dark
                || (themeApp.UserAppTheme == AppTheme.Unspecified && themeApp.RequestedTheme == AppTheme.Dark));
        var resourceKey = dark ? key.Replace("Light", "Dark", StringComparison.Ordinal) : key;
        if (Application.Current is { } app
            && app.Resources.TryGetValue(resourceKey, out var value)
            && value is Color color)
            return color;
        return fallback;
    }
}
