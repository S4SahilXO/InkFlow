using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using InkFlow.Core;
using InkFlow.Services;

[assembly: AssemblyTitle("InkFlow")]
[assembly: AssemblyDescription("Private offline desktop annotations")]
[assembly: AssemblyVersion("1.5.0.0")]
namespace InkFlow
{
    public sealed class App : Application
    {
        private AppController controller;
        private Mutex instance;
        private Mutex installerGuard;
        [STAThread]
        public static int Main(string[] args)
        {
            int dataIndex = Array.IndexOf(args, "--data-dir");
            if (dataIndex >= 0 && dataIndex + 1 < args.Length) Storage.DataDirectory = Path.GetFullPath(args[dataIndex + 1]);
            var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) =>
            {
                MessageBox.Show("InkFlow encountered an error. Your saved files have not been replaced.\n\n" + e.Exception.Message, "InkFlow", MessageBoxButton.OK, MessageBoxImage.Error);
                app.controller?.EmergencyPassThrough(); e.Handled = true;
            };
            app.Run(); return 0;
        }
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            bool created;
            instance = new Mutex(true, "Local\\InkFlow-" + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value, out created);
            if (!created) { MessageBox.Show("InkFlow is already running. Use Ctrl+Alt+H or its tray icon to show the toolbar.", "InkFlow"); Shutdown(); return; }
            installerGuard = new Mutex(false, "Local\\InkFlow.Running");
            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("InkFlow.Resources.Theme.xaml"))
                    Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
                controller = new AppController(); controller.Start();
            }
            catch (Exception ex) { MessageBox.Show("InkFlow could not start:\n" + ex.Message, "InkFlow", MessageBoxButton.OK, MessageBoxImage.Error); Shutdown(1); }
        }
        protected override void OnExit(ExitEventArgs e)
        {
            controller?.Dispose(); installerGuard?.Dispose(); instance?.Dispose(); base.OnExit(e);
        }
    }
}
