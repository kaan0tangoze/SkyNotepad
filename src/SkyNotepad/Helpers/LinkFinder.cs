// Librarys
using System;
using System.Text.RegularExpressions;

namespace SkyNotepad.Helpers
{
    /// <summary>
    /// Finds the link at a position of a plain text, used by Ctrl+click in the editor
    /// </summary>
    public static class LinkFinder
    {
        // [text](address) and [text](address "title"). The address may have one level of parentheses in it.
        private static readonly Regex MarkdownLinkRegex = new Regex(
            @"\[[^\[\]\r\n]*\]\([ \t]*<?(?<url>[^\s()<>]+(?:\([^\s()<>]*\)[^\s()<>]*)*)>?(?:[ \t]+(?:""[^""\r\n]*""|'[^'\r\n]*'))?[ \t]*\)",
            RegexOptions.Compiled);

        // An address written as it is
        private static readonly Regex AddressRegex = new Regex(
            @"(?:https?://|mailto:|www\.)[^\s<>""`]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Finds the web or mail link that contains a character
        /// </summary>
        /// <param name="text">Text of the editor</param>
        /// <param name="index">Index of the character</param>
        /// <returns>The link, or null when the character is not part of one</returns>
        public static Uri FindAt(string text, int index)
        {
            if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length)
            {
                return null;
            }

            // Links do not go over a line break, so only the line of the character is searched
            char[] lineBreaks = { '\r', '\n' };
            int start = index == 0 ? 0 : text.LastIndexOfAny(lineBreaks, index - 1) + 1;
            int end = text.IndexOfAny(lineBreaks, index);
            string line = text.Substring(start, (end < 0 ? text.Length : end) - start);
            index -= start;

            foreach (Match match in AddressRegex.Matches(line))
            {
                string address = TrimAddress(match.Value);
                if (index >= match.Index && index < match.Index + address.Length && TryCreateLink(address, out Uri link))
                {
                    return link;
                }
            }
            foreach (Match match in MarkdownLinkRegex.Matches(line))
            {
                if (index >= match.Index && index < match.Index + match.Length
                    && TryCreateLink(match.Groups["url"].Value, out Uri link))
                {
                    return link;
                }
            }
            return null;
        }

        /// <summary>
        /// Accepts web and mail links only. The file may come from anywhere, so other schemes
        /// (file:, ms-settings: ...) are never opened.
        /// </summary>
        /// <param name="address">Address of the link</param>
        /// <param name="link">The link</param>
        /// <returns>True when the link may be opened</returns>
        public static bool TryCreateLink(string address, out Uri link)
        {
            if (address != null && address.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            {
                address = "https://" + address;
            }
            if (Uri.TryCreate(address, UriKind.Absolute, out link)
                && (link.Scheme == Uri.UriSchemeHttp || link.Scheme == Uri.UriSchemeHttps || link.Scheme == Uri.UriSchemeMailto))
            {
                return true;
            }
            link = null;
            return false;
        }

        /// <summary>
        /// Removes what follows an address in a sentence: "(see https://example.com)." ends before ")"
        /// </summary>
        private static string TrimAddress(string address)
        {
            // The address of [text](address) ends at the parenthesis that has no opening one
            int open = 0;
            for (int i = 0; i < address.Length; i++)
            {
                if (address[i] == '(')
                {
                    open++;
                }
                else if (address[i] == ')' && --open < 0)
                {
                    address = address.Substring(0, i);
                    break;
                }
            }
            return address.TrimEnd('.', ',', ';', ':', '!', '?', '\'', '*', '_', ']');
        }
    }
}
