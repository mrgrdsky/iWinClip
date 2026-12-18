using System;
using System.Reflection;
using System.Threading;

namespace IWinClip
{
    static class Program
    {
        const string MutexName = @"Local\iWinClip";
        public const string ShowEventName = @"Local\iWinClip.ShowSetup";

        [STAThread]
        static void Main(string[] args)
        {
            // QRCoder.dll is embedded in the exe; hand it to the runtime when asked.
            AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbedded;

            using var mutex = new Mutex(true, MutexName, out bool first);
            if (!first)
            {
                // Already running: ask that copy to show its window, then exit.
                try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
                return;
            }

            // WPF runs the message loop; the WinForms NotifyIcon works fine under it.
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) =>
            {
                Log.Error("UI error", e.Exception);
                e.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Error("Crash", e.ExceptionObject as Exception);

            new TrayApp(args);
            app.Run();
        }

        static Assembly ResolveEmbedded(object sender, ResolveEventArgs args)
        {
            string name = "lib." + new AssemblyName(args.Name).Name + ".dll";
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream == null) return null;
            var bytes = new byte[stream.Length];
            stream.Read(bytes, 0, bytes.Length);
            return Assembly.Load(bytes);
        }
    }
}
