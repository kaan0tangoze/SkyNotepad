// Librarys
using System;
using Microsoft.UI.Xaml.Controls;

// Project Folders
using SkyNotepad.Services;

namespace SkyNotepad.Views.Settings
{
    /// <summary>
    /// Settings page for the app theme (Light, Dark, Use system setting) and the Markdown preview position
    /// </summary>
    public sealed partial class AppearancePage : Page
    {
        // Ignores SelectionChanged while the saved value is being loaded
        private bool isLoading;

        public AppearancePage()
        {
            this.InitializeComponent();
            LoadSelectedTheme();
            LoadMarkdownPreviewPosition();
        }

        /// <summary>
        /// Selects the saved side of the Markdown preview in the combo box
        /// </summary>
        private void LoadMarkdownPreviewPosition()
        {
            isLoading = true;

            string savedPosition = MarkdownSettings.PreviewPosition.ToString();
            foreach (ComboBoxItem item in ComboBoxMarkdownPreviewPosition.Items)
            {
                if (item.Tag as string == savedPosition)
                {
                    ComboBoxMarkdownPreviewPosition.SelectedItem = item;
                    break;
                }
            }

            isLoading = false;
        }

        /// <summary>
        /// Saves the side of the Markdown preview. The main page applies it when it is shown again.
        /// </summary>
        /// <param name="sender">Combo Box</param>
        /// <param name="e"></param>
        private void ComboBoxMarkdownPreviewPosition_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isLoading)
            {
                return;
            }

            if (ComboBoxMarkdownPreviewPosition.SelectedItem is ComboBoxItem item &&
                Enum.TryParse(item.Tag as string, out MarkdownPreviewPosition position))
            {
                MarkdownSettings.PreviewPosition = position;
            }
        }

        /// <summary>
        /// Selects the saved theme in the combo box
        /// </summary>
        private void LoadSelectedTheme()
        {
            isLoading = true;

            string savedTheme = ThemeService.CurrentTheme.ToString();
            foreach (ComboBoxItem item in ComboBoxAppTheme.Items)
            {
                if (item.Tag as string == savedTheme)
                {
                    ComboBoxAppTheme.SelectedItem = item;
                    break;
                }
            }

            isLoading = false;
        }

        /// <summary>
        /// Saves and applies the theme chosen by the user
        /// </summary>
        /// <param name="sender">Combo Box</param>
        /// <param name="e"></param>
        private void ComboBoxAppTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isLoading)
            {
                return;
            }

            if (ComboBoxAppTheme.SelectedItem is ComboBoxItem item &&
                Enum.TryParse(item.Tag as string, out AppTheme theme))
            {
                ThemeService.SetTheme(theme);
            }
        }
    }
}
