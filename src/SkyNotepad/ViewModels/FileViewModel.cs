// Imported Librarys
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        // Open tabs
        public TabsViewModel Tabs { get; }

        // Menu Items Commands
        public ICommand NewCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand SaveAsCommand { get; }
        public ICommand OpenCommand { get; }
        public ICommand CloseTabCommand { get; }
        public ICommand ExitRequestCommand { get; }
        public ICommand ExitCommand { get; }

        /// <summary>
        /// Loads Commands
        /// </summary>
        /// <param name="_document">Document shown in the editor</param>
        /// <param name="_tabs">Open tabs</param>
        public FileViewModel(DocumentModel _document, TabsViewModel _tabs)
        {
            Document = _document;
            Tabs = _tabs;
            NewCommand = new RelayCommand(NewFile);
            SaveCommand = new RelayCommand(async () => await SaveAsync());
            SaveAsCommand = new RelayCommand(async () => await SaveAsAsync());
            OpenCommand = new RelayCommand(OpenFile);
            CloseTabCommand = new RelayCommand(async () => await CloseTabAsync(Tabs.SelectedTab));
            ExitRequestCommand = new RelayCommand(ExitRequest);
            ExitCommand = new RelayCommand(Exit); 
            
            CreateNewFile();
            Tabs.SelectedTab?.Update(Document.FileName, Document.FilePath, Document.IsDirty);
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
            Document.MarkAsSaved();
        }

        /// <summary>
        /// Creates new file in a new tab, the open files stay open
        /// </summary>
        private void NewFile()
        {
            Tabs.AddNewTab();
        }

        /// <summary>
        /// Closes a tab, after asking to save its unsaved changes
        /// </summary>
        /// <param name="tab">Tab to close</param>
        /// <returns>True when the tab was closed</returns>
        public async Task<bool> CloseTabAsync(DocumentTab tab)
        {
            if (tab == null || DialogHelper.IsDialogOpen)
            {
                return false;
            }

            if (Tabs.IsTabDirty(tab))
            {
                // The dialog names the file, so its tab is shown while the question is asked
                Tabs.SelectedTab = tab;
                if (!await ConfirmDiscardChangesAsync())
                {
                    return false;
                }
            }

            Tabs.RemoveTab(tab);
            return true;
        }

        /// <summary>
        /// Asks to save every tab with unsaved changes, one by one, before the window closes
        /// </summary>
        /// <returns>True when the window can close, false when the user pressed Cancel or a save failed</returns>
        public async Task<bool> ConfirmCloseAllTabsAsync()
        {
            foreach (DocumentTab tab in Tabs.Tabs.ToList())
            {
                if (Tabs.IsTabDirty(tab))
                {
                    Tabs.SelectedTab = tab;
                    if (!await ConfirmDiscardChangesAsync())
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// True when any open tab has unsaved changes
        /// </summary>
        public bool HasUnsavedTabs => Tabs.Tabs.Any(tab => Tabs.IsTabDirty(tab));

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
                    await FileIO.WriteTextAsync(storageFile, Document.Text);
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
                    await FileIO.WriteTextAsync(storageFile, Document.Text);
                    FileUpdateStatus updateStatus = await CachedFileManager.CompleteUpdatesAsync(storageFile);
                    Document.FileToken = StorageApplicationPermissions.FutureAccessList.Add(storageFile);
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

                // Every picked file opens in its own tab
                var storageFiles = await openPicker.PickMultipleFilesAsync();
                foreach (StorageFile storageFile in storageFiles)
                {
                    await OpenFileInTabAsync(storageFile);
                }
            }
            catch
            {
                await ShowErrorDialogAsync("File Couldn't Opened! Try Again.", OpenCommand);
            }
        }

        /// <summary>
        /// Opens files that were dragged and dropped onto the window, each in its own tab
        /// </summary>
        /// <param name="storageFiles">Dropped files</param>
        public async Task OpenDroppedFilesAsync(IReadOnlyList<StorageFile> storageFiles)
        {
            // The picker only offers these types, so a drop follows the same rule
            List<StorageFile> supportedFiles = storageFiles
                .Where(file => FileExtensionProvider.SupportedFileExtensions.Contains(file.FileType.ToLowerInvariant()))
                .ToList();
            List<string> failedFiles = new List<string>();

            foreach (StorageFile storageFile in supportedFiles)
            {
                try
                {
                    await OpenFileInTabAsync(storageFile);
                }
                catch
                {
                    failedFiles.Add(storageFile.Name);
                }
            }

            if (supportedFiles.Count < storageFiles.Count)
            {
                await ShowMessageDialogAsync("Only " + string.Join(" and ", FileExtensionProvider.SupportedFileExtensions) + " files can be opened.");
            }
            else if (failedFiles.Count > 0)
            {
                await ShowMessageDialogAsync("File Couldn't Opened! Try Again.\n" + string.Join("\n", failedFiles));
            }
        }

        /// <summary>
        /// Opens a file in a new tab. A file that is already open is only selected.
        /// </summary>
        /// <param name="storageFile">File to open</param>
        private async Task OpenFileInTabAsync(StorageFile storageFile)
        {
            if (Tabs.SelectTabWithFile(storageFile.Path))
            {
                return;
            }

            // Read before the tab is made, so a file that can not be read leaves no empty tab
            string text;
            var stream = await storageFile.OpenAsync(FileAccessMode.Read);
            using (StreamReader sReader = new StreamReader(stream.AsStream()))
            {
                text = sReader.ReadToEnd();
            }

            Tabs.PrepareTabForFile();
            Document.Text = text;

            // Without a token "Save" has no file to write to (it used to throw for opened files)
            Document.FileToken = StorageApplicationPermissions.FutureAccessList.Add(storageFile);
            Document.FileName = storageFile.Name;
            Document.FilePath = storageFile.Path;
            Document.FileType = storageFile.FileType;
            Document.DateCreated = storageFile.DateCreated.ToString();
            Document.IsSaved = true;
            Document.MarkAsSaved();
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
            if (HasUnsavedTabs)
            {
                // The save dialogs already ask, so a second "Exit?" dialog is not needed
                if (await ConfirmCloseAllTabsAsync())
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
            Application.Current.Exit();
        }
    }
}
