using WplacePainter.Core;
using WplacePainter.UI;

namespace WplacePainter;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            return SelfTest.RunAll();
        }

        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
            return 0;
        }
        catch (Exception ex)
        {
            string logPath = Path.Combine(AppContext.BaseDirectory, "error_log.txt");
            try
            {
                File.WriteAllText(logPath, ex.ToString());
            }
            catch
            {
                // bo qua loi ghi file log
            }

            MessageBox.Show(
                $"Ứng dụng gặp sự cố không mong muốn (đã lưu vào error_log.txt):\n\n{ex.Message}",
                "Wplace Painter - Lỗi",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }
}
