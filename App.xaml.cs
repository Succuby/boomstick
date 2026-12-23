using System.IO;
using System.Windows;

namespace BoomStick;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--worker", var job]) { Shutdown(await Task.Run(() => Worker.Run(job))); return; }
        if (e.Args is ["--check-links", var report, ..]) { ShutdownMode = ShutdownMode.OnExplicitShutdown; await DevTools.CheckLinksAsync(report, e.Args.Skip(2).ToArray()); Shutdown(); return; }
        if (e.Args is ["--fetch", var rep, ..]) { ShutdownMode = ShutdownMode.OnExplicitShutdown; await DevTools.FetchAsync(rep, e.Args.Skip(2).ToArray()); Shutdown(); return; }
        if (e.Args is ["--flash-virtual", var image, var log]) { ShutdownMode = ShutdownMode.OnExplicitShutdown; await DevTools.FlashVirtualAsync(image, log); Shutdown(); return; }
        if (e.Args is ["--self-test", var outp]) { DevTools.SelfTest(outp); Shutdown(); return; }
#pragma warning disable WPF0001
        ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001
        DispatcherUnhandledException += (_, x) => { File.AppendAllText(Path.Combine(Catalog.DataDir, "error.log"), $"{DateTime.Now:s} {x.Exception}\n"); MessageBox.Show(x.Exception.Message, "BoomStick", MessageBoxButton.OK, MessageBoxImage.Error); x.Handled = true; };
        var w = new MainWindow();
        w.Show();
        if (e.Args is ["--screenshot", var id, var png]) await w.ScreenshotAsync(id, png);
    }
}
