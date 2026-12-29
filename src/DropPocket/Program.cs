using System.Windows;

namespace DropPocket;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is [PickerProcess.Switch, var mode]) return PickerProcess.Run(mode);
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var window = new PocketWindow();
        window.EnableDesktop(Preferences.Location);
        return app.Run(window);
    }
}
