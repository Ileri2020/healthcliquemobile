using System.Collections.ObjectModel;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows.Input;

namespace EEE.Components.Utility;

public partial class CommonMedications : DeferredContentView
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<string, string> _featuredIds = [];
    private bool _hasLoaded;
    public static readonly BindableProperty ApiBaseUrlProperty = BindableProperty.Create(nameof(ApiBaseUrl), typeof(string), typeof(CommonMedications), string.Empty, propertyChanged: OnApiBaseUrlChanged);
    public static readonly BindableProperty IsAdminProperty = BindableProperty.Create(nameof(IsAdmin), typeof(bool), typeof(CommonMedications), false, propertyChanged: OnAdminChanged);
    public static readonly BindableProperty IsLoadingProperty = BindableProperty.Create(nameof(IsLoading), typeof(bool), typeof(CommonMedications), false, propertyChanged: OnLoadingChanged);
    public static readonly BindableProperty HasStatusProperty = BindableProperty.Create(nameof(HasStatus), typeof(bool), typeof(CommonMedications), false);
    public static readonly BindableProperty HasProductsProperty = BindableProperty.Create(nameof(HasProducts), typeof(bool), typeof(CommonMedications), false);
    public static readonly BindableProperty StatusMessageProperty = BindableProperty.Create(nameof(StatusMessage), typeof(string), typeof(CommonMedications), string.Empty);

    public CommonMedications()
    {
        Products = [];
        InitializeComponent();
        RefreshCommand = new Command(async () => await LoadAsync(force: true), () => !IsLoading);
        AddToCartCommand = new Command<CommerceProduct>(AddToCart);
        ToggleFeaturedCommand = new Command<CommerceProduct>(async product => await ToggleFeaturedAsync(product), product => IsAdmin && !IsLoading);
        Loaded += async (_, _) => await LoadAsync();
    }

    public string ApiBaseUrl { get => (string)GetValue(ApiBaseUrlProperty); set => SetValue(ApiBaseUrlProperty, value); }
    public bool IsAdmin { get => (bool)GetValue(IsAdminProperty); set => SetValue(IsAdminProperty, value); }
    public bool IsLoading { get => (bool)GetValue(IsLoadingProperty); private set => SetValue(IsLoadingProperty, value); }
    public bool HasStatus { get => (bool)GetValue(HasStatusProperty); private set => SetValue(HasStatusProperty, value); }
    public bool HasProducts { get => (bool)GetValue(HasProductsProperty); private set => SetValue(HasProductsProperty, value); }
    public string StatusMessage { get => (string)GetValue(StatusMessageProperty); private set => SetValue(StatusMessageProperty, value); }
    public ObservableCollection<FeaturedProductView> Products { get; }
    public ICommand RefreshCommand { get; }
    public ICommand AddToCartCommand { get; }
    public ICommand ToggleFeaturedCommand { get; }
    public event Action<object?, CommerceProduct>? AddToCartRequested;
    public event Action<object?, Exception>? RequestFailed;

    private static void OnLoadingChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var control = (CommonMedications)bindable;
        (control.RefreshCommand as Command)?.ChangeCanExecute();
        (control.ToggleFeaturedCommand as Command<CommerceProduct>)?.ChangeCanExecute();
    }

    private static void OnAdminChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((CommonMedications)bindable).UpdateCommandAvailability();

    private static void OnApiBaseUrlChanged(BindableObject bindable, object oldValue, object newValue) =>
        _ = ((CommonMedications)bindable).LoadAsync(force: true);

    private void UpdateCommandAvailability() =>
        (ToggleFeaturedCommand as Command<CommerceProduct>)?.ChangeCanExecute();

    protected override void OnLoadEnabled() => _ = LoadAsync();

    private async Task LoadAsync(bool force = false)
    {
        if (!IsLoadEnabled || IsLoading || string.IsNullOrWhiteSpace(ApiBaseUrl) || (!force && _hasLoaded))
            return;
        IsLoading = true;
        HasStatus = false;
        try
        {
            var productUri = UtilityApi.CreateUri(ApiBaseUrl, "api/dbhandler?model=product&card=true&include=category&minimal=true&limit=15&requirePrice=true&requireImages=true");
            var featuredUri = UtilityApi.CreateUri(ApiBaseUrl, "api/dbhandler?model=featuredProduct&card=true&minimal=true&limit=15");
            var productsTask = UtilityApi.SendAsync(
                HttpMethod.Get, productUri, (object?)null, useLocalData: false);
            var featuredTask = UtilityApi.SendAsync(
                HttpMethod.Get, featuredUri, (object?)null, useLocalData: false);
            using var productsResponse = await productsTask;
            using var featuredResponse = await featuredTask;
            var products = await productsResponse.Content.ReadFromJsonAsync<List<CommerceProduct>>(JsonOptions)
                ?? throw new JsonException("Product API returned an invalid response.");
            var featured = await featuredResponse.Content.ReadFromJsonAsync<List<CommerceFeaturedProduct>>(JsonOptions)
                ?? throw new JsonException("Featured product API returned an invalid response.");

            _featuredIds.Clear();
            foreach (var item in featured)
                _featuredIds[item.ProductId] = item.Id;
            Products.Clear();
            foreach (var product in products.Where(product => product.Price > 0 && product.Images.Length > 0).Take(15))
                Products.Add(new FeaturedProductView(product, _featuredIds.ContainsKey(product.Id), ApiBaseUrl));
            HasProducts = Products.Count > 0;
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
            SetError(exception.Message);
            RequestFailed?.Invoke(this, exception);
        }
        finally
        {
            IsLoading = false;
            _hasLoaded = true;
        }
    }

    private void AddToCart(CommerceProduct? product)
    {
        if (product is not null)
            AddToCartRequested?.Invoke(this, product);
    }

    private async Task ToggleFeaturedAsync(CommerceProduct? product)
    {
        if (!IsAdmin || product is null || IsLoading)
            return;
        IsLoading = true;
        HasStatus = false;
        try
        {
            if (_featuredIds.TryGetValue(product.Id, out var featuredId))
            {
                var uri = UtilityApi.CreateUri(ApiBaseUrl, $"api/dbhandler?model=featuredProduct&id={Uri.EscapeDataString(featuredId)}");
                using var response = await UtilityApi.SendAsync(HttpMethod.Delete, uri, (object?)null);
                _featuredIds.Remove(product.Id);
                UpdateProductView(product, false);
            }
            else
            {
                var uri = UtilityApi.CreateUri(ApiBaseUrl, "api/dbhandler?model=featuredProduct");
                using var response = await UtilityApi.SendAsync(HttpMethod.Post, uri, new { productId = product.Id });
                var created = await response.Content.ReadFromJsonAsync<CommerceFeaturedProduct>(JsonOptions)
                    ?? throw new JsonException("Featured product API returned an invalid response.");
                _featuredIds[product.Id] = created.Id;
                UpdateProductView(product, true);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
            SetError(exception.Message);
            RequestFailed?.Invoke(this, exception);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void UpdateProductView(CommerceProduct product, bool featured)
    {
        var index = -1;
        for (var itemIndex = 0; itemIndex < Products.Count; itemIndex++)
        {
            if (Products[itemIndex].Product.Id != product.Id)
                continue;
            index = itemIndex;
            break;
        }
        if (index >= 0)
            Products[index] = new FeaturedProductView(product, featured, ApiBaseUrl);
    }

    private void SetError(string message)
    {
        StatusMessage = message;
        HasStatus = true;
    }

    public sealed class FeaturedProductView
    {
        public FeaturedProductView(CommerceProduct product, bool featured, string apiBaseUrl)
        {
            Product = product;
            Name = product.Name;
            Images = product.Images;
            ImageUrl = ResolveImageUrl(apiBaseUrl, product.Images.FirstOrDefault());
            Category = product.Category;
            PriceText = $"₦{product.Price:N0}";
            IsFeatured = featured;
        }
        public CommerceProduct Product { get; }
        public string Name { get; }
        public string[] Images { get; }
        public string ImageUrl { get; }
        public CommerceCategory? Category { get; }
        public string PriceText { get; }
        public bool IsFeatured { get; }
        public string FeaturedButtonText => IsFeatured ? "Remove from deals" : "Add to deals";
    }

    private static string ResolveImageUrl(string apiBaseUrl, string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return string.Empty;
        if (Uri.TryCreate(imageUrl, UriKind.Absolute, out var absoluteUri)
            && (absoluteUri.Scheme == Uri.UriSchemeHttps || absoluteUri.Scheme == Uri.UriSchemeHttp))
            return absoluteUri.ToString();
        if (Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out var baseUri)
            && (baseUri.Scheme == Uri.UriSchemeHttps || baseUri.Scheme == Uri.UriSchemeHttp))
            return new Uri(baseUri, imageUrl).ToString();
        return imageUrl;
    }
}
