using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using EEE.Components.Utility;
using TailwindScale = EEE.Components.UI.TailwindScale;

namespace EEE.ClientApp.Pages;

public partial class AnalyticsPage : ContentPage, IQueryAttributable
{
    private bool _inventoryMode;
    private DateTime _from = DateTime.Today.AddDays(-30);
    private DateTime _to = DateTime.Today;
    private DatePicker? _fromPicker;
    private DatePicker? _toPicker;
    private VerticalStackLayout? _results;

    public AnalyticsPage()
    {
        InitializeComponent();
        PageLayout.CurrentPath = "/admin/analytics";
        Loaded += async (_, _) => await RenderAsync();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _inventoryMode = query.TryGetValue("mode", out var value)
            && string.Equals(value?.ToString(), "inventory", StringComparison.OrdinalIgnoreCase);
        PageLayout.CurrentPath = _inventoryMode ? "/inventory/analytics" : "/admin/analytics";
        if (IsLoaded)
            _ = RenderAsync();
    }

    private async Task RenderAsync()
    {
        Workspace.Children.Clear();
        AddLabel(_inventoryMode ? "Inventory analytics" : "Analytics dashboard", TailwindScale.Text("3xl"), true);
        AddLabel(_inventoryMode
            ? "Inventory, sales, purchasing, expense, and profit summary."
            : "Store performance and activity for the selected period.");
        try
        {
            var user = CommerceSessionState.CurrentUser ?? await UtilityApi.GetSignedInUserAsync(PageLayout.ApiBaseUrl);
            if (user is not null) CommerceSessionState.CurrentUser = user;
            var isAdmin = string.Equals(user?.Role, "admin", StringComparison.OrdinalIgnoreCase);
            var allowed = isAdmin || (_inventoryMode && string.Equals(user?.Role, "staff", StringComparison.OrdinalIgnoreCase));
            if (!allowed)
            {
                AddLabel(_inventoryMode ? "Staff access is required." : "Administrator access is required.", TailwindScale.Text("base"), true, true);
                Workspace.Children.Add(CreateButton("Open my account", async () => await PageLayout.NavigateToAsync("/account")));
                return;
            }

            _fromPicker = new DatePicker { Date = _from };
            _toPicker = new DatePicker { Date = _to };
            Workspace.Children.Add(SectionLabel("From date"));
            Workspace.Children.Add(_fromPicker);
            Workspace.Children.Add(SectionLabel("To date"));
            Workspace.Children.Add(_toPicker);
            Workspace.Children.Add(CreateButton("Load analytics", LoadAnalyticsAsync));
            _results = new VerticalStackLayout { Spacing = TailwindScale.Space(6) };
            Workspace.Children.Add(_results);
            await LoadAnalyticsAsync();
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
            AddLabel($"Analytics could not be loaded: {exception.Message}", error: true);
        }
    }

    private async Task LoadAnalyticsAsync()
    {
        if (_fromPicker is null || _toPicker is null || _results is null)
            return;
        _from = _fromPicker.Date.GetValueOrDefault().Date;
        _to = _toPicker.Date.GetValueOrDefault().Date;
        if (_from > _to)
        {
            await DisplayAlertAsync("Analytics", "The start date must be on or before the end date.", "OK");
            return;
        }

        _results.Children.Clear();
        for (var i = 0; i < 4; i++)
        {
            var placeholder = new Border
            {
                Padding = TailwindScale.Space(4),
                StrokeThickness = 1,
                Stroke = TailwindScale.ThemeColor("ThemeBorderLight", "ThemeBorderDark", Colors.LightGray),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                Content = new VerticalStackLayout
                {
                    Spacing = TailwindScale.Space(2),
                    Children =
                    {
                        new EEE.Components.UI.SkeletonPlaceholder { HeightRequest = 20, WidthRequest = 180 },
                        new EEE.Components.UI.SkeletonPlaceholder { HeightRequest = 14, HorizontalOptions = LayoutOptions.Fill },
                        new EEE.Components.UI.SkeletonPlaceholder { HeightRequest = 14, WidthRequest = 240 }
                    }
                }
            };
            _results.Children.Add(placeholder);
        }
        try
        {
            var endpoint = _inventoryMode ? "api/inventory/analytics" : "api/analytics";
            var fromText = _from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var toText = _to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var data = await InventoryApi.GetAsync<JsonElement>(
                PageLayout.ApiBaseUrl, $"{endpoint}?from={Uri.EscapeDataString(fromText)}&to={Uri.EscapeDataString(toText)}");
            _results.Children.Clear();
            AddJsonSection(data, _inventoryMode ? "summary" : "kpis");
            AddJsonArrays(data);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
            _results.Children.Clear();
            AddLabel($"Analytics could not be loaded: {exception.Message}", error: true);
        }
    }

    private void AddJsonSection(JsonElement data, string key)
    {
        if (!data.TryGetProperty(key, out var summary) || summary.ValueKind != JsonValueKind.Object)
        {
            AddLabel("The analytics service returned no summary data.");
            return;
        }
        AddLabel(key.Equals("kpis", StringComparison.OrdinalIgnoreCase) ? "Key metrics" : "Inventory summary", TailwindScale.Text("xl"), true);
        var cards = new FlexLayout
        {
            Direction = Microsoft.Maui.Layouts.FlexDirection.Row,
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap
        };
        foreach (var property in summary.EnumerateObject())
        {
            var card = MetricCard(property.Name, FormatValue(property.Value));
            card.Margin = new Thickness(TailwindScale.Space(1.5));
            cards.Children.Add(card);
        }
        (_results ?? Workspace).Children.Add(cards);
    }

    private void AddJsonArrays(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
            return;
        foreach (var property in data.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Array || property.Value.GetArrayLength() == 0)
                continue;
            AddLabel($"{Humanize(property.Name)} · {property.Value.GetArrayLength()} records", TailwindScale.Text("lg"), true);
            foreach (var item in property.Value.EnumerateArray().Take(12))
            {
                if (item.ValueKind == JsonValueKind.Object)
                {
                    var fields = item.EnumerateObject().Take(5)
                        .Select(field => $"{Humanize(field.Name)}: {FormatValue(field.Value)}");
                    (_results ?? Workspace).Children.Add(new Border
                    {
                        Padding = TailwindScale.Space(3),
                        Margin = new Thickness(0, TailwindScale.Space(0.5)),
                        Stroke = ThemeColor("ThemeBorderLight", "ThemeBorderDark", Colors.Gray),
                        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = TailwindScale.Space(2.5) },
                        BackgroundColor = ThemeColor("ThemeCardLight", "ThemeCardDark", Colors.White),
                        Content = new Label
                        {
                            Text = string.Join(" · ", fields), FontSize = TailwindScale.Text("sm"),
                            TextColor = ThemeColor("ThemeForegroundLight", "ThemeForegroundDark", Colors.Black)
                        }
                    });
                }
                else
                    (_results ?? Workspace).Children.Add(new Label
                    {
                        Text = FormatValue(item), FontSize = TailwindScale.Text("sm"),
                        TextColor = ThemeColor("ThemeForegroundLight", "ThemeForegroundDark", Colors.Black)
                    });
            }
        }
    }

    private static Border MetricCard(string title, string value) =>
        new()
        {
            Padding = TailwindScale.Space(4),
            Stroke = ThemeColor("ThemeBorderLight", "ThemeBorderDark", Colors.Gray),
            BackgroundColor = ThemeColor("ThemeCardLight", "ThemeCardDark", Colors.White),
            WidthRequest = TailwindScale.Space(48),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = TailwindScale.Space(3) },
            Content = new VerticalStackLayout
            {
                Children =
                {
                    new Label { Text = Humanize(title), FontSize = TailwindScale.Text("xs"), TextColor = ThemeColor("ThemeMutedForegroundLight", "ThemeMutedForegroundDark", Colors.Gray) },
                    new Label { Text = value, FontSize = TailwindScale.Text("xl"), FontAttributes = FontAttributes.Bold, TextColor = ThemeColor("ThemeForegroundLight", "ThemeForegroundDark", Colors.Black) }
                }
            }
        };

    private void AddLabel(string text, double size = 14, bool bold = false, bool error = false) =>
        (_results ?? Workspace).Children.Add(new Label
        {
            Text = text,
            FontSize = size,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            TextColor = ThemeColor(error ? "ThemeDestructiveLight" : "ThemeForegroundLight", error ? "ThemeDestructiveDark" : "ThemeForegroundDark", error ? Colors.Red : Colors.Black)
        });

    private static Label SectionLabel(string text) => new()
    {
        Text = text,
        FontSize = TailwindScale.Text("sm"),
        FontAttributes = FontAttributes.Bold,
        TextColor = ThemeColor("ThemeForegroundLight", "ThemeForegroundDark", Colors.Black)
    };

    private static string FormatValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number when value.TryGetDouble(out var number) => number.ToString("N0", CultureInfo.CurrentCulture),
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.True => "Yes",
        JsonValueKind.False => "No",
        JsonValueKind.Null => "—",
        JsonValueKind.Array => $"{value.GetArrayLength()} items",
        JsonValueKind.Object => "Details",
        _ => value.ToString()
    };

    private static string Humanize(string text) =>
        string.Concat(text.Select((character, index) =>
            index > 0 && char.IsUpper(character) ? $" {character}" : character.ToString())).Replace('_', ' ');

    private static Button CreateButton(string text, Func<Task> onClick)
    {
        var button = new Button
        {
            Text = text,
            Style = Application.Current?.Resources["ThemeButtonPrimary"] as Style,
            FontSize = TailwindScale.Text("sm")
        };
        button.Clicked += async (_, _) => await onClick();
        return button;
    }

    private static Color ThemeColor(string lightKey, string darkKey, Color fallback)
    {
        var dark = Application.Current is { } app
            && (app.UserAppTheme == AppTheme.Dark
                || (app.UserAppTheme == AppTheme.Unspecified && app.RequestedTheme == AppTheme.Dark));
        if (Application.Current is { } current
            && current.Resources.TryGetValue(dark ? darkKey : lightKey, out var value)
            && value is Color color)
            return color;
        return fallback;
    }
}
