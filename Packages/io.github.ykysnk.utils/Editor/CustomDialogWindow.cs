using System;
using JetBrains.Annotations;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>
    ///     Custom dialog built on UI Toolkit and <see cref="DialogContent" />. It can be shown as a non-modal utility
    ///     window whose result is reported through callbacks, or as a blocking modal window whose chosen button index is
    ///     returned synchronously. Both forms share the same frame, content and button styles.
    /// </summary>
    [PublicAPI]
    public class CustomDialogWindow : EditorWindow
    {
        private static CustomDialogWindow? _instance;
        [SerializeField] private VisualTreeAsset? uxml;
        private string _cancel = "";

        private DialogContent? _content;
        private bool _isClosed;
        private string _ok = "Ok";
        private Action? _onCancel;
        private Action? _onOk;
        private int _waitTime;
        private DialogButton[]? _buttons;
        private int _dismissButtonIndex = -1;
        private int _modalResult = -1;
        private Action<int>? _onButtonResult;

        private void OnDestroy()
        {
            // Closing without pressing a button still reports a result.
            if (_isClosed) return;
            _isClosed = true;

            if (_buttons != null)
            {
                _onButtonResult?.Invoke(_dismissButtonIndex);
                return;
            }

            _onCancel?.Invoke();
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
            if (_buttons != null)
            {
                BuildCustomButtons(tree);
                return;
            }

            BuildUtilityButtons(tree);
        }

        private void BuildUtilityButtons(VisualElement tree)
        {
            var okButton = tree.Q<Button>("ok");
            okButton.text = _ok;

            // waitTime keeps Ok unusable for that many seconds, so a long message cannot be dismissed unread.
            if (_waitTime > 0)
            {
                okButton.AddToClassList("dialog-button-wait");
                okButton.schedule.Execute(() =>
                {
                    if (_waitTime > 0)
                    {
                        okButton.text = $"{_ok} ({_waitTime})";
                        _waitTime--;
                    }
                    else if (okButton.text != _ok)
                        okButton.text = _ok;
                }).Every(1000);
            }

            okButton.clicked += () =>
            {
                if (_waitTime > 0) return;
                _onOk?.Invoke();
                _isClosed = true;
                Close();
            };

            var cancelButton = tree.Q<Button>("cancel");
            cancelButton.text = _cancel;
            cancelButton.clicked += () =>
            {
                _onCancel?.Invoke();
                _isClosed = true;
                Close();
            };

            if (string.IsNullOrEmpty(_cancel))
                cancelButton.style.display = DisplayStyle.None;
        }

        private void BuildCustomButtons(VisualElement tree)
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

        private static void ApplyContentSize(CustomDialogWindow window, DialogContent content)
        {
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

        private static void InitializeButtonDialog(CustomDialogWindow window, DialogContent content,
            DialogButton[] buttons)
        {
            window._content = content;
            window._buttons = buttons;
            window._dismissButtonIndex = Array.FindIndex(buttons, button => button.IsCancel);
            window._modalResult = window._dismissButtonIndex;
        }

        /// <summary>
        ///     Builds the dialog, shows it as a utility window and centers it over the main editor window. A dialog that
        ///     is still open is closed first, and its pending result is reported as cancel.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="ok">Caption of the confirm button.</param>
        /// <param name="cancel">Caption of the cancel button; an empty string hides the button.</param>
        /// <param name="waitTime">Seconds the Ok button stays disabled; zero disables the delay.</param>
        /// <param name="onOk">Invoked when Ok is pressed.</param>
        /// <param name="onCancel">Invoked when Cancel is pressed or the window is closed without a choice.</param>
        internal static void Show(string title, DialogContent content, string ok, string cancel, int waitTime,
            Action onOk, Action onCancel)
        {
            CloseOpenDialog();

            var window = CreateInstance<CustomDialogWindow>();
            _instance = window;
            window.titleContent = EditorGUIUtils.IconContent(title, "unityeditor.inspectorwindow");
            window._content = content;
            window._ok = ok;
            window._cancel = cancel;
            window._waitTime = waitTime;
            window._onOk = onOk;
            window._onCancel = onCancel;

            var size = content.Size;
            ApplyContentSize(window, content);
            window.ShowUtility();
            window.position = CenteredPosition(size);
        }

        /// <summary>
        ///     Builds a non-modal button dialog and reports the chosen button index, or the cancel button index when the
        ///     window is closed without pressing a button.
        /// </summary>
        internal static void ShowButtons(string title, DialogContent content, DialogButton[] buttons,
            Action<int>? onResult)
        {
            if (buttons == null) throw new ArgumentNullException(nameof(buttons));
            if (buttons.Length == 0)
                throw new ArgumentException("A dialog needs at least one button.", nameof(buttons));

            CloseOpenDialog();

            var window = CreateInstance<CustomDialogWindow>();
            _instance = window;
            window.titleContent = EditorGUIUtils.IconContent(title, "unityeditor.inspectorwindow");
            InitializeButtonDialog(window, content, buttons);
            window._onButtonResult = onResult;

            var size = content.Size;
            ApplyContentSize(window, content);
            window.ShowUtility();
            window.position = CenteredPosition(size);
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
            if (buttons == null) throw new ArgumentNullException(nameof(buttons));
            if (buttons.Length == 0)
                throw new ArgumentException("A modal dialog needs at least one button.", nameof(buttons));

            CloseOpenDialog();

            var window = CreateInstance<CustomDialogWindow>();
            _instance = window;
            window.titleContent = EditorGUIUtils.IconContent(title, "unityeditor.inspectorwindow");
            InitializeButtonDialog(window, content, buttons);

            var size = content.Size;
            ApplyContentSize(window, content);
            window.position = CenteredPosition(size);
            window.ShowModal();
            return window._modalResult;
        }
    }
}
