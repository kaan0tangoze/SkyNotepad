// Librarys
using System;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.UI;

namespace SkyNotepad.Services
{
    /// <summary>
    /// Theme the user can pick in Settings > Appearance
    /// </summary>
    public enum AppTheme
    {
        System,
        Light,
        Dark
    }

    /// <summary>
    /// Saves, loads and applies the application theme.
    /// Application.RequestedTheme cannot change while the app runs in WinUI 3,
    /// so the theme is set on the window's root element instead.
    /// </summary>
    public static class ThemeService
    {
        private const string SettingsKey = "AppTheme";

        private static FrameworkElement observedRoot;

        /// <summary>
        /// Theme saved by the user (System when nothing is saved yet)
        /// </summary>
        public static AppTheme CurrentTheme
        {
            get
            {
                return Enum.TryParse(ApplicationSettings.GetSettings(SettingsKey), out AppTheme theme)
                    ? theme
                    : AppTheme.System;
            }
        }

        /// <summary>
        /// Saves the theme and applies it to the main window
        /// </summary>
        /// <param name="theme">Theme to use</param>
        public static void SetTheme(AppTheme theme)
        {
            ApplicationSettings.SaveSettings(SettingsKey, theme);
            ApplyTheme();
        }

        /// <summary>
        /// Applies the saved theme to the main window content and the title bar buttons
        /// </summary>
        public static void ApplyTheme()
        {
            if (App.MainWindow?.Content is not FrameworkElement root)
            {
                return;
            }

            root.RequestedTheme = CurrentTheme switch
            {
                AppTheme.Light => ElementTheme.Light,
                AppTheme.Dark => ElementTheme.Dark,
                _ => ElementTheme.Default
            };

            // Follow Windows theme changes while "Use system setting" is selected
            if (!ReferenceEquals(observedRoot, root))
            {
                if (observedRoot != null)
                {
                    observedRoot.ActualThemeChanged -= Root_ActualThemeChanged;
                }
                root.ActualThemeChanged += Root_ActualThemeChanged;
                observedRoot = root;
            }

            UpdateTitleBarButtons(root.ActualTheme);
        }

        private static void Root_ActualThemeChanged(FrameworkElement sender, object args)
        {
            UpdateTitleBarButtons(sender.ActualTheme);
        }

        /// <summary>
        /// Caption buttons (minimize, maximize, close) are drawn by the system,
        /// so their colors are set by hand to match the theme.
        /// </summary>
        /// <param name="theme">Actual theme of the window content</param>
        public static void UpdateTitleBarButtons(ElementTheme theme)
        {
            if (App.MainWindow == null || !AppWindowTitleBar.IsCustomizationSupported())
            {
                return;
            }

            AppWindowTitleBar titleBar = App.MainWindow.AppWindow.TitleBar;
            bool isDark = theme == ElementTheme.Dark;

            Color foreground = isDark ? Colors.White : Colors.Black;
            Color inactiveForeground = isDark ? Color.FromArgb(255, 160, 160, 160) : Color.FromArgb(255, 110, 110, 110);
            Color hoverBackground = isDark ? Color.FromArgb(255, 45, 45, 45) : Color.FromArgb(255, 233, 233, 233);
            Color pressedBackground = isDark ? Color.FromArgb(255, 60, 60, 60) : Color.FromArgb(255, 225, 225, 225);

            // Default
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonForegroundColor = foreground;

            // Hover
            titleBar.ButtonHoverBackgroundColor = hoverBackground;
            titleBar.ButtonHoverForegroundColor = foreground;

            // Inactive
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveForegroundColor = inactiveForeground;

            // Pressed
            titleBar.ButtonPressedBackgroundColor = pressedBackground;
            titleBar.ButtonPressedForegroundColor = foreground;
        }
    }
}
