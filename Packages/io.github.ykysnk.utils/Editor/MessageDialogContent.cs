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

            var label = new Label(_message ?? string.Empty)
            {
                name = "message",
                parseEscapeSequences = true
            };
            label.AddToClassList("dialog-message");

            scroll.Add(label);
            return scroll;
        }
    }
}
