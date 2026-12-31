using System.Collections.Generic;
using System.Text;
using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.UIElements;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>The default dialog body: a scrollable message that can be copied.</summary>
    [PublicAPI]
    public sealed class MessageDialogContent : DialogContent
    {
        private readonly string _message;

        /// <summary>Creates a message body with the given text.</summary>
        public MessageDialogContent([NotNull] string message) => _message = message;

        /// <inheritdoc />
        public override string? CopyText => _message;

        public override Vector2 Size
        {
            get
            {
                var message = _message ?? string.Empty;
                var longestLine = 0;
                var currentLine = 0;
                foreach (var character in message)
                {
                    if (character == '\r') continue;
                    if (character == '\n')
                    {
                        currentLine = 0;
                        continue;
                    }

                    currentLine++;
                    if (currentLine > longestLine) longestLine = currentLine;
                }

                var width = Mathf.Clamp(520f + Mathf.Max(0, longestLine - 56) * 4f, 520f, 720f);
                var columns = Mathf.Max(24, Mathf.FloorToInt((width - 78f) / 6.4f));
                var wrappedLines = 0;
                currentLine = 0;
                foreach (var character in message)
                {
                    if (character == '\r') continue;
                    if (character == '\n')
                    {
                        wrappedLines += Mathf.Max(1, Mathf.CeilToInt(currentLine / (float)columns));
                        currentLine = 0;
                        continue;
                    }

                    currentLine++;
                }

                wrappedLines += Mathf.Max(1, Mathf.CeilToInt(currentLine / (float)columns));
                var height = Mathf.Clamp(175f + wrappedLines * 18f, 250f, 600f);
                return new Vector2(width, height);
            }
        }

        /// <inheritdoc />
        public override VisualElement CreateContent()
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "messageScroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto
            };
            scroll.AddToClassList("dialog-scroll");

            var message = new VisualElement { name = "message" };
            message.AddToClassList("dialog-message");
            foreach (var chunk in SplitMessage(_message ?? string.Empty))
            {
                var label = new Label(chunk)
                {
                    parseEscapeSequences = true
                };
                label.AddToClassList("dialog-message__text");
                message.Add(label);
            }

            scroll.Add(message);
            return scroll;
        }

        private static IEnumerable<string> SplitMessage(string message)
        {
            const int maxChars = 6000;
            var normalized = message.Replace("\r\n", "\n").Replace('\r', '\n');
            var lines = normalized.Split('\n');
            var chunks = new List<string>();
            var current = new StringBuilder();
            var hasLine = false;

            void Flush()
            {
                if (!hasLine) return;
                chunks.Add(current.ToString());
                current.Clear();
                hasLine = false;
            }

            foreach (var line in lines)
            {
                if (line.Length > maxChars)
                {
                    Flush();
                    for (var offset = 0; offset < line.Length; offset += maxChars)
                    {
                        var length = Mathf.Min(maxChars, line.Length - offset);
                        if (length > 1 && offset + length < line.Length &&
                            char.IsHighSurrogate(line[offset + length - 1])) length--;
                        chunks.Add(line.Substring(offset, length));
                    }

                    continue;
                }

                if (hasLine && current.Length + 1 + line.Length > maxChars) Flush();
                if (hasLine) current.Append('\n');
                current.Append(line);
                hasLine = true;
            }

            Flush();
            if (chunks.Count == 0) chunks.Add(string.Empty);
            return chunks;
        }
    }
}
