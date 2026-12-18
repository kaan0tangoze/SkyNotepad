// Project Folders
using SkyNotepad.Helpers;

namespace SkyNotepad.Models
{
    /// <summary>
    /// One tab of the window. The active tab is shown in the shared DocumentModel,
    /// the others keep their file in State until they are selected again.
    /// </summary>
    public class DocumentTab : ObservableObject
    {
        private string _header = "Untitled";
        /// <summary>
        /// File name shown on the tab
        /// </summary>
        public string Header
        {
            get { return _header; }
            set { OnPropertyChanged(ref _header, value); }
        }

        private string _toolTip = "Untitled";
        /// <summary>
        /// Full path of the file, shown when the pointer is on the tab
        /// </summary>
        public string ToolTip
        {
            get { return _toolTip; }
            set { OnPropertyChanged(ref _toolTip, value); }
        }

        private bool _isDirty;
        /// <summary>
        /// True when the file of the tab has unsaved changes (shows a dot on the tab)
        /// </summary>
        public bool IsDirty
        {
            get { return _isDirty; }
            set
            {
                if (_isDirty != value)
                {
                    OnPropertyChanged(ref _isDirty, value);
                }
            }
        }

        /// <summary>
        /// File of the tab while it is not selected, null while it is the active tab
        /// </summary>
        public DocumentState State { get; set; }

        /// <summary>
        /// Cursor position of the tab while it is not selected
        /// </summary>
        public int SelectionStart { get; set; }
        public int SelectionLength { get; set; }

        /// <summary>
        /// True when the Markdown file of the tab was shown formatted
        /// </summary>
        public bool IsMarkdownViewMode { get; set; }

        /// <summary>
        /// Updates the header from the file of the tab
        /// </summary>
        public void Update(string fileName, string filePath, bool isDirty)
        {
            Header = string.IsNullOrEmpty(fileName) ? "Untitled" : fileName;
            ToolTip = string.IsNullOrEmpty(filePath) ? Header : filePath;
            IsDirty = isDirty;
        }
    }
}
