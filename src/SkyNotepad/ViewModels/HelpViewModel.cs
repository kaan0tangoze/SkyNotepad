// Librarys
using System.Windows.Input;
using Microsoft.UI.Xaml.Controls;

// From Project
using SkyNotepad.Helpers;
using SkyNotepad.Views.Settings;

namespace SkyNotepad.ViewModels
{
    public class HelpViewModel
    {
        // Help Menu Items
        public ICommand SettingsCommand { get; }

        /// <summary>
        /// Loads Commands
        /// </summary>
        public HelpViewModel()
        {
            SettingsCommand = new RelayCommand(ViewSettings);
        }

        /// <summary>
        /// Opens Settings menu
        /// </summary>
        private void ViewSettings()
        {
            if (WindowHelper.RootFrame is Frame rootFrame)
            {
                rootFrame.Navigate(typeof(SettingsPage));
            }
        }
    }
}
