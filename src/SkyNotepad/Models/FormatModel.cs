// Librarys
using Microsoft.UI.Xaml;

// Project Librarys 
using SkyNotepad.Helpers;

namespace SkyNotepad.Models
{
    public class FormatModel : ObservableObject
    {
        // Text Wrapping
        // (TextWrapping has no 0 value, so start with the TextBox default instead of default(TextWrapping))
        private TextWrapping _wrap = TextWrapping.NoWrap;
        public TextWrapping Wrap
        {
            get { return _wrap; }
            set
            {
                OnPropertyChanged(ref _wrap, value);
                isWrapped = value == TextWrapping.Wrap ? true : false;
            }
        }

        private bool _isWrapped;
        public bool isWrapped
        {
            get { return _isWrapped; }
            set { OnPropertyChanged(ref _isWrapped, value); }
        }
    }
}
