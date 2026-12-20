using System.Net.Http;
using System.Text.Json;
using EEE.Components.Utility;

namespace EEE.ClientApp.Pages;

public partial class PharmacistPage : ContentPage
{
    public PharmacistPage()
    {
        InitializeComponent();
        BindingContext = this;
        OpenWhatsAppCommand = new Command(async () => await OpenWhatsAppAsync());
        PharmacistLogin.LoginSucceeded += (_, user) => SetCurrentUser(user);
        PharmacistLogin.RequestFailed += async (_, exception) =>
            await DisplayAlertAsync("Sign in failed", exception.Message, "OK");
        PharmacistChat.RequestFailed += async (_, exception) =>
            await DisplayAlertAsync("Chat unavailable", exception.Message, "OK");
        Loaded += async (_, _) => await LoadIdentityAsync();
    }

    public Command OpenWhatsAppCommand { get; }

    private async Task LoadIdentityAsync()
    {
        try
        {
            var user = await CommerceSessionState.GetOrLoadCurrentUserAsync(PageLayout.ApiBaseUrl);
            SetCurrentUser(user);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
            await DisplayAlertAsync("Account status unavailable", exception.Message, "OK");
            SignInPanel.IsVisible = true;
        }
    }

    private void SetCurrentUser(CommerceChatUser? user)
    {
        var signedIn = user is not null && !string.IsNullOrWhiteSpace(user.Id) && user.Id != "nil";
        SignInPanel.IsVisible = !signedIn;
        ChatPanel.IsVisible = signedIn;
        PharmacistChat.CurrentUserId = signedIn ? user!.Id : string.Empty;
        PharmacistChat.CurrentUserName = signedIn ? user!.Name : string.Empty;
        PharmacistChat.CurrentUserRole = signedIn ? user!.Role : "customer";
    }

    private void OnOpenLogin(object? sender, EventArgs args) =>
        PharmacistLogin.IsVisible = true;

    private async Task OpenWhatsAppAsync()
    {
        var message = Uri.EscapeDataString($"Hello {AppEnvironment.Name}, I would like to speak with a pharmacist.");
        var uri = new Uri($"{AppEnvironment.WhatsAppUrl}?text={message}");
        try
        {
            await Launcher.Default.OpenAsync(uri);
        }
        catch (Exception exception) when (exception is FeatureNotSupportedException or UriFormatException or InvalidOperationException)
        {
            await DisplayAlertAsync("Link unavailable", exception.Message, "OK");
        }
    }
}
