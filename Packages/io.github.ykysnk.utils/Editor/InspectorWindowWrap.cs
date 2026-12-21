using System;
using io.github.ykysnk.utils.NonUdon;
using io.github.ykysnk.utils.NonUdon.Reflection;
using JetBrains.Annotations;
using UnityEditor;
using UnityEditorInternal;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>
    ///     Reflection wrapper over the internal part of <see cref="InspectorWindow" />. Unity does not expose the
    ///     method that refreshes every open Inspector after the custom editor table changes.
    /// </summary>
    [PublicAPI]
    public static class InspectorWindowWrap
    {
        private static readonly Type? InspectorWindowType = ReflectionUtils.FindType("UnityEditor.InspectorWindow");

        /// <summary>
        ///     Forces every open Inspector window to rebuild its editors and repaints the editor views. Uses Unity's
        ///     internal <c>InspectorWindow.RefreshInspectors</c> when available and falls back to rebuilding the shared
        ///     editor tracker.
        /// </summary>
        public static void RefreshInspectors()
        {
            var refreshed = false;
            if (InspectorWindowType != null)
            {
                try
                {
                    refreshed = Reflect.For(InspectorWindowType).Method("RefreshInspectors").TryInvoke(out _);
                }
                catch (Exception)
                {
                    refreshed = false;
                }
            }
            if (!refreshed) ActiveEditorTracker.sharedTracker.ForceRebuild();
            InternalEditorUtility.RepaintAllViews();
        }
    }
}
