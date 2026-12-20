using System.Windows.Input;
using EEE.Components.Utility;
using EEE.ClientApp;
using Microsoft.Maui.ApplicationModel;
using EEE.Components.UI;

namespace EEE.ClientApp.Pages;

public partial class StorePage : ContentPage, IQueryAttributable
{
    public StorePage()
    {
        InitializeComponent();
        BindingContext = this;
        StoreCardLayout = AppSettings.StoreCardLayout;
        ToggleCardLayoutCommand = new Command(ToggleCardLayout);
        ContactCommand = new Command(async () => await PageLayout.NavigateToAsync("/contact"));
        OpenSpecialOrderCommand = new Command(() => SpecialOrderForm.IsOpen = true);

        StoreSearch.ProductSelected += async (_, product) => await OpenProductAsync(product.Id);
        StoreSearch.SearchFailed += async (_, exception) =>
            await DisplayAlertAsync("Search unavailable", exception.Message, "OK");
        StoreProducts.ProductSelected += async (_, product) => await OpenProductAsync(product.Id);
        StoreProducts.AddToCartRequested += (_, product) => CommerceCartState.Shared.Add(product);
        StoreProducts.RequestFailed += async (_, exception) =>
            await DisplayAlertAsync("Store unavailable", exception.Message, "OK");
        SpecialOrderForm.AddToCartRequested += (_, item) => CommerceCartState.Shared.Add(item);
        PageLayout.NavigationFailed += async (_, exception) =>
            await DisplayAlertAsync("Navigation unavailable", exception.Message, "OK");
        Loaded += OnStoreLoaded;
        Unloaded += OnStoreUnloaded;
    }

    public ICommand ContactCommand { get; }
    public ICommand OpenSpecialOrderCommand { get; }
    public ICommand ToggleCardLayoutCommand { get; }
    public string StoreCardLayout { get; private set; }
    public string LayoutToggleText => StoreCardLayout == "Horizontal" ? "▦  Vertical cards" : "☷  Horizontal cards";
    public bool IsLayoutToggleVisible => Width > 0 && Width < TailwindScale.BreakpointMd;

    private void OnStoreLoaded(object? sender, EventArgs args)
    {
        CommerceSessionState.CurrentUserChanged += OnCurrentUserChanged;
        AppSettings.Changed += OnAppSettingsChanged;
        UpdateSessionBindings();
        UpdateCardLayout();
    }

    private void OnStoreUnloaded(object? sender, EventArgs args)
    {
        CommerceSessionState.CurrentUserChanged -= OnCurrentUserChanged;
        AppSettings.Changed -= OnAppSettingsChanged;
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        OnPropertyChanged(nameof(IsLayoutToggleVisible));
    }

    private void ToggleCardLayout() =>
        AppSettings.SetStoreCardLayout(StoreCardLayout == "Horizontal" ? "Vertical" : "Horizontal");

    private void OnAppSettingsChanged(object? sender, EventArgs args) =>
        MainThread.BeginInvokeOnMainThread(UpdateCardLayout);

    private void UpdateCardLayout()
    {
        StoreCardLayout = AppSettings.StoreCardLayout;
        StoreProducts.CardLayoutPreference = StoreCardLayout;
        OnPropertyChanged(nameof(StoreCardLayout));
        OnPropertyChanged(nameof(LayoutToggleText));
        OnPropertyChanged(nameof(IsLayoutToggleVisible));
    }

    private void OnCurrentUserChanged() =>
        MainThread.BeginInvokeOnMainThread(UpdateSessionBindings);

    private void UpdateSessionBindings()
    {
        var user = CommerceSessionState.CurrentUser;
        var role = user?.Role ?? "visitor";
        StoreSearch.UserRole = role;
        StoreProducts.UserRole = role;
        StoreProducts.IsAdmin = string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase);
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        var hasProductQuery = false;
        if (query.TryGetValue("brand", out var brand))
        {
            StoreProducts.BrandFilter = Convert.ToString(brand) ?? string.Empty;
            hasProductQuery = true;
        }
        if (query.TryGetValue("categoryName", out var categoryName))
        {
            StoreProducts.CategoryFilter = Convert.ToString(categoryName) ?? string.Empty;
            hasProductQuery = true;
        }
        if (query.TryGetValue("concern", out var concern))
        {
            StoreProducts.ConcernFilter = Convert.ToString(concern) ?? string.Empty;
            hasProductQuery = true;
        }
        if (query.TryGetValue("discounted", out var discounted)
            && bool.TryParse(Convert.ToString(discounted), out var isDiscounted))
        {
            StoreProducts.IsDiscounted = isDiscounted;
            hasProductQuery = true;
        }
        if (query.TryGetValue("query", out var search))
        {
            var searchText = Convert.ToString(search) ?? string.Empty;
            StoreSearch.SearchText = searchText;
            StoreProducts.SearchFilter = searchText;
            hasProductQuery = true;
        }

        if (hasProductQuery && StoreProducts.IsLoaded)
            _ = StoreProducts.ApplyFiltersAsync();
    }

    private async Task OpenProductAsync(string productId)
    {
        if (!string.IsNullOrWhiteSpace(productId))
            await PageLayout.NavigateToAsync($"/products/{Uri.EscapeDataString(productId)}");
    }
}
