// Project Folders
using SkyNotepad.Helpers;

namespace SkyNotepad.Models
{
    public class DocumentModel : ObservableObject
    {
        private string _text;
        public string Text
        {
            get { return _text; }
            set
            {
                OnPropertyChanged(ref _text, value);
                UpdateIsDirty();
            }

        }

        // Text as it was last opened or saved, used to find unsaved changes
        private string _savedText = string.Empty;

        private bool _isDirty;
        /// <summary>
        /// True when the text has changes that are not saved yet
        /// </summary>
        public bool IsDirty
        {
            get { return _isDirty; }
            private set
            {
                if (_isDirty != value)
                {
                    OnPropertyChanged(ref _isDirty, value);
                    UpdateAppTitle();
                }
            }
        }

        /// <summary>
        /// Marks the current text as saved (after New, Open and Save)
        /// </summary>
        public void MarkAsSaved()
        {
            _savedText = NormalizeLineEndings(Text);
            UpdateIsDirty();
            UpdateAppTitle();
        }

        /// <summary>
        /// Sets the title shown in the title bar. A "*" in front means unsaved changes, as in Windows Notepad.
        /// </summary>
        public void UpdateAppTitle()
        {
            AppTitle = (IsDirty ? "*" : string.Empty) + FileName + " - SkyNotepad Preview";
        }

        private void UpdateIsDirty()
        {
            IsDirty = NormalizeLineEndings(_text) != _savedText;
        }

        /// <summary>
        /// The TextBox turns line breaks into "\r", so "\r\n" in a file would look like a change without this
        /// </summary>
        private static string NormalizeLineEndings(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\r").Replace('\n', '\r');
        }

        private string _selectedText;
        public string SelectedText
        {
            get { return _selectedText; }
            set { OnPropertyChanged(ref _selectedText, value); }
        }

        private string _filePath;
        public string FilePath
        {
            get { return _filePath; }
            set { OnPropertyChanged(ref _filePath, value); }

        }

        private string _fileName;
        public string FileName
        {
            get { return _fileName; }
            set { OnPropertyChanged(ref _fileName, value); }
        }

        private string _fileType;
        public string FileType
        {
            get { return _fileType; }
            set { OnPropertyChanged(ref _fileType, value); }
        }

        private string _dateCreated;
        public string DateCreated
        {
            get { return _dateCreated; }
            set { OnPropertyChanged(ref _dateCreated, value); }
        }

        private string _appTitle;
        public string AppTitle
        {
            get { return _appTitle; }
            set { OnPropertyChanged(ref _appTitle, value); }
        }

        public bool isEmpty
        {
            get
            {
                if (string.IsNullOrEmpty(FileName) || string.IsNullOrEmpty(FilePath) || string.IsNullOrEmpty(AppTitle) || string.IsNullOrEmpty(SelectedText))
                    return true;

                return false;
            }
        }

        public bool IsSaved = false;

        public string FileToken { get; set; }
    }
}