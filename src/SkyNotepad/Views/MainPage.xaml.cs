// Imported Librarys
using System;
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

        // True while a Markdown file is shown formatted instead of as source
        private bool isMarkdownViewMode;

        // Blocks shown in the View mode
        private MarkdownBlocks viewBlocks = new MarkdownBlocks();

        // Block being edited in the View mode (-1 when none, viewBlocks.Blocks.Count for a new block)
        private int editingBlockIndex = -1;

        // Text box of the block being edited
        private TextBox blockEditor;

        // Document text before the block edit started, restored with Escape
        private string textBeforeBlockEdit;

        // True while the document text is changed by a block editor
        private bool isUpdatingDocumentText;

        // True when a link was clicked, so the click does not also start editing the block
        private bool isLinkClicked;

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
            ActualThemeChanged += (sender, args) => UpdateMarkdownTheme();

            // The TextBox handles drag events itself, so they would not reach the grid otherwise
            RootGrid.AddHandler(DragOverEvent, new DragEventHandler(RootGrid_DragOver), true);
            RootGrid.AddHandler(DropEvent, new DragEventHandler(RootGrid_Drop), true);

            // Asks to save unsaved changes when the window is closed (X button, Alt+F4, taskbar)
            WindowHelper.AppWindow.Closing += AppWindow_Closing;
        }

        /// <summary>
        /// Stops the window from closing while there are unsaved changes, then asks to save them
        /// </summary>
        /// <param name="sender">App Window</param>
        /// <param name="args">Closing</param>
        private async void AppWindow_Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
        {
            FileViewModel file = ((MainViewModel)DataContext).File;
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
        /// Saves the cursor and the view of the tab that is left, and shows the editor while the file changes
        /// </summary>
        /// <param name="sender">Tabs View Model</param>
        /// <param name="tab">Tab that is left</param>
        private void Tabs_TabDeactivating(object sender, DocumentTab tab)
        {
            // Writes an open block edit into the file before the file is put away
            EndBlockEdit();

            tab.IsMarkdownViewMode = isMarkdownViewMode;
            tab.SelectionStart = TextBox.SelectionStart;
            tab.SelectionLength = TextBox.SelectionLength;

            isMarkdownViewMode = false;
            UpdateMarkdownMode();
        }

        /// <summary>
        /// Shows the file of the selected tab with its own cursor and view
        /// </summary>
        /// <param name="sender">Tabs View Model</param>
        /// <param name="tab">Selected tab</param>
        private void Tabs_TabActivated(object sender, DocumentTab tab)
        {
            isMarkdownViewMode = tab.IsMarkdownViewMode && IsMarkdownFile;
            MarkdownModeButton.Visibility = IsMarkdownFile ? Visibility.Visible : Visibility.Collapsed;
            UpdateMarkdownMode();
            if (isMarkdownViewMode)
            {
                MarkdownViewer.ChangeView(null, 0, null, true);
            }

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
        /// would type a Tab for Ctrl+Tab, and Ctrl+N of the closed File menu did not reach the menu item.
        /// Ctrl+N new tab, Ctrl+W and Ctrl+F4 close tab, Ctrl+Tab next tab, Ctrl+Shift+Tab previous tab.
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
                case Windows.System.VirtualKey.Tab:
                    e.Handled = true;
                    viewModel.Tabs.SelectNextTab(isShiftDown ? -1 : 1);
                    break;
                case Windows.System.VirtualKey.N when !isShiftDown:
                    e.Handled = true;
                    viewModel.File.NewCommand.Execute(null);
                    break;
                case Windows.System.VirtualKey.W when !isShiftDown:
                case Windows.System.VirtualKey.F4 when !isShiftDown:
                    e.Handled = true;
                    viewModel.File.CloseTabCommand.Execute(null);
                    break;
            }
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
        /// Keeps the View / Editor button and the formatted view in sync with the document
        /// </summary>
        /// <param name="sender">Document Model</param>
        /// <param name="e">Changed property</param>
        private void Document_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DocumentModel.FileType))
            {
                if (!IsMarkdownFile)
                {
                    // Other files can only be edited, and the next Markdown file starts in the editor
                    isMarkdownViewMode = false;
                }
                MarkdownModeButton.Visibility = IsMarkdownFile ? Visibility.Visible : Visibility.Collapsed;
                UpdateMarkdownMode();
            }
            else if (e.PropertyName == nameof(DocumentModel.Text) && !isUpdatingDocumentText
                && MarkdownViewer.Visibility == Visibility.Visible)
            {
                // Another file was opened while the formatted view is shown
                RenderMarkdownView();
                MarkdownViewer.ChangeView(null, 0, null, true);
            }
        }

        /// <summary>
        /// Switches between the formatted view and the text editor
        /// </summary>
        /// <param name="sender">Button</param>
        /// <param name="e">Click</param>
        private void MarkdownModeButton_Click(object sender, RoutedEventArgs e)
        {
            isMarkdownViewMode = !isMarkdownViewMode;
            UpdateMarkdownMode();
        }

        /// <summary>
        /// Shows the formatted view or the text editor, depending on the selected mode
        /// </summary>
        private void UpdateMarkdownMode()
        {
            bool isView = IsMarkdownFile && isMarkdownViewMode;

            // The button names the mode it switches to
            string targetMode = isView ? "Editor" : "View";
            MarkdownModeText.Text = targetMode;
            MarkdownModeIcon.Glyph = isView ? "\uE70F" : "\uE890";
            AutomationProperties.SetName(MarkdownModeButton, targetMode);
            ToolTipService.SetToolTip(MarkdownModeButton, isView ? "Edit Markdown source" : "Show formatted Markdown");

            if (isView)
            {
                RenderMarkdownView();
            }
            else
            {
                ClearMarkdownView();
            }
            MarkdownViewer.Visibility = isView ? Visibility.Visible : Visibility.Collapsed;
            TextBox.Visibility = isView ? Visibility.Collapsed : Visibility.Visible;

            // The side preview would show the same content twice
            MainSplitView.IsPaneOpen = !isView && AppBarButtonMarkdownPreview.IsChecked == true;
            AppBarButtonMarkdownPreview.IsEnabled = !isView;

            // These act on the hidden text editor, so they must not change the text.
            // Block editors of the View mode have their own undo, cut, copy and paste.
            // Disabling the menu items also turns off their keyboard shortcuts.
            Control[] editorControls =
            {
                AppBarButtonUndo, AppBarButtonRedo, AppBarButtonCut, AppBarButtonCopy, AppBarButtonPaste,
                MenuItemUndo, MenuItemRedo, MenuItemCut, MenuItemCopy, MenuItemPaste,
                MenuSubItemSearch, MenuItemSelectAll, MenuItemTimeDate
            };
            foreach (Control control in editorControls)
            {
                control.IsEnabled = !isView;
            }
        }

        /// <summary>
        /// Opens web and mail links of the formatted view in the default app
        /// </summary>
        /// <param name="sender">Markdown Text Block</param>
        /// <param name="e">Link Clicked</param>
        private async void MarkdownViewer_LinkClicked(object sender, LinkClickedEventArgs e)
        {
            isLinkClicked = true;

            // The file may come from anywhere, so other schemes (file:, ms-settings: ...) are ignored
            if (Uri.TryCreate(e.Link, UriKind.Absolute, out Uri uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto))
            {
                await Windows.System.Launcher.LaunchUriAsync(uri);
            }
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
        }

        /// <summary>
        /// Renders Markdown with the theme of the page. MarkdownTextBlock follows the Windows theme
        /// on its own, which is wrong when another theme is picked in Settings.
        /// </summary>
        private void UpdateMarkdownTheme()
        {
            MarkdownTextBlock.RequestedTheme = ActualTheme;
            MarkdownBlocksPanel.RequestedTheme = ActualTheme;

            // Colors are applied while rendering, so the blocks have to be created again.
            // A block being edited is rendered again when the edit ends.
            if (MarkdownViewer.Visibility == Visibility.Visible && blockEditor == null)
            {
                RenderMarkdownView();
            }
        }

        /// <summary>
        /// Shows the document as formatted blocks. Each block can be clicked to edit its source.
        /// </summary>
        private void RenderMarkdownView()
        {
            ClearMarkdownView();

            viewBlocks = MarkdownBlocks.Parse(document.Text);
            for (int index = 0; index < viewBlocks.Blocks.Count; index++)
            {
                MarkdownBlocksPanel.Children.Add(CreateBlockView(index));
            }
            MarkdownAddBlockArea.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Removes the formatted blocks and any open block editor
        /// </summary>
        private void ClearMarkdownView()
        {
            if (blockEditor != null)
            {
                blockEditor.LostFocus -= BlockEditor_LostFocus;
                blockEditor = null;
            }
            editingBlockIndex = -1;
            MarkdownBlocksPanel.Children.Clear();
        }

        /// <summary>
        /// Creates the formatted view of one block
        /// </summary>
        /// <param name="index">Index of the block</param>
        /// <returns>Focusable container with the formatted block</returns>
        private ContentControl CreateBlockView(int index)
        {
            MarkdownTextBlock markdown = new MarkdownTextBlock
            {
                Style = (Style)Resources["MarkdownViewerBlockStyle"],
                RequestedTheme = ActualTheme,
                Text = viewBlocks.GetRenderText(viewBlocks.Blocks[index])
            };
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
                RequestBlockEdit(index);
            }), true);
            container.KeyDown += (sender, args) =>
            {
                if (args.Key == Windows.System.VirtualKey.Enter || args.Key == Windows.System.VirtualKey.F2)
                {
                    args.Handled = true;
                    BeginBlockEdit(index);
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
            int count = MarkdownBlocksPanel.Children.Count;
            if (count == 0)
            {
                MarkdownAddBlockArea.Focus(FocusState.Keyboard);
            }
            else if (MarkdownBlocksPanel.Children[Math.Clamp(index, 0, count - 1)] is Control control)
            {
                control.Focus(FocusState.Keyboard);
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
                MarkdownBlocksPanel.Children[index] = blockEditor;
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
        /// Toggle Markdown preview on or off
        /// </summary>
        /// <param name="sender">App Bar Button</param>
        /// <param name="e">Click</param>
        private void AppBarButtonMarkdownPreview_Click(object sender, RoutedEventArgs e)
        {
            if (MainSplitView.IsPaneOpen == true)
            {
                MainSplitView.IsPaneOpen = false;
                AppBarButtonMarkdownPreview.Icon = new SymbolIcon(Symbol.ClosePane);
            }
            else
            {
                MainSplitView.IsPaneOpen = true;
                AppBarButtonMarkdownPreview.Icon = new SymbolIcon(Symbol.OpenPane);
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
