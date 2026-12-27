// Librarys
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace SkyNotepad.Helpers
{
    /// <summary>
    /// One block of a Markdown document: a paragraph, heading, list, table, code block...
    /// </summary>
    public sealed class MarkdownBlock
    {
        /// <summary>
        /// Markdown source of the block, without the line break after its last line
        /// </summary>
        public string Source { get; set; }

        /// <summary>
        /// Text between this block and the next one: the line break after the block and the blank lines
        /// </summary>
        public string Gap { get; set; }
    }

    /// <summary>
    /// Splits a Markdown document into blocks at blank lines, so each block can be shown formatted
    /// and edited on its own. Joining the blocks gives back the exact original text.
    /// </summary>
    public sealed class MarkdownBlocks
    {
        // A line with its line break. The last line may have no line break.
        private static readonly Regex LineRegex = new Regex(@"[^\r\n]*(?:\r\n|\r|\n)|[^\r\n]+$", RegexOptions.Compiled);

        // Start or end of a fenced code block (``` or ~~~)
        private static readonly Regex FenceRegex = new Regex(@"^ {0,3}(```|~~~)", RegexOptions.Compiled);

        // Reference link definition, such as [docs]: https://example.com. A footnote ([^1]: text) is normal text.
        private static readonly Regex ReferenceRegex = new Regex(@"^ {0,3}\[(?!\^)[^\]]+\]:\s*\S+", RegexOptions.Compiled);

        // A link without text: [ ](address), [ ] (address) or [ ][reference]. An empty task followed by
        // parentheses, such as "- [ ] (note) text", looks the same.
        private static readonly Regex EmptyLinkRegex = new Regex(@"\[[ \t\r\n]+\](?=[ \t\r\n]*[(\[])", RegexOptions.Compiled);

        /// <summary>
        /// Blank lines before the first block
        /// </summary>
        public string Leading { get; private set; } = string.Empty;

        /// <summary>
        /// Blocks of the document, in order
        /// </summary>
        public List<MarkdownBlock> Blocks { get; } = new List<MarkdownBlock>();

        /// <summary>
        /// Reference link definitions of the whole document, one per line. They are added when a block
        /// is rendered, so a link still works when its definition is in another block.
        /// </summary>
        public string References { get; private set; } = string.Empty;

        /// <summary>
        /// Line break used by the document (\r\n when it has none yet)
        /// </summary>
        public string NewLine { get; private set; } = "\r\n";

        /// <summary>
        /// Splits a Markdown document into blocks
        /// </summary>
        /// <param name="text">Markdown document</param>
        /// <returns>Blocks of the document</returns>
        public static MarkdownBlocks Parse(string text)
        {
            MarkdownBlocks result = new MarkdownBlocks();
            StringBuilder references = new StringBuilder();

            MarkdownBlock current = null;
            StringBuilder source = null;
            string pendingBreak = string.Empty;
            bool inFence = false;
            bool newLineFound = false;

            foreach (Match match in LineRegex.Matches(text ?? string.Empty))
            {
                string line = match.Value;
                string content = line.TrimEnd('\r', '\n');
                string lineBreak = line.Substring(content.Length);
                bool isBlank = content.Trim().Length == 0;

                if (!newLineFound && lineBreak.Length > 0)
                {
                    result.NewLine = lineBreak;
                    newLineFound = true;
                }
                if (!inFence && ReferenceRegex.IsMatch(content))
                {
                    references.Append(content).Append('\n');
                }

                if (current != null)
                {
                    if (isBlank && !inFence)
                    {
                        // A blank line ends the block
                        current.Source = source.ToString();
                        current.Gap = pendingBreak + line;
                        result.Blocks.Add(current);
                        current = null;
                    }
                    else
                    {
                        source.Append(pendingBreak).Append(content);
                        pendingBreak = lineBreak;
                    }
                }
                else if (isBlank)
                {
                    // More blank lines between two blocks, or before the first one
                    if (result.Blocks.Count > 0)
                    {
                        result.Blocks[^1].Gap += line;
                    }
                    else
                    {
                        result.Leading += line;
                    }
                }
                else if (result.Blocks.Count > 0 && (content[0] == ' ' || content[0] == '\t'))
                {
                    // An indented line belongs to the block above (list item text, indented code).
                    // Shown alone it would turn into a code block.
                    current = result.Blocks[^1];
                    result.Blocks.RemoveAt(result.Blocks.Count - 1);
                    source = new StringBuilder(current.Source).Append(current.Gap).Append(content);
                    pendingBreak = lineBreak;
                }
                else
                {
                    current = new MarkdownBlock();
                    source = new StringBuilder(content);
                    pendingBreak = lineBreak;
                }

                if (FenceRegex.IsMatch(content))
                {
                    inFence = !inFence;
                }
            }

            if (current != null)
            {
                current.Source = source.ToString();
                current.Gap = pendingBreak;
                result.Blocks.Add(current);
            }

            result.References = references.ToString();
            return result;
        }

        /// <summary>
        /// Joins the blocks back into one document
        /// </summary>
        /// <returns>Markdown document</returns>
        public override string ToString()
        {
            StringBuilder text = new StringBuilder(Leading);
            foreach (MarkdownBlock block in Blocks)
            {
                text.Append(block.Source).Append(block.Gap);
            }
            return text.ToString();
        }

        /// <summary>
        /// Markdown used to render a block: its source and the reference link definitions
        /// </summary>
        /// <param name="block">Block to render</param>
        /// <returns>Markdown to render</returns>
        public string GetRenderText(MarkdownBlock block)
        {
            string[] lines = block.Source.Split(new[] { "\r\n", "\r", "\n" }, System.StringSplitOptions.None);
            if (System.Array.TrueForAll(lines, line => ReferenceRegex.IsMatch(line)))
            {
                // Definitions alone render as nothing, which would leave an empty block to click.
                // They are shown as code instead, one per line.
                return "`" + string.Join("`  \n`", lines) + "`";
            }
            // The TextBox changes the line breaks of the file. A block has to give the same text before and
            // after that, or typing one letter would render the whole document again.
            string source = string.Join("\n", lines);

            // MarkdownTextBlock never stops rendering a link without text (stack overflow, the app closes).
            // An invisible zero width space after the "]" keeps it plain text.
            source = EmptyLinkRegex.Replace(source, "$0\u200B");
            return References.Length == 0 ? source : source + "\n\n" + References;
        }

        /// <summary>
        /// Replaces the source of a block. Text typed in a TextBox uses \r line breaks,
        /// so they are changed to the line break of the document.
        /// </summary>
        /// <param name="index">Index of the block. Blocks.Count adds a new block at the end.</param>
        /// <param name="newSource">New Markdown source of the block</param>
        public void SetSource(int index, string newSource)
        {
            newSource = Regex.Replace(newSource ?? string.Empty, @"\r\n|\r|\n", NewLine);

            if (index >= Blocks.Count)
            {
                if (newSource.Trim().Length == 0)
                {
                    return;
                }
                if (Blocks.Count > 0)
                {
                    // Make sure the new block is separated from the last one by a blank line
                    MarkdownBlock last = Blocks[^1];
                    last.Gap = NewLine + NewLine;
                }
                Blocks.Add(new MarkdownBlock { Source = newSource, Gap = string.Empty });
                return;
            }

            Blocks[index].Source = newSource;
        }
    }
}
