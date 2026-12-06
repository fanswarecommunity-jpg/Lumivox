using System.IO;
using System.Windows;
using System.Windows.Threading;
using Lumivox.Services;
using Lumivox.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace Lumivox;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var logsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Lumivox",
            "logs");
        Directory.CreateDirectory(logsDir);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(Path.Combine(logsDir, "lumivox-client-.log"), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        _host = Host.CreateDefaultBuilder()
#if DEBUG
            .UseEnvironment("Development")
#else
            .UseEnvironment("Production")
#endif
            .UseSerilog()
            .ConfigureServices((ctx, services) =>
            {
                var defaultServerUrl = ctx.Configuration["Lumivox:ServerUrl"];
                services.AddSingleton<ISessionStore>(_ => new SessionStore(defaultServerUrl: defaultServerUrl));
                services.AddSingleton<IToastService, ToastService>();
                services.AddSingleton<INavigationService, NavigationService>();
                services.AddHttpClient<LumivoxApiClient>();
                services.AddSingleton<RealtimeService>();
                services.AddSingleton<IVoiceService, VoiceService>();

                services.AddSingleton<ChatViewModel>();
                services.AddSingleton<CircleViewModel>();
                services.AddSingleton<KnocksViewModel>();
                services.AddSingleton<VoiceViewModel>();
                services.AddSingleton<PlugboardViewModel>();
                services.AddSingleton<HappeningsViewModel>();
                services.AddSingleton<ExploreViewModel>();
                services.AddSingleton<SettingsViewModel>();
                services.AddSingleton<CreateServerViewModel>();
                services.AddSingleton<MainWindowViewModel>();

                services.AddSingleton<MainWindow>();
            })
            .Build();

        await _host.StartAsync();

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(3));
            _host.Dispose();
        }
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unhandled WPF dispatcher exception");
        _host?.Services.GetService<IToastService>()?.Show($"Unexpected error: {e.Exception.Message}");
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            Log.Fatal(ex, "Unhandled AppDomain exception");
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unobserved task exception");
        e.SetObserved();
    }
}
