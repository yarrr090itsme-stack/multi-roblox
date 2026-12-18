namespace MyRobloxLauncher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        LoginForm.CleanUpOldProfiles(); // remove any temporary login profile left from a crash
        Application.Run(new MainForm());
    }
}
