namespace RoMulti;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var appMutex = new Mutex(true, @"Local\RoMulti_app", out bool first);
        if (!first)
        {
            MessageBox.Show("RoMulti zaten çalışıyor (sistem tepsisine bakın).", "RoMulti");
            return;
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
