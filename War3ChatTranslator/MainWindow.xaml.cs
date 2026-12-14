using Microsoft.UI.Xaml;

namespace War3ChatTranslator;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new Windows.Graphics.SizeInt32(460, 650));

        RootFrame.Navigate(typeof(MainPage));
    }
}
