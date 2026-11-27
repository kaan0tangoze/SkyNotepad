// Librarys
using System;
using Windows.Foundation;
using Windows.ApplicationModel.DataTransfer;

// Project Folders
using SkyNotepad.Helpers;

namespace SkyNotepad.Services
{
    public static class SharingService
    {
        private static bool _isInitialized;
        private static Func<string> _textProvider;

        /// <summary>
        /// Loads share service. The DataRequested handler is registered only once for the window.
        /// </summary>
        /// <param name="textProvider">Returns the text that will be shared</param>
        public static void ShareLoad(Func<string> textProvider)
        {
            _textProvider = textProvider;

            if (_isInitialized)
            {
                return;
            }

            DataTransferManager dataTransferManager = DataTransferManagerHelper.GetForWindow(WindowHelper.WindowHandle);
            dataTransferManager.DataRequested += new TypedEventHandler<DataTransferManager, DataRequestedEventArgs>(DataRequested);
            _isInitialized = true;
        }

        /// <summary>
        /// Shows share UI
        /// </summary>
        public static void ShowShareUI()
        {
            DataTransferManagerHelper.ShowShareUIForWindow(WindowHelper.WindowHandle);
        }

        /// <summary>
        /// Shares you text to selected people/e-mail
        /// </summary>
        /// <param name="sender">Data Transfer Manager</param>
        /// <param name="e">Data Request</param>
        private static void DataRequested(DataTransferManager sender, DataRequestedEventArgs e)
        {
            DataRequest request = e.Request;
            request.Data.Properties.Title = "SkyNotepad Sharing Service";
            request.Data.Properties.Description = "Share your Document to selected people/E-Mail";
            request.Data.Properties.ApplicationName = "SkyNotepad";
            request.Data.SetText(_textProvider?.Invoke() ?? string.Empty);
        }
    }
}
