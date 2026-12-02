using AHKFolio.Desktop.Storage;
using AHKFolio.Desktop.UI;

namespace AHKFolio.Desktop;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var gate = new Mutex(true, @"Local\AHKFolio.Manager.v1", out bool first);
        if (!first)
        {
            try
            {
                using var signal = EventWaitHandle.OpenExisting(@"Local\AHKFolio.Show.v1");
                signal.Set();
            }
            catch (WaitHandleCannotBeOpenedException) { }
            return;
        }
        try
        {
            using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\AHKFolio.Show.v1");
            using var manager = new Manager(ConfigStore.ForUser(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
            using var main = new MainWindow(manager);
            using var poll = new System.Windows.Forms.Timer { Interval = 350 };
            poll.Tick += (_, _) => { if (signal.WaitOne(0)) main.RestoreWindow(); };
            poll.Start();
            Application.Run(main);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "键册 · 启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
