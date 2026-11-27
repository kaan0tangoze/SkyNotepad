// Librarys
using System;
using System.Windows.Input;
using Windows.System;

// Project Folders
using SkyNotepad.Models;
using SkyNotepad.Helpers;

namespace SkyNotepad.ViewModels
{
    public class WebSearchViewModel
    {
        // Document Model
        public DocumentModel Document { get; set; }

        // Commands
        public ICommand SearchWithMicrosoftBingCommand { get; set; }
        public ICommand SearchWithGoogleCommand { get; set; }
        public ICommand SearchWithDuckDuckGoCommand { get; set; }
        public ICommand SearchWithYandexCommand { get; set; }
        public ICommand SearchWithYahooCommand { get; set; }

        /// <summary>
        /// Loads commands
        /// </summary>
        /// <param name="_document"></param>
        public WebSearchViewModel(DocumentModel _document)
        {
            Document = _document;
            SearchWithMicrosoftBingCommand = new RelayCommand(MicrosoftBingSearch);
            SearchWithGoogleCommand = new RelayCommand(GoogleSearch);
            SearchWithDuckDuckGoCommand = new RelayCommand(DuckDuckSearch);
            SearchWithYandexCommand = new RelayCommand(YandexSearch);
            SearchWithYahooCommand = new RelayCommand(YahooSearch);
        }

        /// <summary>
        /// Search selected text in Microsoft Bing
        /// </summary>
        private void MicrosoftBingSearch()
        {
            Search("https://bing.com/", "https://bing.com/search?q=");
        }

        /// <summary>
        /// Search selected text in Google
        /// </summary>
        private void GoogleSearch()
        {
            Search("https://google.com/", "https://google.com/search?q=");
        }

        /// <summary>
        /// Search selected text in DuckDuckGo
        /// </summary>
        private void DuckDuckSearch()
        {
            Search("https://duckduckgo.com/", "https://duckduckgo.com/?q=");
        }

        /// <summary>
        /// Search selected text in Yandex
        /// </summary>
        private void YandexSearch()
        {
            Search("https://yandex.com/", "https://yandex.com/search/?text=");
        }

        /// <summary>
        /// Search selected text in Yahoo
        /// </summary>
        private void YahooSearch()
        {
            Search("https://search.yahoo.com/", "https://search.yahoo.com/search?p=");
        }

        /// <summary>
        /// Opens the search engine in the default browser.
        /// The selected text is URL-encoded, so spaces, &amp;, #, + and non-ASCII characters (ç, ş, ğ...) work.
        /// If nothing is selected the home page of the search engine is opened.
        /// </summary>
        /// <param name="homeUrl">Home page of the search engine</param>
        /// <param name="searchUrlPrefix">Search url up to and including the query parameter name, e.g. https://google.com/search?q=</param>
        private async void Search(string homeUrl, string searchUrlPrefix)
        {
            try
            {
                string searchString = Document.SelectedText;

                Uri uri = string.IsNullOrWhiteSpace(searchString)
                    ? new Uri(homeUrl)
                    : new Uri(searchUrlPrefix + Uri.EscapeDataString(searchString.Trim()));

                await Launcher.LaunchUriAsync(uri);
            }
            catch (Exception)
            {
                // async void: never let a failed launch (e.g. too long url) crash the app
            }
        }
    }
}
