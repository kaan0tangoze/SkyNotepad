// Librarys
using System;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace SkyNotepad.Helpers
{
    /// <summary>
    /// Replacements for the UWP-only APIs (Window.Current, ApplicationView, CoreApplicationViewTitleBar...)
    /// </summary>
    public static class WindowHelper
    {
        /// <summary>
        /// Native window handle (HWND) of the main window. Needed by pickers and the share UI.
        /// </summary>
        public static IntPtr WindowHandle => WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);

        /// <summary>
        /// AppWindow of the main window (full screen, compact overlay, title bar colors...)
        /// </summary>
        public static AppWindow AppWindow => App.MainWindow.AppWindow;

        /// <summary>
        /// Root frame of the main window (the old Window.Current.Content as Frame)
        /// </summary>
        public static Frame RootFrame => App.MainWindow?.Content as Frame;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>
        /// Shows the main window in front of other windows, restoring it when it is minimized
        /// </summary>
        public static void BringToFront()
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter && presenter.State == OverlappedPresenterState.Minimized)
            {
                presenter.Restore();
            }
            SetForegroundWindow(WindowHandle);
        }

        /// <summary>
        /// Hides default title bar and replaces it with the given XAML element (drag region)
        /// </summary>
        /// <param name="dragRegion">Element that will be used as the drag region</param>
        public static void SetCustomTitleBar(UIElement dragRegion)
        {
            Window window = App.MainWindow;

            // Hide default title bar.
            window.ExtendsContentIntoTitleBar = true;

            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                AppWindowTitleBar titleBar = window.AppWindow.TitleBar;

                // Set caption buttons background to transparent.
                titleBar.ButtonBackgroundColor = Colors.Transparent;

                // Match the 48px custom title bar row
                titleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
            }

            // Set XAML element as a drag region.
            window.SetTitleBar(dragRegion);
        }
    }
}
