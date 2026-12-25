using System;
using JetBrains.Annotations;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>Visual weight of a button in a custom dialog.</summary>
    public enum DialogButtonStyle
    {
        /// <summary>Quiet button for secondary or destructive actions.</summary>
        Secondary,

        /// <summary>Filled accent button for the main action.</summary>
        Primary
    }

    /// <summary>One button of a custom dialog, listed in display order.</summary>
    public readonly struct DialogButton
    {
        /// <summary>Creates a button with the given caption, visual style and cancel role.</summary>
        /// <param name="text">Caption shown on the button.</param>
        /// <param name="style">Visual weight of the button.</param>
        /// <param name="isCancel">
        ///     When true, dismissing a button dialog with Escape or the window close button chooses this button.
        /// </param>
        /// <param name="waitTime">Seconds the button stays disabled before it can be pressed; zero disables the delay.</param>
        public DialogButton([NotNull] string text, DialogButtonStyle style = DialogButtonStyle.Secondary,
            bool isCancel = false, int waitTime = 0)
        {
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Style = style;
            IsCancel = isCancel;
            WaitTime = Math.Max(0, waitTime);
        }

        /// <summary>Caption shown on the button.</summary>
        public string Text { get; }

        /// <summary>Visual weight of the button.</summary>
        public DialogButtonStyle Style { get; }

        /// <summary>Whether dismissing the dialog without pressing a button chooses this button.</summary>
        public bool IsCancel { get; }

        /// <summary>Seconds the button stays disabled before it can be pressed.</summary>
        public int WaitTime { get; }

        /// <summary>Creates a quiet secondary button.</summary>
        public static DialogButton Secondary([NotNull] string text, int waitTime = 0) => new(text,
            DialogButtonStyle.Secondary, false, waitTime);

        /// <summary>Creates a filled primary button for the main action.</summary>
        public static DialogButton Primary([NotNull] string text, int waitTime = 0) => new(text,
            DialogButtonStyle.Primary, false, waitTime);

        /// <summary>Creates a secondary button that is chosen when the dialog is dismissed.</summary>
        public static DialogButton Cancel([NotNull] string text, int waitTime = 0) => new(text,
            DialogButtonStyle.Secondary, true, waitTime);
    }
}
