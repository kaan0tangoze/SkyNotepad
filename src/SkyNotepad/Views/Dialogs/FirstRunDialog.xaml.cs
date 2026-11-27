// Imported Librarys
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SkyNotepad.Helpers;
using SkyNotepad.Views.Settings;
using System;

// The Blank Page item template is documented at https://go.microsoft.com/fwlink/?LinkId=234238

namespace SkyNotepad.Views.Dialogs
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class FirstRunDialog : Page
    {
        public FirstRunDialog()
        {
            this.InitializeComponent();
        }

        /// <summary>
        /// Hides default title bar and replaces with custom title bar 
        /// </summary>
        /// <param name="sender">Grid</param>
        /// <param name="e">Loaded</param>
        private void DragRegion_Loaded(object sender, RoutedEventArgs e)
        {
            WindowHelper.SetCustomTitleBar(DragRegion);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="sender">Button</param>
        /// <param name="e">Click</param>
        private void ButtonStartUsing_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(MainPage));
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void ButtonWhatsNew_Click(object sender, RoutedEventArgs e)
        {
            ContentDialog WhatsNewDialog = new ContentDialog()
            {
                Title = "What's New In This Version?",
                CloseButtonText = "Close"
            };
            WhatsNewDialog.Content = new WhatsNewDialog();
            await DialogHelper.ShowAsync(WhatsNewDialog, this.XamlRoot);
        }
    }
}
