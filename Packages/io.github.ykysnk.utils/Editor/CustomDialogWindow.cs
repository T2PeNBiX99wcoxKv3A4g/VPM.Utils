using System;
using JetBrains.Annotations;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>
    ///     Custom dialog built on UI Toolkit and <see cref="DialogContent" />. Its body and buttons always come from the
    ///     same content and <see cref="DialogButton" /> list; only the presentation differs: a non-modal utility window
    ///     reporting the chosen index through a callback, or a blocking modal window returning it synchronously.
    /// </summary>
    [PublicAPI]
    public class CustomDialogWindow : EditorWindow
    {
        private static CustomDialogWindow? _instance;
        [SerializeField] private VisualTreeAsset? uxml;

        private DialogContent? _content;
        private bool _isClosed;
        private DialogButton[]? _buttons;
        private int _dismissButtonIndex = -1;
        private int _modalResult = -1;
        private bool _centerOnCreate;
        private Action<int>? _onButtonResult;

        private void OnDestroy()
        {
            // Closing without pressing a button still reports a result.
            if (_isClosed) return;
            _isClosed = true;
            _onButtonResult?.Invoke(_dismissButtonIndex);
        }

        private void CreateGUI()
        {
            // A domain reload clears the non-serialized content; the pending result is handled by OnDestroy.
            if (_content == null)
            {
                Close();
                return;
            }

            var tree = DialogView.BuildFrame(this, uxml!, _content);
            BuildButtons(tree);

            if (_centerOnCreate)
            {
                _centerOnCreate = false;
                // ShowModal presents its auxiliary window at the mouse position; reposition once the window exists.
                rootVisualElement.schedule.Execute(() =>
                {
                    if (_content != null) position = CenteredPosition(_content.Size);
                });
            }
        }

        private void BuildButtons(VisualElement tree)
        {
            var footer = DialogView.FindFooter(tree);
            if (footer != null)
                DialogView.BuildButtons(footer, _buttons!, Choose);

            if (_dismissButtonIndex >= 0)
                DialogView.RegisterEscape(rootVisualElement, () => Choose(_dismissButtonIndex));
        }

        private void Choose(int index)
        {
            if (_isClosed) return;
            _isClosed = true;
            var callback = _onButtonResult;
            if (callback == null) _modalResult = index;
            Close();
            callback?.Invoke(index);
        }

        private static void CloseOpenDialog()
        {
            if (_instance != null) _instance.Close();
        }

        private static void Configure(CustomDialogWindow window, string title, DialogContent content,
            DialogButton[] buttons)
        {
            window.titleContent = EditorGUIUtils.IconContent(title, "unityeditor.inspectorwindow");
            window._content = content;
            window._buttons = buttons;
            window._dismissButtonIndex = Array.FindIndex(buttons, button => button.IsCancel);
            window._modalResult = window._dismissButtonIndex;

            var size = content.Size;
            window.minSize = size;
            window.maxSize = size;
        }

        private static Rect CenteredPosition(Vector2 size)
        {
            var main = EditorGUIUtility.GetMainWindowPosition();
            return new Rect(
                main.x + (main.width - size.x) * 0.5f,
                main.y + (main.height - size.y) * 0.5f,
                size.x, size.y);
        }

        private static CustomDialogWindow CreateWindow(string title, DialogContent content, DialogButton[] buttons)
        {
            var window = CreateInstance<CustomDialogWindow>();
            _instance = window;
            Configure(window, title, content, buttons);
            return window;
        }

        private static DialogButton[] ValidateButtons(DialogButton[]? buttons)
        {
            if (buttons == null) throw new ArgumentNullException(nameof(buttons));
            if (buttons.Length == 0)
                throw new ArgumentException("A dialog needs at least one button.", nameof(buttons));
            return buttons;
        }

        /// <summary>
        ///     Builds a non-modal button dialog and reports the chosen button index, or the cancel button index when the
        ///     window is closed without pressing a button.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="buttons">Buttons in display order.</param>
        /// <param name="onResult">Invoked with the chosen button index, or the cancel index when dismissed.</param>
        internal static void ShowButtons(string title, DialogContent content, DialogButton[]? buttons,
            Action<int>? onResult)
        {
            buttons = ValidateButtons(buttons);
            CloseOpenDialog();

            var window = CreateWindow(title, content, buttons);
            window._onButtonResult = onResult;
            window.ShowUtility();
            window.position = CenteredPosition(content.Size);
        }

        /// <summary>
        ///     Builds the dialog and shows it as a blocking modal window using Unity's native modal loop. The call
        ///     returns after the dialog closes with the chosen button index, or with the index of the button marked
        ///     <see cref="DialogButton.IsCancel" /> when dismissed with Escape or the window close button.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="buttons">Buttons in display order.</param>
        /// <returns>Index of the pressed button, the cancel button index when dismissed, or -1 when there is no cancel button.</returns>
        internal static int ShowModal(string title, DialogContent content, DialogButton[]? buttons)
        {
            buttons = ValidateButtons(buttons);
            CloseOpenDialog();

            var window = CreateWindow(title, content, buttons);
            window._centerOnCreate = true;
            window.ShowModal();
            return window._modalResult;
        }
    }
}
