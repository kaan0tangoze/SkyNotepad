// Imported Librarys
using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SkyNotepad.Helpers;
using Windows.System;
using Windows.UI;

namespace SkyNotepad.Views.Controls
{
    /// <summary>
    /// Find / Replace bar that floats over a TextBox (Ctrl+F, Ctrl+H, F3, Shift+F3).
    /// Everything it needs is in this control, so the page only sets Target and calls Open.
    /// </summary>
    public sealed partial class FindReplaceBar : UserControl
    {
        // Text box that is searched
        private TextBox target;

        // Scroll viewer inside the target's template, used to bring a match into view
        private ScrollViewer targetScrollViewer;

        // Token of the Visibility callback of the target
        private long targetVisibilityToken;

        // Tokens of the Grid.Column / Grid.ColumnSpan callbacks of the target
        private long targetColumnToken;
        private long targetColumnSpanToken;

        // Search in the formatted Markdown, used instead of the target while the editor is hidden
        private MarkdownPreviewFinder preview;

        // "Replaced N", shown until the next search or change by the user
        private string replacedNote;

        /// <summary>
        /// Constructor for FindReplaceBar
        /// </summary>
        public FindReplaceBar()
        {
            InitializeComponent();
        }

        /// <summary>
        /// True while the bar is shown
        /// </summary>
        public bool IsOpen => Visibility == Visibility.Visible;

        /// <summary>
        /// Text box that is searched
        /// </summary>
        public TextBox Target
        {
            get => target;
            set
            {
                if (target != null)
                {
                    target.TextChanged -= Target_TextChanged;
                    target.SelectionChanged -= Target_SelectionChanged;
                    target.UnregisterPropertyChangedCallback(VisibilityProperty, targetVisibilityToken);
                    target.UnregisterPropertyChangedCallback(Grid.ColumnProperty, targetColumnToken);
                    target.UnregisterPropertyChangedCallback(Grid.ColumnSpanProperty, targetColumnSpanToken);
                }

                target = value;
                targetScrollViewer = null;

                if (target != null)
                {
                    target.TextChanged += Target_TextChanged;
                    target.SelectionChanged += Target_SelectionChanged;
                    // The bar has nothing to search while the editor is hidden (Markdown View mode)
                    targetVisibilityToken = target.RegisterPropertyChangedCallback(VisibilityProperty, (sender, property) =>
                    {
                        if (target.Visibility != Visibility.Visible)
                        {
                            Close(false);
                        }
                    });


                    // Stays over the editor when it moves to another column (Markdown Split mode)
                    targetColumnToken = target.RegisterPropertyChangedCallback(Grid.ColumnProperty, (sender, property) => FollowTargetColumn());
                    targetColumnSpanToken = target.RegisterPropertyChangedCallback(Grid.ColumnSpanProperty, (sender, property) => FollowTargetColumn());
                    FollowTargetColumn();
                }
            }
        }

        /// <summary>
        /// Search of the Markdown Preview mode, null while the editor is searched. Changing it closes the bar.
        /// </summary>
        public MarkdownPreviewFinder Preview
        {
            get => preview;
            set
            {
                if (ReferenceEquals(preview, value))
                {
                    return;
                }
                Close(false);
                if (preview != null)
                {
                    preview.Changed -= Preview_Changed;
                }
                preview = value;
                if (preview != null)
                {
                    preview.Changed += Preview_Changed;
                }
            }
        }

        private void Preview_Changed(object sender, EventArgs e)
        {
            UpdateResultText();
        }

        /// <summary>
        /// True when there is something to search: the visible editor or the Markdown preview
        /// </summary>
        private bool CanSearch => preview != null || (target != null && target.Visibility == Visibility.Visible);

        /// <summary>
        /// Puts the bar in the same grid column as the editor
        /// </summary>
        private void FollowTargetColumn()
        {
            Grid.SetColumn(this, Grid.GetColumn(target));
            Grid.SetColumnSpan(this, Grid.GetColumnSpan(target));
        }

        /// <summary>
        /// Shows the bar and moves the focus to the find box
        /// </summary>
        /// <param name="showReplace">True to show the replace row too</param>
        public void Open(bool showReplace)
        {
            if (!CanSearch)
            {
                return;
            }

            replacedNote = null;

            // The formatted text can only be searched
            ToggleReplaceButton.Visibility = preview == null ? Visibility.Visible : Visibility.Collapsed;
            if (preview != null)
            {
                SetReplaceVisible(false);
                bool wasOpen = IsOpen;
                Visibility = Visibility.Visible;
                if (!wasOpen)
                {
                    preview.Search(Query, MatchCase);
                }
                UpdateResultText();
                FocusFindBox();
                return;
            }

            // Selected text (one line only) becomes the text to find, like in Notepad
            string selected = target.SelectedText;
            if (!string.IsNullOrEmpty(selected) && selected.IndexOfAny(new[] { '\r', '\n' }) < 0)
            {
                FindTextBox.Text = selected;
            }

            SetReplaceVisible(showReplace);
            Visibility = Visibility.Visible;

            // The match stays visible in the editor while the focus is in the find box
            Color accent = (Color)Application.Current.Resources["SystemAccentColor"];
            target.SelectionHighlightColorWhenNotFocused = new SolidColorBrush(accent) { Opacity = 0.4 };

            UpdateResultText();
            FocusFindBox();
        }

        private void FocusFindBox()
        {
            // The bar has to be in the visual tree before it can take the focus
            DispatcherQueue.TryEnqueue(() =>
            {
                FindTextBox.Focus(FocusState.Programmatic);
                FindTextBox.SelectAll();
            });
        }

        /// <summary>
        /// Hides the bar
        /// </summary>
        /// <param name="focusTarget">True to move the focus back to the editor</param>
        public void Close(bool focusTarget = true)
        {
            if (!IsOpen)
            {
                return;
            }

            Visibility = Visibility.Collapsed;
            if (preview != null)
            {
                Control block = preview.CurrentBlock as Control;
                preview.Clear();
                if (focusTarget)
                {
                    block?.Focus(FocusState.Programmatic);
                }
                return;
            }
            if (target != null)
            {
                target.SelectionHighlightColorWhenNotFocused = null;
                if (focusTarget && target.Visibility == Visibility.Visible)
                {
                    target.Focus(FocusState.Programmatic);
                }
            }
        }

        /// <summary>
        /// Selects the next match (F3). Opens the bar when there is nothing to find yet.
        /// </summary>
        public void FindNext()
        {
            Find(true);
        }

        /// <summary>
        /// Selects the previous match (Shift+F3). Opens the bar when there is nothing to find yet.
        /// </summary>
        public void FindPrevious()
        {
            Find(false);
        }

        /// <summary>
        /// Text to find, with the line breaks the TextBox uses
        /// </summary>
        private string Query => TextSearch.NormalizeLineBreaks(FindTextBox.Text);

        private bool MatchCase => MatchCaseButton.IsChecked == true;

        private void Find(bool forward)
        {
            if (!CanSearch)
            {
                return;
            }
            if (string.IsNullOrEmpty(FindTextBox.Text) || (preview != null && !IsOpen))
            {
                Open(ReplaceTextBox.Visibility == Visibility.Visible);
                return;
            }
            if (preview != null)
            {
                preview.Move(forward);
                UpdateResultText();
                return;
            }

            replacedNote = null;
            string text = target.Text;
            int start = forward ? target.SelectionStart + target.SelectionLength : target.SelectionStart;
            int index = TextSearch.FindNext(text, Query, start, forward, MatchCase);
            if (index >= 0)
            {
                SelectMatch(index, Query.Length);
            }
            UpdateResultText();
        }

        /// <summary>
        /// Selects a match in the editor and scrolls it into view
        /// </summary>
        private void SelectMatch(int index, int length)
        {
            target.Select(index, length);
            BringIntoView(index);
        }

        /// <summary>
        /// Scrolls the editor so that the character at index is visible. The editor does this
        /// on its own only while it has the focus, and the focus stays in the find box.
        /// </summary>
        private void BringIntoView(int index)
        {
            targetScrollViewer ??= FindDescendant<ScrollViewer>(target);
            if (targetScrollViewer == null)
            {
                return;
            }

            // Measured against the first character, the position is the same whether the
            // rectangles include the current scroll offset or not: it is the place of the match
            // in the text, which is what the offsets of the scroll viewer count.
            // UpdateLayout makes sure it is measured with the current text.
            target.UpdateLayout();
            Windows.Foundation.Rect rect;
            try
            {
                Windows.Foundation.Rect match = target.GetRectFromCharacterIndex(index, false);
                Windows.Foundation.Rect origin = target.GetRectFromCharacterIndex(0, false);
                rect = new Windows.Foundation.Rect(
                    match.X - origin.X, match.Y - origin.Y, match.Width, match.Height);
            }
            catch (ArgumentException)
            {
                return;
            }

            double? vertical = null;
            double? horizontal = null;
            double viewportHeight = targetScrollViewer.ViewportHeight;
            double viewportWidth = targetScrollViewer.ViewportWidth;

            // The bar covers the top of the editor, so a match there is moved further down
            double topMargin = ActualHeight + 16;
            if (rect.Top < targetScrollViewer.VerticalOffset + topMargin
                || rect.Bottom > targetScrollViewer.VerticalOffset + viewportHeight)
            {
                vertical = Math.Max(0, rect.Top - viewportHeight / 3);
            }
            if (rect.Left < targetScrollViewer.HorizontalOffset
                || rect.Right > targetScrollViewer.HorizontalOffset + viewportWidth)
            {
                horizontal = Math.Max(0, rect.Left - viewportWidth / 2);
            }

            if (vertical.HasValue || horizontal.HasValue)
            {
                targetScrollViewer.ChangeView(horizontal, vertical, null, true);
            }
        }

        /// <summary>
        /// Shows "2 of 5", "5 results" or "No results" in the find box
        /// </summary>
        private void UpdateResultText()
        {
            if (!IsOpen || target == null || string.IsNullOrEmpty(FindTextBox.Text))
            {
                ResultText.Text = string.Empty;
                return;
            }
            if (replacedNote != null)
            {
                ResultText.Text = replacedNote;
                return;
            }
            if (preview != null)
            {
                ResultText.Text = preview.Count == 0 ? "No results"
                    : preview.Current >= 0 ? $"{preview.Current + 1} of {preview.Count}"
                    : preview.Count == 1 ? "1 result" : $"{preview.Count} results";
                return;
            }

            string text = target.Text;
            int total = TextSearch.CountMatches(text, Query, MatchCase, target.SelectionStart, out int before);
            if (total == 0)
            {
                ResultText.Text = "No results";
            }
            else if (TextSearch.IsMatchAt(text, Query, target.SelectionStart, target.SelectionLength, MatchCase))
            {
                ResultText.Text = $"{before + 1} of {total}";
            }
            else
            {
                ResultText.Text = total == 1 ? "1 result" : $"{total} results";
            }
        }

        /// <summary>
        /// Replaces the selected match and selects the next one
        /// </summary>
        private void ReplaceCurrent()
        {
            if (target == null || preview != null || string.IsNullOrEmpty(FindTextBox.Text))
            {
                return;
            }

            if (TextSearch.IsMatchAt(target.Text, Query, target.SelectionStart, target.SelectionLength, MatchCase))
            {
                // Setting SelectedText keeps the change in the editor's undo history
                target.SelectedText = TextSearch.NormalizeLineBreaks(ReplaceTextBox.Text);
                // The replaced text stays selected: the search goes on after it
                target.Select(target.SelectionStart + target.SelectionLength, 0);
            }
            Find(true);
        }

        /// <summary>
        /// Replaces every match
        /// </summary>
        private void ReplaceAll()
        {
            if (target == null || preview != null || string.IsNullOrEmpty(FindTextBox.Text))
            {
                return;
            }

            string text = target.Text;
            string newText = TextSearch.ReplaceAll(text, Query, TextSearch.NormalizeLineBreaks(ReplaceTextBox.Text), MatchCase, out int count);
            if (count == 0)
            {
                UpdateResultText();
                return;
            }

            // Replacing the whole selection (instead of setting Text) can be undone with Ctrl+Z
            double? offset = targetScrollViewer?.VerticalOffset;
            target.SelectAll();
            target.SelectedText = newText;
            target.Select(0, 0);
            if (offset.HasValue)
            {
                targetScrollViewer.ChangeView(null, offset, null, true);
            }

            replacedNote = count == 1 ? "Replaced 1" : $"Replaced {count}";
            ResultText.Text = replacedNote;
        }

        private void SetReplaceVisible(bool visible)
        {
            Visibility visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            ReplaceTextBox.Visibility = visibility;
            ReplaceButtons.Visibility = visibility;
            ToggleReplaceButton.IsChecked = visible;
            ToggleReplaceIcon.Glyph = visible ? "\uE70D" : "\uE76C";
        }

        private void Target_TextChanged(object sender, TextChangedEventArgs e)
        {
            ClearReplacedNoteIfUserChange();
            UpdateResultText();
        }

        private void Target_SelectionChanged(object sender, RoutedEventArgs e)
        {
            ClearReplacedNoteIfUserChange();
            UpdateResultText();
        }

        /// <summary>
        /// Changes made while the editor has the focus come from the user, not from Replace all
        /// </summary>
        private void ClearReplacedNoteIfUserChange()
        {
            if (target != null && target.FocusState != FocusState.Unfocused)
            {
                replacedNote = null;
            }
        }

        private void FindTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            SearchFromSelection();
        }

        /// <summary>
        /// Search as you type, starting from the beginning of the current selection
        /// </summary>
        private void SearchFromSelection()
        {
            replacedNote = null;
            if (preview != null)
            {
                if (IsOpen)
                {
                    preview.Search(Query, MatchCase);
                }
                UpdateResultText();
                return;
            }
            if (target != null && !string.IsNullOrEmpty(FindTextBox.Text))
            {
                int index = TextSearch.FindNext(target.Text, Query, target.SelectionStart, true, MatchCase);
                if (index >= 0)
                {
                    SelectMatch(index, Query.Length);
                }
            }
            UpdateResultText();
        }

        private void MatchCaseButton_Click(object sender, RoutedEventArgs e)
        {
            // The selected match may no longer match: select the nearest one that does
            SearchFromSelection();
        }

        private void ToggleReplaceButton_Click(object sender, RoutedEventArgs e)
        {
            SetReplaceVisible(ToggleReplaceButton.IsChecked == true);
        }

        private void FindPreviousButton_Click(object sender, RoutedEventArgs e)
        {
            FindPrevious();
        }

        private void FindNextButton_Click(object sender, RoutedEventArgs e)
        {
            FindNext();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void ReplaceButton_Click(object sender, RoutedEventArgs e)
        {
            ReplaceCurrent();
        }

        private void ReplaceAllButton_Click(object sender, RoutedEventArgs e)
        {
            ReplaceAll();
        }

        /// <summary>
        /// Enter: next match (Shift+Enter: previous). Enter in the replace box replaces.
        /// Ctrl+Alt+Enter replaces all. Escape closes the bar.
        /// </summary>
        private void Card_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            bool shift = IsKeyDown(VirtualKey.Shift);
            bool control = IsKeyDown(VirtualKey.Control);
            bool alt = IsKeyDown(VirtualKey.Menu);

            switch (e.Key)
            {
                case VirtualKey.Escape:
                    Close();
                    e.Handled = true;
                    break;

                case VirtualKey.Enter:
                    if (control && alt)
                    {
                        ReplaceAll();
                    }
                    else if (ReferenceEquals(e.OriginalSource, ReplaceTextBox))
                    {
                        ReplaceCurrent();
                    }
                    else
                    {
                        Find(!shift);
                    }
                    e.Handled = true;
                    break;
            }
        }

        /// <summary>
        /// Shift+F3 is Find previous. The find and replace boxes would also change the case of
        /// their selected text with it, so they never get the key.
        /// </summary>
        private void Card_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.F3 && IsKeyDown(VirtualKey.Shift))
            {
                Find(false);
                e.Handled = true;
            }
        }

        private static bool IsKeyDown(VirtualKey key)
        {
            return Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        }

        private static T FindDescendant<T>(DependencyObject parent) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match)
                {
                    return match;
                }
                T descendant = FindDescendant<T>(child);
                if (descendant != null)
                {
                    return descendant;
                }
            }
            return null;
        }
    }
}
