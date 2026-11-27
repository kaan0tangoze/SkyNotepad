// Librarys
using System.Windows.Input;

// Project Folders
using SkyNotepad.Helpers;
using SkyNotepad.Services;

namespace SkyNotepad.ViewModels
{
    public class ShareViewModel
    {
        // Commands
        public ICommand ShareCommand { get; }

        /// <summary>
        /// Loads commands
        /// </summary>
        public ShareViewModel()
        {
            ShareCommand = new RelayCommand(Share);
        }

        /// <summary>
        /// Shares text to selected people/e-mail
        /// (SharingService.ShareLoad(...) has to be called once by the page that owns the text)
        /// </summary>
        private void Share()
        {
            SharingService.ShowShareUI();
        }
    }
}
