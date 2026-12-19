// Imported Librarys
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;
using Windows.Storage.Provider;

// Project Folders
using SkyNotepad.Helpers;
using SkyNotepad.Models;
using SkyNotepad.Services;

namespace SkyNotepad.ViewModels
{
    public class FileViewModel
    {
        // Document Model
        public DocumentModel Document { get; set; }

        // Menu Items Commands
        public ICommand NewCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand SaveAsCommand { get; }
        public ICommand OpenCommand { get; }
        public ICommand ExitRequestCommand { get; }
        public ICommand ExitCommand { get; }

        /// <summary>
        /// Loads Commands
        /// </summary>
        /// <param name="_document"></param>
        public FileViewModel(DocumentModel _document)
        {
            Document = _document;
            NewCommand = new RelayCommand(NewFile);
            SaveCommand = new RelayCommand(async () => await SaveAsync());
            SaveAsCommand = new RelayCommand(async () => await SaveAsAsync());
            OpenCommand = new RelayCommand(OpenFile);
            ExitRequestCommand = new RelayCommand(ExitRequest);
            ExitCommand = new RelayCommand(Exit); 
            
            CreateNewFile();
        }

        /// <summary>
        /// Creates new file while first run on application
        /// </summary>
        private void CreateNewFile()
        {
            Document.FileName = "Untitled";
            Document.FilePath = string.Empty;
            Document.FileType = string.Empty;
            Document.Text = string.Empty;
            Document.LineEnding = "\r\n";
            Document.IsSaved = false;
            Document.DateCreated = string.Empty;
            Document.MarkAsSaved();
        }

        /// <summary>
        /// Creates new file
        /// </summary>
        private async void NewFile()
        {
            if (!await ConfirmDiscardChangesAsync())
            {
                return;
            }

            Document.FileName = "Untitled";
            Document.FilePath = string.Empty;
            Document.FileType = string.Empty;
            Document.Text = string.Empty;
            Document.LineEnding = "\r\n";
            Document.IsSaved = false;
            Document.DateCreated = string.Empty;
            Document.MarkAsSaved();
        }

        /// <summary>
        /// Asks to save the unsaved changes before they are replaced or closed
        /// </summary>
        /// <returns>True when the caller can go on, false when the user pressed Cancel or the save failed</returns>
        public async Task<bool> ConfirmDiscardChangesAsync()
        {
            if (!Document.IsDirty)
            {
                return true;
            }

            ContentDialog saveDialog = new ContentDialog()
            {
                Title = "SkyNotepad",
                Content = "Do you want to save changes to " + Document.FileName + "?",
                PrimaryButtonText = "Save",
                SecondaryButtonText = "Don't save",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };

            switch (await DialogHelper.ShowAsync(saveDialog))
            {
                case ContentDialogResult.Primary:
                    return await SaveAsync();
                case ContentDialogResult.Secondary:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Saves current file
        /// </summary>
        /// <returns>True when the file was saved</returns>
        private async Task<bool> SaveAsync()
        {
            if (Document.IsSaved == true)
            {
                try
                {
                    StorageFile storageFile = await StorageApplicationPermissions.FutureAccessList.GetFileAsync(Document.FileToken);
                    await FileIO.WriteTextAsync(storageFile, Document.GetTextForSave());
                    Document.MarkAsSaved();
                    return true;
                }
                catch
                {
                    // Called from async void commands: an unhandled exception here would crash the app
                    await ShowErrorDialogAsync("File Couldn't Saved! Try Again.", SaveCommand);
                    return false;
                }
            }
            else
            {
                return await SaveAsAsync();
            }
        }

        /// <summary>
        /// Saves copy of current file
        /// </summary>
        /// <returns>True when the file was saved</returns>
        private async Task<bool> SaveAsAsync()
        {
            try
            {
                FileSavePicker savePicker = new FileSavePicker()
                {
                    SuggestedFileName = "Untitled",
                    SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                    DefaultFileExtension = ".txt"
                };
                savePicker.FileTypeChoices.Add("Text Document", new List<string>() { ".txt" });
                savePicker.FileTypeChoices.Add("Markdown Source File", new List<string>() { ".md" });

                // WinUI 3 desktop: pickers must be associated with the window handle
                WinRT.Interop.InitializeWithWindow.Initialize(savePicker, WindowHelper.WindowHandle);

                StorageFile storageFile = await savePicker.PickSaveFileAsync();
                if (storageFile != null)
                {
                    CachedFileManager.DeferUpdates(storageFile);
                    await FileIO.WriteTextAsync(storageFile, Document.GetTextForSave());
                    FileUpdateStatus updateStatus = await CachedFileManager.CompleteUpdatesAsync(storageFile);
                    SetFile(storageFile);
                    Document.FileName = storageFile.Name;
                    Document.FilePath = storageFile.Path;
                    Document.FileType = storageFile.FileType;
                    Document.DateCreated = storageFile.DateCreated.ToString();
                    Document.IsSaved = true;
                    Document.MarkAsSaved();
                    return true;
                }
                // Picker closed without a file
                return false;
            }
            catch
            {
                await ShowErrorDialogAsync("File Couldn't Saved! Try Again.", SaveAsCommand);
                return false;
            }
        }

        /// <summary>
        /// Opens file
        /// </summary>
        private async void OpenFile()
        {
            if (!await ConfirmDiscardChangesAsync())
            {
                return;
            }

            try
            {
                FileOpenPicker openPicker = new FileOpenPicker()
                {
                    ViewMode = PickerViewMode.Thumbnail,
                    SuggestedStartLocation = PickerLocationId.DocumentsLibrary
                };
                // Adds all supported file extensions to open file dialog
                foreach (string FileExtension in FileExtensionProvider.SupportedFileExtensions)
                {
                    openPicker.FileTypeFilter.Add(FileExtension);
                }

                // WinUI 3 desktop: pickers must be associated with the window handle
                WinRT.Interop.InitializeWithWindow.Initialize(openPicker, WindowHelper.WindowHandle);

                StorageFile storageFile = await openPicker.PickSingleFileAsync();
                if (storageFile != null)
                {
                    await LoadFileAsync(storageFile);
                }
            }
            catch
            {
                await ShowErrorDialogAsync("File Couldn't Opened! Try Again.", OpenCommand);
            }
        }

        /// <summary>
        /// Opens a file that was dragged and dropped onto the window
        /// </summary>
        /// <param name="storageFile">Dropped file</param>
        public async Task OpenDroppedFileAsync(StorageFile storageFile)
        {
            // The picker only offers these types, so a drop follows the same rule
            if (!FileExtensionProvider.SupportedFileExtensions.Contains(storageFile.FileType.ToLowerInvariant()))
            {
                await ShowMessageDialogAsync("Only " + string.Join(" and ", FileExtensionProvider.SupportedFileExtensions) + " files can be opened.");
                return;
            }

            if (!await ConfirmDiscardChangesAsync())
            {
                return;
            }

            try
            {
                await LoadFileAsync(storageFile);
            }
            catch
            {
                await ShowMessageDialogAsync("File Couldn't Opened! Try Again.");
            }
        }

        /// <summary>
        /// Reads a file into the document
        /// </summary>
        /// <param name="storageFile">File to open</param>
        private async Task LoadFileAsync(StorageFile storageFile)
        {
            // Read access is enough here, and it also works for read-only files
            var stream = await storageFile.OpenAsync(FileAccessMode.Read);
            using (StreamReader sReader = new StreamReader(stream.AsStream()))
            {
                string text = sReader.ReadToEnd();
                Document.LineEnding = DocumentModel.DetectLineEnding(text);
                Document.Text = text;
            }

            // Without a token "Save" has no file to write to (it used to throw for opened files)
            SetFile(storageFile);
            Document.FileName = storageFile.Name;
            Document.FilePath = storageFile.Path;
            Document.FileType = storageFile.FileType;
            Document.DateCreated = storageFile.DateCreated.ToString();
            Document.IsSaved = true;
            Document.MarkAsSaved();
        }

        /// <summary>
        /// Gives the document access to its file and puts the file on the recent files list
        /// </summary>
        /// <param name="storageFile">Opened or saved file</param>
        private void SetFile(StorageFile storageFile)
        {
            // The FutureAccessList holds at most 1000 files, so the token of the previous file is given back
            if (!string.IsNullOrEmpty(Document.FileToken))
            {
                try
                {
                    StorageApplicationPermissions.FutureAccessList.Remove(Document.FileToken);
                }
                catch
                {
                    // Windows may have dropped the token already
                }
            }
            Document.FileToken = StorageApplicationPermissions.FutureAccessList.Add(storageFile);

            RecentFilesService.Add(storageFile);
        }

        /// <summary>
        /// Opens a file from File > Open recent
        /// </summary>
        /// <param name="recentFile">Entry of the recent files list</param>
        public async Task OpenRecentFileAsync(RecentFile recentFile)
        {
            if (!await ConfirmDiscardChangesAsync())
            {
                return;
            }

            StorageFile storageFile = await RecentFilesService.GetFileAsync(recentFile);
            if (storageFile == null)
            {
                await ShowMessageDialogAsync(recentFile.Path + " couldn't be found. It was moved, renamed or deleted, so it is removed from the recent files.");
                return;
            }

            try
            {
                await LoadFileAsync(storageFile);
            }
            catch
            {
                await ShowMessageDialogAsync("File Couldn't Opened! Try Again.");
            }
        }

        /// <summary>
        /// Opens the document of the last session again, with its unsaved text
        /// </summary>
        /// <param name="state">Saved session</param>
        public async Task RestoreSessionAsync(SessionState state)
        {
            // Only one document can be open for now: the active one is restored
            if (state?.Documents == null || state.Documents.Count == 0)
            {
                return;
            }
            SessionDocument saved = state.Documents[Math.Clamp(state.ActiveIndex, 0, state.Documents.Count - 1)];

            StorageFile storageFile = null;
            if (!string.IsNullOrEmpty(saved.FileToken))
            {
                try
                {
                    storageFile = await StorageApplicationPermissions.FutureAccessList.GetFileAsync(saved.FileToken);
                }
                catch
                {
                    // The file was moved, renamed or deleted
                }
            }

            if (storageFile != null)
            {
                try
                {
                    // The file on the disk is the saved state, so the restored text shows as a change to it
                    await LoadFileAsync(storageFile);
                }
                catch
                {
                    storageFile = null;
                }
            }

            if (storageFile == null)
            {
                if (!saved.IsDirty || string.IsNullOrEmpty(saved.Text))
                {
                    // Nothing that is not on the disk already
                    return;
                }

                // Keeps the text even when its file is gone; Save asks for a new place
                Document.FileName = string.IsNullOrEmpty(saved.FileName) ? "Untitled" : saved.FileName;
                Document.FilePath = string.Empty;
                Document.FileType = saved.FileType ?? string.Empty;
                Document.Text = string.Empty;
                Document.LineEnding = "\r\n";
                Document.IsSaved = false;
                Document.DateCreated = string.Empty;
                Document.FileToken = null;
                Document.MarkAsSaved();
            }

            if (saved.IsDirty && saved.Text != null)
            {
                Document.Text = saved.Text;
            }
        }

        /// <summary>
        /// Saves the session for the next launch (does nothing when the setting is off)
        /// </summary>
        public void SaveSession()
        {
            SessionService.Save(new[] { Document });
        }

        /// <summary>
        /// Shows an error dialog with only an "OK" button
        /// </summary>
        /// <param name="message">Error message</param>
        private async Task ShowMessageDialogAsync(string message)
        {
            ContentDialog errorDialog = new ContentDialog()
            {
                Title = "Error",
                CloseButtonText = "OK",
                DefaultButton = ContentDialogButton.Close,
                Content = message
            };
            await DialogHelper.ShowAsync(errorDialog);
        }

        /// <summary>
        /// Shows an error dialog with a "Try Again" button
        /// </summary>
        /// <param name="message">Error message</param>
        /// <param name="retryCommand">Command that runs when the user presses "Try Again"</param>
        private async Task ShowErrorDialogAsync(string message, ICommand retryCommand)
        {
            ContentDialog errorDialog = new ContentDialog()
            {
                Title = "Error",
                CloseButtonText = "OK",
                PrimaryButtonText = "Try Again",
                DefaultButton = ContentDialogButton.Close,
                Content = message,
                PrimaryButtonCommand = retryCommand
            };
            await DialogHelper.ShowAsync(errorDialog);
        }

        /// <summary>
        /// Sends request for exit
        /// </summary>
        private async void ExitRequest()
        {
            // With session restore the unsaved text comes back on the next launch, so there is nothing to ask
            if (Document.IsDirty && !SessionService.IsEnabled)
            {
                // The save dialog already asks, so a second "Exit?" dialog is not needed
                if (await ConfirmDiscardChangesAsync())
                {
                    Exit();
                }
                return;
            }

            ContentDialog saveRememberDialog = new ContentDialog()
            {
                Title = "Warning",
                Content = "Do you want to Exit from SkyNotepad?",
                CloseButtonText = "Cancel",
                PrimaryButtonText = "Exit",
                PrimaryButtonCommand = ExitCommand
            };
            await DialogHelper.ShowAsync(saveRememberDialog);
        }

        /// <summary>
        /// Exits from SkyNotepad
        /// </summary>
        private void Exit()
        {
            // Application.Exit does not raise AppWindow.Closing, so the session is saved here
            SaveSession();
            Application.Current.Exit();
        }
    }
}
