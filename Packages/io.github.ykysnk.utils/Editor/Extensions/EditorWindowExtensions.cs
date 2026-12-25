using JetBrains.Annotations;
using UnityEditor;
using UnityEngine;

namespace io.github.ykysnk.utils.Editor.Extensions
{
    /// <summary>Positioning and presentation helpers for editor windows.</summary>
    [PublicAPI]
    public static class EditorWindowExtensions
    {
        /// <summary>
        ///     Shows the window as a blocking modal dialog centered over the main editor window.
        /// <para>
        ///     Uses <see cref="EditorWindow.ShowModalUtility" /> instead of <see cref="EditorWindow.ShowModal" />:
        ///     Unity's auxiliary modal path moves the window to the current mouse position, while the modal utility path
        ///     keeps the centered position set before showing.
        /// </para>
        /// </summary>
        /// <param name="window">Window to show.</param>
        /// <param name="size">Fixed dialog size in points.</param>
        public static void ShowModalCentered([NotNull] this EditorWindow window, Vector2 size)
        {
            window.minSize = size;
            window.maxSize = size;
            window.position = CenteredPosition(size);
            window.ShowModalUtility();
        }

        /// <summary>Shows the window as a non-modal utility window centered over the main editor window.</summary>
        /// <param name="window">Window to show.</param>
        /// <param name="size">Fixed dialog size in points.</param>
        public static void ShowUtilityCentered([NotNull] this EditorWindow window, Vector2 size)
        {
            window.minSize = size;
            window.maxSize = size;
            window.ShowUtility();
            window.position = CenteredPosition(size);
        }

        private static Rect CenteredPosition(Vector2 size)
        {
            var main = EditorGUIUtility.GetMainWindowPosition();
            return new Rect(
                main.x + (main.width - size.x) * 0.5f,
                main.y + (main.height - size.y) * 0.5f,
                size.x, size.y);
        }
    }
}
