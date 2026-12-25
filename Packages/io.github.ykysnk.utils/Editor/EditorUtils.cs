using System;
using System.Threading.Tasks;
using JetBrains.Annotations;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>
    ///     Dialog helpers that wrap <see cref="CustomDialogWindow" />. All variants use the same multi-button window;
    ///     the Ok/Cancel helpers map their two buttons onto it.
    /// </summary>
    [PublicAPI]
    public static class EditorUtils
    {
        private static DialogButton[] CreateDefaultButtons(string ok, string cancel, int waitTime, out int okIndex)
        {
            if (string.IsNullOrEmpty(cancel))
            {
                okIndex = 0;
                return new[] { DialogButton.Primary(ok, waitTime) };
            }

            okIndex = 1;
            return new[]
            {
                DialogButton.Cancel(cancel),
                DialogButton.Primary(ok, waitTime)
            };
        }

        /// <summary>
        ///     Shows the dialog and returns a task that resolves to <c>true</c> when Ok is pressed and <c>false</c> when
        ///     Cancel is pressed or the window is closed without a choice.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="message">Text shown in the window.</param>
        /// <param name="ok">Caption of the confirm button; <c>OK</c> when omitted.</param>
        /// <param name="cancel">Caption of the cancel button; an empty string hides the button.</param>
        /// <param name="waitTime">Seconds the Ok button stays disabled; zero disables the delay.</param>
        /// <returns>Task resolving to the user's answer.</returns>
        public static Task<bool> DisplayDialogAsync(string title, string message,
            string ok = "OK", string cancel = "", int waitTime = 0) =>
            DisplayDialogAsync(title, new MessageDialogContent(message), ok, cancel, waitTime);

        /// <summary>
        ///     Shows a dialog with a custom body and returns a task that resolves to <c>true</c> when Ok is pressed and
        ///     <c>false</c> when Cancel is pressed or the window is closed without a choice.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="ok">Caption of the confirm button; <c>OK</c> when omitted.</param>
        /// <param name="cancel">Caption of the cancel button; an empty string hides the button.</param>
        /// <param name="waitTime">Seconds the Ok button stays disabled; zero disables the delay.</param>
        /// <returns>Task resolving to the user's answer.</returns>
        public static Task<bool> DisplayDialogAsync(string title, DialogContent content,
            string ok = "OK", string cancel = "", int waitTime = 0)
        {
            var buttons = CreateDefaultButtons(ok, cancel, waitTime, out var okIndex);
            var tcs = new TaskCompletionSource<bool>();
            CustomDialogWindow.ShowButtons(title, content, buttons, index => tcs.TrySetResult(index == okIndex));
            return tcs.Task;
        }

        /// <summary>
        ///     Shows the dialog and reports the answer through callbacks instead of a task. Closing the window without
        ///     pressing a button counts as cancel.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="message">Text shown in the window.</param>
        /// <param name="ok">Caption of the confirm button; <c>OK</c> when omitted.</param>
        /// <param name="cancel">Caption of the cancel button; an empty string hides the button.</param>
        /// <param name="onOk">Invoked when Ok is pressed; <c>null</c> ignores it.</param>
        /// <param name="onCancel">
        ///     Invoked when Cancel is pressed or the window is closed without a choice; <c>null</c> ignores it.
        /// </param>
        /// <param name="waitTime">Seconds the Ok button stays disabled; zero disables the delay.</param>
        public static void DisplayDialog(string title, string message, string ok = "OK", string cancel = "",
            Action? onOk = null, Action? onCancel = null, int waitTime = 0) =>
            DisplayDialog(title, new MessageDialogContent(message), ok, cancel, onOk, onCancel, waitTime);

        /// <summary>
        ///     Shows a dialog with a custom body and reports the answer through callbacks instead of a task. Closing the
        ///     window without pressing a button counts as cancel.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="ok">Caption of the confirm button; <c>OK</c> when omitted.</param>
        /// <param name="cancel">Caption of the cancel button; an empty string hides the button.</param>
        /// <param name="onOk">Invoked when Ok is pressed; <c>null</c> ignores it.</param>
        /// <param name="onCancel">
        ///     Invoked when Cancel is pressed or the window is closed without a choice; <c>null</c> ignores it.
        /// </param>
        /// <param name="waitTime">Seconds the Ok button stays disabled; zero disables the delay.</param>
        public static void DisplayDialog(string title, DialogContent content, string ok = "OK", string cancel = "",
            Action? onOk = null, Action? onCancel = null, int waitTime = 0)
        {
            var buttons = CreateDefaultButtons(ok, cancel, waitTime, out var okIndex);
            CustomDialogWindow.ShowButtons(title, content, buttons, index =>
            {
                if (index == okIndex) onOk?.Invoke();
                else onCancel?.Invoke();
            });
        }

        /// <summary>
        ///     Shows a non-modal dialog with custom buttons and returns a task that resolves to the index of the chosen
        ///     button. Closing the window or pressing Escape resolves to the first button marked
        ///     <see cref="DialogButton.IsCancel" />, or to -1 when no button is marked.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="message">Text shown in the window.</param>
        /// <param name="buttons">Buttons in display order.</param>
        /// <returns>Task resolving to the chosen button index.</returns>
        public static Task<int> DisplayButtonsDialogAsync(string title, string message,
            params DialogButton[] buttons) =>
            DisplayButtonsDialogAsync(title, new MessageDialogContent(message), buttons);

        /// <summary>
        ///     Shows a non-modal dialog with a custom body and buttons and returns a task that resolves to the index of
        ///     the chosen button. Closing the window or pressing Escape resolves to the first button marked
        ///     <see cref="DialogButton.IsCancel" />, or to -1 when no button is marked.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="buttons">Buttons in display order.</param>
        /// <returns>Task resolving to the chosen button index.</returns>
        public static Task<int> DisplayButtonsDialogAsync(string title, DialogContent content,
            params DialogButton[] buttons)
        {
            var tcs = new TaskCompletionSource<int>();
            CustomDialogWindow.ShowButtons(title, content, buttons, index => tcs.TrySetResult(index));
            return tcs.Task;
        }

        /// <summary>
        ///     Shows a non-modal dialog with custom buttons and reports the chosen button index through a callback.
        ///     The call returns immediately; closing the window or pressing Escape reports the first button marked
        ///     <see cref="DialogButton.IsCancel" />, or -1 when no button is marked.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="message">Text shown in the window.</param>
        /// <param name="onResult">Invoked with the chosen button index.</param>
        /// <param name="buttons">Buttons in display order.</param>
        public static void DisplayButtonsDialog(string title, string message, [NotNull] Action<int> onResult,
            params DialogButton[] buttons) =>
            DisplayButtonsDialog(title, new MessageDialogContent(message), onResult, buttons);

        /// <summary>
        ///     Shows a non-modal dialog with a custom body and buttons and reports the chosen button index through a
        ///     callback. The call returns immediately; closing the window or pressing Escape reports the first button
        ///     marked <see cref="DialogButton.IsCancel" />, or -1 when no button is marked.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="onResult">Invoked with the chosen button index.</param>
        /// <param name="buttons">Buttons in display order.</param>
        public static void DisplayButtonsDialog(string title, DialogContent content, [NotNull] Action<int> onResult,
            params DialogButton[] buttons) =>
            CustomDialogWindow.ShowButtons(title, content, buttons, onResult);

        /// <summary>
        ///     Shows a blocking custom dialog with a message and returns the index of the pressed button. The Editor is
        ///     blocked until a button is pressed or the window is closed. The first button marked
        ///     <see cref="DialogButton.IsCancel" /> is returned when the dialog is dismissed with Escape or the window
        ///     close button; when no button is marked, dismissal returns -1.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="message">Text shown in the window.</param>
        /// <param name="buttons">Buttons in display order.</param>
        /// <returns>Index of the pressed button, the cancel button index when dismissed, or -1.</returns>
        public static int DisplayModalDialog(string title, string message, params DialogButton[] buttons) =>
            DisplayModalDialog(title, new MessageDialogContent(message), buttons);

        /// <summary>
        ///     Shows a blocking custom dialog with a custom body and returns the index of the pressed button. The Editor
        ///     is blocked until a button is pressed or the window is closed. The first button marked
        ///     <see cref="DialogButton.IsCancel" /> is returned when the dialog is dismissed with Escape or the window
        ///     close button; when no button is marked, dismissal returns -1.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="buttons">Buttons in display order.</param>
        /// <returns>Index of the pressed button, the cancel button index when dismissed, or -1.</returns>
        public static int DisplayModalDialog(string title, DialogContent content, params DialogButton[] buttons) =>
            CustomDialogWindow.ShowModal(title, content, buttons);
    }
}
