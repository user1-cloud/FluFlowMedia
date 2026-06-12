using FluFlowMedia.Services;
using FluFlowMedia.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace FluFlowMedia;

public partial class App : Application
{
    public IServiceProvider Services { get; private set; } = null!;
    public Window? ActiveWindow { get; set; }

    public T GetService<T>() where T : notnull
        => Services.GetRequiredService<T>();

    public App()
    {
        Services = ConfigureServices();
        InitializeComponent();
        UnhandledException += (s, e) =>
        {
            var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FluFlowMedia", "crash.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            File.WriteAllText(logPath, $"[{DateTime.Now:O}] UE: {e.Exception.GetType()}: {e.Message}\n{e.Exception.StackTrace}");
            e.Handled = true;
        };
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<LocalizationService>();
        services.AddSingleton<SettingsService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<FfmpegCommandBuilder>();
        services.AddSingleton<FfmpegService>();
        services.AddSingleton<NavigationService>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<WorkflowProfileService>();
        services.AddSingleton<CustomNodeTemplateService>();
        services.AddSingleton<WorkflowExecutionService>();

        services.AddTransient<HomeViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddSingleton<WorkflowEditorViewModel>();
        services.AddTransient<MainViewModel>();

        return services.BuildServiceProvider();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var window = new MainWindow();
        ActiveWindow = window;
        window.Activate();
    }
}
