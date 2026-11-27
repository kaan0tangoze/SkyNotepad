// Imported Librarys
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SkyNotepad.Helpers;
using SkyNotepad.Services;

// The Blank Page item template is documented at https://go.microsoft.com/fwlink/?LinkId=402352&clcid=0x409

namespace SkyNotepad.Views
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        /// <summary>
        /// Constructor for MainPage
        /// </summary>
        public MainPage()
        {
            InitializeComponent();
            SharingService.ShareLoad(() => TextBox.Text);
            RestoreSpellCheckSetting();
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
        /// Changes application title bar buttons background/foreground colors when Main Page loadeds
        /// </summary>
        /// <param name="sender">Page</param>
        /// <param name="e">Loaded</param>
        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (!AppWindowTitleBar.IsCustomizationSupported())
            {
                return;
            }

            // Title bar of the application window
            AppWindowTitleBar titleBar = WindowHelper.AppWindow.TitleBar;

            // Default
            titleBar.ButtonForegroundColor = Colors.Black;
            
            // Hover
            titleBar.ButtonHoverForegroundColor = Colors.Black;
            titleBar.ButtonHoverBackgroundColor = Colors.LightGray;

            // Inactive
            titleBar.ButtonInactiveBackgroundColor = Colors.White;
            titleBar.ButtonInactiveForegroundColor = Colors.Black;

            // Pressed
            titleBar.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(255, 225, 225, 225);
            titleBar.ButtonPressedForegroundColor = Colors.Black;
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
