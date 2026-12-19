// Librarys
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

// Project Folders
using SkyNotepad.Services;

namespace SkyNotepad.Views.Settings
{
    /// <summary>
    /// Settings page for the editor
    /// </summary>
    public sealed partial class EditorPage : Page
    {
        // Ignores Toggled while the saved value is being loaded
        private bool isLoading;

        public EditorPage()
        {
            this.InitializeComponent();

            isLoading = true;
            ToggleSwitchRestoreSession.IsOn = SessionService.IsEnabled;
            isLoading = false;
        }

        /// <summary>
        /// Turns session restore on or off. Turning it off deletes the saved session.
        /// </summary>
        /// <param name="sender">Toggle Switch</param>
        /// <param name="e">Toggled</param>
        private void ToggleSwitchRestoreSession_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoading)
            {
                SessionService.IsEnabled = ToggleSwitchRestoreSession.IsOn;
            }
        }
    }
}
