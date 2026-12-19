// Librarys
using System;
using System.Collections.Generic;
using System.Drawing.Text;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

// Project Folders
using SkyNotepad.Services;

namespace SkyNotepad.Views.Settings
{
    /// <summary>
    /// Settings page for the app theme (Light, Dark, Use system setting) and the Markdown preview position,
    /// font, text size and heading sizes
    /// </summary>
    public sealed partial class AppearancePage : Page
    {
        // Ignores SelectionChanged while the saved value is being loaded
        private bool isLoading;

        // First entry of the font list: the default font of the app
        private const string DefaultFontItem = "Default (Segoe UI Variable)";

        // Sample shown in the preview card
        private const string PreviewMarkdown =
            "# Heading 1\n\n## Heading 2\n\n### Heading 3\n\n#### Heading 4\n\n##### Heading 5\n\n###### Heading 6\n\n"
            + "Body text with **bold**, *italic* and `code`.\n\n- List item\n- Another item";

        // Number boxes of the heading levels, H1 first
        private NumberBox[] headingBoxes;

        public AppearancePage()
        {
            this.InitializeComponent();
            LoadSelectedTheme();
            LoadMarkdownPreviewPosition();
            LoadMarkdownFonts();

            // The preview control follows the Windows theme on its own, so it is rendered again with the app theme
            ActualThemeChanged += (sender, args) => UpdateFontPreview();
        }

        /// <summary>
        /// Fills the font list and shows the saved font, text size and heading sizes
        /// </summary>
        private void LoadMarkdownFonts()
        {
            isLoading = true;

            headingBoxes = new[]
            {
                NumberBoxHeading1, NumberBoxHeading2, NumberBoxHeading3,
                NumberBoxHeading4, NumberBoxHeading5, NumberBoxHeading6
            };

            List<string> fonts = new List<string> { DefaultFontItem };
            fonts.AddRange(GetInstalledFonts());
            string savedFont = MarkdownSettings.FontFamily;
            if (savedFont.Length > 0 && !fonts.Contains(savedFont, StringComparer.OrdinalIgnoreCase))
            {
                // The saved font is not installed any more (or was not listed): keep it in the list
                fonts.Insert(1, savedFont);
            }
            ComboBoxMarkdownFont.ItemsSource = fonts;
            ComboBoxMarkdownFont.SelectedItem = savedFont.Length == 0
                ? DefaultFontItem
                : fonts.First(font => string.Equals(font, savedFont, StringComparison.OrdinalIgnoreCase));

            foreach (NumberBox box in headingBoxes.Append(NumberBoxMarkdownFontSize))
            {
                box.Minimum = MarkdownSettings.MinFontSize;
                box.Maximum = MarkdownSettings.MaxFontSize;
            }
            ShowSavedSizes();

            isLoading = false;
            UpdateFontPreview();
        }

        /// <summary>
        /// Font families installed on the computer, sorted by name
        /// </summary>
        /// <returns>Font family names</returns>
        private static IEnumerable<string> GetInstalledFonts()
        {
            try
            {
                using InstalledFontCollection collection = new InstalledFontCollection();
                return collection.Families
                    .Select(family => family.Name)
                    // Names starting with @ are the vertical versions of East Asian fonts
                    .Where(name => !string.IsNullOrWhiteSpace(name) && !name.StartsWith('@'))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
            catch (Exception)
            {
                // Font enumeration failed: offer common Windows fonts instead
                return new[] { "Arial", "Calibri", "Cambria", "Cascadia Code", "Consolas", "Georgia", "Segoe UI", "Times New Roman", "Verdana" };
            }
        }

        /// <summary>
        /// Shows the saved text size and heading sizes in the number boxes
        /// </summary>
        private void ShowSavedSizes()
        {
            NumberBoxMarkdownFontSize.Value = MarkdownSettings.FontSize;
            for (int level = 1; level <= 6; level++)
            {
                headingBoxes[level - 1].Value = MarkdownSettings.GetHeadingSize(level);
            }
        }

        /// <summary>
        /// Renders the sample with the saved font and sizes
        /// </summary>
        private void UpdateFontPreview()
        {
            MarkdownFontPreview.RequestedTheme = ActualTheme;
            if (MarkdownSettings.FontFamily.Length == 0)
            {
                MarkdownFontPreview.ClearValue(Control.FontFamilyProperty);
            }
            MarkdownSettings.ApplyFonts(MarkdownFontPreview);

            // Changing the text makes the control render again with the new values
            MarkdownFontPreview.Text = string.Empty;
            MarkdownFontPreview.Text = PreviewMarkdown;
        }

        /// <summary>
        /// Saves the font of the formatted Markdown
        /// </summary>
        /// <param name="sender">Combo Box</param>
        /// <param name="e"></param>
        private void ComboBoxMarkdownFont_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isLoading || ComboBoxMarkdownFont.SelectedItem is not string font)
            {
                return;
            }

            MarkdownSettings.FontFamily = font == DefaultFontItem ? string.Empty : font;
            UpdateFontPreview();
        }

        /// <summary>
        /// Saves the text size of the formatted Markdown
        /// </summary>
        /// <param name="sender">Number Box</param>
        /// <param name="args"></param>
        private void NumberBoxMarkdownFontSize_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            if (isLoading)
            {
                return;
            }

            if (double.IsNaN(args.NewValue))
            {
                // The box was cleared: show the saved size again
                sender.Value = MarkdownSettings.FontSize;
                return;
            }
            MarkdownSettings.FontSize = args.NewValue;
            UpdateFontPreview();
        }

        /// <summary>
        /// Saves the size of a heading level
        /// </summary>
        /// <param name="sender">Number Box, its Tag is the heading level</param>
        /// <param name="args"></param>
        private void NumberBoxHeading_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            if (isLoading || !int.TryParse(sender.Tag as string, out int level))
            {
                return;
            }

            if (double.IsNaN(args.NewValue))
            {
                sender.Value = MarkdownSettings.GetHeadingSize(level);
                return;
            }
            MarkdownSettings.SetHeadingSize(level, args.NewValue);
            UpdateFontPreview();
        }

        /// <summary>
        /// Puts the font, text size and heading sizes back to their defaults
        /// </summary>
        /// <param name="sender">Button</param>
        /// <param name="e"></param>
        private void ButtonMarkdownFontReset_Click(object sender, RoutedEventArgs e)
        {
            MarkdownSettings.ResetFonts();

            isLoading = true;
            ComboBoxMarkdownFont.SelectedItem = DefaultFontItem;
            ShowSavedSizes();
            isLoading = false;

            UpdateFontPreview();
        }

        /// <summary>
        /// Selects the saved side of the Markdown preview in the combo box
        /// </summary>
        private void LoadMarkdownPreviewPosition()
        {
            isLoading = true;

            string savedPosition = MarkdownSettings.PreviewPosition.ToString();
            foreach (ComboBoxItem item in ComboBoxMarkdownPreviewPosition.Items)
            {
                if (item.Tag as string == savedPosition)
                {
                    ComboBoxMarkdownPreviewPosition.SelectedItem = item;
                    break;
                }
            }

            isLoading = false;
        }

        /// <summary>
        /// Saves the side of the Markdown preview. The main page applies it when it is shown again.
        /// </summary>
        /// <param name="sender">Combo Box</param>
        /// <param name="e"></param>
        private void ComboBoxMarkdownPreviewPosition_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isLoading)
            {
                return;
            }

            if (ComboBoxMarkdownPreviewPosition.SelectedItem is ComboBoxItem item &&
                Enum.TryParse(item.Tag as string, out MarkdownPreviewPosition position))
            {
                MarkdownSettings.PreviewPosition = position;
            }
        }

        /// <summary>
        /// Selects the saved theme in the combo box
        /// </summary>
        private void LoadSelectedTheme()
        {
            isLoading = true;

            string savedTheme = ThemeService.CurrentTheme.ToString();
            foreach (ComboBoxItem item in ComboBoxAppTheme.Items)
            {
                if (item.Tag as string == savedTheme)
                {
                    ComboBoxAppTheme.SelectedItem = item;
                    break;
                }
            }

            isLoading = false;
        }

        /// <summary>
        /// Saves and applies the theme chosen by the user
        /// </summary>
        /// <param name="sender">Combo Box</param>
        /// <param name="e"></param>
        private void ComboBoxAppTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isLoading)
            {
                return;
            }

            if (ComboBoxAppTheme.SelectedItem is ComboBoxItem item &&
                Enum.TryParse(item.Tag as string, out AppTheme theme))
            {
                ThemeService.SetTheme(theme);
            }
        }
    }
}
