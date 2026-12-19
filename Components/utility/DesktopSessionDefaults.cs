namespace EEE.Components.Utility;

/// <summary>Windows-only local session fallback. Set Enabled to false to require a real account login.</summary>
public static class DesktopSessionDefaults
{
    // Change this single value to false before a desktop build to require account login.
    public const bool Enabled = true;

    public static CommerceChatUser CreateStaffUser() => new()
    {
        Id = "000000000000000000000001",
        Name = "HealthClique Desktop Staff",
        Email = "desktop.staff@healthclique.local",
        Role = "staff",
    };
}
