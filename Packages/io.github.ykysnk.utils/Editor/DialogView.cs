using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>
    ///     Builds the shared visual parts of <see cref="CustomDialogWindow" />: the UXML frame, content host, copy menu
    ///     and footer buttons. Keeping the UI construction here leaves the window class responsible for state and
    ///     lifetime.
    /// </summary>
    internal static class DialogView
    {
        public static VisualElement BuildFrame(EditorWindow window, VisualTreeAsset uxml, DialogContent content)
        {
            var tree = uxml.CloneTree();
            tree.style.flexGrow = 1;
            window.rootVisualElement.Add(tree);

            tree.Q<VisualElement>("content")?.Add(content.CreateContent());

            var copyText = content.CopyText;
            if (!string.IsNullOrEmpty(copyText))
                window.rootVisualElement.AddManipulator(new ContextualMenuManipulator(contextMenuEvent =>
                    contextMenuEvent.menu.AppendAction("Copy", _ => EditorGUIUtility.systemCopyBuffer = copyText)));

            return tree;
        }

        public static VisualElement? FindFooter(VisualElement tree) =>
            tree.Q<VisualElement>(className: "dialog-footer");

        public static void BuildButtons(VisualElement footer, IReadOnlyList<DialogButton> definitions,
            Action<int> onPressed)
        {
            footer.Clear();
            for (var i = 0; i < definitions.Count; i++)
            {
                var index = i;
                footer.Add(CreateButton(definitions[i], () => onPressed(index)));
            }
        }

        private static Button CreateButton(DialogButton definition, Action onPressed)
        {
            var remaining = definition.WaitTime;
            var button = new Button
            {
                text = remaining > 0 ? $"{definition.Text} ({remaining})" : definition.Text
            };
            button.AddToClassList("dialog-button");
            button.AddToClassList(definition.Style == DialogButtonStyle.Primary
                ? "dialog-button--primary"
                : "dialog-button--secondary");

            if (remaining > 0)
            {
                button.AddToClassList("dialog-button-wait");
                button.schedule.Execute(() =>
                {
                    remaining--;
                    if (remaining > 0)
                    {
                        button.text = $"{definition.Text} ({remaining})";
                        return;
                    }

                    remaining = 0;
                    button.text = definition.Text;
                    button.RemoveFromClassList("dialog-button-wait");
                }).Every(1000);
            }

            button.clicked += () =>
            {
                if (remaining > 0) return;
                onPressed();
            };
            return button;
        }

        public static void RegisterEscape(VisualElement root, Action onEscape)
        {
            root.focusable = true;
            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape) return;
                onEscape();
                evt.StopPropagation();
            });
            root.schedule.Execute(() => root.Focus());
        }
    }
}
