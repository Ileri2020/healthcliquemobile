using System.ComponentModel;
using System.Windows.Input;
using EEE.Components.Utility;
using EEE.ViewModels;
using EEE.ClientApp;
using Microsoft.Maui.ApplicationModel;

namespace EEE.ClientApp.Pages;

public partial class HomePage : ContentPage
{
    private readonly HashSet<DeferredContentView> _activatedHomeSections = [];
    private readonly HashSet<VisualElement> _activatedHomeSubsections = [];
    private DeferredContentView[] _deferredHomeSections = [];
    private bool _sectionActivationQueued;

    public HomePage() : this(new MainViewModel())
    {
    }

    public HomePage(MainViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        _deferredHomeSections =
        [
            HomeCommonMedications,
            HomeDiscounted,
            HomePartnerBrands,
            HomeCategories,
            HomeIngredients,
            HomeProducts
        ];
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
        HomeProducts.NavigationRequested += async (_, path) => await PageLayout.NavigateToAsync(path);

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
        HomeScroll.Scrolled += OnHomeScrolled;
        HomeScroll.SizeChanged += OnHomeLayoutChanged;
        HomeProducts.PropertyChanged += OnHomeProductsPropertyChanged;
        UpdateSessionBindings();
        ActivateNearbySections();
    }

    private void OnHomeUnloaded(object? sender, EventArgs args)
    {
        CommerceSessionState.CurrentUserChanged -= OnCurrentUserChanged;
        HomeScroll.Scrolled -= OnHomeScrolled;
        HomeScroll.SizeChanged -= OnHomeLayoutChanged;
        HomeProducts.PropertyChanged -= OnHomeProductsPropertyChanged;
    }

    private void OnHomeScrolled(object? sender, ScrolledEventArgs args) =>
        QueueNearbySectionActivation();

    private void OnHomeLayoutChanged(object? sender, EventArgs args) =>
        QueueNearbySectionActivation();

    private void QueueNearbySectionActivation()
    {
        if (_sectionActivationQueued || !IsLoaded) return;
        _sectionActivationQueued = true;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(100), () =>
        {
            _sectionActivationQueued = false;
            if (IsLoaded) ActivateNearbySections();
        });
    }

    private void ActivateNearbySections()
    {
        var viewportHeight = HomeScroll.Height;
        if (viewportHeight <= 0)
            return;

        var scrollTop = HomeScroll.ScrollY;
        var prefetchDistance = Math.Clamp(viewportHeight * 0.2, 120, 240);
        var activationTop = Math.Max(0, scrollTop - prefetchDistance);
        var activationBottom = scrollTop + viewportHeight + prefetchDistance;

        foreach (var section in _deferredHomeSections)
        {
            if (_activatedHomeSections.Contains(section)
                || !section.IsVisible
                || section.Bounds.Height <= 0)
                continue;

            var sectionTop = GetVerticalOffset(section, HomeContent);
            if (sectionTop is null)
                continue;
            var sectionBottom = sectionTop.Value + section.Bounds.Height;
            if (sectionBottom < activationTop || sectionTop.Value > activationBottom)
                continue;

            _activatedHomeSections.Add(section);
            section.IsLoadEnabled = true;
        }

        if (!HomeProducts.IsLoadEnabled || !HomeProducts.HasLoadedFeatured)
            return;

        ActivateSubsection(
            HomeProducts.BrandGroupsActivationRegion,
            HomeProducts.HasLoadedBrands,
            HomeProducts.EnsureBrandsLoaded,
            activationTop,
            activationBottom);

        if (HomeProducts.HasLoadedBrands)
        {
            ActivateSubsection(
                HomeProducts.OralCareActivationRegion,
                HomeProducts.HasLoadedOralCare,
                HomeProducts.EnsureOralCareLoaded,
                activationTop,
                activationBottom);
        }
    }

    private void ActivateSubsection(
        VisualElement section,
        bool alreadyLoaded,
        Action activate,
        double activationTop,
        double activationBottom)
    {
        if (alreadyLoaded || _activatedHomeSubsections.Contains(section) || !section.IsVisible)
            return;

        var sectionTop = GetVerticalOffset(section, HomeContent);
        if (sectionTop is null || section.Bounds.Height <= 0)
            return;

        var sectionBottom = sectionTop.Value + section.Bounds.Height;
        if (sectionBottom < activationTop || sectionTop.Value > activationBottom)
            return;

        _activatedHomeSubsections.Add(section);
        activate();
    }

    private static double? GetVerticalOffset(VisualElement element, VisualElement ancestor)
    {
        var offset = 0d;
        Element? current = element;
        while (current is VisualElement visual && !ReferenceEquals(visual, ancestor))
        {
            offset += visual.Bounds.Y;
            current = visual.Parent;
        }

        return ReferenceEquals(current, ancestor) ? offset : null;
    }

    private void OnHomeProductsPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(FeaturedProducts.HasLoadedFeatured)
            or nameof(FeaturedProducts.HasLoadedBrands))
        {
            QueueNearbySectionActivation();
        }
    }

    private void OnCurrentUserChanged() =>
        MainThread.BeginInvokeOnMainThread(UpdateSessionBindings);

    private void UpdateSessionBindings()
    {
        var user = CommerceSessionState.CurrentUser;
        var role = user?.Role ?? "visitor";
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
    }

    private async Task OpenStoreAsync(string query) =>
        await PageLayout.NavigateToAsync($"/store?{query}");

    private async Task OpenProductAsync(string productId)
    {
        if (!string.IsNullOrWhiteSpace(productId))
            await PageLayout.NavigateToAsync($"/products/{Uri.EscapeDataString(productId)}");
    }
}
