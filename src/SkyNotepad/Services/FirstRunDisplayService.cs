// Imported Librarys
using System;
using System.Threading.Tasks;

// Project Folders
using SkyNotepad.Helpers;
using SkyNotepad.Views.Dialogs;

namespace SkyNotepad.Services
{
    public static class FirstRunDisplayService
    {
        private static bool IsShown = false;

        internal static Task ShowIfAppropriateAsync()
        {
            TaskCompletionSource tcs = new TaskCompletionSource();

            App.MainWindow.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    if (AppLaunchInfo.IsFirstRun && !IsShown)
                    {
                        IsShown = true;
                        WindowHelper.RootFrame?.Navigate(typeof(FirstRunDialog));
                    }
                    tcs.SetResult();
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });

            return tcs.Task;
        }
    }
}
