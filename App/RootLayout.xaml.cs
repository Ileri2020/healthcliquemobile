using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Windows.Input;
using EEE.Components.Utility;
using Microsoft.Maui.ApplicationModel;
using TailwindScale = EEE.Components.UI.TailwindScale;

namespace EEE.ClientApp;

[ContentProperty(nameof(PageContent))]
public partial class RootLayout : ContentView
{
    public static readonly BindableProperty PageContentProperty =
        BindableProperty.Create(nameof(PageContent), typeof(View), typeof(RootLayout),
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is RootLayout layout)
                {
                    // Disconnect the outgoing page before changing its scroll tree.
                    if (layout.PageContentPresenter is not null)
                        layout.PageContentPresenter.Content = null;
                    layout.DetachPageChrome(oldValue as View);
                    if (newValue is View)
                        layout.AttachPageChromeToScroll();
                    if (layout.PageContentPresenter is not null)
                        layout.PageContentPresenter.Content = newValue as View;
                }
            });
    public static readonly BindableProperty IsFullBleedContentProperty =
        BindableProperty.Create(nameof(IsFullBleedContent), typeof(bool), typeof(RootLayout), false,
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is RootLayout layout)
                    layout.UpdatePageContentWidth();
            });
    public static readonly BindableProperty AttachFooterToPageProperty =
        BindableProperty.Create(nameof(AttachFooterToPage), typeof(bool), typeof(RootLayout), true);
    public static readonly BindableProperty ApiBaseUrlProperty =
        BindableProperty.Create(nameof(ApiBaseUrl), typeof(string), typeof(RootLayout), AppEnvironment.ApiBaseUrl);
    public static readonly BindableProperty CurrentPathProperty =
        BindableProperty.Create(nameof(CurrentPath), typeof(string), typeof(RootLayout), "/",
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is RootLayout layout && layout.SideNavigationItems is not null)
                {
                    layout.UpdateNavigationItems();
                    layout.UpdateChromeContext();
                }
            });
    public static readonly BindableProperty IsCartOpenProperty =
        BindableProperty.Create(nameof(IsCartOpen), typeof(bool), typeof(RootLayout), false,
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is RootLayout layout && newValue is bool isOpen)
                    layout.UpdateCartDialogState(isOpen);
            });
    public static readonly BindableProperty IsDrawerOpenProperty =
        BindableProperty.Create(nameof(IsDrawerOpen), typeof(bool), typeof(RootLayout), false,
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is RootLayout layout && newValue is bool isOpen)
                    layout.UpdateDrawerState(isOpen);
            });
    public static readonly BindableProperty IsCompactLayoutProperty =
        BindableProperty.Create(nameof(IsCompactLayout), typeof(bool), typeof(RootLayout), false,
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is RootLayout layout)
                {
                    layout.OnPropertyChanged(nameof(IsDesktopLayout));
                    layout.OnPropertyChanged(nameof(CartButtonText));
                }
            });
    public static readonly BindableProperty IsProductEditOpenProperty =
        BindableProperty.Create(nameof(IsProductEditOpen), typeof(bool), typeof(RootLayout), false, BindingMode.TwoWay);
    public static readonly BindableProperty EditProductNameProperty =
        BindableProperty.Create(nameof(EditProductName), typeof(string), typeof(RootLayout), string.Empty);
    public static readonly BindableProperty EditProductDescriptionProperty =
        BindableProperty.Create(nameof(EditProductDescription), typeof(string), typeof(RootLayout), string.Empty);
    public static readonly BindableProperty EditProductPriceProperty =
        BindableProperty.Create(nameof(EditProductPrice), typeof(string), typeof(RootLayout), string.Empty);
    public static readonly BindableProperty IsSavingProductEditProperty =
        BindableProperty.Create(nameof(IsSavingProductEdit), typeof(bool), typeof(RootLayout), false);

    private bool _navigationEventsSubscribed;
    private bool _pageChromeAttached;
    private bool _sessionChecked;
    private bool _isMobileSearchLayout;
    private bool _isMobileSearchOpen;
    private bool _notificationErrorShown;
    private string? _navigationSignature;
    private Footer? _pageFooter;
    private ContentView? _pageContentHost;
    private Grid? _pageContentWithFooter;
    private ProductCard? _editingProductCard;
    private CartClient? _headerCartClient;
    private ScrollView? _headerCartScrollView;
    private string _editingProductApiBaseUrl = string.Empty;

    public RootLayout()
    {
        DesktopNavItems = new BatchObservableCollection<UtilityNavigationItem>();
        SideNavigationItems = new BatchObservableCollection<UtilityNavigationItem>();
#if WINDOWS
        if (CommerceSessionState.CurrentUser is null
            && !CommerceSessionState.HasCheckedSession
            && DesktopSessionDefaults.Enabled)
            CommerceSessionState.CurrentUser = DesktopSessionDefaults.CreateStaffUser();
#endif
        OpenCartCommand = new Command(() => IsCartOpen = true);
        CloseCartCommand = new Command(() => IsCartOpen = false);
        OpenDrawerCommand = new Command(() => IsDrawerOpen = true);
        CloseDrawerCommand = new Command(() => IsDrawerOpen = false);
        OpenMobileSearchCommand = new Command(OpenMobileSearch);
        CloseMobileSearchCommand = new Command(() => IsMobileSearchOpen = false);
        RemoveCartItemCommand = new Command<CommerceCartItem>(item =>
        {
            if (item is not null)
                CommerceCartState.Shared?.Remove(item);
        });
        CheckoutCommand = new Command(async () =>
        {
            IsCartOpen = false;
            await NavigateToAsync("/cart");
        });
        HomeCommand = new Command(async () =>
        {
            IsDrawerOpen = false;
            await NavigateToAsync("/home");
        });
        ToggleThemeCommand = new Command(() =>
        {
            if (Application.Current is null) return;
            var isDark = Application.Current.UserAppTheme == AppTheme.Dark
                || (Application.Current.UserAppTheme == AppTheme.Unspecified && Application.Current.RequestedTheme == AppTheme.Dark);
            AppSettings.SetThemePreference(isDark ? "Light" : "Dark");
            UpdateNavigationIconSources();
            OnPropertyChanged(nameof(ThemeToggleText));
        });
        LoginCommand = new Command(async () =>
        {
            IsDrawerOpen = false;
            await NavigateToAsync("/login");
        });
        SignupCommand = new Command(async () =>
        {
            IsDrawerOpen = false;
            await NavigateToAsync("/signup");
        });
        AccountCommand = new Command(async () =>
        {
            IsDrawerOpen = false;
            await NavigateToAsync("/account");
        });
        ChatCommand = new Command(async () =>
        {
            IsDrawerOpen = false;
            await NavigateToAsync("/contact");
        });
        SaveProductEditCommand = new Command(async () => await SaveProductEditAsync(), CanSaveProductEdit);
        SignOutCommand = new Command(async () =>
        {
            try
            {
                await UtilityApi.SignOutAsync(ApiBaseUrl);
            }
            catch
            {
            }
            CommerceSessionState.CurrentUser = null;
#if WINDOWS
            await UtilityApi.ClearDesktopLoginAsync();
#endif
            UpdateNavigationItems();
            NotifyUserStateChanged();
        });

        InitializeComponent();
        UpdatePageContentWidth();
        UpdateDrawerState(false);
        _headerCartClient = new CartClient
        {
            Items = CommerceCartState.Shared.Items
        };
        _headerCartClient.SetBinding(CartClient.ApiBaseUrlProperty, new Binding(nameof(ApiBaseUrl), source: this));
        _headerCartClient.SetBinding(CartClient.UserIdProperty, new Binding(nameof(CurrentUserId), source: this));
        _headerCartClient.SetBinding(CartClient.UserRoleProperty, new Binding(nameof(CurrentUserRole), source: this));
        _headerCartClient.SetBinding(CartClient.IsDesktopDefaultStaffAccountProperty, new Binding(nameof(IsDesktopDefaultStaffAccount), source: this));
        _headerCartClient.RequestFailed += (_, exception) =>
            ShowNotification("Cart request failed", exception.Message);
        _headerCartClient.PaymentConfirmed += (_, _) => IsCartOpen = false;
        _headerCartClient.AccountRequested += async (_, _) =>
        {
            IsCartOpen = false;
            await NavigateToAsync("/account");
        };
        _headerCartScrollView = new ScrollView
        {
            Content = _headerCartClient,
            VerticalScrollBarVisibility = ScrollBarVisibility.Always
        };
        MobileCartDrawer.Dismissed += (_, _) => IsCartOpen = false;
        DesktopCartSheet.Dismissed += (_, _) => IsCartOpen = false;
        UpdateCartDialogState(false);
        _pageFooter = new Footer
        {
            ApiBaseUrl = ApiBaseUrl,
            CurrentPath = CurrentPath,
            HorizontalOptions = LayoutOptions.Fill
        };
        PageContentPresenter.SizeChanged += OnPageContentPresenterSizeChanged;
        PageAdvert.OperationFailed += (_, exception) => RequestFailed?.Invoke(this, exception);
        PageNav.Items = DesktopNavItems;
        PageNav.CurrentPath = CurrentPath;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        if (CommerceCartState.Shared is { } cartState)
            cartState.PropertyChanged += OnCartStatePropertyChanged;
        PageNav.NavigationFailed += (_, exception) => NavigationFailed?.Invoke(this, exception);
        HeaderSearch.ProductSelected += async (_, product) => await NavigateToAsync($"/products/{Uri.EscapeDataString(product.Id)}");
        HeaderSearch.SearchFailed += (_, _) =>
            ShowNotification("Search unavailable", "Search results couldn't be loaded. Please try again.");
        MobileHeaderSearch.ProductSelected += async (_, product) =>
        {
            IsMobileSearchOpen = false;
            await NavigateToAsync($"/products/{Uri.EscapeDataString(product.Id)}");
        };
        MobileHeaderSearch.SearchFailed += (_, _) =>
            ShowNotification("Search unavailable", "Search results couldn't be loaded. Please try again.");
        PageNotifications.NavigationRequested += async (_, path) => await NavigateToAsync(path);
        PageNotifications.PropertyChanged += OnPageNotificationsPropertyChanged;
        PageNotifications.RequestFailed += (_, exception) =>
        {
            if (_notificationErrorShown)
                return;
            _notificationErrorShown = true;
            ShowNotification("Notifications unavailable", "Your messages couldn't be loaded right now.");
        };
        _pageFooter.NavigationRequested += async (_, path) => await NavigateToAsync(path);
        _pageFooter.CategorySelected += (_, category) => CategorySelected?.Invoke(this, category);
        _pageFooter.RequestFailed += (_, exception) => RequestFailed?.Invoke(this, exception);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateFooterContentMinimumHeight();
        if (width > 0)
        {
            UpdatePageContentWidth();
            var compact = width < EEE.Components.UI.TailwindScale.BreakpointLg;
            if (IsCompactLayout != compact)
                IsCompactLayout = compact;
            var mobileSearchLayout = width < TailwindScale.BreakpointMd;
            if (IsMobileSearchLayout != mobileSearchLayout)
            {
                IsMobileSearchLayout = mobileSearchLayout;
                if (!mobileSearchLayout)
                    IsMobileSearchOpen = false;
                if (IsCartOpen)
                    UpdateCartDialogState(true);
            }
        }
    }

    private void UpdatePageContentWidth()
    {
        if (PageContentPresenter is null || Width <= 0)
            return;

        if (PageContentPresenter.WidthRequest != -1) PageContentPresenter.WidthRequest = -1;
        if (!double.IsPositiveInfinity(PageContentPresenter.MaximumWidthRequest))
            PageContentPresenter.MaximumWidthRequest = double.PositiveInfinity;
        if (PageContentPresenter.HorizontalOptions != LayoutOptions.Fill)
            PageContentPresenter.HorizontalOptions = LayoutOptions.Fill;
        if (_pageContentHost is not null)
        {
            var maximum = IsFullBleedContent ? double.PositiveInfinity : 1440;
            var available = PageContentPresenter.Width > 0 ? PageContentPresenter.Width : Width;
            var requested = IsFullBleedContent ? -1 : Math.Min(available, 1440);
            var alignment = IsFullBleedContent ? LayoutOptions.Fill : LayoutOptions.Center;
            if (_pageContentHost.MaximumWidthRequest != maximum) _pageContentHost.MaximumWidthRequest = maximum;
            if (_pageContentHost.WidthRequest != requested) _pageContentHost.WidthRequest = requested;
            if (_pageContentHost.HorizontalOptions != alignment) _pageContentHost.HorizontalOptions = alignment;
        }
    }

    private void OnPageContentPresenterSizeChanged(object? sender, EventArgs args) =>
        UpdateFooterContentMinimumHeight();

    private void UpdateFooterContentMinimumHeight()
    {
        if (_pageContentWithFooter is not null && PageContentPresenter.Height > 0)
            _pageContentWithFooter.MinimumHeightRequest = PageContentPresenter.Height;
    }

    public void ShowNotification(string title, string description = "")
    {
        void Show() => AppToastHost.Show(title, description);
        if (MainThread.IsMainThread)
            Show();
        else
            MainThread.BeginInvokeOnMainThread(Show);
    }

    private void OnCartStatePropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(CommerceCartState.ItemCount) or nameof(CommerceCartState.TotalText))
        {
            OnPropertyChanged(nameof(CartButtonText));
            OnPropertyChanged(nameof(CartCountBadgeText));
            OnPropertyChanged(nameof(CartTotalText));
            OnPropertyChanged(nameof(HasCartItems));
            OnPropertyChanged(nameof(IsCartEmpty));
        }
    }

    private void OnPageNotificationsPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(NotificationUI.UnreadBadgeText))
            return;

        var badgeText = PageNotifications.HasUnread ? PageNotifications.UnreadBadgeText : string.Empty;
        foreach (var item in DesktopNavItems.Concat(SideNavigationItems))
        {
            if (item.Route == "/account")
                item.NotificationBadgeText = badgeText;
        }
    }

    public View? PageContent { get => (View?)GetValue(PageContentProperty); set => SetValue(PageContentProperty, value); }
    public bool IsFullBleedContent { get => (bool)GetValue(IsFullBleedContentProperty); set => SetValue(IsFullBleedContentProperty, value); }
    public bool AttachFooterToPage { get => (bool)GetValue(AttachFooterToPageProperty); set => SetValue(AttachFooterToPageProperty, value); }
    public string ApiBaseUrl { get => (string)GetValue(ApiBaseUrlProperty); set => SetValue(ApiBaseUrlProperty, value); }
    public string CurrentPath { get => (string)GetValue(CurrentPathProperty); set => SetValue(CurrentPathProperty, value); }
    public bool IsMobileSearchLayout
    {
        get => _isMobileSearchLayout;
        private set
        {
            if (_isMobileSearchLayout == value)
                return;
            _isMobileSearchLayout = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowMobileSearchButton));
            OnPropertyChanged(nameof(ShowDesktopHeaderSearch));
        }
    }
    public bool IsMobileSearchOpen
    {
        get => _isMobileSearchOpen;
        private set
        {
            if (_isMobileSearchOpen == value)
                return;
            _isMobileSearchOpen = value;
            OnPropertyChanged();
        }
    }
    public bool ShowMobileSearchButton => IsMobileSearchLayout && CanShowHeaderSearch(CurrentPath);
    public bool ShowDesktopHeaderSearch => !IsMobileSearchLayout && CanShowHeaderSearch(CurrentPath);
    public bool IsCartOpen { get => (bool)GetValue(IsCartOpenProperty); set => SetValue(IsCartOpenProperty, value); }
    public bool IsDrawerOpen { get => (bool)GetValue(IsDrawerOpenProperty); set => SetValue(IsDrawerOpenProperty, value); }
    public bool IsCompactLayout { get => (bool)GetValue(IsCompactLayoutProperty); set => SetValue(IsCompactLayoutProperty, value); }
    public bool IsProductEditOpen { get => (bool)GetValue(IsProductEditOpenProperty); set => SetValue(IsProductEditOpenProperty, value); }
    public string EditProductName { get => (string)GetValue(EditProductNameProperty); set => SetValue(EditProductNameProperty, value); }
    public string EditProductDescription { get => (string)GetValue(EditProductDescriptionProperty); set => SetValue(EditProductDescriptionProperty, value); }
    public string EditProductPrice { get => (string)GetValue(EditProductPriceProperty); set => SetValue(EditProductPriceProperty, value); }
    public bool IsSavingProductEdit { get => (bool)GetValue(IsSavingProductEditProperty); private set => SetValue(IsSavingProductEditProperty, value); }
    public bool IsDesktopLayout => !IsCompactLayout;
    public bool IsAdminUser => string.Equals(CommerceSessionState.CurrentUser?.Role, "admin", StringComparison.OrdinalIgnoreCase);
    public bool IsUserSignedIn => CommerceSessionState.CurrentUser is not null;
    public bool IsUserSignedOut => CommerceSessionState.CurrentUser is null;
    public string CurrentUserName => CommerceSessionState.CurrentUser?.Name ?? "Guest";
    public string CurrentUserRole => CommerceSessionState.CurrentUser?.Role ?? "visitor";
    public string CurrentUserId => CommerceSessionState.CurrentUser?.Id ?? string.Empty;
    public bool IsDesktopDefaultStaffAccount => OperatingSystem.IsWindows()
        && CommerceSessionState.CurrentUser?.Id == DesktopSessionDefaults.CreateStaffUser().Id;
    public bool IsHomePage => CurrentPath.Equals("/home", StringComparison.OrdinalIgnoreCase)
        || CurrentPath.Equals("/", StringComparison.OrdinalIgnoreCase);
    public string CurrentUserAvatarUrl => !string.IsNullOrEmpty(CommerceSessionState.CurrentUser?.AvatarUrl) ? CommerceSessionState.CurrentUser.AvatarUrl : AppEnvironment.DefaultAvatarUrl;
    public string CurrentUserInitials => !string.IsNullOrWhiteSpace(CommerceSessionState.CurrentUser?.Name) ? CommerceSessionState.CurrentUser.Name[0].ToString().ToUpperInvariant() : "HC";
    public string ThemeToggleText => (Application.Current?.UserAppTheme == AppTheme.Dark || (Application.Current?.UserAppTheme == AppTheme.Unspecified && Application.Current?.RequestedTheme == AppTheme.Dark)) ? "☀️" : "🌙";
    public bool ShowAdvert =>
        !CurrentPath.StartsWith("/stock", StringComparison.OrdinalIgnoreCase)
        && !CurrentPath.StartsWith("/sales", StringComparison.OrdinalIgnoreCase)
        && !CurrentPath.StartsWith("/count", StringComparison.OrdinalIgnoreCase)
        && !CurrentPath.StartsWith("/expenses", StringComparison.OrdinalIgnoreCase);

    public ObservableCollection<CommerceCartItem> CartItems => CommerceCartState.Shared.Items;
    public ImageSource CartIcon => GetNavigationIcon("/cart");
    public string CartButtonText => IsCompactLayout
        ? $"🛒 {CommerceCartState.Shared?.ItemCount ?? 0}"
        : $"Cart ({CommerceCartState.Shared?.ItemCount ?? 0})";
    public string CartCountBadgeText
    {
        get
        {
            var count = CommerceCartState.Shared?.ItemCount ?? 0;
            return count > 9 ? "9+" : count.ToString(CultureInfo.InvariantCulture);
        }
    }
    public string CartTotalText => CommerceCartState.Shared?.TotalText ?? "₦0";
    public bool HasCartItems => CommerceCartState.Shared.Items is { Count: > 0 };
    public bool IsCartEmpty => !HasCartItems;

    public ICommand OpenCartCommand { get; }
    public ICommand CloseCartCommand { get; }
    public ICommand OpenDrawerCommand { get; }
    public ICommand CloseDrawerCommand { get; }
    public ICommand OpenMobileSearchCommand { get; }
    public ICommand CloseMobileSearchCommand { get; }
    public ICommand RemoveCartItemCommand { get; }
    public ICommand CheckoutCommand { get; }
    public ICommand HomeCommand { get; }
    public ICommand ToggleThemeCommand { get; }
    public ICommand LoginCommand { get; }
    public ICommand SignupCommand { get; }
    public ICommand SignOutCommand { get; }
    public ICommand AccountCommand { get; }
    public ICommand ChatCommand { get; }
    public ICommand SaveProductEditCommand { get; }
    public ObservableCollection<UtilityNavigationItem> DesktopNavItems { get; }
    public ObservableCollection<UtilityNavigationItem> SideNavigationItems { get; }

    public event Action<object?, string>? NavigationRequested;
    public event Action<object?, DiscoveryCategory>? CategorySelected;
    public event Action<object?, Exception>? NavigationFailed;
    public event Action<object?, Exception>? RequestFailed;

    private async void OnLoaded(object? sender, EventArgs args)
    {
        ProductCard.EditRequested -= OnProductEditRequested;
        ProductCard.EditRequested += OnProductEditRequested;
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnRequestedThemeChanged;
            app.RequestedThemeChanged += OnRequestedThemeChanged;
        }
        UpdateChromeContext();
        if (!_navigationEventsSubscribed)
        {
            CommerceSessionState.CurrentUserChanged += OnCurrentUserChanged;
            _navigationEventsSubscribed = true;
        }

        UpdateNavigationItems();
        var shouldCheckRemoteSession = !_sessionChecked && !CommerceSessionState.HasCheckedSession;
        if (shouldCheckRemoteSession)
        {
            _sessionChecked = true;
            try
            {
                var signedInUser = await UtilityApi.GetSignedInUserAsync(ApiBaseUrl);
                if (signedInUser is not null)
                    CommerceSessionState.CurrentUser = signedInUser;
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
            {
                // Keep the local default staff identity available if the service is offline.
#if !WINDOWS
                CommerceSessionState.CurrentUser = null;
#endif
            }
        }
        else
        {
            _sessionChecked = true;
#if WINDOWS
            if (DesktopSessionDefaults.Enabled
                && CommerceSessionState.CurrentUser?.Id == DesktopSessionDefaults.CreateStaffUser().Id)
                _ = DesktopSyncDatabase.SetUserAsync(CommerceSessionState.CurrentUser.Id);
#endif
        }
        UpdateNavigationItems();
        NotifyUserStateChanged();
    }

    private void OnUnloaded(object? sender, EventArgs args)
    {
        ProductCard.EditRequested -= OnProductEditRequested;
        if (Application.Current is { } app)
            app.RequestedThemeChanged -= OnRequestedThemeChanged;
        if (!_navigationEventsSubscribed)
            return;
        CommerceSessionState.CurrentUserChanged -= OnCurrentUserChanged;
        _navigationEventsSubscribed = false;
    }

    private void OnProductEditRequested(ProductCard card)
    {
        if (!IsAdminUser || card.Product is null)
            return;

        _editingProductCard = card;
        _editingProductApiBaseUrl = card.ApiBaseUrl;
        EditProductName = card.Product.Name;
        EditProductDescription = card.Product.Description ?? string.Empty;
        EditProductPrice = card.Product.Price.ToString(CultureInfo.InvariantCulture);
        IsProductEditOpen = true;
    }

    private bool CanSaveProductEdit() =>
        IsAdminUser && _editingProductCard?.Product is not null && !IsSavingProductEdit;

    private async Task SaveProductEditAsync()
    {
        var product = _editingProductCard?.Product;
        if (!IsAdminUser || product is null || IsSavingProductEdit)
            return;
        if (string.IsNullOrWhiteSpace(_editingProductApiBaseUrl))
        {
            ShowNotification("Product update failed", "The API address is not configured.");
            return;
        }
        if (string.IsNullOrWhiteSpace(EditProductName))
        {
            ShowNotification("Product update failed", "Product name is required.");
            return;
        }
        if (!double.TryParse(EditProductPrice, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) || price < 0)
        {
            ShowNotification("Product update failed", "Enter a valid product price.");
            return;
        }

        IsSavingProductEdit = true;
        (SaveProductEditCommand as Command)?.ChangeCanExecute();
        try
        {
            using var response = await UtilityApi.SendAsync(
                HttpMethod.Put,
                UtilityApi.CreateUri(_editingProductApiBaseUrl, $"api/dbhandler?model=product&id={Uri.EscapeDataString(product.Id)}"),
                new
                {
                    name = EditProductName.Trim(),
                    description = EditProductDescription,
                    price
                });
            product.Name = EditProductName.Trim();
            product.Description = EditProductDescription;
            product.Price = price;
            _editingProductCard?.RefreshProductDisplay();
            IsProductEditOpen = false;
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or TaskCanceledException)
        {
            ShowNotification("Product update failed", exception.Message);
        }
        finally
        {
            IsSavingProductEdit = false;
            (SaveProductEditCommand as Command)?.ChangeCanExecute();
        }
    }

    private void OnCurrentUserChanged() =>
        MainThread.BeginInvokeOnMainThread(() =>
        {
            UpdateNavigationItems();
            NotifyUserStateChanged();
        });

    private void OpenMobileSearch()
    {
        IsDrawerOpen = false;
        IsMobileSearchOpen = true;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(100), MobileHeaderSearch.FocusSearchInput);
    }

    private static bool CanShowHeaderSearch(string path)
    {
        var route = path.Split('?', '#')[0];
        var isSearchPage = route == "/"
            || route.Equals("/home", StringComparison.OrdinalIgnoreCase)
            || route.Equals("/store", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/store/", StringComparison.OrdinalIgnoreCase)
            || route.Equals("/products", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/products/", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/supermarket", StringComparison.OrdinalIgnoreCase);
        var isInventoryPage = route.StartsWith("/inventory/", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/stock", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/sales", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/multisales", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/count", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/expenses", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/vitals", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("/staff", StringComparison.OrdinalIgnoreCase);
        return isSearchPage && !isInventoryPage;
    }

    private void NotifyUserStateChanged()
    {
        OnPropertyChanged(nameof(IsAdminUser));
        OnPropertyChanged(nameof(IsUserSignedIn));
        OnPropertyChanged(nameof(IsUserSignedOut));
        OnPropertyChanged(nameof(CurrentUserName));
        OnPropertyChanged(nameof(CurrentUserRole));
        OnPropertyChanged(nameof(CurrentUserId));
        OnPropertyChanged(nameof(IsDesktopDefaultStaffAccount));
        OnPropertyChanged(nameof(CurrentUserAvatarUrl));
        OnPropertyChanged(nameof(CurrentUserInitials));
        OnPropertyChanged(nameof(ThemeToggleText));
    }

    private void UpdateDrawerState(bool isOpen)
    {
        if (DrawerOverlay is not null)
        {
            DrawerOverlay.IsVisible = isOpen;
            DrawerOverlay.InputTransparent = !isOpen;
        }
    }

    private void UpdateCartDialogState(bool isOpen)
    {
        if (MobileCartDrawer is null || DesktopCartSheet is null)
            return;

        var isMobile = IsMobileSearchLayout;
        if (isOpen && _headerCartScrollView is not null)
        {
            if (isMobile)
            {
                if (!ReferenceEquals(MobileCartDrawer.BodyContent, _headerCartScrollView))
                {
                    DesktopCartSheet.BodyContent = null;
                    MobileCartDrawer.BodyContent = _headerCartScrollView;
                }
                if (Height > 0)
                    MobileCartDrawer.DrawerHeight = Math.Max(320, Math.Min(Height - 8, 760));
            }
            else if (!ReferenceEquals(DesktopCartSheet.BodyContent, _headerCartScrollView))
            {
                MobileCartDrawer.BodyContent = null;
                DesktopCartSheet.BodyContent = _headerCartScrollView;
            }
        }

        MobileCartDrawer.IsOpen = isOpen && isMobile;
        DesktopCartSheet.IsOpen = isOpen && !isMobile;
    }

    private void UpdateChromeContext()
    {
        PageNav.CurrentPath = CurrentPath;
        PageNavbar.SearchContent = HeaderSearch;
        PageNavbar.IsSearchVisible = ShowDesktopHeaderSearch;
        UpdateItemsActiveState();
        OnPropertyChanged(nameof(ShowMobileSearchButton));
        OnPropertyChanged(nameof(ShowDesktopHeaderSearch));
        OnPropertyChanged(nameof(ShowAdvert));
        if (_pageFooter is not null)
            _pageFooter.CurrentPath = CurrentPath;
    }

    private void AttachPageChromeToScroll()
    {
        if (_pageChromeAttached || _pageFooter is null)
            return;

        if (!AttachFooterToPage)
        {
            _pageChromeAttached = true;
            return;
        }

        if (PageContent is null)
            return;

        var scrollView = FindScrollView(PageContent);
        if (scrollView is not null)
        {
            var existingContent = scrollView.Content;
            scrollView.Content = null;
            _pageContentHost = new ContentView
            {
                Content = existingContent,
                VerticalOptions = LayoutOptions.Fill,
                HorizontalOptions = IsFullBleedContent ? LayoutOptions.Fill : LayoutOptions.Center,
                MaximumWidthRequest = IsFullBleedContent ? double.PositiveInfinity : 1440,
                WidthRequest = IsFullBleedContent || Width <= 0 ? -1 : Math.Min(Width, 1440)
            };
            _pageContentWithFooter = new Grid
            {
                RowDefinitions =
                {
                    new RowDefinition(GridLength.Star),
                    new RowDefinition(GridLength.Auto)
                },
                MinimumHeightRequest = Math.Max(0, PageContentPresenter.Height),
                HorizontalOptions = LayoutOptions.Fill
            };
            _pageContentWithFooter.Children.Add(_pageContentHost);
            Grid.SetRow(_pageFooter, 1);
            _pageContentWithFooter.Children.Add(_pageFooter);
            scrollView.Content = _pageContentWithFooter;
            scrollView.VerticalScrollBarVisibility = ScrollBarVisibility.Default;
            UpdateFooterContentMinimumHeight();
            UpdatePageContentWidth();
        }
        else if (FindCollectionView(PageContent)?.Footer is Layout footerLayout
                 && !footerLayout.Children.Contains(_pageFooter))
        {
            footerLayout.Children.Add(_pageFooter);
        }

        _pageChromeAttached = true;
    }

    private void DetachPageChrome(View? previousContent)
    {
        if (_pageFooter is not null && _pageFooter.Parent is Layout parent)
            parent.Children.Remove(_pageFooter);

        if (_pageContentWithFooter is not null && _pageContentHost is not null
            && FindScrollView(previousContent) is { } scroll
            && ReferenceEquals(scroll.Content, _pageContentWithFooter))
        {
            var content = _pageContentHost.Content;
            scroll.Content = null;
            _pageContentHost.Content = null;
            scroll.Content = content;
        }
        _pageContentHost = null;
        _pageContentWithFooter = null;
        _pageChromeAttached = false;
    }

    private static ScrollView? FindScrollView(View? view)
    {
        if (view is ScrollView scrollView)
            return scrollView;
        if (view is ContentView contentView)
            return FindScrollView(contentView.Content);
        if (view is Border border)
            return FindScrollView(border.Content);
        if (view is Layout layout)
        {
            foreach (var child in layout.Children)
            {
                var result = FindScrollView(child as View);
                if (result is not null)
                    return result;
            }
        }
        return null;
    }

    private static CollectionView? FindCollectionView(View? view)
    {
        if (view is CollectionView collectionView)
            return collectionView;
        if (view is ContentView contentView)
            return FindCollectionView(contentView.Content);
        if (view is Border border)
            return FindCollectionView(border.Content);
        if (view is Layout layout)
        {
            foreach (var child in layout.Children)
            {
                var result = FindCollectionView(child as View);
                if (result is not null)
                    return result;
            }
        }
        return null;
    }

    private void UpdateNavigationItems()
    {
        var role = CommerceSessionState.CurrentUser?.Role?.Trim().ToLowerInvariant();
        var isAdmin = role == "admin";
        var hasInventoryAccess = isAdmin || role == "staff";
        var isSignedIn = CommerceSessionState.CurrentUser is not null;
        var signature = $"{isAdmin}|{hasInventoryAccess}|{isSignedIn}";
        if (string.Equals(_navigationSignature, signature, StringComparison.Ordinal))
            return;

        var desktopItems = (BatchObservableCollection<UtilityNavigationItem>)DesktopNavItems;
        var sideItems = (BatchObservableCollection<UtilityNavigationItem>)SideNavigationItems;
        desktopItems.BeginUpdate();
        sideItems.BeginUpdate();
        try
        {
            DesktopNavItems.Clear();
            SideNavigationItems.Clear();
            AddDesktopNavigation("/home", "Home", "⌂");
            AddSideNavigation("/home", "Home", "🏠");

            if (hasInventoryAccess)
            {
                AddDesktopInventoryNavigation();
                AddDesktopGeneralNavigation();
                if (isAdmin)
                {
                    AddDesktopNavigation("/admin", "Administration", "⚙");
                    AddDesktopNavigation("/admin/analytics", "Store analytics", "▦");
                    AddDesktopNavigation("/sheet", "Data sheet", "▧");
                }
                AddDesktopGeneralSecondaryNavigation();
            }
            else
            {
                AddDesktopGeneralNavigation(includeSecondary: true);
#if WINDOWS
                AddDesktopNavigation("/sync", "Database sync", "⟳");
#endif
            }

            if (hasInventoryAccess)
            {
                AddSideNavigation("/stock", "Stock", "▦");
                AddSideNavigation("/sales", "Sales", "$");
                AddSideNavigation("/count", "Stock count", "☷");
                AddSideNavigation("/stock/products", "Inventory products", "◇");
                AddSideNavigation("/expenses", "Expenses", "◉");
                AddSideNavigation("/vitals", "Blood pressure tracker", "♡");
                AddSideNavigation("/staff", "Register customer", "♙");
                AddSideNavigation("/sales/all", "All sales", "▤");
                AddSideNavigation("/inventory/analytics", "Inventory analytics", "▥");
                AddSideNavigation("/stock/all", "All stock", "▤");
#if WINDOWS
                AddSideNavigation("/sync", "Database sync", "🔄");
#endif
            }

            AddSideNavigation("/store", "Store", "🏪");
            AddSideNavigation("/products", "Products", "💊");
            AddSideNavigation("/blog", "Clinical insights", "🩺");
            AddSideNavigation("/cart", "Cart", "🛒");
            AddSideNavigation("/contact", "Contact", "💬");
            AddSideNavigation("/account", "My account", "👤");
            AddSideNavigation("/settings", "Settings", "⚙");
            AddSideNavigation("/about", "About", "ℹ️");
            AddSideNavigation("/help", "Help", "❓");
            AddSideNavigation("/privacy", "Privacy", "🔒");
            AddSideNavigation("/terms", "Terms", "📄");

            if (isAdmin)
            {
                AddSideNavigation("/admin", "Administration", "⚙️");
                AddSideNavigation("/admin/analytics", "Store analytics", "📊");
                AddSideNavigation("/sheet", "Data sheet", "📑");
            }
        }
        finally
        {
            try
            {
                sideItems.EndUpdate();
            }
            finally
            {
                desktopItems.EndUpdate();
            }
        }
        UpdateItemsActiveState();
        UpdateNavigationIconSources();
        _navigationSignature = signature;
    }

    private void AddDesktopNavigation(string route, string title, string icon = "•") =>
        DesktopNavItems.Add(CreateNavigationItem(route, title, icon));

    private void AddDesktopGeneralNavigation(bool includeSecondary = false)
    {
        AddDesktopNavigation("/store", "Store", "▤");
        AddDesktopNavigation("/about", "About", "ⓘ");
        AddDesktopNavigation("/contact", "Contact", "✆");
        AddDesktopNavigation("/blog", "Blog", "▤");
        AddDesktopNavigation("/account", "Account", "●");
        AddDesktopNavigation("/settings", "Settings", "⚙");
        if (!includeSecondary)
            return;

        AddDesktopGeneralSecondaryNavigation();
    }

    private void AddDesktopGeneralSecondaryNavigation()
    {
        AddDesktopNavigation("/products", "Products", "◇");
        AddDesktopNavigation("/cart", "Cart", "🛒");
        AddDesktopNavigation("/help", "Help", "❓");
        AddDesktopNavigation("/privacy", "Privacy", "🔒");
        AddDesktopNavigation("/terms", "Terms", "📄");
    }

    private void AddDesktopInventoryNavigation()
    {
        AddDesktopNavigation("/stock", "Stock", "▦");
        AddDesktopNavigation("/sales", "Sales", "$");
        AddDesktopNavigation("/count", "Count", "☷");
        AddDesktopNavigation("/stock/products", "Inventory products", "◇");
        AddDesktopNavigation("/vitals", "Vitals", "♡");
        AddDesktopNavigation("/expenses", "Expenses", "◉");
        AddDesktopNavigation("/staff", "Register customer", "♙");
        AddDesktopNavigation("/sales/all", "All sales", "▤");
        AddDesktopNavigation("/inventory/analytics", "Inventory analytics", "▥");
        AddDesktopNavigation("/stock/all", "All stock", "▤");
#if WINDOWS
        AddDesktopNavigation("/sync", "Database sync", "⟳");
#endif
    }

    private void AddSideNavigation(string route, string title, string icon = "•") =>
        SideNavigationItems.Add(CreateNavigationItem(route, title, icon));

    private void UpdateItemsActiveState()
    {
        foreach (var item in DesktopNavItems)
            item.IsActive = NavigationUtility.IsActiveRoute(CurrentPath, item.Route);
        foreach (var item in SideNavigationItems)
            item.IsActive = NavigationUtility.IsActiveRoute(CurrentPath, item.Route);
        PageNav?.UpdateActiveStates();
    }

    private UtilityNavigationItem CreateNavigationItem(string route, string title, string icon = "")
    {
        var item = new UtilityNavigationItem
        {
            Name = title,
            Title = title,
            Route = route,
            Icon = icon,
            NavIcon = GetNavigationIcon(route),
            IsActive = NavigationUtility.IsActiveRoute(CurrentPath, route),
            Command = new Command(async () =>
            {
                IsDrawerOpen = false;
                await NavigateToAsync(route);
            })
        };
        if (route == "/account" && PageNotifications?.HasUnread == true)
            item.NotificationBadgeText = PageNotifications.UnreadBadgeText;
        return item;
    }

    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs args) =>
        UpdateNavigationIconSources();

    private void UpdateNavigationIconSources()
    {
        foreach (var item in DesktopNavItems.Concat(SideNavigationItems))
            item.NavIcon = GetNavigationIcon(item.Route);
        PageNav?.UpdateThemeIcons();
        OnPropertyChanged(nameof(CartIcon));
    }

    private static ImageSource GetNavigationIcon(string route)
    {
        var icon = route switch
        {
            "/home" => "nav_home",
            "/store" => "nav_store",
            "/about" => "nav_about",
            "/contact" => "nav_contact",
            "/blog" => "nav_blog",
            "/account" => "nav_account",
            "/cart" => "nav_cart",
            "/settings" => "nav_settings",
            "/products" or "/stock" or "/stock/products" => "nav_products",
            "/sales" or "/sales/all" => "nav_sales",
            "/count" => "nav_count",
            "/expenses" => "nav_expenses",
            "/inventory/analytics" or "/admin/analytics" => "nav_analytics",
            "/sync" => "nav_sync",
            _ => "nav_more"
        };
        var isDark = Application.Current is { } app
            && (app.UserAppTheme == AppTheme.Dark
                || (app.UserAppTheme == AppTheme.Unspecified && app.RequestedTheme == AppTheme.Dark));
        return NavigationIconSource.Get(isDark ? $"{icon}_dark" : icon);
    }

    public async Task NavigateToAsync(string path)
    {
        IsDrawerOpen = false;

        if (path.IndexOf(':') > 0 && Uri.TryCreate(path, UriKind.Absolute, out var uri))
        {
            if (uri.Scheme is not ("http" or "https" or "mailto"))
            {
                var exception = new InvalidOperationException($"Navigation to the '{uri.Scheme}' URI scheme is not supported.");
                NavigationFailed?.Invoke(this, exception);
                return;
            }

            try
            {
                await Launcher.Default.OpenAsync(uri);
            }
            catch (Exception exception) when (exception is InvalidOperationException or FeatureNotSupportedException or UriFormatException)
            {
                NavigationFailed?.Invoke(this, exception);
            }
            return;
        }

        var separator = path.IndexOf('?');
        var route = (separator >= 0 ? path[..separator] : path).Trim('/');
        var query = separator >= 0 ? path[(separator + 1)..] : string.Empty;
        NavigationRequested?.Invoke(this, path);

#if WINDOWS
        if (route.Equals("sync", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateShellAsync("sync");
            return;
        }
#endif

        if (route.Length == 0 || route.Equals("home", StringComparison.OrdinalIgnoreCase))
        {
            if (AppShell.Current?.CurrentRoute.Equals("home", StringComparison.OrdinalIgnoreCase) == true)
            {
                var sv = FindScrollView(PageContent);
                if (sv is not null)
                    await sv.ScrollToAsync(0, 0, true);
                return;
            }
            await NavigateShellAsync("//home");
            return;
        }

        if (route.Equals("store", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateShellAsync(string.IsNullOrWhiteSpace(query) ? "store" : $"store?{query}");
            return;
        }

        if (route.Equals("products", StringComparison.OrdinalIgnoreCase))
        {
            // The native store is the shared product catalogue and search experience.
            await NavigateShellAsync(string.IsNullOrWhiteSpace(query) ? "store" : $"store?{query}");
            return;
        }

        if (route.StartsWith("store/", StringComparison.OrdinalIgnoreCase))
        {
            var productId = route["store/".Length..];
            await NavigateShellAsync($"product?id={Uri.EscapeDataString(Uri.UnescapeDataString(productId))}");
            return;
        }

        if (route.Equals("account", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateShellAsync("account");
            return;
        }

        if (route.Equals("settings", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateShellAsync("settings");
            return;
        }

        if (route.Equals("admin", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateManagementPageAsync("admin", string.Empty, query);
            return;
        }

        if (route.Equals("admin/analytics", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateManagementPageAsync("analytics", string.Empty, query);
            return;
        }

        if (route.Equals("inventory/analytics", StringComparison.OrdinalIgnoreCase))
        {
            var analyticsQuery = string.IsNullOrWhiteSpace(query) ? "mode=inventory" : $"{query}&mode=inventory";
            await NavigateManagementPageAsync("analytics", string.Empty, analyticsQuery);
            return;
        }

        if (route.Equals("inventory", StringComparison.OrdinalIgnoreCase))
        {
            var analyticsQuery = string.IsNullOrWhiteSpace(query) ? "mode=inventory" : $"{query}&mode=inventory";
            await NavigateManagementPageAsync("analytics", string.Empty, analyticsQuery);
            return;
        }

        if (route.Equals("login", StringComparison.OrdinalIgnoreCase)
            || route.Equals("signup", StringComparison.OrdinalIgnoreCase)
            || route.Equals("staff", StringComparison.OrdinalIgnoreCase)
            || route.Equals("vitals", StringComparison.OrdinalIgnoreCase)
            || route.Equals("sheet", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateManagementPageAsync(route, string.Empty, query);
            return;
        }

        if (route.Equals("about", StringComparison.OrdinalIgnoreCase)
            || route.Equals("help", StringComparison.OrdinalIgnoreCase)
            || route.Equals("lunch", StringComparison.OrdinalIgnoreCase)
            || route.Equals("privacy", StringComparison.OrdinalIgnoreCase)
            || route.Equals("terms", StringComparison.OrdinalIgnoreCase)
            || route.Equals("myui", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateManagementPageAsync(route, string.Empty, query);
            return;
        }

        if (route.Equals("blog", StringComparison.OrdinalIgnoreCase)
            || route.Equals("cart", StringComparison.OrdinalIgnoreCase)
            || route.Equals("contact", StringComparison.OrdinalIgnoreCase))
        {
            await NavigateManagementPageAsync(route, string.Empty, query);
            return;
        }

        if (route.Equals("count", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("count/", StringComparison.OrdinalIgnoreCase))
        {
            var subPath = route.Length > "count".Length ? route["count/".Length..] : string.Empty;
            await NavigateManagementPageAsync("count", subPath, query);
            return;
        }

        if (route.Equals("expenses", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("expenses/", StringComparison.OrdinalIgnoreCase))
        {
            var subPath = route.Length > "expenses".Length ? route["expenses/".Length..] : string.Empty;
            await NavigateManagementPageAsync("expenses", subPath, query);
            return;
        }

        if (route.Equals("sales", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("sales/", StringComparison.OrdinalIgnoreCase))
        {
            var subPath = route.Length > "sales".Length ? route["sales/".Length..] : string.Empty;
            await NavigateManagementPageAsync("sales", subPath, query);
            return;
        }

        if (route.Equals("stock", StringComparison.OrdinalIgnoreCase)
            || route.StartsWith("stock/", StringComparison.OrdinalIgnoreCase))
        {
            var subPath = route.Length > "stock".Length ? route["stock/".Length..] : string.Empty;
            await NavigateManagementPageAsync("stock", subPath, query);
            return;
        }

        if (route.StartsWith("products/", StringComparison.OrdinalIgnoreCase))
        {
            var productId = route["products/".Length..];
            await NavigateShellAsync($"product?id={Uri.EscapeDataString(Uri.UnescapeDataString(productId))}");
            return;
        }

        try
        {
            if (string.IsNullOrWhiteSpace(ApiBaseUrl))
                throw new InvalidOperationException("Set ApiBaseUrl before opening a web page.");
            var baseUri = UtilityApi.CreateUri(ApiBaseUrl, string.Empty);
            var pageUri = new Uri(baseUri, path.TrimStart('/'));
            await Launcher.Default.OpenAsync(pageUri);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or UriFormatException or FeatureNotSupportedException)
        {
            NavigationFailed?.Invoke(this, exception);
        }
    }

    private async Task NavigateShellAsync(string route)
    {
        try
        {
            if (AppShell.Current is null)
                throw new InvalidOperationException("App navigation is unavailable.");
            var absoluteRoute = route.StartsWith("//", StringComparison.Ordinal)
                ? route
                : $"//{route.TrimStart('/')}";
            await AppShell.Current.NavigateAsync(absoluteRoute);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            NavigationFailed?.Invoke(this, exception);
        }
    }

    private async Task NavigateManagementPageAsync(string shellRoute, string subPath, string query)
    {
        var parameters = new List<string>();
        if (!string.IsNullOrWhiteSpace(subPath))
            parameters.Add($"path={Uri.EscapeDataString(Uri.UnescapeDataString(subPath))}");
        if (!string.IsNullOrWhiteSpace(query))
            parameters.Add(query);
        await NavigateShellAsync(parameters.Count == 0 ? shellRoute : $"{shellRoute}?{string.Join("&", parameters)}");
    }
}
