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
            Document.LineEnding = "\r\n";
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
            string text = await ReadFileAsync(storageFile);
            Tabs.PrepareTabForFile();
            ShowFile(storageFile, text);
        }

        /// <summary>
        /// Reads the text of a file
        /// </summary>
        /// <param name="storageFile">File to read</param>
        private static async Task<string> ReadFileAsync(StorageFile storageFile)
        {
            // Read access is enough here, and it also works for read-only files
            var stream = await storageFile.OpenAsync(FileAccessMode.Read);
            using (StreamReader sReader = new StreamReader(stream.AsStream()))
            {
                return sReader.ReadToEnd();
            }
        }

        /// <summary>
        /// Shows a file in the selected tab
        /// </summary>
        /// <param name="storageFile">File</param>
        /// <param name="text">Text of the file</param>
        private void ShowFile(StorageFile storageFile, string text)
        {
            Document.LineEnding = DocumentModel.DetectLineEnding(text);
            Document.Text = text;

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
        /// Gives the document a token for its file and adds the file to the recent files
        /// </summary>
        /// <param name="storageFile">File of the document</param>
        private void SetFile(StorageFile storageFile)
        {
            // The FutureAccessList holds at most 1000 files, so the token of the previous file is given back
            // (a file opened in a new tab has no token yet, so other tabs keep theirs)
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
        /// Opens a file of File > Open recent in a new tab
        /// </summary>
        /// <param name="recentFile">Recent file</param>
        public async Task OpenRecentFileAsync(RecentFile recentFile)
        {
            StorageFile storageFile = await RecentFilesService.GetFileAsync(recentFile);
            if (storageFile == null)
            {
                await ShowMessageDialogAsync(recentFile.Path + " couldn't be found. It was moved, renamed or deleted, so it is removed from the recent files.");
                return;
            }

            try
            {
                await OpenFileInTabAsync(storageFile);
            }
            catch
            {
                await ShowMessageDialogAsync("File Couldn't Opened! Try Again.");
            }
        }

        /// <summary>
        /// Opens the tabs of the last session again, with their unsaved text
        /// </summary>
        /// <param name="state">Saved session</param>
        public async Task RestoreSessionAsync(SessionState state)
        {
            if (state?.Documents == null || state.Documents.Count == 0)
            {
                return;
            }

            // Tab of each saved document, null for documents that had nothing to restore
            List<DocumentTab> restoredTabs = new List<DocumentTab>();
            foreach (SessionDocument saved in state.Documents)
            {
                restoredTabs.Add(await RestoreDocumentAsync(saved) ? Tabs.SelectedTab : null);
            }

            // Shows the tab that was selected when the app closed
            int activeIndex = Math.Clamp(state.ActiveIndex, 0, state.Documents.Count - 1);
            DocumentTab activeTab = restoredTabs[activeIndex] ?? restoredTabs.LastOrDefault(tab => tab != null);
            if (activeTab != null)
            {
                Tabs.SelectedTab = activeTab;
            }
        }

        /// <summary>
        /// Opens one document of the last session in a tab
        /// </summary>
        /// <param name="saved">Saved document</param>
        /// <returns>True when a tab was opened for it</returns>
        private async Task<bool> RestoreDocumentAsync(SessionDocument saved)
        {
            StorageFile storageFile = null;
            string text = null;
            if (!string.IsNullOrEmpty(saved.FileToken))
            {
                try
                {
                    storageFile = await StorageApplicationPermissions.FutureAccessList.GetFileAsync(saved.FileToken);
                    text = await ReadFileAsync(storageFile);
                }
                catch
                {
                    // The file was moved, renamed or deleted
                    storageFile = null;
                }
            }

            bool hasUnsavedText = saved.IsDirty && saved.Text != null;
            if (storageFile == null && (!hasUnsavedText || saved.Text.Length == 0))
            {
                // Nothing that is not on the disk already
                return false;
            }

            if (storageFile != null && Tabs.SelectTabWithFile(storageFile.Path))
            {
                // Listed twice in the session file
                return true;
            }

            Tabs.PrepareTabForFile();
            if (storageFile != null)
            {
                // The file on the disk is the saved state, so the restored text shows as a change to it
                ShowFile(storageFile, text);
            }
            else
            {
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

            if (hasUnsavedText)
            {
                Document.Text = saved.Text;
            }
            return true;
        }

        /// <summary>
        /// Saves every open tab, so the next launch opens them again
        /// </summary>
        public void SaveSession()
        {
            List<SessionDocument> documents = new List<SessionDocument>();
            int activeIndex = 0;
            foreach (DocumentTab tab in Tabs.Tabs)
            {
                if (ReferenceEquals(tab, Tabs.SelectedTab))
                {
                    activeIndex = documents.Count;
                    documents.Add(SessionService.FromDocument(Document));
                }
                else if (tab.State != null)
                {
                    documents.Add(SessionService.FromState(tab.State, tab.IsDirty));
                }
            }
            SessionService.Save(documents, activeIndex);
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
            if (HasUnsavedTabs && !SessionService.IsEnabled)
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
            // Application.Exit does not raise AppWindow.Closing, so the session is saved here
            SaveSession();
            Application.Current.Exit();
        }
    }
}
