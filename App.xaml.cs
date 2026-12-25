using System.IO;
using System.Windows;
using System.Windows.Threading;
using GridAlignment.Core;
using GridAlignment.UI;

namespace GridAlignment;

public partial class App : Application
{
    private static readonly object loglock = new();
    private Extension? ext;
    private MainWindow? window;
    private volatile bool running;

    internal static void logerror(string source, Exception ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WallGridAlignment"
            );
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "crash.log");
            var entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {source}: {ex}\r\n\r\n";
            lock (loglock)
                File.AppendAllText(path, entry);
        }
        catch { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        DispatcherUnhandledException += (s, args) =>
        {
            logerror("ui", args.Exception);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                logerror("domain", ex);
        };

        TaskScheduler.UnobservedTaskException += (s, args) =>
        {
            logerror("task", args.Exception);
            args.SetObserved();
        };

        Task.Run(start);
    }

    private async void start()
    {
        try
        {
            ext = new Extension();

            ext.Activated += () =>
            {
                Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        if (window == null)
                        {
                            window = new MainWindow(ext);
                            window.Closing += onclose;
                        }
                        window.Show();
                        window.Activate();
                    }
                    catch (Exception ex)
                    {
                        logerror("activate", ex);
                    }
                });
            };

            running = true;
            ext.Run();
        }
        catch (Exception ex)
        {
            logerror("run", ex);
        }
        finally
        {
            running = false;
            await Task.Delay(2000);
            try
            {
                if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    _ = Dispatcher.BeginInvoke(() => Shutdown());
            }
            catch { }
        }
    }

    private void onclose(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!running)
        {
            Shutdown();
        }
        else
        {
            e.Cancel = true;
            if (sender is Window w)
                w.Hide();
        }
    }
}
