using System.Windows;

namespace DropPocket;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var window = new PocketWindow();
        window.EnableDesktop(Preferences.Location);
        app.Run(window);
    }
}
