using EEE.Components.Utility;

namespace EEE.ClientApp.Pages;

public partial class ContactPage : ContentPage
{
    private bool? _isCompactContactLayout;

    public ContactPage()
    {
        InitializeComponent();
        ContactSocialLinks.Items.Add(new SocialLink { Name = "LinkedIn", Uri = "https://www.linkedin.com/in/ololade-adepoju-0501b9284", IconText = "in" });
        ContactSocialLinks.Items.Add(new SocialLink { Name = "Facebook", Uri = "https://www.facebook.com/profile.php?id=100075397718948", IconText = "f" });
        ContactSocialLinks.Items.Add(new SocialLink { Name = "WhatsApp", Uri = "https://wa.link/24rg59", IconText = "WA" });
        ContactSocialLinks.Items.Add(new SocialLink { Name = "Instagram", Uri = "https://www.instagram.com/adepoju1481?igsh=cTI4dGFzODgyd3Jy", IconText = "IG" });
        ContactSocialLinks.Items.Add(new SocialLink { Name = "Email", Uri = "mailto:adepojuololade2020@gmail.com?subject=Hello%20from%20your%20resume", IconText = "@" });
        ContactSocialLinks.Items.Add(new SocialLink { Name = "Upwork", Uri = "https://www.upwork.com/freelancers/~017d60f162181ee100", IconText = "UP" });
        ContactSocialLinks.Items.Add(new SocialLink { Name = "Admin", Uri = "/admin", IconText = "A" });
        ContactSocialLinks.NavigationRequested += async (_, path) => await PageLayout.NavigateToAsync(path);
        ContactSocialLinks.OpenFailed += async (_, exception) =>
            await DisplayAlertAsync("Link unavailable", exception.Message, "OK");
        ContactMessageForm.EndpointUrl = UtilityApi.CreateUri(PageLayout.ApiBaseUrl, "api/data/notification").ToString();
        ContactMessageForm.SubmissionFailed += async (_, exception) =>
            await DisplayAlertAsync("Message could not be sent", exception.Message, "OK");
        SupportChat.ApiBaseUrl = PageLayout.ApiBaseUrl;
        SupportChat.RequestFailed += async (_, exception) =>
            await DisplayAlertAsync("Chat unavailable", exception.Message, "OK");
        Loaded += async (_, _) => await LoadIdentityAsync();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0)
            return;

        var compact = width < 1280;
        if (_isCompactContactLayout == compact)
            return;
        _isCompactContactLayout = compact;

        ContactColumns.ColumnDefinitions.Clear();
        ContactColumns.RowDefinitions.Clear();
        if (compact)
        {
            ContactColumns.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            ContactColumns.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            ContactColumns.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(ContactDetailsColumn, 0);
            Grid.SetColumn(ContactDetailsColumn, 0);
            Grid.SetRow(ContactFormColumn, 1);
            Grid.SetColumn(ContactFormColumn, 0);
        }
        else
        {
            ContactColumns.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            ContactColumns.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            ContactColumns.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(ContactFormColumn, 0);
            Grid.SetColumn(ContactFormColumn, 0);
            Grid.SetRow(ContactDetailsColumn, 0);
            Grid.SetColumn(ContactDetailsColumn, 1);
        }
    }

    private async Task LoadIdentityAsync()
    {
        try
        {
            var user = CommerceSessionState.CurrentUser ?? await UtilityApi.GetSignedInUserAsync(PageLayout.ApiBaseUrl);
            if (user is not null) CommerceSessionState.CurrentUser = user;
            SupportChat.CurrentUserId = user?.Id ?? string.Empty;
            SupportChat.CurrentUserName = user?.Name ?? string.Empty;
            SupportChat.CurrentUserRole = user?.Role ?? "customer";
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or TaskCanceledException)
        {
            await DisplayAlertAsync("Account status unavailable", exception.Message, "OK");
        }
    }
}
