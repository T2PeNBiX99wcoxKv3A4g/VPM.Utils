using System;
using JetBrains.Annotations;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>Visual weight of a button in a blocking custom dialog.</summary>
    public enum DialogButtonStyle
    {
        /// <summary>Quiet button for secondary or destructive actions.</summary>
        Secondary,

        /// <summary>Filled accent button for the main action.</summary>
        Primary
    }

    /// <summary>One button of a blocking custom dialog, listed in display order.</summary>
    public readonly struct DialogButton
    {
        /// <summary>Creates a button with the given caption and visual style.</summary>
        /// <param name="text">Caption shown on the button.</param>
        /// <param name="style">Visual weight of the button.</param>
        public DialogButton([NotNull] string text, DialogButtonStyle style = DialogButtonStyle.Secondary)
        {
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Style = style;
        }

        /// <summary>Caption shown on the button.</summary>
        public string Text { get; }

        /// <summary>Visual weight of the button.</summary>
        public DialogButtonStyle Style { get; }
    }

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
        private DialogButton[]? _modalButtons;
        private int _modalCancelIndex = -1;
        private int _modalResult = -1;

        private void OnDestroy()
        {
            // Closing without pressing Ok counts as a cancel, so the window's close button still reports a result.
            if (_isClosed) return;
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

            var tree = uxml!.CloneTree();
            tree.style.flexGrow = 1;
            rootVisualElement.Add(tree);

            tree.Q<VisualElement>("content")?.Add(_content.CreateContent());

            var copyText = _content.CopyText;
            if (!string.IsNullOrEmpty(copyText))
                rootVisualElement.AddManipulator(new ContextualMenuManipulator(contextMenuEvent =>
                    contextMenuEvent.menu.AppendAction("Copy", _ => EditorGUIUtility.systemCopyBuffer = copyText)));

            if (_modalButtons != null)
            {
                BuildModalButtons(tree);
                return;
            }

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

        private void BuildModalButtons(VisualElement tree)
        {
            var footer = tree.Q<VisualElement>(className: "dialog-footer");
            if (footer != null)
            {
                footer.Clear();
                for (var i = 0; i < _modalButtons!.Length; i++)
                {
                    var index = i;
                    var definition = _modalButtons[i];
                    var button = new Button(() =>
                    {
                        _modalResult = index;
                        _isClosed = true;
                        Close();
                    })
                    {
                        text = definition.Text
                    };
                    button.AddToClassList("dialog-button");
                    button.AddToClassList(definition.Style == DialogButtonStyle.Primary
                        ? "dialog-button--primary"
                        : "dialog-button--secondary");
                    footer.Add(button);
                }
            }

            if (_modalCancelIndex < 0) return;
            rootVisualElement.focusable = true;
            rootVisualElement.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape) return;
                _modalResult = _modalCancelIndex;
                _isClosed = true;
                Close();
                evt.StopPropagation();
            });
            rootVisualElement.schedule.Execute(() => rootVisualElement.Focus());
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
            if (_instance != null)
                _instance.Close();

            _instance = CreateInstance<CustomDialogWindow>();
            _instance.titleContent = EditorGUIUtils.IconContent(title, "unityeditor.inspectorwindow");
            _instance._content = content;
            _instance._ok = ok;
            _instance._cancel = cancel;
            _instance._waitTime = waitTime;
            _instance._onOk = onOk;
            _instance._onCancel = onCancel;

            var size = content.Size;
            _instance.minSize = size;
            _instance.maxSize = size;
            _instance.ShowUtility();

            var main = EditorGUIUtility.GetMainWindowPosition();
            var x = main.x + (main.width - size.x) * 0.5f;
            var y = main.y + (main.height - size.y) * 0.5f;

            _instance.position = new(x, y, size.x, size.y);
        }

        /// <summary>
        ///     Builds the dialog and shows it as a blocking modal window using Unity's native modal loop. The call
        ///     returns after the dialog closes with the chosen button index, or with <paramref name="cancelIndex" />
        ///     when the window is dismissed without a button.
        /// </summary>
        /// <param name="title">Window title, also used for the title bar icon.</param>
        /// <param name="content">Body of the dialog, built when the window opens.</param>
        /// <param name="buttons">Buttons in display order.</param>
        /// <param name="cancelIndex">Index returned when dismissed without a button; -1 when there is no cancel action.</param>
        /// <returns>Index of the pressed button, or cancelIndex when dismissed.</returns>
        internal static int ShowModal(string title, DialogContent content, DialogButton[] buttons, int cancelIndex)
        {
            if (buttons == null || buttons.Length == 0)
                throw new ArgumentException("A modal dialog needs at least one button.", nameof(buttons));

            if (_instance != null)
                _instance.Close();

            var window = CreateInstance<CustomDialogWindow>();
            _instance = window;
            window.titleContent = EditorGUIUtils.IconContent(title, "unityeditor.inspectorwindow");
            window._content = content;
            window._modalButtons = buttons;
            window._modalCancelIndex = cancelIndex >= 0 && cancelIndex < buttons.Length ? cancelIndex : -1;
            window._modalResult = window._modalCancelIndex;

            var size = content.Size;
            window.minSize = size;
            window.maxSize = size;
            var main = EditorGUIUtility.GetMainWindowPosition();
            window.position = new Rect(
                main.x + (main.width - size.x) * 0.5f,
                main.y + (main.height - size.y) * 0.5f,
                size.x, size.y);

            window.ShowModal();
            return window._modalResult;
        }
    }
}