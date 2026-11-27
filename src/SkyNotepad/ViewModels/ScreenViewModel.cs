// Librarys
using System.Windows.Input;
using Microsoft.UI.Windowing;

// From Project
using SkyNotepad.Helpers;

namespace SkyNotepad.ViewModels
{
    public class ScreenViewModel
    {
        // Application Window (resolved on use, the window doesn't exist yet when the view model is created)
        private AppWindow AppWindow => WindowHelper.AppWindow;

        // Menu Item Commands
        public ICommand FullScreenModeCommand { get; }
        public ICommand CompactOverlayCommand { get; }

        /// <summary>
        /// Loads commands
        /// </summary>
        public ScreenViewModel()
        {
            FullScreenModeCommand = new RelayCommand(ToggleFullScreen);
            CompactOverlayCommand = new RelayCommand(ToggleCompactOverlay);
        }

        /// <summary>
        /// Toggle Full Screen Mode on or off
        /// </summary>
        private void ToggleFullScreen()
        {
            if (AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen)
            {
                AppWindow.SetPresenter(AppWindowPresenterKind.Default);
            }
            else
            {
                AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
            }
        }

        /// <summary>
        /// Toggle compact overlay mode on or off
        /// </summary>
        private void ToggleCompactOverlay()
        {
            if (AppWindow.Presenter.Kind == AppWindowPresenterKind.CompactOverlay)
            {
                AppWindow.SetPresenter(AppWindowPresenterKind.Default);
            }
            else
            {
                AppWindow.SetPresenter(AppWindowPresenterKind.CompactOverlay);
            }
        }
    }
}
