// Librarys
using System;

namespace SkyNotepad.Services
{
    /// <summary>
    /// How a Markdown file is shown
    /// </summary>
    public enum MarkdownViewMode
    {
        // Markdown source in the text editor
        Source,

        // Source and formatted preview side by side
        Split,

        // Formatted preview only (blocks can be clicked to edit)
        Preview
    }

    /// <summary>
    /// Side of the window the preview takes in the Split mode
    /// </summary>
    public enum MarkdownPreviewPosition
    {
        Right,
        Left
    }

    /// <summary>
    /// Saves and loads the Markdown view settings
    /// </summary>
    public static class MarkdownSettings
    {
        private const string ViewModeKey = "MarkdownViewMode";
        private const string PreviewPositionKey = "MarkdownPreviewPosition";

        /// <summary>
        /// Last view mode picked by the user, used for the next Markdown file (Source when nothing is saved yet)
        /// </summary>
        public static MarkdownViewMode ViewMode
        {
            get
            {
                return Enum.TryParse(ApplicationSettings.GetSettings(ViewModeKey), out MarkdownViewMode mode)
                    && Enum.IsDefined(mode)
                    ? mode
                    : MarkdownViewMode.Source;
            }
            set
            {
                ApplicationSettings.SaveSettings(ViewModeKey, value);
            }
        }

        /// <summary>
        /// Side of the preview in the Split mode (Right when nothing is saved yet)
        /// </summary>
        public static MarkdownPreviewPosition PreviewPosition
        {
            get
            {
                return Enum.TryParse(ApplicationSettings.GetSettings(PreviewPositionKey), out MarkdownPreviewPosition position)
                    && Enum.IsDefined(position)
                    ? position
                    : MarkdownPreviewPosition.Right;
            }
            set
            {
                ApplicationSettings.SaveSettings(PreviewPositionKey, value);
            }
        }
    }
}
