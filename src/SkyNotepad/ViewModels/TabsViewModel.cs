// Imported Librarys
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

// Project Folders
using SkyNotepad.Helpers;
using SkyNotepad.Models;

namespace SkyNotepad.ViewModels
{
    /// <summary>
    /// Keeps the open tabs. The text editor and the other view models always work on one
    /// DocumentModel; switching tabs swaps the file shown in it.
    /// </summary>
    public class TabsViewModel : ObservableObject
    {
        // Document shown in the editor (the file of the selected tab)
        private readonly DocumentModel document;

        /// <summary>
        /// Open tabs, in the order shown
        /// </summary>
        public ObservableCollection<DocumentTab> Tabs { get; } = new ObservableCollection<DocumentTab>();

        /// <summary>
        /// Raised before another tab is shown, so the page can save the cursor and view of the active tab
        /// </summary>
        public event EventHandler<DocumentTab> TabDeactivating;

        /// <summary>
        /// Raised after the file of a tab is shown in the document
        /// </summary>
        public event EventHandler<DocumentTab> TabActivated;

        private DocumentTab _selectedTab;
        /// <summary>
        /// Tab shown in the editor. Bound to the TabView, so a click on a tab switches the file.
        /// </summary>
        public DocumentTab SelectedTab
        {
            get { return _selectedTab; }
            set
            {
                // The TabView sends null while a tab is removed; there is always a selected tab
                if (value == null || ReferenceEquals(value, _selectedTab) || !Tabs.Contains(value))
                {
                    if (value == null && _selectedTab != null)
                    {
                        // Puts the selection back on the TabView
                        OnPropertyChanged(ref _selectedTab, _selectedTab);
                    }
                    return;
                }

                if (_selectedTab != null)
                {
                    TabDeactivating?.Invoke(this, _selectedTab);
                    _selectedTab.State = document.CaptureState();
                }

                OnPropertyChanged(ref _selectedTab, value);
                if (value.State != null)
                {
                    document.RestoreState(value.State);
                    value.State = null;
                }
                UpdateSelectedTab();
                TabActivated?.Invoke(this, value);
            }
        }

        /// <summary>
        /// Creates the first tab with the document that is already open
        /// </summary>
        /// <param name="_document">Document Model</param>
        public TabsViewModel(DocumentModel _document)
        {
            document = _document;
            document.PropertyChanged += Document_PropertyChanged;

            DocumentTab firstTab = new DocumentTab();
            Tabs.Add(firstTab);
            _selectedTab = firstTab;
            UpdateSelectedTab();
        }

        /// <summary>
        /// Keeps the header of the selected tab in sync with its file
        /// </summary>
        private void Document_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DocumentModel.FileName)
                || e.PropertyName == nameof(DocumentModel.FilePath)
                || e.PropertyName == nameof(DocumentModel.IsDirty))
            {
                UpdateSelectedTab();
            }
        }

        private void UpdateSelectedTab()
        {
            _selectedTab?.Update(document.FileName, document.FilePath, document.IsDirty);
        }

        /// <summary>
        /// Adds an empty "Untitled" tab after the selected one and selects it
        /// </summary>
        public void AddNewTab()
        {
            DocumentTab tab = new DocumentTab
            {
                State = new DocumentState
                {
                    Text = string.Empty,
                    SavedText = string.Empty,
                    FileName = "Untitled",
                    FilePath = string.Empty,
                    FileType = string.Empty,
                    DateCreated = string.Empty,
                    IsSaved = false
                }
            };
            int index = _selectedTab == null ? Tabs.Count : Tabs.IndexOf(_selectedTab) + 1;
            Tabs.Insert(index, tab);
            SelectedTab = tab;
        }

        /// <summary>
        /// Selects the tab that already shows a file
        /// </summary>
        /// <param name="filePath">Full path of the file</param>
        /// <returns>True when the file was already open</returns>
        public bool SelectTabWithFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            DocumentTab tab = Tabs.FirstOrDefault(item => string.Equals(
                ReferenceEquals(item, _selectedTab) ? document.FilePath : item.State?.FilePath,
                filePath, StringComparison.OrdinalIgnoreCase));
            if (tab == null)
            {
                return false;
            }
            SelectedTab = tab;
            return true;
        }

        /// <summary>
        /// Gives a tab to open a file in: the selected tab when it is still blank, a new tab otherwise
        /// </summary>
        public void PrepareTabForFile()
        {
            if (!document.IsBlank)
            {
                AddNewTab();
            }
        }

        /// <summary>
        /// True when the file of a tab has unsaved changes
        /// </summary>
        public bool IsTabDirty(DocumentTab tab)
        {
            return ReferenceEquals(tab, _selectedTab) ? document.IsDirty : tab.IsDirty;
        }

        /// <summary>
        /// Removes a tab. Removing the last tab leaves a new empty tab, so the editor always has a file.
        /// </summary>
        public void RemoveTab(DocumentTab tab)
        {
            if (!Tabs.Contains(tab))
            {
                return;
            }

            if (Tabs.Count == 1)
            {
                AddNewTab();
            }
            else if (ReferenceEquals(tab, _selectedTab))
            {
                // Like a browser, the tab on the right is shown next (the left one for the last tab)
                int index = Tabs.IndexOf(tab);
                SelectedTab = Tabs[index + 1 < Tabs.Count ? index + 1 : index - 1];
            }
            Tabs.Remove(tab);
        }

        /// <summary>
        /// Selects the next tab, or the previous one with a negative step (Ctrl+Tab, Ctrl+Shift+Tab)
        /// </summary>
        public void SelectNextTab(int step)
        {
            if (Tabs.Count < 2 || _selectedTab == null)
            {
                return;
            }
            int index = (Tabs.IndexOf(_selectedTab) + step + Tabs.Count) % Tabs.Count;
            SelectedTab = Tabs[index];
        }
    }
}
