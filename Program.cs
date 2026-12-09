using System.Text;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

namespace Kirin_Tool;

class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .UseSkia()
        .LogToTrace();
}
