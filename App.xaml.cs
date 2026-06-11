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

        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IFfmpegCommandBuilder, FfmpegCommandBuilder>();
        services.AddSingleton<IFfmpegService, FfmpegService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IWorkflowProfileService, WorkflowProfileService>();
        services.AddSingleton<ICustomNodeTemplateService, CustomNodeTemplateService>();
        services.AddSingleton<IWorkflowExecutionService, WorkflowExecutionService>();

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
