using System.IO;
using System.Windows;
using Loyalty.Data;
using Loyalty.Services;
using Loyalty.Wpf.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;

namespace Loyalty.Wpf;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    public static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Loyalty");
    private bool _handlingFatalError;
    private FileStream? instanceLock;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("ru-KZ");
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            HandleFatalError(args.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            Log.Fatal(args.ExceptionObject as Exception, "Необработанная ошибка процесса");
            Log.CloseAndFlush();
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Необработанная ошибка фоновой задачи");
            args.SetObserved();
        };

        try
        {
            Directory.CreateDirectory(DataDirectory);
            instanceLock = new FileStream(Path.Combine(DataDirectory, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            string logDirectory = Path.Combine(DataDirectory, "Logs");
            Directory.CreateDirectory(logDirectory);
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.File(Path.Combine(logDirectory, "errors-.log"),
                    rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30, shared: true)
                .CreateLogger();
            Log.Information("Запуск версии {Version}", typeof(App).Assembly.GetName().Version);

            var collection = new ServiceCollection();
            collection.AddLogging(builder => builder.AddSerilog());
            collection.AddDbContextFactory<LoyaltyDbContext>(options =>
                options.UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                {
                    DataSource = Path.Combine(DataDirectory, "loyalty.db"),
                    ForeignKeys = true, Pooling = false, DefaultTimeout = 30
                }.ToString()));
            collection.AddSingleton(TimeProvider.System);
            collection.AddSingleton<DatabaseGate>();
            collection.AddSingleton<AccessService>();
            collection.AddSingleton<CustomerService>();
            collection.AddSingleton<SettingsService>();
            collection.AddSingleton<MarketingService>();
            collection.AddSingleton<AnalyticsService>();
            collection.AddSingleton<StoreProfileService>();
            collection.AddSingleton<BrandingService>();
            collection.AddTransient<ViewModels.MainViewModel>();
            collection.AddTransient<ViewModels.AdminViewModel>();
            collection.AddSingleton<LoyaltyOperationService>();
            collection.AddSingleton<BackupService>();
            collection.AddSingleton<IUserInteraction, WpfUserInteraction>();
            Services = collection.BuildServiceProvider();
            AuditLogger.ErrorLogger = Services.GetRequiredService<ILoggerFactory>().CreateLogger("Audit");

            string path = Path.Combine(DataDirectory, "loyalty.db");
            await DatabaseMaintenance.InitializeAsync(path);
            await DatabaseMaintenance.AutomaticBackupAsync(path);
            await Services.GetRequiredService<LoyaltyOperationService>().ProcessExpirationsAsync();
            await Services.GetRequiredService<LoyaltyOperationService>().ProcessBirthdaysAsync();
            await Services.GetRequiredService<BrandingService>().RefreshAsync();
            var access = Services.GetRequiredService<AccessService>();
            if (new Views.LoginWindow(access, await access.NeedsSetupAsync()).ShowDialog() != true) { Shutdown(); return; }
            MainWindow = new Views.MainWindow();
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow.Show();
        }
        catch (Exception ex) { HandleFatalError(ex); }
    }

    private void HandleFatalError(Exception exception)
    {
        if (_handlingFatalError) return;
        _handlingFatalError = true;
        Log.Fatal(exception, "Критическая ошибка приложения");
        MessageBox.Show($"Программа не может продолжить работу.\n\n{exception}\n\n" +
            $"Диагностика: {Path.Combine(DataDirectory, "Logs")}",
            "Касса лояльности — ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        (Services as IDisposable)?.Dispose();
        Log.CloseAndFlush();
        instanceLock?.Dispose();
        base.OnExit(e);
    }
}
