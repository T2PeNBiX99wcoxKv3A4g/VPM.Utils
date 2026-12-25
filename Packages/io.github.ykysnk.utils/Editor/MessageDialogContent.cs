using JetBrains.Annotations;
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

        /// <inheritdoc />
        public override VisualElement CreateContent()
        {
            var scroll = new ScrollView
            {
                name = "messageScroll"
            };
            scroll.AddToClassList("dialog-scroll");

            var label = new Label(_message)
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
