// Librarys
using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace SkyNotepad.Helpers
{
    /// <summary>
    /// Searches the formatted text of the Markdown preview and highlights the matches.
    /// It looks at what is shown, so **bold** is found as "bold".
    /// </summary>
    public sealed class MarkdownPreviewFinder
    {
        // Text of one text element of the preview
        private sealed class TextPart
        {
            public FrameworkElement Element;
            public IList<TextHighlighter> Highlighters;
            public string Text;
            // Runs with the index of their first character in Text
            public List<KeyValuePair<int, Run>> Runs = new List<KeyValuePair<int, Run>>();
        }

        private readonly ScrollViewer viewer;
        private readonly Panel panel;

        // Read again after the preview changed
        private List<TextPart> parts;

        private readonly List<(TextPart Part, int Index)> matches = new List<(TextPart Part, int Index)>();
        private readonly List<TextPart> highlightedParts = new List<TextPart>();
        private string query = string.Empty;
        private bool matchCase;

        // Selected match before the preview changed
        private int lastCurrent = -1;

        /// <summary>
        /// Constructor for MarkdownPreviewFinder
        /// </summary>
        /// <param name="viewer">Scroll viewer of the preview</param>
        /// <param name="panel">Panel with the formatted blocks</param>
        public MarkdownPreviewFinder(ScrollViewer viewer, Panel panel)
        {
            this.viewer = viewer;
            this.panel = panel;
        }

        /// <summary>
        /// Number of matches
        /// </summary>
        public int Count => matches.Count;

        /// <summary>
        /// Index of the selected match, -1 when there is none
        /// </summary>
        public int Current { get; private set; } = -1;

        /// <summary>
        /// Raised when the preview changed and the matches were searched again
        /// </summary>
        public event EventHandler Changed;

        /// <summary>
        /// Searches the preview and selects the first match that is not above the visible part
        /// </summary>
        /// <param name="newQuery">Text to find</param>
        /// <param name="newMatchCase">True for a case sensitive search</param>
        public void Search(string newQuery, bool newMatchCase)
        {
            // While the user types, the search stays at the match it was on
            (TextPart Part, int Index)? last = Current >= 0 ? matches[Current] : null;

            query = newQuery ?? string.Empty;
            matchCase = newMatchCase;
            FindMatches();

            if (matches.Count > 0)
            {
                Current = last.HasValue ? FindFrom(last.Value.Part, last.Value.Index) : FindFirstVisible();
                ScrollToCurrent();
            }
            Highlight();
        }

        /// <summary>
        /// Selects the next or the previous match, around the end of the document
        /// </summary>
        /// <param name="forward">Search direction</param>
        public void Move(bool forward)
        {
            if (matches.Count == 0)
            {
                return;
            }
            Current = Current < 0
                ? FindFirstVisible()
                : (Current + (forward ? 1 : -1) + matches.Count) % matches.Count;
            ScrollToCurrent();
            Highlight();
        }

        /// <summary>
        /// Forgets the matches, before their blocks are removed from the preview. Refresh finds them again.
        /// </summary>
        public void Invalidate()
        {
            parts = null;
            if (Current >= 0)
            {
                lastCurrent = Current;
            }
            matches.Clear();
            highlightedParts.Clear();
            Current = -1;
        }

        /// <summary>
        /// Searches again after blocks of the preview were added or removed. Does not scroll.
        /// </summary>
        public void Refresh()
        {
            parts = null;
            if (query.Length == 0)
            {
                return;
            }

            int current = Current >= 0 ? Current : lastCurrent;
            FindMatches();
            Current = Math.Min(current, matches.Count - 1);
            Highlight();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Ends the search and removes the highlights
        /// </summary>
        public void Clear()
        {
            query = string.Empty;
            parts = null;
            matches.Clear();
            Current = -1;
            lastCurrent = -1;
            Highlight();
        }

        /// <summary>
        /// Block of the preview with the selected match, or null
        /// </summary>
        public UIElement CurrentBlock
        {
            get
            {
                DependencyObject element = Current >= 0 ? matches[Current].Part.Element : null;
                while (element != null)
                {
                    DependencyObject parent = VisualTreeHelper.GetParent(element);
                    if (ReferenceEquals(parent, panel))
                    {
                        return element as UIElement;
                    }
                    element = parent;
                }
                return null;
            }
        }

        private void FindMatches()
        {
            matches.Clear();
            Current = -1;
            if (query.Length == 0)
            {
                return;
            }

            if (parts == null)
            {
                // The text elements exist after the first layout
                panel.UpdateLayout();
                parts = new List<TextPart>();
                CollectParts(panel);
            }

            StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            foreach (TextPart part in parts)
            {
                int index = part.Text.IndexOf(query, comparison);
                while (index >= 0)
                {
                    matches.Add((part, index));
                    index = part.Text.IndexOf(query, index + query.Length, comparison);
                }
            }
        }

        private int FindFrom(TextPart part, int index)
        {
            int partIndex = parts.IndexOf(part);
            for (int i = 0; i < matches.Count; i++)
            {
                int matchPart = parts.IndexOf(matches[i].Part);
                if (matchPart > partIndex || (matchPart == partIndex && matches[i].Index >= index))
                {
                    return i;
                }
            }
            return 0;
        }

        private int FindFirstVisible()
        {
            for (int i = 0; i < matches.Count; i++)
            {
                if (GetMatchRect(matches[i]).Bottom > 0)
                {
                    return i;
                }
            }
            return 0;
        }

        /// <summary>
        /// Collects the text of the preview, from top to bottom
        /// </summary>
        private void CollectParts(DependencyObject parent)
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is TextBox)
                {
                    // The block that is being edited
                    continue;
                }

                if (child is RichTextBlock richTextBlock)
                {
                    TextPart part = new TextPart { Element = richTextBlock, Highlighters = richTextBlock.TextHighlighters };
                    StringBuilder text = new StringBuilder();
                    foreach (Block block in richTextBlock.Blocks)
                    {
                        if (block is Paragraph paragraph)
                        {
                            CollectText(paragraph.Inlines, text, part);
                        }
                        text.Append('\n');
                    }
                    part.Text = text.ToString();
                    parts.Add(part);
                }
                else if (child is TextBlock textBlock)
                {
                    TextPart part = new TextPart { Element = textBlock, Highlighters = textBlock.TextHighlighters };
                    StringBuilder text = new StringBuilder();
                    CollectText(textBlock.Inlines, text, part);
                    part.Text = text.ToString();
                    parts.Add(part);
                }

                // Inline code is an element of its own inside the text
                CollectParts(child);
            }
        }

        private static void CollectText(InlineCollection inlines, StringBuilder text, TextPart part)
        {
            foreach (Inline inline in inlines)
            {
                switch (inline)
                {
                    case Run run:
                        part.Runs.Add(new KeyValuePair<int, Run>(text.Length, run));
                        text.Append(run.Text);
                        break;
                    case Span span:
                        CollectText(span.Inlines, text, part);
                        break;
                    case LineBreak:
                        text.Append('\n');
                        break;
                    default:
                        // An element inside the text takes the place of one character
                        text.Append('\uFFFC');
                        break;
                }
            }
        }

        /// <summary>
        /// Marks every match in yellow and the selected one in orange, like web browsers do.
        /// Highlighters ignore the opacity of a brush, so two shades of the accent color would look the same.
        /// </summary>
        private void Highlight()
        {
            foreach (TextPart part in highlightedParts)
            {
                part.Highlighters.Clear();
            }
            highlightedParts.Clear();

            if (matches.Count == 0)
            {
                return;
            }

            SolidColorBrush textBrush = new SolidColorBrush(Microsoft.UI.Colors.Black);
            SolidColorBrush otherBrush = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0xFF, 0xE0, 0x66));
            SolidColorBrush selectedBrush = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0xFF, 0x96, 0x32));
            TextPart lastPart = null;
            TextHighlighter others = null;
            for (int i = 0; i < matches.Count; i++)
            {
                TextPart part = matches[i].Part;
                TextRange range = new TextRange { StartIndex = matches[i].Index, Length = query.Length };
                if (!ReferenceEquals(part, lastPart))
                {
                    others = new TextHighlighter
                    {
                        Background = otherBrush,
                        Foreground = textBrush
                    };
                    part.Highlighters.Add(others);
                    highlightedParts.Add(part);
                    lastPart = part;
                }

                if (i == Current)
                {
                    TextHighlighter selected = new TextHighlighter
                    {
                        Background = selectedBrush,
                        Foreground = textBrush
                    };
                    selected.Ranges.Add(range);
                    part.Highlighters.Add(selected);
                }
                else
                {
                    others.Ranges.Add(range);
                }
            }
        }

        /// <summary>
        /// Place of a match, relative to the visible part of the preview
        /// </summary>
        private Rect GetMatchRect((TextPart Part, int Index) match)
        {
            Rect rect = new Rect(0, 0, match.Part.Element.ActualWidth, match.Part.Element.ActualHeight);
            for (int i = match.Part.Runs.Count - 1; i >= 0; i--)
            {
                KeyValuePair<int, Run> run = match.Part.Runs[i];
                if (run.Key <= match.Index)
                {
                    // Long paragraphs and code blocks: the line of the match, not the top of the block
                    TextPointer pointer = run.Value.ContentStart.GetPositionAtOffset(
                        Math.Min(match.Index - run.Key, run.Value.Text.Length), LogicalDirection.Forward);
                    if (pointer != null)
                    {
                        rect = pointer.GetCharacterRect(LogicalDirection.Forward);
                    }
                    break;
                }
            }
            return match.Part.Element.TransformToVisual(viewer).TransformBounds(rect);
        }

        private void ScrollToCurrent()
        {
            Rect rect = GetMatchRect(matches[Current]);

            // The find bar covers the top of the preview
            const double topMargin = 64;
            if (rect.Top < topMargin || rect.Bottom > viewer.ViewportHeight)
            {
                viewer.ChangeView(null, Math.Max(0, viewer.VerticalOffset + rect.Top - viewer.ViewportHeight / 3), null, true);
            }
        }
    }
}
