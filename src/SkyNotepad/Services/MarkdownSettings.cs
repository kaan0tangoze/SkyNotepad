// Librarys
using System;
using System.Globalization;
using CommunityToolkit.WinUI.UI.Controls;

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
        private const string FontFamilyKey = "MarkdownFontFamily";
        private const string FontSizeKey = "MarkdownFontSize";
        private const string HeadingSizeKeyPrefix = "MarkdownHeading";
        private const string HeadingSizeKeySuffix = "FontSize";

        /// <summary>
        /// Text size of the formatted Markdown when nothing is saved yet
        /// </summary>
        public const double DefaultFontSize = 15;

        /// <summary>
        /// Heading sizes (H1 to H6) of the formatted Markdown when nothing is saved yet
        /// </summary>
        public static readonly double[] DefaultHeadingSizes = { 32, 26, 21, 18, 16, 15 };

        /// <summary>
        /// Smallest and largest size that can be picked for the text and the headings
        /// </summary>
        public const double MinFontSize = 8;
        public const double MaxFontSize = 96;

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

        /// <summary>
        /// Font of the formatted Markdown. Empty means the default font of the app (Segoe UI Variable).
        /// </summary>
        public static string FontFamily
        {
            get
            {
                return ApplicationSettings.GetSettings(FontFamilyKey)?.Trim() ?? string.Empty;
            }
            set
            {
                ApplicationSettings.SaveSettings(FontFamilyKey, value?.Trim() ?? string.Empty);
            }
        }

        /// <summary>
        /// Text size of the formatted Markdown (paragraphs, lists, tables, quotes)
        /// </summary>
        public static double FontSize
        {
            get
            {
                return GetSize(FontSizeKey, DefaultFontSize);
            }
            set
            {
                SaveSize(FontSizeKey, value);
            }
        }

        /// <summary>
        /// Size of a heading level
        /// </summary>
        /// <param name="level">Heading level, 1 (#) to 6 (######)</param>
        /// <returns>Font size of the heading</returns>
        public static double GetHeadingSize(int level)
        {
            level = Math.Clamp(level, 1, 6);
            return GetSize(HeadingSizeKey(level), DefaultHeadingSizes[level - 1]);
        }

        /// <summary>
        /// Saves the size of a heading level
        /// </summary>
        /// <param name="level">Heading level, 1 (#) to 6 (######)</param>
        /// <param name="size">Font size of the heading</param>
        public static void SetHeadingSize(int level, double size)
        {
            SaveSize(HeadingSizeKey(Math.Clamp(level, 1, 6)), size);
        }

        /// <summary>
        /// Puts the font, the text size and the heading sizes back to their defaults
        /// </summary>
        public static void ResetFonts()
        {
            FontFamily = string.Empty;
            FontSize = DefaultFontSize;
            for (int level = 1; level <= 6; level++)
            {
                SetHeadingSize(level, DefaultHeadingSizes[level - 1]);
            }
        }

        /// <summary>
        /// Applies the saved font, text size and heading sizes to a formatted Markdown block
        /// </summary>
        /// <param name="markdown">Markdown Text Block</param>
        public static void ApplyFonts(MarkdownTextBlock markdown)
        {
            string fontFamily = FontFamily;
            if (fontFamily.Length > 0)
            {
                markdown.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily(fontFamily);
            }

            markdown.FontSize = FontSize;
            markdown.Header1FontSize = GetHeadingSize(1);
            markdown.Header2FontSize = GetHeadingSize(2);
            markdown.Header3FontSize = GetHeadingSize(3);
            markdown.Header4FontSize = GetHeadingSize(4);
            markdown.Header5FontSize = GetHeadingSize(5);
            markdown.Header6FontSize = GetHeadingSize(6);
        }

        private static string HeadingSizeKey(int level)
        {
            return HeadingSizeKeyPrefix + level.ToString(CultureInfo.InvariantCulture) + HeadingSizeKeySuffix;
        }

        // Sizes are saved with the invariant culture, so "15.5" reads the same with a Turkish (15,5) or English locale
        private static double GetSize(string key, double defaultSize)
        {
            return double.TryParse(ApplicationSettings.GetSettings(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double size)
                && size >= MinFontSize && size <= MaxFontSize
                ? size
                : defaultSize;
        }

        private static void SaveSize(string key, double size)
        {
            if (double.IsNaN(size))
            {
                return;
            }
            size = Math.Clamp(size, MinFontSize, MaxFontSize);
            ApplicationSettings.SaveSettings(key, size.ToString(CultureInfo.InvariantCulture));
        }
    }
}
