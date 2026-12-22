using System.IO;
using System.Text;
using EEE.ClientApp.Pages;
using EEE.Components.Utility;
using Microsoft.Extensions.DependencyInjection;

namespace EEE;

public partial class App : Application
{
	public App(IServiceProvider services)
	{
		InitializeComponent();
		AppSettings.Apply(this);
		_services = services;
		AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
	}

	private readonly IServiceProvider _services;

	private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
	{
		try
		{
			var directory = Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				AppEnvironment.StorageDirectoryName);
			Directory.CreateDirectory(directory);
			var details = $"[{DateTimeOffset.Now:O}] {e.ExceptionObject}\n---\n";
			File.AppendAllText(Path.Combine(directory, "startup-crash.log"), details, Encoding.UTF8);
		}
		catch
		{
			// Crash diagnostics must never trigger another application failure.
		}
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppStartupPage(() => _services.GetRequiredService<AppShell>()))
		{
			Title = AppEnvironment.Name
		};
	}
}
