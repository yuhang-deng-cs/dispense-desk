using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using DispenseDesk.Core;
using DispenseDesk.Data;
using DispenseDesk.Domain.Dispensing;
using DispenseDesk.Presentation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DispenseDesk.Wpf;

public partial class App : Application
{
    private IHost? _host;

    private static readonly string AppDataFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DispenseDesk");

    static App()
    {
        // An Australian pharmacy app: $ amounts, dd/MM/yyyy dates and an English date picker,
        // whatever the Windows display language of the PC it runs on.
        var au = CultureInfo.GetCultureInfo("en-AU");
        CultureInfo.DefaultThreadCurrentCulture = au;
        CultureInfo.DefaultThreadCurrentUICulture = au;
        Thread.CurrentThread.CurrentCulture = au;
        Thread.CurrentThread.CurrentUICulture = au;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(au.IetfLanguageTag)));
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        try
        {
            _host = BuildHost();
            await _host.StartAsync();

            var services = _host.Services;
            await DatabaseSetup.InitialiseAsync(
                services.GetRequiredService<IDbContextFactory<DispenseDeskDbContext>>(),
                services.GetRequiredService<DatabaseOptions>(),
                services.GetRequiredService<TimeProvider>());

            var window = services.GetRequiredService<MainWindow>();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            LogError(ex);
            MessageBox.Show($"DispenseDesk could not start:\n\n{ex.Message}\n\nDetails were written to {LogPath}.",
                "DispenseDesk", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.SetBasePath(AppContext.BaseDirectory);
        builder.Configuration.AddJsonFile("appsettings.json", optional: false);

        var dbOptions = builder.Configuration.GetSection("Database").Get<DatabaseOptions>() ?? new DatabaseOptions();
        // "{LocalAppData}" lets the default SQLite file live in the user's profile, not next to the exe.
        Directory.CreateDirectory(AppDataFolder);
        dbOptions.ConnectionString = dbOptions.ConnectionString.Replace("{LocalAppData}", AppDataFolder);

        var pbs = builder.Configuration.GetSection("Pbs").Get<PbsSettings>() ?? new PbsSettings();

        builder.Services.AddDispenseDeskCore(dbOptions, pbs);
        builder.Services.AddSingleton<PosViewModel>();
        builder.Services.AddSingleton<DispenseViewModel>();
        builder.Services.AddSingleton<InventoryViewModel>();
        builder.Services.AddSingleton<ActivityViewModel>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();
        return builder.Build();
    }

    private static string LogPath => Path.Combine(AppDataFolder, "error.log");

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Business-rule errors never get here (view models show them in the status bar),
        // so anything that does is a bug: log it with the stack trace and keep the till running.
        LogError(e.Exception);
        MessageBox.Show($"Something went wrong: {e.Exception.Message}\n\nThe error was logged to {LogPath}.",
            "DispenseDesk", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    private static void LogError(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppDataFolder);
            File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // Logging must never take the app down.
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
        base.OnExit(e);
    }
}
