using Microsoft.UI.Xaml;

namespace War3ChatTranslator;

public partial class App : Application
{
    public Window? MainWindow { get; private set; }

    public App()
    {
        UnhandledException += (_, e) =>
        {
            LogCrash("UI UnhandledException", e.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) LogCrash("Domain UnhandledException", ex);
        };
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            MainWindow = new MainWindow();
            MainWindow.Activate();
        }
        catch (Exception ex)
        {
            LogCrash("OnLaunched", ex);
            throw;
        }
    }

    private static void LogCrash(string source, Exception ex)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "War3ChatTranslator");
            Directory.CreateDirectory(folder);
            File.AppendAllText(
                Path.Combine(folder, "crash.log"),
                $"[{DateTime.Now:O}] [{source}] {ex}\r\n");
        }
        catch
        {
        }
    }
}
