// Imported Librarys
using System;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.WinUI.UI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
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
            ActualThemeChanged += (sender, args) => UpdateMarkdownTheme();

            // The TextBox handles drag events itself, so they would not reach the grid otherwise
            RootGrid.AddHandler(DragOverEvent, new DragEventHandler(RootGrid_DragOver), true);
            RootGrid.AddHandler(DropEvent, new DragEventHandler(RootGrid_Drop), true);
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
        /// Opens the first file dropped onto the window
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
            StorageFile storageFile;
            try
            {
                var items = await e.DataView.GetStorageItemsAsync();
                // Folders are skipped; only one document can be open at a time
                storageFile = items.OfType<StorageFile>().FirstOrDefault();
            }
            catch
            {
                storageFile = null;
            }
            finally
            {
                deferral.Complete();
            }

            if (storageFile != null)
            {
                await ((MainViewModel)DataContext).File.OpenDroppedFileAsync(storageFile);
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
            else if (e.PropertyName == nameof(DocumentModel.Text) && MarkdownViewer.Visibility == Visibility.Visible)
            {
                // Another file was opened while the formatted view is shown
                MarkdownViewerTextBlock.Text = document.Text ?? string.Empty;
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
                MarkdownViewerTextBlock.Text = document.Text ?? string.Empty;
            }
            MarkdownViewer.Visibility = isView ? Visibility.Visible : Visibility.Collapsed;
            TextBox.Visibility = isView ? Visibility.Collapsed : Visibility.Visible;

            // The side preview would show the same content twice
            MainSplitView.IsPaneOpen = !isView && AppBarButtonMarkdownPreview.IsChecked == true;
            AppBarButtonMarkdownPreview.IsEnabled = !isView;

            // These act on the text editor, so they must not change the hidden text.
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
            MarkdownViewerTextBlock.RequestedTheme = ActualTheme;

            if (MarkdownViewer.Visibility == Visibility.Visible)
            {
                // Colors are applied while rendering, so the text has to be set again
                MarkdownViewerTextBlock.Text = string.Empty;
                MarkdownViewerTextBlock.Text = document.Text ?? string.Empty;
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
