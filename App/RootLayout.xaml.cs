using System.Collections.ObjectModel;
using System.ComponentModel;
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
        BindableProperty.Create(nameof(IsFullBleedContent), typeof(bool), typeof(RootLayout), false);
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

    private bool _navigationEventsSubscribed;
    private bool _pageChromeAttached;
    private bool _sessionChecked;
    private Footer? _pageFooter;

    public RootLayout()
    {
        DesktopNavItems = [];
        SideNavigationItems = [];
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
        SignOutCommand = new Command(async () =>
        {
            CommerceSessionState.CurrentUser = null;
            try
            {
                await UtilityApi.SignOutAsync(ApiBaseUrl);
            }
            catch
            {
            }
            UpdateNavigationItems();
            NotifyUserStateChanged();
        });

        InitializeComponent();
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
        DrawerSearch.ProductSelected += async (_, product) =>
        {
            IsDrawerOpen = false;
            await NavigateToAsync($"/products/{Uri.EscapeDataString(product.Id)}");
        };
        PageNotifications.NavigationRequested += async (_, path) => await NavigateToAsync(path);
        _pageFooter.NavigationRequested += async (_, path) => await NavigateToAsync(path);
        _pageFooter.CategorySelected += (_, category) => CategorySelected?.Invoke(this, category);
        _pageFooter.RequestFailed += (_, exception) => RequestFailed?.Invoke(this, exception);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width > 0)
        {
            var compact = width < 1024;
            if (IsCompactLayout != compact)
                IsCompactLayout = compact;
        }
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
    public ObservableCollection<UtilityNavigationItem> DesktopNavItems { get; }
    public ObservableCollection<UtilityNavigationItem> SideNavigationItems { get; }

    public event Action<object?, string>? NavigationRequested;
    public event Action<object?, DiscoveryCategory>? CategorySelected;
    public event Action<object?, Exception>? NavigationFailed;
    public event Action<object?, Exception>? RequestFailed;

    private async void OnLoaded(object? sender, EventArgs args)
    {
        AttachPageChromeToScroll();
        UpdateChromeContext();
        if (!_navigationEventsSubscribed)
        {
            CommerceSessionState.CurrentUserChanged += OnCurrentUserChanged;
            _navigationEventsSubscribed = true;
        }

        UpdateNavigationItems();
        if (!_sessionChecked)
        {
            _sessionChecked = true;
            try
            {
                CommerceSessionState.CurrentUser = await UtilityApi.GetSignedInUserAsync(ApiBaseUrl);
            }
            catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
            {
                CommerceSessionState.CurrentUser = null;
            }
        }
        NotifyUserStateChanged();
    }

    private void OnUnloaded(object? sender, EventArgs args)
    {
        if (!_navigationEventsSubscribed)
            return;
        CommerceSessionState.CurrentUserChanged -= OnCurrentUserChanged;
        _navigationEventsSubscribed = false;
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
        DesktopNavItems.Clear();
        SideNavigationItems.Clear();

        var role = CommerceSessionState.CurrentUser?.Role?.Trim().ToLowerInvariant();
        var isAdmin = role == "admin";
        var hasInventoryAccess = isAdmin || role == "staff";
        var isInventoryPage = CurrentPath.StartsWith("/stock", StringComparison.OrdinalIgnoreCase)
            || CurrentPath.StartsWith("/sales", StringComparison.OrdinalIgnoreCase)
            || CurrentPath.StartsWith("/count", StringComparison.OrdinalIgnoreCase)
            || CurrentPath.StartsWith("/expenses", StringComparison.OrdinalIgnoreCase)
            || CurrentPath.StartsWith("/vitals", StringComparison.OrdinalIgnoreCase)
            || CurrentPath.StartsWith("/staff", StringComparison.OrdinalIgnoreCase)
            || CurrentPath.StartsWith("/inventory", StringComparison.OrdinalIgnoreCase)
            || CurrentPath.StartsWith("/sync", StringComparison.OrdinalIgnoreCase);

        if (isInventoryPage && hasInventoryAccess)
        {
            // Desktop top nav in inventory mode
            AddDesktopNavigation("/stock", "Stock");
            AddDesktopNavigation("/sales", "Sales");
            AddDesktopNavigation("/count", "Count");
            AddDesktopNavigation("/stock/products", "Products");
            AddDesktopNavigation("/expenses", "Expenses");
            AddDesktopNavigation("/inventory/analytics", "Analytics");
#if WINDOWS
            AddDesktopNavigation("/sync", "Database sync");
#endif

            // Drawer in inventory mode
            AddSideNavigation("/stock", "Stock", "📦");
            AddSideNavigation("/sales", "Sales", "💳");
            AddSideNavigation("/count", "Stock count", "📋");
            AddSideNavigation("/stock/products", "Products", "🏷️");
            AddSideNavigation("/stock/count", "Stock count entry", "📝");
            AddSideNavigation("/stock/count/all", "Stock count history", "📚");
            AddSideNavigation("/expenses", "Expenses", "💵");
            AddSideNavigation("/contact", "Contact / support", "💬");
            AddSideNavigation("/vitals", "Vitals", "❤️");
            AddSideNavigation("/staff", "Register a customer", "👥");
            AddSideNavigation("/sales/all", "All sales", "🧾");
            AddSideNavigation("/stock/all", "All stock", "📦");
            AddSideNavigation("/count/all", "Count history", "📚");
            AddSideNavigation("/inventory/analytics", "Inventory analytics", "📈");
            AddSideNavigation("/home", "Home", "🏠");
            AddSideNavigation("/account", "My account", "👤");
#if WINDOWS
            AddSideNavigation("/sync", "Database sync", "🔄");
#endif
            if (isAdmin)
            {
                AddSideNavigation("/admin", "Administration", "⚙️");
                AddSideNavigation("/admin/analytics", "Store analytics", "📊");
                AddSideNavigation("/sheet", "Data sheet", "📑");
            }
            UpdateItemsActiveState();
            return;
        }

        // Desktop top nav (6 primary links mirroring web app)
        AddDesktopNavigation("/home", "Home");
        AddDesktopNavigation("/store", "Store");
        AddDesktopNavigation("/about", "About");
        AddDesktopNavigation("/contact", "Contact");
        AddDesktopNavigation("/blog", "Blog");
        AddDesktopNavigation("/account", "Account");
#if WINDOWS
        AddDesktopNavigation("/sync", "Database sync");
#endif

        // Mobile drawer (complete list)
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

        if (CommerceSessionState.CurrentUser is null)
        {
            AddSideNavigation("/login", "Sign in", "🔑");
            AddSideNavigation("/signup", "Create account", "✨");
        }

        if (hasInventoryAccess)
        {
            AddSideNavigation("/stock", "Stock", "📦");
            AddSideNavigation("/sales", "Sales", "💳");
            AddSideNavigation("/count", "Stock count", "📋");
            AddSideNavigation("/stock/count", "Stock count entry", "📝");
            AddSideNavigation("/count/all", "Count history", "📚");
            AddSideNavigation("/expenses", "Expenses", "💵");
            AddSideNavigation("/vitals", "Vitals", "❤️");
            AddSideNavigation("/staff", "Register a customer", "👥");
            AddSideNavigation("/sales/all", "All sales", "🧾");
            AddSideNavigation("/stock/products", "Products", "🏷️");
            AddSideNavigation("/stock/all", "All stock", "📦");
            AddSideNavigation("/stock/count/all", "Stock count history", "📚");
            AddSideNavigation("/inventory", "Inventory dashboard", "📊");
            AddSideNavigation("/inventory/analytics", "Inventory analytics", "📈");
        }
        if (isAdmin)
        {
            AddSideNavigation("/admin", "Administration", "⚙️");
            AddSideNavigation("/admin/analytics", "Store analytics", "📊");
            AddSideNavigation("/sheet", "Data sheet", "📑");
        }
        UpdateItemsActiveState();
    }

    private void AddDesktopNavigation(string route, string title) =>
        DesktopNavItems.Add(CreateNavigationItem(route, title));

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
            await Shell.Current.GoToAsync(absoluteRoute);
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
