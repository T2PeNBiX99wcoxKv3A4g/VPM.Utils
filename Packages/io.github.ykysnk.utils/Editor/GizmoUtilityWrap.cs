using System;
using io.github.ykysnk.utils.NonUdon;
using io.github.ykysnk.utils.NonUdon.Reflection;
using JetBrains.Annotations;
using UnityEditor;
using UnityEngine;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>
    ///     Reflection wrapper over Unity's per-component gizmo icon annotations. Unity exposes
    ///     <see cref="GizmoUtility.SetIconEnabled" /> but no public getter for the icon state, so the state is read
    ///     through the internal <c>AnnotationUtility</c> API.
    /// </summary>
    [PublicAPI]
    public static class GizmoUtilityWrap
    {
        private const int MonoBehaviourClassId = 114;
        private static readonly Type? AnnotationUtilityType = ReflectionUtils.FindType("UnityEditor.AnnotationUtility");

        /// <summary>
        ///     Reads whether the Scene view gizmo icon is enabled for a component type.
        /// </summary>
        /// <param name="componentType">Component type to inspect; must be a <see cref="MonoBehaviour" /> type.</param>
        /// <param name="enabled">Receives the current annotation icon state when the method returns <c>true</c>.</param>
        /// <returns>
        ///     <c>true</c> when the annotation state was read; <c>false</c> when the type is not a MonoBehaviour or
        ///     Unity's internal annotation API is unavailable or changed.
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="componentType" /> is null.</exception>
        public static bool TryGetGizmoIconEnabled(Type componentType, out bool enabled)
        {
            if (componentType == null) throw new ArgumentNullException(nameof(componentType));
            enabled = false;
            if (AnnotationUtilityType == null || !typeof(MonoBehaviour).IsAssignableFrom(componentType)) return false;
            try
            {
                if (!Reflect.For(AnnotationUtilityType)
                        .Method("GetAnnotation", MonoBehaviourClassId, componentType.Name)
                        .TryInvoke(out var annotation) || annotation == null)
                    return false;
                if (!Reflect.For(annotation).Field("iconEnabled").TryGet<int>(out var iconEnabled)) return false;
                enabled = iconEnabled != 0;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        ///     Reads whether the Scene view gizmo icon is enabled for component type <typeparamref name="T" />.
        /// </summary>
        /// <typeparam name="T">Component type to inspect; must derive from <see cref="MonoBehaviour" />.</typeparam>
        /// <param name="enabled">Receives the current annotation icon state when the method returns <c>true</c>.</param>
        /// <returns><c>true</c> when the annotation state was read, otherwise <c>false</c>.</returns>
        public static bool TryGetGizmoIconEnabled<T>(out bool enabled) where T : Component =>
            TryGetGizmoIconEnabled(typeof(T), out enabled);

        /// <summary>
        ///     Enables or disables the Scene view gizmo icon for a component type.
        /// </summary>
        /// <param name="componentType">Component type whose icon is changed.</param>
        /// <param name="enabled"><c>true</c> to show the icon, <c>false</c> to hide it.</param>
        /// <returns><c>true</c> when Unity accepted the change, otherwise <c>false</c>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="componentType" /> is null.</exception>
        public static bool TrySetGizmoIconEnabled(Type componentType, bool enabled)
        {
            if (componentType == null) throw new ArgumentNullException(nameof(componentType));
            try
            {
                GizmoUtility.SetIconEnabled(componentType, enabled);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        ///     Enables or disables the Scene view gizmo icon for component type <typeparamref name="T" />.
        /// </summary>
        /// <typeparam name="T">Component type whose icon is changed.</typeparam>
        /// <param name="enabled"><c>true</c> to show the icon, <c>false</c> to hide it.</param>
        /// <returns><c>true</c> when Unity accepted the change, otherwise <c>false</c>.</returns>
        public static bool TrySetGizmoIconEnabled<T>(bool enabled) where T : Component =>
            TrySetGizmoIconEnabled(typeof(T), enabled);
    }
}
