namespace LA_Viewer;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Щоб замість стандартного вікна Windows показувати зрозуміле
        // повідомлення та записувати помилку у файл для діагностики
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ShowError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ShowError(e.ExceptionObject as Exception);

        try
        {
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private static void ShowError(Exception? ex)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LA_Viewer");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}");
        }
        catch { /* лог недоступний — неважливо */ }

        MessageBox.Show(
            "Сталася помилка:\n\n" + ex?.ToString() +
            "\n\nПодробиці записано у %APPDATA%\\LA_Viewer\\error.log",
            "LA_Viewer — помилка", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
