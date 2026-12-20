using EEE.ClientApp.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace EEE;

public partial class AppShell : Shell
{
	public AppShell(IServiceProvider services)
	{
		InitializeComponent();
		SetPage<HomePage>(HomeShellContent, services);
		SetPage<StorePage>(StoreShellContent, services);
		SetPage<ProductDetailsPage>(ProductShellContent, services);
		SetPage<AccountPage>(AccountShellContent, services);
		SetPage<SettingsPage>(SettingsShellContent, services);
		SetPage<SalesPage>(SalesShellContent, services);
		SetPage<StockPage>(StockShellContent, services);
		SetPage<BlogPage>(BlogShellContent, services);
		SetPage<CartPage>(CartShellContent, services);
		SetPage<ContactPage>(ContactShellContent, services);
		SetPage<PharmacistPage>(PharmacistShellContent, services);
		SetPage<CountPage>(CountShellContent, services);
		SetPage<ExpensesPage>(ExpensesShellContent, services);
		SetPage<AdminPage>(AdminShellContent, services);
		SetPage<AnalyticsPage>(AnalyticsShellContent, services);
		SetPage<LoginPage>(LoginShellContent, services);
		SetPage<SignupPage>(SignupShellContent, services);
		SetPage<StaffPage>(StaffShellContent, services);
		SetPage<VitalsPage>(VitalsShellContent, services);
		SetPage<SheetPage>(SheetShellContent, services);
		SetPage<AboutPage>(AboutShellContent, services);
		SetPage<HelpPage>(HelpShellContent, services);
		SetPage<LunchPage>(LunchShellContent, services);
		SetPage<PrivacyPage>(PrivacyShellContent, services);
		SetPage<TermsPage>(TermsShellContent, services);
		SetPage<MyUiPage>(MyUiShellContent, services);
#if WINDOWS
		SetPage<DesktopSyncPage>(SyncShellContent, services);
#endif
	}

	private static void SetPage<TPage>(ShellContent shellContent, IServiceProvider services)
		where TPage : Page =>
		shellContent.ContentTemplate = new DataTemplate(() => services.GetRequiredService<TPage>());
}
