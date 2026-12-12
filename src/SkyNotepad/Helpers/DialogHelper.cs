// Librarys
using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace SkyNotepad.Helpers
{
    public static class DialogHelper
    {
        /// <summary>
        /// Shows a ContentDialog. In WinUI 3 a ContentDialog must have its XamlRoot set before ShowAsync.
        /// </summary>
        /// <param name="dialog">Dialog to show</param>
        /// <param name="xamlRoot">Optional XamlRoot, uses the main window content when null</param>
        public static async Task<ContentDialogResult> ShowAsync(ContentDialog dialog, XamlRoot xamlRoot = null)
        {
            FrameworkElement root = App.MainWindow.Content as FrameworkElement;
            dialog.XamlRoot = xamlRoot ?? root?.XamlRoot;

            // Dialogs open in a popup and do not inherit the theme of the page, so pass it on
            if (root != null)
            {
                dialog.RequestedTheme = root.RequestedTheme;
            }

            return await dialog.ShowAsync();
        }
    }
}
