namespace LA_App;

static class Program
{
    [STAThread] // Потрібно для Windows Forms (однопотоковий режим UI)
    static void Main()
    {
        ApplicationConfiguration.Initialize(); // Стандартні налаштування WinForms (шрифти, DPI)
        Application.Run(new MainForm());       // Відкриваємо головне вікно
    }
}
