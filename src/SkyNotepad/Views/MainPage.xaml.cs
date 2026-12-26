// Imported Librarys
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.WinUI.UI.Controls;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SkyNotepad.Helpers;
using SkyNotepad.Models;
using SkyNotepad.Services;
using SkyNotepad.ViewModels;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

// The Blank Page item template is documented at https://go.microsoft.com/fwlink/?LinkId=402352&clcid=0x409

namespace SkyNotepad.Views
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        // Document shown on the page
        private readonly DocumentModel document;

        // View mode picked for Markdown files (other files always show the source)
        private MarkdownViewMode markdownMode = MarkdownSettings.ViewMode;

        // True while the selected view mode is changed from code
        private bool isSelectingMarkdownMode;

        // Layout applied last, so the split sizes are only reset when the layout really changes
        private bool isSplitLayoutApplied;
        private MarkdownPreviewPosition appliedPreviewPosition;

        // Renders the preview a moment after typing stops in the Split mode
        private DispatcherQueueTimer previewRenderTimer;

        // Scroll viewer inside the text editor, used for synced scrolling
        private ScrollViewer editorScrollViewer;

        // Side the user scrolls in the Split mode. Only this side moves the other one.
        private ScrollViewer activeScroller;

        // Blocks shown in the View mode
        private MarkdownBlocks viewBlocks = new MarkdownBlocks();

        // Blocks are added in small groups, with a layout pass after each group. Hundreds of new blocks in
        // one layout pass end in a layout cycle error, which closes the app.
        private const int BlocksPerGroup = 30;

        // Markdown shown by each block, the same count as viewBlocks.Blocks when it was rendered
        private List<string> renderTexts = new List<string>();

        // Blocks that still have to be added to the panel: the first one and their count
        private int pendingBlockIndex;
        private int pendingBlockCount;

        // True while the next group is waiting for its turn
        private bool isAddingBlocks;

        // Scroll position to go back to once enough blocks are added again
        private double? pendingScrollOffset;

        // Searches the formatted text in the View mode (Ctrl+F)
        private readonly MarkdownPreviewFinder previewFinder;

        // Block being edited in the View mode (-1 when none, viewBlocks.Blocks.Count for a new block)
        private int editingBlockIndex = -1;

        // Text box of the block being edited
        private TextBox blockEditor;

        // Document text before the block edit started, restored with Escape
        private string textBeforeBlockEdit;

        // Document texts before and after finished block edits, for Ctrl+Z and Ctrl+Y.
        // The source TextBox does not record text set from code, so these edits need their own history.
        private readonly List<string> blockUndoTexts = new List<string>();
        private readonly List<string> blockRedoTexts = new List<string>();

        // True while the document text is set from the block edit history
        private bool isRestoringBlockHistory;

        // True while the document text is changed by a block editor
        private bool isUpdatingDocumentText;

        // True when a link was clicked, so the click does not also start editing the block
        private bool isLinkClicked;

        // True once the last session was restored (Loaded runs again after the Settings page)
        private static bool isSessionRestored;

        // Saves the session shortly after the last change, so a crash or a shutdown keeps the text
        private DispatcherQueueTimer sessionSaveTimer;

        /// <summary>
        /// Constructor for MainPage
        /// </summary>
        public MainPage()
        {
            InitializeComponent();
            SharingService.ShareLoad(() => TextBox.Text);
            RestoreSpellCheckSetting();

            document = ((MainViewModel)DataContext).File.Document;
            document.PropertyChanged += Document_PropertyChanged;

            TabsViewModel tabs = ((MainViewModel)DataContext).Tabs;
            tabs.TabDeactivating += Tabs_TabDeactivating;
            tabs.TabActivated += Tabs_TabActivated;
            // Opened and closed tabs are part of the session
            tabs.Tabs.CollectionChanged += (sender, args) => ScheduleSessionSave();
            ActualThemeChanged += (sender, args) => UpdateMarkdownTheme();

            // The TextBox handles drag events itself, so they would not reach the grid otherwise
            RootGrid.AddHandler(DragOverEvent, new DragEventHandler(RootGrid_DragOver), true);
            RootGrid.AddHandler(DropEvent, new DragEventHandler(RootGrid_Drop), true);

            // Asks to save unsaved changes when the window is closed (X button, Alt+F4, taskbar)
            WindowHelper.AppWindow.Closing += AppWindow_Closing;

            FindReplaceBar.Target = TextBox;
            previewFinder = new MarkdownPreviewFinder(MarkdownViewer, MarkdownBlocksPanel);
            AddLinkClick(TextBox);
            TextBox.PreviewKeyDown += TextBox_PreviewKeyDown;

            // A focused text box (the editor, the find box, ...) handles these keys on its own
            MenuFlyoutItem[] textBoxKeyItems =
            {
                MenuItemUndo, MenuItemRedo, MenuItemCut, MenuItemCopy, MenuItemPaste, MenuItemSelectAll
            };
            foreach (MenuFlyoutItem item in textBoxKeyItems)
            {
                foreach (KeyboardAccelerator accelerator in item.KeyboardAccelerators)
                {
                    accelerator.Invoked += TextBoxKeyAccelerator_Invoked;
                }
            }

            // Split mode: live preview and synced scrolling
            previewRenderTimer = DispatcherQueue.CreateTimer();
            previewRenderTimer.Interval = TimeSpan.FromMilliseconds(250);
            previewRenderTimer.IsRepeating = false;
            previewRenderTimer.Tick += PreviewRenderTimer_Tick;

            TextBox.Loaded += TextBox_Loaded;
            MarkdownViewer.ViewChanged += MarkdownViewer_ViewChanged;
            TextBox.PointerEntered += (sender, args) => activeScroller = editorScrollViewer;
            TextBox.GotFocus += (sender, args) => activeScroller = editorScrollViewer;
            // handledEventsToo: the TextBox handles the keys that move the caret
            TextBox.AddHandler(KeyDownEvent, new KeyEventHandler((sender, args) => activeScroller = editorScrollViewer), true);
            MarkdownViewer.PointerEntered += (sender, args) => activeScroller = MarkdownViewer;
            MarkdownViewer.GotFocus += (sender, args) => activeScroller = MarkdownViewer;

            UpdateMarkdownMode();

            sessionSaveTimer = DispatcherQueue.CreateTimer();
            sessionSaveTimer.Interval = TimeSpan.FromSeconds(2);
            sessionSaveTimer.IsRepeating = false;
            sessionSaveTimer.Tick += (sender, args) => ((MainViewModel)DataContext).File.SaveSession();

            RecentFilesService.Changed += (sender, args) => BuildRecentFilesMenu();
            BuildRecentFilesMenu();

            AddFileShortcuts();
        }

        /// <summary>
        /// Opens the files of the last session again, once per launch
        /// </summary>
        private async void RestoreSessionOnce()
        {
            if (isSessionRestored)
            {
                return;
            }
            isSessionRestored = true;

            SessionState state = SessionService.Load();
            if (state != null)
            {
                await ((MainViewModel)DataContext).File.RestoreSessionAsync(state);
            }

            // Files opened from File Explorer come after the session, so their tab is the one shown
            await OpenActivatedFilesAsync();
            App.FilesActivated += async (sender, args) => await OpenActivatedFilesAsync();
        }

        /// <summary>
        /// Opens the files SkyNotepad was launched with (File Explorer, "Open with"), each in a tab
        /// </summary>
        private async System.Threading.Tasks.Task OpenActivatedFilesAsync()
        {
            List<StorageFile> files = App.TakePendingFiles();
            if (files.Count > 0)
            {
                await ((MainViewModel)DataContext).File.OpenDroppedFilesAsync(files);
            }
        }

        /// <summary>
        /// Skips the Edit menu command of Ctrl+Z, Ctrl+Y, Ctrl+X, Ctrl+C, Ctrl+V and Ctrl+A while a
        /// text box has the focus: the text box already did it, so it would happen twice
        /// (two pastes) or in the editor while the user types in the find box.
        /// </summary>
        /// <param name="sender">Keyboard Accelerator</param>
        /// <param name="args">Invoked</param>
        private void TextBoxKeyAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            if (XamlRoot != null && FocusManager.GetFocusedElement(XamlRoot) is TextBox)
            {
                args.Handled = true;
            }
        }

        /// <summary>
        /// Shift+F3 is Find previous here. The text box would also change the case of the
        /// selected text with it, so it never gets the key.
        /// </summary>
        /// <param name="sender">Editor</param>
        /// <param name="e">Key</param>
        private void TextBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.F3
                && Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift)
                    .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
            {
                if (MenuItemFindPrevious.IsEnabled)
                {
                    FindReplaceBar.FindPrevious();
                }
                e.Handled = true;
            }
        }

        /// <summary>
        /// Saves the session 2 seconds after the document stopped changing
        /// </summary>
        private void ScheduleSessionSave()
        {
            // Changes made while the session is restored would overwrite it with an empty document
            if (!isSessionRestored || !SessionService.IsEnabled)
            {
                return;
            }
            sessionSaveTimer.Stop();
            sessionSaveTimer.Start();
        }

        /// <summary>
        /// Fills File > Open recent with the recent files list
        /// </summary>
        private void BuildRecentFilesMenu()
        {
            MenuSubItemRecent.Items.Clear();

            foreach (RecentFile recentFile in RecentFilesService.Files)
            {
                MenuFlyoutItem item = new MenuFlyoutItem()
                {
                    Text = recentFile.Name,
                    Tag = recentFile
                };
                ToolTipService.SetToolTip(item, recentFile.Path);
                AutomationProperties.SetName(item, recentFile.Name);
                item.Click += async (sender, args) =>
                    await ((MainViewModel)DataContext).File.OpenRecentFileAsync((RecentFile)((MenuFlyoutItem)sender).Tag);
                MenuSubItemRecent.Items.Add(item);
            }

            if (MenuSubItemRecent.Items.Count == 0)
            {
                MenuSubItemRecent.Items.Add(new MenuFlyoutItem() { Text = "No recent files", IsEnabled = false });
                return;
            }

            MenuSubItemRecent.Items.Add(new MenuFlyoutSeparator());
            MenuFlyoutItem clearItem = new MenuFlyoutItem() { Text = "Clear recent files" };
            clearItem.Click += (sender, args) => RecentFilesService.Clear();
            MenuSubItemRecent.Items.Add(clearItem);
        }

        /// <summary>
        /// Adds Ctrl+N, Ctrl+O, Ctrl+S and Ctrl+Alt+S to the page. On the File menu items they only worked
        /// after the menu was opened once, because WinUI creates the menu items on first open.
        /// </summary>
        private void AddFileShortcuts()
        {
            // No shortcut tooltip on the whole page, the File menu shows the shortcuts
            KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;

            FileViewModel file = ((MainViewModel)DataContext).File;
            AddShortcut(Windows.System.VirtualKey.N, Windows.System.VirtualKeyModifiers.Control, file.NewCommand);
            AddShortcut(Windows.System.VirtualKey.O, Windows.System.VirtualKeyModifiers.Control, file.OpenCommand);
            AddShortcut(Windows.System.VirtualKey.S, Windows.System.VirtualKeyModifiers.Control, file.SaveCommand);
            AddShortcut(Windows.System.VirtualKey.S, Windows.System.VirtualKeyModifiers.Control | Windows.System.VirtualKeyModifiers.Menu, file.SaveAsCommand);
        }

        private void AddShortcut(Windows.System.VirtualKey key, Windows.System.VirtualKeyModifiers modifiers, System.Windows.Input.ICommand command)
        {
            KeyboardAccelerator accelerator = new KeyboardAccelerator() { Key = key, Modifiers = modifiers };
            accelerator.Invoked += (sender, args) =>
            {
                args.Handled = true;
                // A second dialog or picker cannot open while one is shown
                if (!DialogHelper.IsDialogOpen)
                {
                    command.Execute(null);
                }
            };
            KeyboardAccelerators.Add(accelerator);
        }

        /// <summary>
        /// Stops the window from closing while there are unsaved changes, then asks to save them
        /// </summary>
        /// <param name="sender">App Window</param>
        /// <param name="args">Closing</param>
        private async void AppWindow_Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
        {
            FileViewModel file = ((MainViewModel)DataContext).File;

            // With session restore the unsaved text comes back on the next launch, so the window just closes
            if (SessionService.IsEnabled)
            {
                sessionSaveTimer.Stop();
                file.SaveSession();
                return;
            }

            if (!file.HasUnsavedTabs)
            {
                return;
            }

            // The event can not wait for the dialog, so the window stays open and closes after the answer
            args.Cancel = true;

            // Another dialog is already open (e.g. the save dialog itself): only one can be shown
            if (DialogHelper.IsDialogOpen)
            {
                return;
            }

            // Asks for each tab with unsaved changes, one by one
            if (await file.ConfirmCloseAllTabsAsync())
            {
                Application.Current.Exit();
            }
        }

        /// <summary>
        /// Saves the cursor of the tab that is left
        /// </summary>
        /// <param name="sender">Tabs View Model</param>
        /// <param name="tab">Tab that is left</param>
        private void Tabs_TabDeactivating(object sender, DocumentTab tab)
        {
            // Writes an open block edit into the file before the file is put away
            EndBlockEdit();

            tab.SelectionStart = TextBox.SelectionStart;
            tab.SelectionLength = TextBox.SelectionLength;
        }

        /// <summary>
        /// Shows the file of the selected tab with its own cursor. The Markdown mode is the same for every tab.
        /// </summary>
        /// <param name="sender">Tabs View Model</param>
        /// <param name="tab">Selected tab</param>
        private void Tabs_TabActivated(object sender, DocumentTab tab)
        {
            // The block edit history belongs to the file that was shown
            blockUndoTexts.Clear();
            blockRedoTexts.Clear();
            UpdateMarkdownMode();
            if (MarkdownViewer.Visibility == Visibility.Visible)
            {
                MarkdownViewer.ChangeView(null, 0, null, true);
            }
            ScheduleSessionSave();

            // Runs after the TextBox got the new text from the binding and after the click on the tab
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                if (!ReferenceEquals(((MainViewModel)DataContext).Tabs.SelectedTab, tab))
                {
                    return;
                }

                // Undo must not bring back the text of another tab
                TextBox.ClearUndoRedoHistory();

                int start = Math.Clamp(tab.SelectionStart, 0, TextBox.Text.Length);
                int length = Math.Clamp(tab.SelectionLength, 0, TextBox.Text.Length - start);
                TextBox.Select(start, length);
                if (TextBox.Visibility == Visibility.Visible)
                {
                    TextBox.Focus(FocusState.Programmatic);
                }
            });
        }

        /// <summary>
        /// The "+" button of the tab strip opens a new empty tab
        /// </summary>
        /// <param name="sender">Tab View</param>
        /// <param name="args">Add Tab Button Click</param>
        private void DocumentTabView_AddTabButtonClick(TabView sender, object args)
        {
            ((MainViewModel)DataContext).File.NewCommand.Execute(null);
        }

        /// <summary>
        /// The "x" button of a tab closes it, after asking to save its unsaved changes
        /// </summary>
        /// <param name="sender">Tab View</param>
        /// <param name="args">Tab Close Requested</param>
        private async void DocumentTabView_TabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args)
        {
            if (args.Item is DocumentTab tab)
            {
                await ((MainViewModel)DataContext).File.CloseTabAsync(tab);
            }
        }

        /// <summary>
        /// Tab shortcuts. Handled before the focused control gets the key: the multi-line TextBox
        /// would type a Tab for Ctrl+Tab. Ctrl+W and Ctrl+F4 close the tab, Ctrl+Tab shows the next tab,
        /// Ctrl+Shift+Tab the previous one. Ctrl+N (new tab) is in AddFileShortcuts.
        /// </summary>
        /// <param name="sender">Root Grid</param>
        /// <param name="e">Preview Key Down</param>
        private void RootGrid_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (!IsKeyDown(Windows.System.VirtualKey.Control) || IsKeyDown(Windows.System.VirtualKey.Menu))
            {
                return;
            }
            bool isShiftDown = IsKeyDown(Windows.System.VirtualKey.Shift);
            MainViewModel viewModel = (MainViewModel)DataContext;

            switch (e.Key)
            {
                // The Preview mode has no editor that could have the focus, so it does not depend on the menu
                case Windows.System.VirtualKey.F when !isShiftDown && CurrentMarkdownMode == MarkdownViewMode.Preview:
                    e.Handled = true;
                    MenuItemFind_Click(sender, e);
                    break;
                // Undo and redo of finished block edits. Typing in the source is undone by the TextBox itself.
                case Windows.System.VirtualKey.Z:
                case Windows.System.VirtualKey.Y:
                    if (IsBlockHistoryKeyTarget() && UndoBlockEdit(e.Key == Windows.System.VirtualKey.Z && !isShiftDown))
                    {
                        e.Handled = true;
                    }
                    break;
                case Windows.System.VirtualKey.Tab:
                    e.Handled = true;
                    viewModel.Tabs.SelectNextTab(isShiftDown ? -1 : 1);
                    break;
                case Windows.System.VirtualKey.W when !isShiftDown:
                case Windows.System.VirtualKey.F4 when !isShiftDown:
                    e.Handled = true;
                    viewModel.File.CloseTabCommand.Execute(null);
                    break;
            }
        }

        /// <summary>
        /// True when Ctrl+Z / Ctrl+Y may use the block edit history: no block editor is open and the focus
        /// is not in another text field (they have their own undo)
        /// </summary>
        private bool IsBlockHistoryKeyTarget()
        {
            object focused = FocusManager.GetFocusedElement(XamlRoot);
            return blockEditor == null && (!(focused is TextBox) || ReferenceEquals(focused, TextBox));
        }

        /// <summary>
        /// Undoes or redoes a finished block edit of the Split or Preview mode
        /// </summary>
        /// <param name="isUndo">True for undo, false for redo</param>
        /// <returns>True when a block edit was undone or redone</returns>
        private bool UndoBlockEdit(bool isUndo)
        {
            List<string> from = isUndo ? blockUndoTexts : blockRedoTexts;
            List<string> to = isUndo ? blockRedoTexts : blockUndoTexts;

            // Typing in the source after the block edit is undone first, by the TextBox
            if (blockEditor != null || from.Count == 0 || (isUndo ? TextBox.CanUndo : TextBox.CanRedo))
            {
                return false;
            }

            string text = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(document.Text ?? string.Empty);

            // The preview is rendered here, so it keeps its scroll position
            isRestoringBlockHistory = true;
            isUpdatingDocumentText = true;
            document.Text = text;
            isUpdatingDocumentText = false;
            isRestoringBlockHistory = false;
            TextBox.ClearUndoRedoHistory();

            if (MarkdownViewer.Visibility == Visibility.Visible)
            {
                double offset = MarkdownViewer.VerticalOffset;
                RenderMarkdownView();
                MarkdownViewer.ChangeView(null, offset, null, true);
            }
            return true;
        }

        private static bool IsKeyDown(Windows.System.VirtualKey key)
        {
            return Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        }

        /// <summary>
        /// Accepts files dragged over the window. Dragged text is left to the TextBox.
        /// </summary>
        /// <param name="sender">Root Grid</param>
        /// <param name="e">Drag Over</param>
        private void RootGrid_DragOver(object sender, DragEventArgs e)
        {
            if (e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                e.DragUIOverride.Caption = "Open";
                e.Handled = true;
            }
        }

        /// <summary>
        /// Opens the files dropped onto the window, each in its own tab
        /// </summary>
        /// <param name="sender">Root Grid</param>
        /// <param name="e">Drop</param>
        private async void RootGrid_Drop(object sender, DragEventArgs e)
        {
            if (!e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                return;
            }
            e.Handled = true;

            // Keeps the drag data available while it is read asynchronously
            var deferral = e.GetDeferral();
            System.Collections.Generic.List<StorageFile> storageFiles;
            try
            {
                var items = await e.DataView.GetStorageItemsAsync();
                // Folders are skipped
                storageFiles = items.OfType<StorageFile>().ToList();
            }
            catch
            {
                storageFiles = new System.Collections.Generic.List<StorageFile>();
            }
            finally
            {
                deferral.Complete();
            }

            if (storageFiles.Count > 0)
            {
                await ((MainViewModel)DataContext).File.OpenDroppedFilesAsync(storageFiles);
            }
        }

        /// <summary>
        /// True while the open document is a Markdown file
        /// </summary>
        private bool IsMarkdownFile =>
            string.Equals(document.FileType, ".md", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// View mode used for the open document. Files other than Markdown always show the source.
        /// </summary>
        private MarkdownViewMode CurrentMarkdownMode => IsMarkdownFile ? markdownMode : MarkdownViewMode.Source;

        /// <summary>
        /// Keeps the view mode selector and the formatted view in sync with the document
        /// </summary>
        /// <param name="sender">Document Model</param>
        /// <param name="e">Changed property</param>
        private void Document_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DocumentModel.Text) || e.PropertyName == nameof(DocumentModel.FilePath)
                || e.PropertyName == nameof(DocumentModel.IsDirty))
            {
                ScheduleSessionSave();
            }

            if (e.PropertyName == nameof(DocumentModel.Text) && !isUpdatingDocumentText && !isRestoringBlockHistory)
            {
                // A new change in the source: redoing an undone block edit would drop it
                blockRedoTexts.Clear();
            }

            if (e.PropertyName == nameof(DocumentModel.FileType))
            {
                UpdateMarkdownMode();
            }
            else if (e.PropertyName == nameof(DocumentModel.Text) && !isUpdatingDocumentText
                && MarkdownViewer.Visibility == Visibility.Visible)
            {
                if (CurrentMarkdownMode == MarkdownViewMode.Split)
                {
                    // Typed in the source: the preview follows once typing pauses
                    previewRenderTimer.Stop();
                    previewRenderTimer.Start();
                }
                else
                {
                    // Another file was opened while the formatted view is shown
                    RenderMarkdownView();
                    MarkdownViewer.ChangeView(null, 0, null, true);
                }
            }
        }

        /// <summary>
        /// Renders the preview of the Split mode after the source changed
        /// </summary>
        /// <param name="sender">Timer</param>
        /// <param name="args"></param>
        private void PreviewRenderTimer_Tick(DispatcherQueueTimer sender, object args)
        {
            // A block being edited in the preview keeps its editor; it renders when the edit ends
            if (CurrentMarkdownMode != MarkdownViewMode.Split || blockEditor != null)
            {
                return;
            }

            RenderMarkdownView();
            MarkdownViewer.UpdateLayout();
            SyncScroll(editorScrollViewer, MarkdownViewer);
        }

        /// <summary>
        /// Applies the view mode picked by the user and keeps it for the next Markdown file
        /// </summary>
        /// <param name="sender">Segmented</param>
        /// <param name="e">Selection Changed</param>
        private void MarkdownModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isSelectingMarkdownMode)
            {
                return;
            }

            if (MarkdownModeSelector.SelectedItem is FrameworkElement item
                && Enum.TryParse(item.Tag as string, out MarkdownViewMode mode)
                && mode != markdownMode)
            {
                markdownMode = mode;
                MarkdownSettings.ViewMode = mode;
                UpdateMarkdownMode();
            }
        }

        /// <summary>
        /// Shows the text editor, the formatted view or both, depending on the selected mode
        /// </summary>
        private void UpdateMarkdownMode()
        {
            MarkdownViewMode mode = CurrentMarkdownMode;
            bool showPreview = mode != MarkdownViewMode.Source;
            bool isPreviewOnly = mode == MarkdownViewMode.Preview;

            MarkdownModeSelector.Visibility = IsMarkdownFile ? Visibility.Visible : Visibility.Collapsed;
            isSelectingMarkdownMode = true;
            MarkdownModeSelector.SelectedIndex = (int)markdownMode;
            isSelectingMarkdownMode = false;

            // Closes the find bar when the searched side changes
            FindReplaceBar.Preview = isPreviewOnly ? previewFinder : null;

            previewRenderTimer?.Stop();
            if (showPreview)
            {
                RenderMarkdownView();
            }
            else
            {
                ClearMarkdownView();
            }
            MarkdownViewer.Visibility = showPreview ? Visibility.Visible : Visibility.Collapsed;
            TextBox.Visibility = isPreviewOnly ? Visibility.Collapsed : Visibility.Visible;
            UpdateEditorLayout();

            if (mode == MarkdownViewMode.Split)
            {
                // Sizes are known after the layout pass
                DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => SyncScroll(editorScrollViewer, MarkdownViewer));
            }

            // These act on the hidden text editor, so they must not change the text.
            // Block editors of the Preview mode have their own undo, cut, copy and paste.
            // Disabling the menu items also turns off their keyboard shortcuts.
            Control[] editorControls =
            {
                AppBarButtonUndo, AppBarButtonRedo, AppBarButtonCut, AppBarButtonCopy, AppBarButtonPaste,
                MenuItemUndo, MenuItemRedo, MenuItemCut, MenuItemCopy, MenuItemPaste,
                MenuSubItemSearch, MenuItemSelectAll, MenuItemTimeDate, MenuItemReplace
            };
            foreach (Control control in editorControls)
            {
                control.IsEnabled = !isPreviewOnly;
            }
        }

        /// <summary>
        /// Places the text editor and the preview in the columns of the editor grid.
        /// In the Split mode the preview takes the side picked in Settings.
        /// </summary>
        private void UpdateEditorLayout()
        {
            MarkdownViewMode mode = CurrentMarkdownMode;
            bool isSplit = mode == MarkdownViewMode.Split;
            MarkdownPreviewPosition position = MarkdownSettings.PreviewPosition;

            if (isSplit)
            {
                bool isPreviewLeft = position == MarkdownPreviewPosition.Left;
                FrameworkElement first = isPreviewLeft ? MarkdownViewer : TextBox;
                FrameworkElement second = isPreviewLeft ? TextBox : MarkdownViewer;
                Grid.SetColumn(first, 0);
                Grid.SetColumnSpan(first, 1);
                Grid.SetColumn(second, 2);
                Grid.SetColumnSpan(second, 1);

                // Half and half when the Split mode starts or the sides swap. Sizes dragged by the user stay otherwise.
                if (!isSplitLayoutApplied || appliedPreviewPosition != position)
                {
                    EditorColumnFirst.Width = new GridLength(1, GridUnitType.Star);
                    EditorColumnSecond.Width = new GridLength(1, GridUnitType.Star);
                }
                EditorColumnFirst.MinWidth = 200;
                EditorColumnSecond.MinWidth = 200;
                MarkdownSplitter.Visibility = Visibility.Visible;
            }
            else
            {
                // One side only: it takes the whole width
                foreach (FrameworkElement element in new FrameworkElement[] { TextBox, MarkdownViewer })
                {
                    Grid.SetColumn(element, 0);
                    Grid.SetColumnSpan(element, 3);
                }
                EditorColumnFirst.MinWidth = 0;
                EditorColumnSecond.MinWidth = 0;
                EditorColumnFirst.Width = new GridLength(1, GridUnitType.Star);
                EditorColumnSecond.Width = new GridLength(0);
                MarkdownSplitter.Visibility = Visibility.Collapsed;
            }

            isSplitLayoutApplied = isSplit;
            appliedPreviewPosition = position;
        }

        /// <summary>
        /// Finds the scroll viewer of the text editor once its template is loaded
        /// </summary>
        /// <param name="sender">Text Box</param>
        /// <param name="e">Loaded</param>
        private void TextBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (editorScrollViewer != null)
            {
                return;
            }

            editorScrollViewer = FindDescendant<ScrollViewer>(TextBox);
            if (editorScrollViewer != null)
            {
                editorScrollViewer.ViewChanged += EditorScrollViewer_ViewChanged;
            }
        }

        /// <summary>
        /// Moves the preview with the source in the Split mode
        /// </summary>
        /// <param name="sender">Scroll Viewer of the text editor</param>
        /// <param name="e">View Changed</param>
        private void EditorScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            if (!ReferenceEquals(activeScroller, MarkdownViewer))
            {
                SyncScroll(editorScrollViewer, MarkdownViewer);
            }
        }

        /// <summary>
        /// Moves the source with the preview in the Split mode
        /// </summary>
        /// <param name="sender">Scroll Viewer of the preview</param>
        /// <param name="e">View Changed</param>
        private void MarkdownViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            if (ReferenceEquals(activeScroller, MarkdownViewer))
            {
                SyncScroll(MarkdownViewer, editorScrollViewer);
            }
        }

        /// <summary>
        /// Scrolls one side of the Split mode to the same relative position as the other.
        /// Source and preview have different heights, so the position is matched as a fraction.
        /// </summary>
        /// <param name="from">Side the user scrolled</param>
        /// <param name="to">Side that follows</param>
        private void SyncScroll(ScrollViewer from, ScrollViewer to)
        {
            if (CurrentMarkdownMode != MarkdownViewMode.Split || from == null || to == null)
            {
                return;
            }

            double fraction = from.ScrollableHeight > 0 ? from.VerticalOffset / from.ScrollableHeight : 0;
            to.ChangeView(null, fraction * to.ScrollableHeight, null, true);
        }

        /// <summary>
        /// Finds the first element of a type inside another element
        /// </summary>
        /// <typeparam name="T">Type of the element</typeparam>
        /// <param name="parent">Element to search in</param>
        /// <returns>The element, or null when there is none</returns>
        private static T FindDescendant<T>(DependencyObject parent) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int index = 0; index < count; index++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, index);
                if (child is T found)
                {
                    return found;
                }
                T descendant = FindDescendant<T>(child);
                if (descendant != null)
                {
                    return descendant;
                }
            }
            return null;
        }

        /// <summary>
        /// Opens web and mail links of the formatted view in the default app
        /// </summary>
        /// <param name="sender">Markdown Text Block</param>
        /// <param name="e">Link Clicked</param>
        private async void MarkdownViewer_LinkClicked(object sender, LinkClickedEventArgs e)
        {
            isLinkClicked = true;

            if (LinkFinder.TryCreateLink(e.Link, out Uri link))
            {
                await Windows.System.Launcher.LaunchUriAsync(link);
            }
        }

        /// <summary>
        /// Opens the link under the pointer with Ctrl+click in a text box
        /// </summary>
        /// <param name="textBox">Editor or block editor</param>
        private void AddLinkClick(TextBox textBox)
        {
            Uri pressedLink = null;

            // handledEventsToo: the TextBox handles the pointer to move the caret
            textBox.AddHandler(PointerPressedEvent, new PointerEventHandler((sender, args) =>
            {
                Microsoft.UI.Input.PointerPoint point = args.GetCurrentPoint(textBox);
                pressedLink = args.KeyModifiers == Windows.System.VirtualKeyModifiers.Control && point.Properties.IsLeftButtonPressed
                    ? GetLinkAt(textBox, point.Position)
                    : null;
            }), true);
            textBox.AddHandler(PointerReleasedEvent, new PointerEventHandler(async (sender, args) =>
            {
                Uri link = pressedLink;
                pressedLink = null;
                // Released on the same link, so dragging away cancels the click
                if (link != null && link.Equals(GetLinkAt(textBox, args.GetCurrentPoint(textBox).Position)))
                {
                    await Windows.System.Launcher.LaunchUriAsync(link);
                }
            }), true);
        }

        /// <summary>
        /// Finds the link shown at a point of a text box
        /// </summary>
        /// <param name="textBox">Text box</param>
        /// <param name="point">Point, relative to the text box</param>
        /// <returns>The link, or null when there is none</returns>
        private static Uri GetLinkAt(TextBox textBox, Windows.Foundation.Point point)
        {
            // The rectangles of the characters count from the start of the text, without the padding of the
            // text box and wherever it is scrolled to. The element that scrolls uses the same coordinates.
            ScrollContentPresenter presenter = FindDescendant<ScrollContentPresenter>(textBox);
            if (presenter == null || VisualTreeHelper.GetChildrenCount(presenter) == 0)
            {
                return null;
            }
            UIElement content = (UIElement)VisualTreeHelper.GetChild(presenter, 0);
            point = textBox.TransformToVisual(content).TransformPoint(point);

            string text = textBox.Text;
            int low = 0;
            int high = text.Length - 1;

            // Last character that starts at or before the point, in reading order
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                Windows.Foundation.Rect rect = textBox.GetRectFromCharacterIndex(middle, false);
                if (rect.Top > point.Y || (rect.Bottom > point.Y && rect.Left > point.X))
                {
                    high = middle - 1;
                }
                else
                {
                    low = middle;
                }
            }
            if (low >= text.Length)
            {
                return null;
            }

            // The empty space after a line or below the text is not part of a link
            Windows.Foundation.Rect start = textBox.GetRectFromCharacterIndex(low, false);
            Windows.Foundation.Rect end = textBox.GetRectFromCharacterIndex(low, true);
            bool isOnCharacter = point.X >= start.Left && point.X <= end.Right && point.Y >= start.Top && point.Y <= start.Bottom;
            return isOnCharacter ? LinkFinder.FindAt(text, low) : null;
        }

        /// <summary>
        /// Applies the saved Spell Check setting (it was saved on toggle but never read back)
        /// </summary>
        private void RestoreSpellCheckSetting()
        {
            // ApplicationSettings stores values as strings ("True" / "False")
            if (bool.TryParse(ApplicationSettings.GetSettings("SpellCheck"), out bool isSpellCheckEnabled))
            {
                // Setting IsChecked from code does not raise Click, so the TextBox is updated explicitly
                MenuItemSpellCheck.IsChecked = isSpellCheckEnabled;
                TextBox.IsSpellCheckEnabled = isSpellCheckEnabled;
            }
        }

        /// <summary>
        /// Applies the saved theme (and matching title bar button colors) when Main Page loaded
        /// </summary>
        /// <param name="sender">Page</param>
        /// <param name="e">Loaded</param>
        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            ThemeService.ApplyTheme();

            // The theme may have been changed in Settings while this page was not shown
            UpdateMarkdownTheme();

            // The side of the preview may have been changed in Settings
            if (CurrentMarkdownMode == MarkdownViewMode.Split && appliedPreviewPosition != MarkdownSettings.PreviewPosition)
            {
                UpdateEditorLayout();
            }

            RestoreSessionOnce();
        }

        /// <summary>
        /// Renders Markdown with the theme of the page. MarkdownTextBlock follows the Windows theme
        /// on its own, which is wrong when another theme is picked in Settings.
        /// </summary>
        private void UpdateMarkdownTheme()
        {
            MarkdownBlocksPanel.RequestedTheme = ActualTheme;

            // Colors are applied while rendering, so the blocks have to be created again.
            // A block being edited is rendered again when the edit ends.
            if (MarkdownViewer.Visibility == Visibility.Visible && blockEditor == null)
            {
                double offset = MarkdownViewer.VerticalOffset;
                ClearMarkdownView();
                RenderMarkdownView();
                pendingScrollOffset = offset;
            }
        }

        /// <summary>
        /// Shows the document as formatted blocks. Each block can be clicked to edit its source.
        /// Blocks that did not change keep their view, only the changed ones in the middle are created.
        /// </summary>
        private void RenderMarkdownView()
        {
            // An open editor has no Tag, so it is replaced below
            CloseBlockEditor();
            previewFinder.Invalidate();
            pendingScrollOffset = null;

            viewBlocks = MarkdownBlocks.Parse(document.Text);
            renderTexts = viewBlocks.Blocks.Select(viewBlocks.GetRenderText).ToList();

            UIElementCollection children = MarkdownBlocksPanel.Children;
            int same = Math.Min(children.Count, renderTexts.Count);
            int first = 0;
            while (first < same && IsViewOf(children[first], renderTexts[first]))
            {
                first++;
            }
            int last = 0;
            while (last < same - first && IsViewOf(children[children.Count - 1 - last], renderTexts[renderTexts.Count - 1 - last]))
            {
                last++;
            }
            for (int index = children.Count - last - 1; index >= first; index--)
            {
                children.RemoveAt(index);
            }

            pendingBlockIndex = first;
            pendingBlockCount = renderTexts.Count - first - last;
            MarkdownAddBlockArea.Visibility = Visibility.Visible;
            AddPendingBlocks();
        }

        private static bool IsViewOf(UIElement view, string renderText)
        {
            return ((FrameworkElement)view).Tag is string text && text == renderText;
        }

        /// <summary>
        /// Adds the next group of blocks, and the other groups after it once the window had time for input
        /// </summary>
        /// <param name="isFirstGroup">True for the group added by the render itself</param>
        private void AddPendingBlocks(bool isFirstGroup = true)
        {
            for (int added = 0; added < BlocksPerGroup && pendingBlockCount > 0; added++)
            {
                MarkdownBlocksPanel.Children.Insert(pendingBlockIndex, CreateBlockView(renderTexts[pendingBlockIndex]));
                pendingBlockIndex++;
                pendingBlockCount--;
            }

            if (isAddingBlocks)
            {
                return;
            }
            isAddingBlocks = true;
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                isAddingBlocks = false;
                if (MarkdownViewer.Visibility != Visibility.Visible)
                {
                    return;
                }

                // Lays out this group alone, before the next one is added
                MarkdownViewer.UpdateLayout();
                if (pendingScrollOffset.HasValue
                    && (pendingBlockCount == 0 || MarkdownViewer.ScrollableHeight >= pendingScrollOffset.Value))
                {
                    MarkdownViewer.ChangeView(null, pendingScrollOffset, null, true);
                    pendingScrollOffset = null;
                }
                else if ((!isFirstGroup || pendingBlockCount > 0) && !ReferenceEquals(activeScroller, MarkdownViewer))
                {
                    // The preview got longer, so the same place of the source is further down
                    SyncScroll(editorScrollViewer, MarkdownViewer);
                }

                if (pendingBlockCount > 0)
                {
                    AddPendingBlocks(false);
                }
                else
                {
                    previewFinder.Refresh();
                }
            });
        }

        /// <summary>
        /// Index of the block a view of the panel shows. Blocks that are not added yet are counted.
        /// </summary>
        private int GetBlockIndex(UIElement view)
        {
            int index = MarkdownBlocksPanel.Children.IndexOf(view);
            return index < pendingBlockIndex ? index : index + pendingBlockCount;
        }

        /// <summary>
        /// Position of a block in the panel, -1 while it has no view yet
        /// </summary>
        private int GetViewIndex(int blockIndex)
        {
            if (blockIndex >= pendingBlockIndex && blockIndex < pendingBlockIndex + pendingBlockCount)
            {
                return -1;
            }
            return blockIndex < pendingBlockIndex ? blockIndex : blockIndex - pendingBlockCount;
        }

        /// <summary>
        /// Removes the formatted blocks and any open block editor
        /// </summary>
        private void ClearMarkdownView()
        {
            CloseBlockEditor();
            previewFinder.Invalidate();
            pendingBlockIndex = 0;
            pendingBlockCount = 0;
            MarkdownBlocksPanel.Children.Clear();
        }

        /// <summary>
        /// Forgets the open block editor. Its text box stays in the panel until the next render.
        /// </summary>
        private void CloseBlockEditor()
        {
            if (blockEditor != null)
            {
                blockEditor.LostFocus -= BlockEditor_LostFocus;
                blockEditor = null;
            }
            editingBlockIndex = -1;
        }

        /// <summary>
        /// Creates the formatted view of one block
        /// </summary>
        /// <param name="renderText">Markdown of the block</param>
        /// <returns>Focusable container with the formatted block</returns>
        private ContentControl CreateBlockView(string renderText)
        {
            MarkdownTextBlock markdown = new MarkdownTextBlock
            {
                Style = (Style)Resources["MarkdownViewerBlockStyle"],
                RequestedTheme = ActualTheme,
                Text = renderText
            };
            MarkdownSettings.ApplyFonts(markdown);
            markdown.LinkClicked += MarkdownViewer_LinkClicked;

            Border border = new Border
            {
                Padding = new Thickness(8, 4, 8, 4),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                Child = markdown
            };

            ContentControl container = new ContentControl
            {
                Content = border,
                Tag = renderText,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsTabStop = true,
                UseSystemFocusVisuals = true,
                // A click must not take the focus from an open block editor before the tap is handled
                AllowFocusOnInteraction = false
            };
            AutomationProperties.SetName(container, "Edit block");

            // Same color as SubtleFillColorSecondaryBrush, picked for the theme of the page
            container.PointerEntered += (sender, args) => border.Background = new SolidColorBrush(
                ActualTheme == ElementTheme.Dark
                    ? Microsoft.UI.ColorHelper.FromArgb(0x0F, 0xFF, 0xFF, 0xFF)
                    : Microsoft.UI.ColorHelper.FromArgb(0x09, 0x00, 0x00, 0x00));
            container.PointerExited += (sender, args) => border.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

            // handledEventsToo: the formatted text may mark the tap as handled
            container.AddHandler(TappedEvent, new TappedEventHandler((sender, args) =>
            {
                args.Handled = true;
                RequestBlockEdit(GetBlockIndex(container));
            }), true);
            container.KeyDown += (sender, args) =>
            {
                if (args.Key == Windows.System.VirtualKey.Enter || args.Key == Windows.System.VirtualKey.F2)
                {
                    args.Handled = true;
                    BeginBlockEdit(GetBlockIndex(container));
                }
            };
            return container;
        }

        /// <summary>
        /// Starts editing a block after a click, unless the click opened a link
        /// </summary>
        /// <param name="index">Index of the clicked block</param>
        private void RequestBlockEdit(int index)
        {
            isLinkClicked = false;

            // The link click may come before or after the tap, so it is checked once both are handled
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                if (!isLinkClicked)
                {
                    BeginBlockEdit(index);
                }
                isLinkClicked = false;
            });
        }

        /// <summary>
        /// Adds a new block at the end of the document
        /// </summary>
        /// <param name="sender">Content Control</param>
        /// <param name="e">Tapped</param>
        private void MarkdownAddBlockArea_Tapped(object sender, TappedRoutedEventArgs e)
        {
            e.Handled = true;
            BeginBlockEdit(viewBlocks.Blocks.Count);
        }

        /// <summary>
        /// Adds a new block at the end of the document with the keyboard
        /// </summary>
        /// <param name="sender">Content Control</param>
        /// <param name="e">Key Down</param>
        private void MarkdownAddBlockArea_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter || e.Key == Windows.System.VirtualKey.F2)
            {
                e.Handled = true;
                BeginBlockEdit(viewBlocks.Blocks.Count);
            }
        }

        /// <summary>
        /// Finishes the block edit when the empty space of the View mode is clicked
        /// </summary>
        /// <param name="sender">Scroll Viewer</param>
        /// <param name="e">Tapped</param>
        private void MarkdownViewer_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (blockEditor == null)
            {
                return;
            }

            // Clicks inside the block editor keep it open
            for (DependencyObject element = e.OriginalSource as DependencyObject; element != null; element = VisualTreeHelper.GetParent(element))
            {
                if (ReferenceEquals(element, blockEditor))
                {
                    return;
                }
            }
            EndBlockEdit();
        }

        /// <summary>
        /// Moves the keyboard focus to a formatted block after its edit ended with the keyboard
        /// </summary>
        /// <param name="index">Index of the block</param>
        private void FocusBlock(int index)
        {
            int count = viewBlocks.Blocks.Count;
            if (count == 0)
            {
                MarkdownAddBlockArea.Focus(FocusState.Keyboard);
            }
            else
            {
                int viewIndex = GetViewIndex(Math.Clamp(index, 0, count - 1));
                if (viewIndex >= 0 && MarkdownBlocksPanel.Children[viewIndex] is Control control)
                {
                    control.Focus(FocusState.Keyboard);
                }
            }
        }

        /// <summary>
        /// Replaces a formatted block with a text box that shows its Markdown source
        /// </summary>
        /// <param name="index">Index of the block, viewBlocks.Blocks.Count for a new block at the end</param>
        private void BeginBlockEdit(int index)
        {
            if (MarkdownViewer.Visibility != Visibility.Visible || index == editingBlockIndex)
            {
                return;
            }

            if (blockEditor != null)
            {
                // Finishing the open edit can add or remove blocks, which moves the blocks below it
                int editedIndex = editingBlockIndex;
                int countBefore = viewBlocks.Blocks.Count;
                EndBlockEdit();
                if (index > editedIndex)
                {
                    index += viewBlocks.Blocks.Count - countBefore;
                }
                index = Math.Clamp(index, 0, viewBlocks.Blocks.Count);
            }

            bool isNewBlock = index >= viewBlocks.Blocks.Count;
            if (!isNewBlock && GetViewIndex(index) < 0)
            {
                // Not shown yet
                return;
            }
            editingBlockIndex = index;
            textBeforeBlockEdit = document.Text ?? string.Empty;

            blockEditor = new TextBox
            {
                Text = isNewBlock ? string.Empty : viewBlocks.Blocks[index].Source,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                FontFamily = TextBox.FontFamily,
                FontSize = TextBox.FontSize,
                IsSpellCheckEnabled = TextBox.IsSpellCheckEnabled,
                PlaceholderText = "Write Markdown. Press Esc to cancel, Ctrl+Enter to finish.",
                RequestedTheme = ActualTheme
            };
            AutomationProperties.SetName(blockEditor, "Markdown source");
            blockEditor.TextChanged += BlockEditor_TextChanged;
            blockEditor.PreviewKeyDown += BlockEditor_PreviewKeyDown;
            blockEditor.LostFocus += BlockEditor_LostFocus;
            AddLinkClick(blockEditor);

            TextBox editor = blockEditor;
            blockEditor.Loaded += (sender, args) =>
            {
                editor.Focus(FocusState.Programmatic);
                editor.Select(editor.Text.Length, 0);
            };

            if (isNewBlock)
            {
                MarkdownBlocksPanel.Children.Add(blockEditor);
                MarkdownAddBlockArea.Visibility = Visibility.Collapsed;
            }
            else
            {
                MarkdownBlocksPanel.Children[GetViewIndex(index)] = blockEditor;
                // The formatted text of this block is gone
                previewFinder.Invalidate();
                previewFinder.Refresh();
            }
        }

        /// <summary>
        /// Shows the edited block formatted again. Blank lines typed in it split it into more blocks.
        /// </summary>
        private void EndBlockEdit()
        {
            if (blockEditor == null)
            {
                return;
            }

            // Keeps the open file in sync if the editor lost its last change
            ApplyBlockEditorText();

            // The finished edit can be undone with Ctrl+Z
            if (textBeforeBlockEdit != null && textBeforeBlockEdit != (document.Text ?? string.Empty))
            {
                blockUndoTexts.Add(textBeforeBlockEdit);
                blockRedoTexts.Clear();
                // Older source edits would undo into a text that no longer matches
                TextBox.ClearUndoRedoHistory();
            }
            textBeforeBlockEdit = null;

            double offset = MarkdownViewer.VerticalOffset;
            RenderMarkdownView();
            MarkdownViewer.ChangeView(null, offset, null, true);
        }

        /// <summary>
        /// Writes the text of the block editor into the document, so Save always has the latest text
        /// </summary>
        private void ApplyBlockEditorText()
        {
            int countBefore = viewBlocks.Blocks.Count;
            viewBlocks.SetSource(editingBlockIndex, blockEditor.Text);
            if (editingBlockIndex >= countBefore && viewBlocks.Blocks.Count > countBefore)
            {
                // The new block now exists, so later changes go to it
                editingBlockIndex = viewBlocks.Blocks.Count - 1;
            }

            string text = viewBlocks.ToString();
            if (text != (document.Text ?? string.Empty))
            {
                isUpdatingDocumentText = true;
                document.Text = text;
                isUpdatingDocumentText = false;
            }
        }

        /// <summary>
        /// Keeps the document in sync while a block is edited
        /// </summary>
        /// <param name="sender">Text Box</param>
        /// <param name="e">Text Changed</param>
        private void BlockEditor_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (ReferenceEquals(sender, blockEditor))
            {
                ApplyBlockEditorText();
            }
        }

        /// <summary>
        /// Esc cancels the block edit, Ctrl+Enter finishes it
        /// </summary>
        /// <param name="sender">Text Box</param>
        /// <param name="e">Key Down</param>
        private void BlockEditor_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (!ReferenceEquals(sender, blockEditor))
            {
                return;
            }

            if (e.Key == Windows.System.VirtualKey.Escape)
            {
                e.Handled = true;
                int index = editingBlockIndex;
                double offset = MarkdownViewer.VerticalOffset;
                blockEditor.LostFocus -= BlockEditor_LostFocus;
                blockEditor = null;

                isUpdatingDocumentText = true;
                document.Text = textBeforeBlockEdit;
                isUpdatingDocumentText = false;

                RenderMarkdownView();
                MarkdownViewer.ChangeView(null, offset, null, true);
                FocusBlock(index);
            }
            else if (e.Key == Windows.System.VirtualKey.Enter
                && Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control)
                    .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
            {
                e.Handled = true;
                int index = editingBlockIndex;
                EndBlockEdit();
                FocusBlock(index);
            }
        }

        /// <summary>
        /// Finishes the block edit when the user clicks somewhere else
        /// </summary>
        /// <param name="sender">Text Box</param>
        /// <param name="e">Lost Focus</param>
        private void BlockEditor_LostFocus(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, blockEditor))
            {
                EndBlockEdit();
            }
        }

        /// <summary>
        /// Hides default titlebar and replaces with custom titlebar
        /// </summary>
        /// <param name="sender">Grid</param>
        /// <param name="e">Loaded</param>
        private void DragRegion_Loaded(object sender, RoutedEventArgs e)
        {
            WindowHelper.SetCustomTitleBar(DragRegion);
        }

        /// <summary>
        /// Undo changes from textbox
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemUndo_Click(object sender, RoutedEventArgs e)
        {
            if (UndoBlockEdit(true))
            {
                return;
            }
            if(TextBox.CanUndo == true)
            {
                TextBox.Undo();
            }
        }

        /// <summary>
        /// Redo changes from textbox
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemRedo_Click(object sender, RoutedEventArgs e)
        {
            if (UndoBlockEdit(false))
            {
                return;
            }
            if (TextBox.CanRedo == true)
            {
                TextBox.Redo();
            }
        }

        /// <summary>
        /// Cut selected text in textbox
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemCut_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TextBox.SelectedText))
            {
                TextBox.CutSelectionToClipboard();
            }
        }

        /// <summary>
        /// Copy selected text in textbox
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemCopy_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TextBox.SelectedText))
            {
                TextBox.CopySelectionToClipboard();
            }
        }

        /// <summary>
        /// Paste from clipboard to textbox
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemPaste_Click(object sender, RoutedEventArgs e)
        {
            if (TextBox.CanPasteClipboardContent == true)
            {
                TextBox.PasteFromClipboard();
            }
        }

        /// <summary>
        /// Select all text in textbox
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemSelectAll_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TextBox.Text))
            {
                TextBox.SelectAll();
            }
        }

        /// <summary>
        /// Opens the Find bar
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemFind_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentMarkdownMode == MarkdownViewMode.Preview)
            {
                // The formatted text is searched, so an open block edit is finished first
                EndBlockEdit();
            }
            FindReplaceBar.Open(false);
        }

        /// <summary>
        /// Selects the next match of the Find bar
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemFindNext_Click(object sender, RoutedEventArgs e)
        {
            FindReplaceBar.FindNext();
        }

        /// <summary>
        /// Selects the previous match of the Find bar
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemFindPrevious_Click(object sender, RoutedEventArgs e)
        {
            FindReplaceBar.FindPrevious();
        }

        /// <summary>
        /// Opens the Find bar with the Replace row
        /// </summary>
        /// <param name="sender">Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemReplace_Click(object sender, RoutedEventArgs e)
        {
            FindReplaceBar.Open(true);
        }

        /// <summary>
        /// Toggle Spell Checking feature on or off
        /// </summary>
        /// <param name="sender">Toggle Menu Flyout Item</param>
        /// <param name="e">Click</param>
        private void MenuItemSpellCheck_Click(object sender, RoutedEventArgs e)
        {
            ApplicationSettings.SaveSettings("SpellCheck", MenuItemSpellCheck.IsChecked);
            if (MenuItemSpellCheck.IsChecked == true)
            {
                TextBox.IsSpellCheckEnabled = true;
            }
            else 
            {
                TextBox.IsSpellCheckEnabled = false;
            }
        }

        /// <summary>
        /// Shows share UI
        /// </summary>
        /// <param name="sender">App Bar Button</param>
        /// <param name="e">Click</param>
        private void AppBarButtonShare_Click(object sender, RoutedEventArgs e)
        {
            SharingService.ShowShareUI();
        }
    }
}
