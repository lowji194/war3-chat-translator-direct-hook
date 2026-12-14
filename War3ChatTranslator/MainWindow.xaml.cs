using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace War3ChatTranslator;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        var icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(icoPath))
        {
            AppWindow.SetIcon(icoPath);
        }

        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppLogo.png");
        if (File.Exists(logoPath))
        {
            AppTitleBar.IconSource = new ImageIconSource
            {
                ImageSource = new BitmapImage(new Uri(logoPath))
            };
        }

        AppWindow.Resize(new Windows.Graphics.SizeInt32(460, 650));

        RootFrame.Navigate(typeof(MainPage));
    }
}
