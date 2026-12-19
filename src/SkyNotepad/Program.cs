using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace SkyNotepad
{
    /// <summary>
    /// Entry point. Only one SkyNotepad runs at a time: opening a file from File Explorer while the
    /// app is open hands the file to the open window, which shows it in a new tab.
    /// </summary>
    public static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(uint dwProcessId);

        [STAThread]
        private static int Main(string[] args)
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();

            if (RedirectToOpenInstance())
            {
                return 0;
            }

            Application.Start(p =>
            {
                DispatcherQueueSynchronizationContext context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                _ = new App();
            });
            return 0;
        }

        /// <summary>
        /// Sends this activation (and the files in it) to the SkyNotepad that is already open
        /// </summary>
        /// <returns>True when another instance took the activation, so this one ends</returns>
        private static bool RedirectToOpenInstance()
        {
            AppInstance mainInstance;
            AppActivationArguments activation;
            try
            {
                activation = AppInstance.GetCurrent().GetActivatedEventArgs();
                mainInstance = AppInstance.FindOrRegisterForKey("main");
            }
            catch
            {
                // Without app lifecycle support every launch runs on its own
                return false;
            }

            if (mainInstance.IsCurrent)
            {
                mainInstance.Activated += App.OnRedirectedActivation;
                return false;
            }

            // The open window may bring itself to the front
            AllowSetForegroundWindow(mainInstance.ProcessId);

            // Redirected from a worker thread, so this STA thread does not wait on itself
            Task.Run(() => mainInstance.RedirectActivationToAsync(activation).AsTask()).Wait();
            return true;
        }
    }
}
