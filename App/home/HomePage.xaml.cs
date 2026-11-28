using System.Windows.Input;
using EEE.Components.Utility;
using EEE.ViewModels;
using EEE.ClientApp;
using Microsoft.Maui.ApplicationModel;

namespace EEE.ClientApp.Pages;

public partial class HomePage : ContentPage
{
    private string _lastUserRole = "visitor";

    public HomePage() : this(new MainViewModel())
    {
    }

    public HomePage(MainViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        ContactCommand = new Command(async () => await PageLayout.NavigateToAsync("/contact"));

        HomeHero.NavigationRequested += async (_, path) => await PageLayout.NavigateToAsync(path);
        HomeHero.ProductSelected += async (_, product) => await OpenProductAsync(product.Id);
        HomeHero.ActionFailed += async (_, exception) =>
            await DisplayAlertAsync("Action unavailable", exception.Message, "OK");

        HomeCommonMedications.AddToCartRequested += (_, product) => CommerceCartState.Shared.Add(product);

        HomeDiscounted.NavigationRequested += async (_, path) => await PageLayout.NavigateToAsync(path);
        HomeDiscounted.ProductSelected += async (_, product) => await OpenProductAsync(product.Id);

        HomePartnerBrands.BrandSelected += async (_, brand) =>
            await OpenStoreAsync($"brand={Uri.EscapeDataString(brand.Name)}");

        HomeConcerns.ConcernSelected += async (_, concern) =>
            await OpenStoreAsync($"concern={Uri.EscapeDataString(concern.Category)}");

        HomeCategories.CategorySelected += async (_, category) =>
            await OpenStoreAsync($"categoryName={Uri.EscapeDataString(category.Name)}");

        HomeIngredients.IngredientSelected += async (_, ingredient) =>
            await OpenStoreAsync($"query={Uri.EscapeDataString(ingredient)}");

        HomeProducts.AddToCartRequested += (_, product) => CommerceCartState.Shared.Add(product);
        HomeProducts.ProductSelected += async (_, product) => await OpenProductAsync(product.Id);

        PageLayout.CategorySelected += async (_, category) =>
            await OpenStoreAsync($"categoryName={Uri.EscapeDataString(category.Name)}");

        PageLayout.NavigationFailed += async (_, exception) =>
            await DisplayAlertAsync("Navigation unavailable", exception.Message, "OK");

        Loaded += OnHomeLoaded;
        Unloaded += OnHomeUnloaded;
    }

    public ICommand ContactCommand { get; }

    private void OnHomeLoaded(object? sender, EventArgs args)
    {
        CommerceSessionState.CurrentUserChanged += OnCurrentUserChanged;
        UpdateSessionBindings();
    }

    private void OnHomeUnloaded(object? sender, EventArgs args) =>
        CommerceSessionState.CurrentUserChanged -= OnCurrentUserChanged;

    private void OnCurrentUserChanged() =>
        MainThread.BeginInvokeOnMainThread(UpdateSessionBindings);

    private void UpdateSessionBindings()
    {
        var user = CommerceSessionState.CurrentUser;
        var role = user?.Role ?? "visitor";
        var roleChanged = !string.Equals(_lastUserRole, role, StringComparison.OrdinalIgnoreCase);
        _lastUserRole = role;

        var isAdmin = string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase);

        HomeHero.UserRole = role;
        HomeHero.IsAuthenticated = user is not null;

        HomeCommonMedications.IsAdmin = isAdmin;
        HomePartnerBrands.IsAdmin = isAdmin;
        HomeCategories.IsAdmin = isAdmin;

        HomeDiscounted.UserId = user?.Id ?? string.Empty;
        HomeDiscounted.UserRole = role;

        HomeProducts.UserRole = role;
        HomeProducts.IsAdmin = isAdmin;
        if (roleChanged)
            HomeProducts.RefreshCommand.Execute(null);
    }

    private async Task OpenStoreAsync(string query) =>
        await PageLayout.NavigateToAsync($"/store?{query}");

    private async Task OpenProductAsync(string productId)
    {
        if (!string.IsNullOrWhiteSpace(productId))
            await PageLayout.NavigateToAsync($"/products/{Uri.EscapeDataString(productId)}");
    }
}
