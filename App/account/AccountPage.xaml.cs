using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows.Input;
using EEE.Components.Utility;

namespace EEE.ClientApp.Pages;

public partial class AccountPage : ContentPage
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private bool _isSignedIn;
    private bool _isSigningUp;
    private bool _isLoading;
    private bool _hasStatus;
    private string _statusMessage = string.Empty;
    private CommerceChatUser? _currentUser;

    public AccountPage()
    {
        InitializeComponent();
        BindingContext = this;
        SignOutCommand = new Command(async () => await SignOutAsync(), () => !IsLoading);
        OpenSalesCommand = new Command(async () => await PageLayout.NavigateToAsync("/sales"));
        OpenStockCommand = new Command(async () => await PageLayout.NavigateToAsync("/stock"));
        CopyAffiliateLinkCommand = new Command(async () => await CopyAffiliateLinkAsync());
        ExportCsvCommand = new Command(async () => await ExportAccountCsvAsync());
        OpenOrdersCommand = new Command(async () => await PageLayout.NavigateToAsync("/orders"));
        OpenCartCommand = new Command(async () => await PageLayout.NavigateToAsync("/cart"));
        OpenSupportCommand = new Command(async () => await PageLayout.NavigateToAsync("/contact"));
        AccountLogin.SignUpHostCommand = new Command(() => IsSigningUp = true);
        AccountLogin.LoginSucceeded += (_, user) => SetCurrentUser(user);
        AccountLogin.RequestFailed += (_, exception) => SetStatus(exception.Message);
        AccountSignup.LoginRequested += (_, _) => IsSigningUp = false;
        AccountSignup.SignupSucceeded += (_, _) =>
        {
            IsSigningUp = false;
            SetStatus("Account created. Sign in to continue.");
        };
        AccountSignup.RequestFailed += (_, exception) => SetStatus(exception.Message);
        EditProfile.ProfileSaved += (_, profile) =>
        {
            if (CurrentUser is not null)
            {
                CurrentUser.Name = profile.Name;
                CurrentUser.Email = profile.Email;
                CurrentUser.Contact = profile.Contact;
                CurrentUser.Role = profile.Role;
                CurrentUser.AvatarUrl = profile.AvatarUrl;
                OnPropertyChanged(nameof(CurrentUser));
                OnPropertyChanged(nameof(RoleText));
                OnPropertyChanged(nameof(HasInventoryAccess));
                OnPropertyChanged(nameof(IsCustomer));
                OnPropertyChanged(nameof(IsAdmin));
                OnPropertyChanged(nameof(IsAffiliate));
                OnPropertyChanged(nameof(IsNotAffiliate));
                OnPropertyChanged(nameof(AffiliateId));
                OnPropertyChanged(nameof(AffiliateLink));
                CommerceSessionState.CurrentUser = CurrentUser;
            }
        };
        ProfilePhoto.ImageUploaded += (_, imageUrl) =>
        {
            if (CurrentUser is null)
                return;
            CurrentUser.AvatarUrl = imageUrl;
            EditProfile.UserProfile.AvatarUrl = imageUrl;
            EditProfile.AvatarUrl = imageUrl;
            OnPropertyChanged(nameof(CurrentUser));
            CommerceSessionState.CurrentUser = CurrentUser;
        };
        ProfilePhoto.UploadFailed += (_, exception) => SetStatus(exception.Message);
        AffiliateProgram.ApplicationSubmitted += async (_, _) => await RefreshAffiliateStatusAsync();
        AffiliateProgram.SubmissionFailed += (_, exception) => SetStatus(exception.Message);
        EditProfile.RequestFailed += (_, exception) => SetStatus(exception.Message);
        UserManager.OperationFailed += (_, exception) => SetStatus(exception.Message);
        BulkManager.OperationFailed += (_, exception) => SetStatus(exception.Message);
        UpgradeAccount.UpgradeSubmitted += (_, request) =>
        {
            if (CurrentUser is null)
                return;
            CurrentUser.Role = request.Role;
            OnPropertyChanged(nameof(CurrentUser));
            OnPropertyChanged(nameof(RoleText));
            OnPropertyChanged(nameof(HasInventoryAccess));
            OnPropertyChanged(nameof(IsCustomer));
            OnPropertyChanged(nameof(IsAdmin));
            CommerceSessionState.CurrentUser = CurrentUser;
        };
        UpgradeAccount.SubmissionFailed += (_, exception) => SetStatus(exception.Message);
        if (CommerceSessionState.CurrentUser is { } activeUser)
            SetCurrentUser(activeUser);
        PageLayout.NavigationFailed += async (_, exception) =>
            await DisplayAlertAsync("Navigation unavailable", exception.Message, "OK");
        Loaded += async (_, _) => await LoadSessionAsync();
    }

    public CommerceChatUser? CurrentUser
    {
        get => _currentUser;
        private set
        {
            if (_currentUser == value)
                return;
            _currentUser = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WalletBalanceText));
            OnPropertyChanged(nameof(RoleText));
            OnPropertyChanged(nameof(HasInventoryAccess));
            OnPropertyChanged(nameof(IsCustomer));
            OnPropertyChanged(nameof(IsAdmin));
            OnPropertyChanged(nameof(IsAffiliate));
            OnPropertyChanged(nameof(IsNotAffiliate));
            OnPropertyChanged(nameof(AffiliateId));
            OnPropertyChanged(nameof(AffiliateLink));
        }
    }

    private async Task CopyAffiliateLinkAsync()
    {
        if (string.IsNullOrWhiteSpace(AffiliateLink))
        {
            SetStatus("The affiliate link is unavailable.");
            return;
        }

        await Clipboard.Default.SetTextAsync(AffiliateLink);
        SetStatus("Affiliate link copied.");
    }

    private async Task ExportAccountCsvAsync()
    {
        if (CurrentUser is null)
        {
            SetStatus("Sign in before exporting account data.");
            return;
        }

        var escape = (string? value) => $"\"{(value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        var csv = string.Join(Environment.NewLine,
            "Name,Email,Phone,Role,AffiliateId",
            string.Join(",", escape(CurrentUser.Name), escape(CurrentUser.Email), escape(CurrentUser.Contact),
                escape(CurrentUser.Role), escape(CurrentUser.Affiliate?.AffiliateId)));
        var path = Path.Combine(FileSystem.CacheDirectory, "healthclique-account.csv");
        await File.WriteAllTextAsync(path, csv);
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Export HealthClique account",
            File = new ShareFile(path)
        });
        SetStatus("Account CSV is ready to share.");
    }

    public bool IsSignedIn
    {
        get => _isSignedIn;
        private set
        {
            if (_isSignedIn == value)
                return;
            _isSignedIn = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSignedOut));
            OnPropertyChanged(nameof(IsLoginVisible));
            OnPropertyChanged(nameof(IsSignupVisible));
            OnPropertyChanged(nameof(IsNotAffiliate));
        }
    }

    private async Task RefreshAffiliateStatusAsync()
    {
        if (CurrentUser is null)
            return;

        try
        {
            using var response = await UtilityApi.SendAsync(HttpMethod.Get,
                UtilityApi.CreateUri(PageLayout.ApiBaseUrl, "api/affiliate"), (object?)null);
            var status = await response.Content.ReadFromJsonAsync<AffiliateStatusResponse>(JsonOptions)
                ?? throw new JsonException("The affiliate endpoint returned an empty response.");

            CurrentUser.IsAffiliate = status.IsAffiliate;
            CurrentUser.Affiliate = status.Affiliate;
            OnPropertyChanged(nameof(CurrentUser));
            OnPropertyChanged(nameof(IsAffiliate));
            OnPropertyChanged(nameof(IsNotAffiliate));
            OnPropertyChanged(nameof(AffiliateId));
            OnPropertyChanged(nameof(AffiliateLink));
            CommerceSessionState.CurrentUser = CurrentUser;
            SetStatus(status.IsAffiliate ? "Affiliate account activated." : "Affiliate status could not be confirmed.");
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
            SetStatus(exception.Message);
        }
    }

    public bool IsSignedOut => !IsSignedIn && !IsLoading;
    public bool IsSigningUp
    {
        get => _isSigningUp;
        private set
        {
            if (_isSigningUp == value)
                return;
            _isSigningUp = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsLoginVisible));
            OnPropertyChanged(nameof(IsSignupVisible));
        }
    }
    public bool IsLoginVisible => !IsSignedIn && !IsSigningUp;
    public bool IsSignupVisible => !IsSignedIn;
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (_isLoading == value)
                return;
            _isLoading = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSignedOut));
            (SignOutCommand as Command)?.ChangeCanExecute();
        }
    }
    public bool HasStatus { get => _hasStatus; private set { _hasStatus = value; OnPropertyChanged(); } }
    public string StatusMessage { get => _statusMessage; private set { _statusMessage = value; OnPropertyChanged(); } }
    public string RoleText => $"Account type: {CurrentUser?.Role ?? "customer"}";
    public string WalletBalanceText => $"{CurrentUser?.WalletCurrency ?? "₦"}{CurrentUser?.WalletBalance ?? 0:N2}";
    public bool IsAdmin => string.Equals(CurrentUser?.Role, "admin", StringComparison.OrdinalIgnoreCase);
    public bool IsAffiliate => CurrentUser?.IsAffiliate == true;
    public bool IsNotAffiliate => IsSignedIn && !IsAffiliate;
    public string AffiliateId => CurrentUser?.Affiliate?.AffiliateId ?? string.Empty;
    public string AffiliateLink => string.IsNullOrWhiteSpace(AffiliateId)
        ? string.Empty
        : $"{PageLayout.ApiBaseUrl.TrimEnd('/')}/?affiliate={Uri.EscapeDataString(AffiliateId)}";
    public ICommand CopyAffiliateLinkCommand { get; }
    public ICommand ExportCsvCommand { get; }
    public ICommand OpenOrdersCommand { get; }
    public ICommand OpenCartCommand { get; }
    public ICommand OpenSupportCommand { get; }
    public bool HasInventoryAccess => IsAdmin || string.Equals(CurrentUser?.Role, "staff", StringComparison.OrdinalIgnoreCase);
    public bool IsCustomer => CurrentUser is not null && !HasInventoryAccess
        && !CurrentUser.Role.Equals("professional", StringComparison.OrdinalIgnoreCase)
        && !CurrentUser.Role.Equals("wholesaler", StringComparison.OrdinalIgnoreCase);
    public ICommand SignOutCommand { get; }
    public ICommand OpenSalesCommand { get; }
    public ICommand OpenStockCommand { get; }

    private async Task LoadSessionAsync()
    {
        if (IsLoading)
            return;
        IsLoading = true;
        HasStatus = false;
        try
        {
            var user = CommerceSessionState.CurrentUser ?? await UtilityApi.GetSignedInUserAsync(PageLayout.ApiBaseUrl);
            if (user is not null)
                SetCurrentUser(user);
            else if (!OperatingSystem.IsWindows())
                SetCurrentUser(null);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
            SetStatus(exception.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task SignOutAsync()
    {
        if (IsLoading)
            return;
        IsLoading = true;
        HasStatus = false;
        try
        {
            await UtilityApi.SignOutAsync(PageLayout.ApiBaseUrl);
            SetCurrentUser(null);
            StatusMessage = "You have signed out.";
            HasStatus = true;
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
#if WINDOWS
            await UtilityApi.ClearDesktopLoginAsync();
            SetCurrentUser(null);
#endif
            SetStatus(exception.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void SetCurrentUser(CommerceChatUser? user)
    {
        CurrentUser = user;
        IsSignedIn = user is not null;
        CommerceSessionState.CurrentUser = user;
        if (user is null)
        {
            EditProfile.UserProfile = new UserEditProfile();
            UpgradeAccount.UserId = string.Empty;
            UpgradeAccount.UserRole = string.Empty;
            return;
        }

        EditProfile.UserProfile = new UserEditProfile
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            Contact = user.Contact,
            Role = user.Role,
            AvatarUrl = user.AvatarUrl
        };
        UpgradeAccount.UserId = user.Id;
        UpgradeAccount.UserRole = user.Role;
    }

    private void SetStatus(string message)
    {
        StatusMessage = message;
        HasStatus = true;
    }

    private sealed class AffiliateStatusResponse
    {
        public bool IsAffiliate { get; set; }
        public CommerceAffiliate? Affiliate { get; set; }
    }
}
