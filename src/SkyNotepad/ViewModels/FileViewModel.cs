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
            SaveCommand = new RelayCommand(SaveFile);
            SaveAsCommand = new RelayCommand(SaveFileAs);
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
            Document.IsSaved = false;
            Document.DateCreated = string.Empty;
            Document.AppTitle = Document.FileName + " - SkyNotepad Preview";
        }

        /// <summary>
        /// Creates new file
        /// </summary>
        private void NewFile()
        {
            Document.FileName = "Untitled";
            Document.FilePath = string.Empty;
            Document.FileType = string.Empty;
            Document.Text = string.Empty;
            Document.IsSaved = false;
            Document.DateCreated = string.Empty;
            Document.AppTitle = Document.FileName + " - SkyNotepad Preview";
        }

        /// <summary>
        /// Saves current file
        /// </summary>
        private async void SaveFile()
        {
            if (Document.IsSaved == true)
            {
                try
                {
                    StorageFile storageFile = await StorageApplicationPermissions.FutureAccessList.GetFileAsync(Document.FileToken);
                    await FileIO.WriteTextAsync(storageFile, Document.Text);
                }
                catch
                {
                    // async void: an unhandled exception here would crash the app
                    await ShowErrorDialogAsync("File Couldn't Saved! Try Again.", SaveCommand);
                }
            }
            else
            {
                SaveFileAs();
            }
        }

        /// <summary>
        /// Saves copy of current file
        /// </summary>
        private async void SaveFileAs()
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
                    await FileIO.WriteTextAsync(storageFile, Document.Text);
                    FileUpdateStatus updateStatus = await CachedFileManager.CompleteUpdatesAsync(storageFile);
                    Document.FileToken = StorageApplicationPermissions.FutureAccessList.Add(storageFile);
                    Document.FileName = storageFile.Name;
                    Document.FilePath = storageFile.Path;
                    Document.FileType = storageFile.FileType;
                    Document.DateCreated = storageFile.DateCreated.ToString();
                    Document.IsSaved = true;
                    Document.AppTitle = Document.FileName + " - SkyNotepad Preview";
                }
            }
            catch
            {
                await ShowErrorDialogAsync("File Couldn't Saved! Try Again.", SaveAsCommand);
            }
        }

        /// <summary>
        /// Opens file
        /// </summary>
        private async void OpenFile()
        {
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
                Document.Text = sReader.ReadToEnd();
            }

            // Without a token "Save" has no file to write to (it used to throw for opened files)
            Document.FileToken = StorageApplicationPermissions.FutureAccessList.Add(storageFile);
            Document.FileName = storageFile.Name;
            Document.FilePath = storageFile.Path;
            Document.FileType = storageFile.FileType;
            Document.DateCreated = storageFile.DateCreated.ToString();
            Document.IsSaved = true;
            Document.AppTitle = Document.FileName + " - SkyNotepad Preview";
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
            Application.Current.Exit();
        }
    }
}
