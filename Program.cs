using System.IO.Pipes;
using FlashTranslate.UI;

namespace FlashTranslate;

internal static class Program
{
    private const string MutexName = "Global\\FlashTranslate_SingleInstance_Mutex_v1";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool isNewInstance);
        if (!isNewInstance)
        {
            // 已有实例运行：通过命名管道唤醒已有实例的设置窗口，绝不出现“双击没反应”
            WakeExistingInstance();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetCompatibleTextRenderingDefault(false); // 原生 GDI ClearType 像素对齐，96 DPI 屏幕最锐利清晰
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.Run(new TrayAppContext());
    }

    private static void WakeExistingInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", TrayAppContext.PipeName, PipeDirection.Out);
            client.Connect(800);
            client.WriteByte(1);
            client.Flush();
        }
        catch
        {
            // Ignore if existing instance is closing
        }
    }
}
