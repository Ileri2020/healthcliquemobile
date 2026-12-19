using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Windows.Input;
using EEE.Components.Utility;
using Microsoft.Maui.ApplicationModel;

namespace EEE.ClientApp;

[ContentProperty(nameof(PageContent))]
public partial class RootLayout : ContentView
{
    public static readonly BindableProperty PageContentProperty =
        BindableProperty.Create(nameof(PageContent), typeof(View), typeof(RootLayout));
    public static readonly BindableProperty IsFullBleedContentProperty =
        BindableProperty.Create(nameof(IsFullBleedContent), typeof(bool), typeof(RootLayout), false,
            propertyChanged: (bindable, oldValue, newValue) =>
            {
                if (bindable is RootLayout layout)
                    layout.UpdatePageContentWidth();
            });
    public static readonly BindableProperty ApiBaseUrlProperty =
        BindableProperty.Create(nameof(ApiBaseUrl), typeof(string), typeof(RootLayout), "https://healthcliquecare.com/");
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
    private bool _notificationErrorShown;
    private string? _navigationSignature;
    private Footer? _pageFooter;
    private ProductCard? _editingProductCard;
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
            Application.Current.UserAppTheme = isDark ? AppTheme.Light : AppTheme.Dark;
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
        UpdateCartDialogState(false);
        _pageFooter = new Footer
        {
            ApiBaseUrl = ApiBaseUrl,
            CurrentPath = CurrentPath,
            HorizontalOptions = LayoutOptions.Fill
        };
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
        DrawerSearch.SearchFailed += (_, _) =>
            ShowNotification("Search unavailable", "Search results couldn't be loaded. Please try again.");
        DrawerSearch.ProductSelected += async (_, product) =>
        {
            IsDrawerOpen = false;
            await NavigateToAsync($"/products/{Uri.EscapeDataString(product.Id)}");
        };
        PageNotifications.NavigationRequested += async (_, path) => await NavigateToAsync(path);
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
        if (width > 0)
        {
            UpdatePageContentWidth();
            var compact = width < 1024;
            if (IsCompactLayout != compact)
                IsCompactLayout = compact;
        }
    }

    private void UpdatePageContentWidth()
    {
        if (PageContentPresenter is null || Width <= 0)
            return;

        if (IsFullBleedContent)
        {
            PageContentPresenter.WidthRequest = -1;
            PageContentPresenter.MaximumWidthRequest = double.PositiveInfinity;
            PageContentPresenter.HorizontalOptions = LayoutOptions.Fill;
            return;
        }

        PageContentPresenter.MaximumWidthRequest = 1440;
        PageContentPresenter.WidthRequest = Math.Min(Width, PageContentPresenter.MaximumWidthRequest);
        PageContentPresenter.HorizontalOptions = LayoutOptions.Center;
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
            OnPropertyChanged(nameof(CartTotalText));
            OnPropertyChanged(nameof(HasCartItems));
            OnPropertyChanged(nameof(IsCartEmpty));
        }
    }

    public View? PageContent { get => (View?)GetValue(PageContentProperty); set => SetValue(PageContentProperty, value); }
    public bool IsFullBleedContent { get => (bool)GetValue(IsFullBleedContentProperty); set => SetValue(IsFullBleedContentProperty, value); }
    public string ApiBaseUrl { get => (string)GetValue(ApiBaseUrlProperty); set => SetValue(ApiBaseUrlProperty, value); }
    public string CurrentPath { get => (string)GetValue(CurrentPathProperty); set => SetValue(CurrentPathProperty, value); }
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
    public bool IsHomePage => CurrentPath.Equals("/home", StringComparison.OrdinalIgnoreCase)
        || CurrentPath.Equals("/", StringComparison.OrdinalIgnoreCase);
    public string CurrentUserAvatarUrl => !string.IsNullOrEmpty(CommerceSessionState.CurrentUser?.AvatarUrl) ? CommerceSessionState.CurrentUser.AvatarUrl : "https://res.cloudinary.com/dc5khnuiu/image/upload/v1752627019/uxokaq0djttd7gsslwj9.png";
    public string CurrentUserInitials => !string.IsNullOrWhiteSpace(CommerceSessionState.CurrentUser?.Name) ? CommerceSessionState.CurrentUser.Name[0].ToString().ToUpperInvariant() : "HC";
    public string ThemeToggleText => (Application.Current?.UserAppTheme == AppTheme.Dark || (Application.Current?.UserAppTheme == AppTheme.Unspecified && Application.Current?.RequestedTheme == AppTheme.Dark)) ? "☀️" : "🌙";
    public bool ShowAdvert =>
        !CurrentPath.StartsWith("/stock", StringComparison.OrdinalIgnoreCase)
        && !CurrentPath.StartsWith("/sales", StringComparison.OrdinalIgnoreCase)
        && !CurrentPath.StartsWith("/count", StringComparison.OrdinalIgnoreCase)
        && !CurrentPath.StartsWith("/expenses", StringComparison.OrdinalIgnoreCase);

    public ObservableCollection<CommerceCartItem> CartItems => CommerceCartState.Shared.Items;
    public string CartButtonText => IsCompactLayout
        ? $"🛒 {CommerceCartState.Shared?.ItemCount ?? 0}"
        : $"Cart ({CommerceCartState.Shared?.ItemCount ?? 0})";
    public string CartTotalText => CommerceCartState.Shared?.TotalText ?? "₦0";
    public bool HasCartItems => CommerceCartState.Shared.Items is { Count: > 0 };
    public bool IsCartEmpty => !HasCartItems;

    public ICommand OpenCartCommand { get; }
    public ICommand CloseCartCommand { get; }
    public ICommand OpenDrawerCommand { get; }
    public ICommand CloseDrawerCommand { get; }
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
        AttachPageChromeToScroll();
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
                await CommerceSessionState.GetOrLoadCurrentUserAsync(ApiBaseUrl);
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
            {
                // Keep the local default staff identity available if the service is offline.
#if !WINDOWS
                CommerceSessionState.CurrentUser = null;
#endif
            }
            finally
            {
                CommerceSessionState.MarkSessionChecked();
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
        NotifyUserStateChanged();
    }

    private void OnUnloaded(object? sender, EventArgs args)
    {
        ProductCard.EditRequested -= OnProductEditRequested;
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

    private void NotifyUserStateChanged()
    {
        OnPropertyChanged(nameof(IsAdminUser));
        OnPropertyChanged(nameof(IsUserSignedIn));
        OnPropertyChanged(nameof(IsUserSignedOut));
        OnPropertyChanged(nameof(CurrentUserName));
        OnPropertyChanged(nameof(CurrentUserRole));
        OnPropertyChanged(nameof(CurrentUserId));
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
        if (CartDialog is not null)
        {
            CartDialog.IsOpen = isOpen;
            CartDialog.IsVisible = isOpen;
            CartDialog.InputTransparent = !isOpen;
        }
    }

    private void UpdateChromeContext()
    {
        PageNav.CurrentPath = CurrentPath;
        PageNavbar.SearchContent = HeaderSearch;
        UpdateItemsActiveState();
        OnPropertyChanged(nameof(ShowAdvert));
        if (_pageFooter is not null)
            _pageFooter.CurrentPath = CurrentPath;
    }

    private void AttachPageChromeToScroll()
    {
        if (_pageChromeAttached || _pageFooter is null)
            return;

        var scrollView = FindScrollView(PageContent);
        if (scrollView is not null)
        {
            if (scrollView.Content is Layout layout)
            {
                if (!layout.Children.Contains(_pageFooter))
                    layout.Children.Add(_pageFooter);
            }
            else if (scrollView.Content is null)
            {
                scrollView.Content = _pageFooter;
            }

            scrollView.VerticalScrollBarVisibility = ScrollBarVisibility.Default;
        }
        else if (FindCollectionView(PageContent)?.Footer is Layout footerLayout
                 && !footerLayout.Children.Contains(_pageFooter))
        {
            footerLayout.Children.Add(_pageFooter);
        }

        _pageChromeAttached = true;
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

            if (hasInventoryAccess)
            {
                AddDesktopNavigation("/home", "Home", "⌂");
                AddDesktopNavigation("/store", "Store", "▤");
                AddDesktopNavigation("/about", "About", "ⓘ");
                AddDesktopNavigation("/contact", "Contact", "✆");
                AddDesktopNavigation("/blog", "Blog", "▤");
                AddDesktopNavigation("/account", "Account", "●");
                AddDesktopNavigation("/stock", "Stock", "▦");
                AddDesktopNavigation("/sales", "Sales", "$ ");
                AddDesktopNavigation("/count", "Count", "☷");
                AddDesktopNavigation("/stock/products", "Products", "◇");
                AddDesktopNavigation("/expenses", "Expenses", "◉");
                AddDesktopNavigation("/inventory/analytics", "Analytics", "▥");
#if WINDOWS
                AddDesktopNavigation("/sync", "Database sync", "⟳");
#endif
                if (isAdmin)
                {
                    AddDesktopNavigation("/admin", "Administration", "⚙");
                    AddDesktopNavigation("/admin/analytics", "Store analytics", "▦");
                    AddDesktopNavigation("/sheet", "Data sheet", "▧");
                }
            }
            else
            {
                AddDesktopNavigation("/home", "Home", "⌂");
                AddDesktopNavigation("/store", "Store", "▤");
                AddDesktopNavigation("/about", "About", "ⓘ");
                AddDesktopNavigation("/contact", "Contact", "✆");
                AddDesktopNavigation("/blog", "Blog", "▤");
                AddDesktopNavigation("/account", "Account", "●");
#if WINDOWS
                AddDesktopNavigation("/sync", "Database sync", "⟳");
#endif
            }

            AddSideNavigation("/home", "Home", "🏠");
            AddSideNavigation("/store", "Store", "🏪");
            AddSideNavigation("/products", "Products", "💊");
            AddSideNavigation("/blog", "Clinical insights", "🩺");
            AddSideNavigation("/cart", "Cart", "🛒");
            AddSideNavigation("/contact", "Contact", "💬");
            AddSideNavigation("/account", "My account", "👤");
            AddSideNavigation("/about", "About", "ℹ️");
            AddSideNavigation("/help", "Help", "❓");
            AddSideNavigation("/lunch", "Lunch", "🥗");
            AddSideNavigation("/privacy", "Privacy", "🔒");
            AddSideNavigation("/terms", "Terms", "📄");
            AddSideNavigation("/myui", "UI gallery", "🎨");
#if WINDOWS
            AddSideNavigation("/sync", "Database sync", "🔄");
#endif

            if (!isSignedIn)
            {
                AddSideNavigation("/login", "Sign in", "🔑");
                AddSideNavigation("/signup", "Create account", "✨");
            }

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
        _navigationSignature = signature;
    }

    private void AddDesktopNavigation(string route, string title, string icon = "•") =>
        DesktopNavItems.Add(CreateNavigationItem(route, title, icon));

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

    private UtilityNavigationItem CreateNavigationItem(string route, string title, string icon = "") =>
        new()
        {
            Name = title,
            Title = title,
            Route = route,
            Icon = icon,
            NavIcon = NavigationIconSource.Get(route switch
            {
                "/home" => "nav_home",
                "/store" => "nav_store",
                "/about" => "nav_about",
                "/contact" => "nav_contact",
                "/blog" => "nav_blog",
                "/account" => "nav_account",
                "/products" or "/stock" or "/stock/products" => "nav_products",
                "/sales" => "nav_sales",
                "/count" => "nav_count",
                "/expenses" => "nav_expenses",
                "/inventory/analytics" or "/admin/analytics" => "nav_analytics",
                "/sync" => "nav_sync",
                _ => "nav_more"
            }),
            IsActive = NavigationUtility.IsActiveRoute(CurrentPath, route),
            Command = new Command(async () =>
            {
                IsDrawerOpen = false;
                await NavigateToAsync(route);
            })
        };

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
            if (Shell.Current is not null && Shell.Current.CurrentState?.Location?.OriginalString?.EndsWith("home", StringComparison.OrdinalIgnoreCase) == true)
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
            if (Shell.Current is null)
                throw new InvalidOperationException("Shell navigation is unavailable.");
            var absoluteRoute = route.StartsWith("//", StringComparison.Ordinal)
                ? route
                : $"//{route.TrimStart('/')}";
            await Shell.Current.GoToAsync(new ShellNavigationState(absoluteRoute), animate: false);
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
