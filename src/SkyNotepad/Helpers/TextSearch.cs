// Imported Librarys
using System;
using System.Text;

namespace SkyNotepad.Helpers
{
    /// <summary>
    /// Plain text search used by the Find / Replace bar. Works on the text exactly as the
    /// TextBox holds it, so the returned indexes can be passed to TextBox.Select.
    /// </summary>
    public static class TextSearch
    {
        /// <summary>
        /// Finds the next match of query, starting at start and going forward or backward.
        /// Wraps around the end (or the start) of the text.
        /// </summary>
        /// <param name="text">Text to search in</param>
        /// <param name="query">Text to find</param>
        /// <param name="start">Forward: first index that may match. Backward: a match must end at or before it.</param>
        /// <param name="forward">Search direction</param>
        /// <param name="matchCase">True for a case sensitive search</param>
        /// <returns>Index of the match, or -1 when there is none</returns>
        public static int FindNext(string text, string query, int start, bool forward, bool matchCase)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query) || query.Length > text.Length)
            {
                return -1;
            }

            StringComparison comparison = GetComparison(matchCase);
            start = Math.Clamp(start, 0, text.Length);

            if (forward)
            {
                int index = text.IndexOf(query, start, comparison);
                // Wraps around to the start of the text
                return index >= 0 ? index : text.IndexOf(query, 0, comparison);
            }
            else
            {
                // LastIndexOf(value, startIndex) looks for a match that ends at or before startIndex
                int index = start > 0 ? text.LastIndexOf(query, start - 1, start, comparison) : -1;
                // Wraps around to the end of the text
                return index >= 0 ? index : text.LastIndexOf(query, comparison);
            }
        }

        /// <summary>
        /// Counts the matches of query (matches do not overlap)
        /// </summary>
        /// <param name="text">Text to search in</param>
        /// <param name="query">Text to find</param>
        /// <param name="matchCase">True for a case sensitive search</param>
        /// <param name="beforeIndex">Also counts the matches that start before this index</param>
        /// <param name="countBefore">Matches that start before beforeIndex</param>
        /// <returns>Number of matches</returns>
        public static int CountMatches(string text, string query, bool matchCase, int beforeIndex, out int countBefore)
        {
            countBefore = 0;
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
            {
                return 0;
            }

            StringComparison comparison = GetComparison(matchCase);
            int count = 0;
            int index = text.IndexOf(query, 0, comparison);
            while (index >= 0)
            {
                if (index < beforeIndex)
                {
                    countBefore++;
                }
                count++;
                index = text.IndexOf(query, index + query.Length, comparison);
            }
            return count;
        }

        /// <summary>
        /// Replaces every match of query
        /// </summary>
        /// <param name="text">Text to search in</param>
        /// <param name="query">Text to find</param>
        /// <param name="replacement">New text for each match</param>
        /// <param name="matchCase">True for a case sensitive search</param>
        /// <param name="count">Number of replaced matches</param>
        /// <returns>Text with the matches replaced</returns>
        public static string ReplaceAll(string text, string query, string replacement, bool matchCase, out int count)
        {
            count = 0;
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
            {
                return text ?? string.Empty;
            }

            StringComparison comparison = GetComparison(matchCase);
            StringBuilder result = new StringBuilder(text.Length);
            int last = 0;
            int index = text.IndexOf(query, 0, comparison);
            while (index >= 0)
            {
                result.Append(text, last, index - last).Append(replacement);
                count++;
                last = index + query.Length;
                index = text.IndexOf(query, last, comparison);
            }
            result.Append(text, last, text.Length - last);
            return result.ToString();
        }

        /// <summary>
        /// True when the text at index is a match of query
        /// </summary>
        public static bool IsMatchAt(string text, string query, int index, int length, bool matchCase)
        {
            return !string.IsNullOrEmpty(query) && length == query.Length && index >= 0 && index + length <= (text?.Length ?? 0)
                && string.Compare(text, index, query, 0, length, GetComparison(matchCase)) == 0;
        }

        /// <summary>
        /// Text in the find box uses the user's line breaks, the TextBox uses \r only
        /// </summary>
        public static string NormalizeLineBreaks(string value)
        {
            return (value ?? string.Empty).Replace("\r\n", "\r").Replace('\n', '\r');
        }

        private static StringComparison GetComparison(bool matchCase)
        {
            // Ordinal: a match is always as long as the query, so it can be selected exactly.
            // (Culture rules can match text of another length, e.g. with ignorable characters.)
            return matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        }
    }
}
