using System.Windows.Input;
using EEE.Components.Utility;
using EEE.ViewModels;
using EEE.ClientApp;

namespace EEE.ClientApp.Pages;

public partial class HomePage : ContentPage
{
    private Task? _homeSectionsTask;
    private VerticalStackLayout? _prescriptionSection;
    private SnapPrescription? _prescriptionFlow;
    private SpecialOrderForm? _specialOrderFlow;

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
        HomeHero.PrescriptionRequested += async (_, _) => await OpenPrescriptionAsync();
        HomeHero.SpecialOrderRequested += async (_, _) => await OpenSpecialOrderAsync();
        HomeHero.ActionFailed += async (_, exception) =>
            await DisplayAlertAsync("Action unavailable", exception.Message, "OK");

        PageLayout.CategorySelected += async (_, category) =>
            await OpenStoreAsync($"categoryName={Uri.EscapeDataString(category.Name)}");

        PageLayout.NavigationFailed += async (_, exception) =>
            await DisplayAlertAsync("Navigation unavailable", exception.Message, "OK");
        Loaded += OnHomeLoaded;
    }

    public ICommand ContactCommand { get; }

    private async void OnHomeLoaded(object? sender, EventArgs args) =>
        await EnsureHomeSectionsLoadedAsync();

    private Task EnsureHomeSectionsLoadedAsync() =>
        _homeSectionsTask ??= LoadHomeSectionsAsync();

    private async Task LoadHomeSectionsAsync()
    {
        await Task.Delay(250);

        var commonMeds = new CommonMedications { ApiBaseUrl = PageLayout.ApiBaseUrl };
        commonMeds.AddToCartRequested += (_, product) => CommerceCartState.Shared.Add(product);
        DeferredSections.Children.Clear();
        DeferredSections.Children.Add(commonMeds);

        await Task.Delay(100);
        var discountedDeals = new HeavilyDiscountedCarousel
        {
            ApiBaseUrl = PageLayout.ApiBaseUrl,
            UserRole = "visitor",
        };
        discountedDeals.NavigationRequested += async (_, path) => await PageLayout.NavigateToAsync(path);
        discountedDeals.ProductSelected += async (_, product) => await OpenProductAsync(product.Id);
        DeferredSections.Children.Add(discountedDeals);

        await Task.Delay(100);
        var partners = new PartnerBrands
        {
            ApiBaseUrl = PageLayout.ApiBaseUrl,
            IsAdmin = false,
        };
        partners.BrandSelected += async (_, brand) =>
            await OpenStoreAsync($"brand={Uri.EscapeDataString(brand.Name)}");
        DeferredSections.Children.Add(partners);

        await Task.Delay(100);
        var healthConcerns = new ConcernGrid { Columns = 2 };
        healthConcerns.ConcernSelected += async (_, concern) =>
            await OpenStoreAsync($"concern={Uri.EscapeDataString(concern.Category)}");
        DeferredSections.Children.Add(healthConcerns);

        await Task.Delay(100);
        var categories = new FeaturedCategories
        {
            ApiBaseUrl = PageLayout.ApiBaseUrl,
            IsAdmin = false,
        };
        categories.CategorySelected += async (_, category) =>
            await OpenStoreAsync($"categoryName={Uri.EscapeDataString(category.Name)}");
        DeferredSections.Children.Add(categories);

        await Task.Delay(100);
        var ingredients = new FeaturedIngredients { ApiBaseUrl = PageLayout.ApiBaseUrl };
        ingredients.IngredientSelected += async (_, ingredient) =>
            await OpenStoreAsync($"query={Uri.EscapeDataString(ingredient)}");
        DeferredSections.Children.Add(ingredients);

        await Task.Delay(100);
        var products = new FeaturedProducts
        {
            ApiBaseUrl = PageLayout.ApiBaseUrl,
            UserRole = "visitor",
            IsAdmin = false,
        };
        products.AddToCartRequested += (_, product) => CommerceCartState.Shared.Add(product);
        products.ProductSelected += async (_, product) => await OpenProductAsync(product.Id);
        DeferredSections.Children.Add(products);

        await Task.Delay(100);
        DeferredSections.Children.Add(new Features());

        _prescriptionSection = new VerticalStackLayout { Padding = 16, Spacing = 12 };
        var prescriptionTitle = new Label
        {
            Text = "Prescription and special orders",
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        };
        prescriptionTitle.SetAppThemeColor(
            Label.TextColorProperty,
            (Color)Application.Current!.Resources["ThemeForegroundLight"],
            (Color)Application.Current.Resources["ThemeForegroundDark"]);
        _prescriptionSection.Children.Add(prescriptionTitle);
        _prescriptionFlow = new SnapPrescription
        {
            ApiBaseUrl = PageLayout.ApiBaseUrl,
            ShowTrigger = false,
        };
        _prescriptionFlow.AddToCartRequested += (_, item) => CommerceCartState.Shared.Add(item);
        _specialOrderFlow = new SpecialOrderForm { ShowTrigger = false };
        _specialOrderFlow.AddToCartRequested += (_, item) => CommerceCartState.Shared.Add(item);
        _prescriptionSection.Children.Add(_prescriptionFlow);
        _prescriptionSection.Children.Add(_specialOrderFlow);
        DeferredSections.Children.Add(_prescriptionSection);
    }

    private async Task OpenStoreAsync(string query) =>
        await PageLayout.NavigateToAsync($"/store?{query}");

    private async Task OpenProductAsync(string productId)
    {
        if (!string.IsNullOrWhiteSpace(productId))
            await PageLayout.NavigateToAsync($"/products/{Uri.EscapeDataString(productId)}");
    }

    private async Task OpenPrescriptionAsync()
    {
        await EnsureHomeSectionsLoadedAsync();
        var section = _prescriptionSection
            ?? throw new InvalidOperationException("Prescription section did not load.");
        var prescriptionFlow = _prescriptionFlow
            ?? throw new InvalidOperationException("Prescription form did not load.");
        await HomeScroll.ScrollToAsync(section, ScrollToPosition.Start, true);
        prescriptionFlow.IsOpen = true;
    }

    private async Task OpenSpecialOrderAsync()
    {
        await EnsureHomeSectionsLoadedAsync();
        var section = _prescriptionSection
            ?? throw new InvalidOperationException("Prescription section did not load.");
        var specialOrderFlow = _specialOrderFlow
            ?? throw new InvalidOperationException("Special-order form did not load.");
        await HomeScroll.ScrollToAsync(section, ScrollToPosition.Start, true);
        specialOrderFlow.IsOpen = true;
    }

}
