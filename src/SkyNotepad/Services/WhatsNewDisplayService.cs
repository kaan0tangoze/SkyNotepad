// Imported Librarys
using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;

// Projects Folders
using SkyNotepad.Helpers;
using SkyNotepad.Views.Dialogs;

namespace SkyNotepad.Services
{
    public static class WhatsNewDisplayService
    {
        private static bool shown = false;

        internal static Task ShowIfAppropriateAsync()
        {
            TaskCompletionSource tcs = new TaskCompletionSource();

            App.MainWindow.DispatcherQueue.TryEnqueue(async () =>
            {
                try
                {
                    if (AppLaunchInfo.IsAppUpdated && !shown)
                    {
                        shown = true;
                        ContentDialog whatsNewDialog = new ContentDialog()
                        {
                            Title = "What's New In This Version?",
                            Content = new WhatsNewDialog(),
                            CloseButtonText = "Close"
                        };
                        await DialogHelper.ShowAsync(whatsNewDialog);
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
