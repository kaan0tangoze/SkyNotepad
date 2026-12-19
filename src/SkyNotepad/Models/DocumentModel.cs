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

        /// <summary>
        /// Line break of the opened file ("\r\n", "\n" or "\r"). New files use "\r\n" like Windows Notepad.
        /// </summary>
        public string LineEnding { get; set; } = "\r\n";

        /// <summary>
        /// Finds the line break a file uses, from its first line break. Files without one get "\r\n".
        /// </summary>
        public static string DetectLineEnding(string text)
        {
            int index = (text ?? string.Empty).IndexOfAny(new[] { '\r', '\n' });
            if (index < 0)
            {
                return "\r\n";
            }
            if (text[index] == '\n')
            {
                return "\n";
            }
            return index + 1 < text.Length && text[index + 1] == '\n' ? "\r\n" : "\r";
        }

        /// <summary>
        /// Text to write to the file: every line break becomes LineEnding, so saving keeps the file's own line breaks
        /// </summary>
        public string GetTextForSave()
        {
            return NormalizeLineEndings(Text).Replace("\r", LineEnding);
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

        /// <summary>
        /// True for a new tab nobody has typed in yet. Opening a file reuses such a tab.
        /// </summary>
        public bool IsBlank => !IsSaved && !IsDirty && string.IsNullOrEmpty(Text);

        /// <summary>
        /// Copies the file of the active tab, so another tab can be shown in this document
        /// </summary>
        public DocumentState CaptureState()
        {
            return new DocumentState
            {
                Text = Text,
                SavedText = _savedText,
                FileName = FileName,
                FilePath = FilePath,
                FileType = FileType,
                LineEnding = LineEnding,
                DateCreated = DateCreated,
                IsSaved = IsSaved,
                FileToken = FileToken
            };
        }

        /// <summary>
        /// Shows the file of another tab in this document
        /// </summary>
        public void RestoreState(DocumentState state)
        {
            // Set before Text, so the new text is compared with its own saved text
            _savedText = state.SavedText ?? string.Empty;
            FileName = state.FileName;
            FilePath = state.FilePath;
            FileType = state.FileType;
            LineEnding = string.IsNullOrEmpty(state.LineEnding) ? "\r\n" : state.LineEnding;
            DateCreated = state.DateCreated;
            IsSaved = state.IsSaved;
            FileToken = state.FileToken;
            Text = state.Text;
            UpdateIsDirty();
            UpdateAppTitle();
        }
    }

    /// <summary>
    /// File of a tab that is not shown at the moment
    /// </summary>
    public class DocumentState
    {
        public string Text { get; set; }
        public string SavedText { get; set; }
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public string FileType { get; set; }
        public string LineEnding { get; set; } = "\r\n";
        public string DateCreated { get; set; }
        public bool IsSaved { get; set; }
        public string FileToken { get; set; }
    }
}