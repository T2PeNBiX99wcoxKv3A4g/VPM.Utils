using System;
using io.github.ykysnk.utils.NonUdon;
using io.github.ykysnk.utils.NonUdon.Reflection;
using JetBrains.Annotations;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>
    ///     Reflection wrapper over Unity's internal <c>CustomEditorAttributes</c> table, used when a package needs to
    ///     rebuild or query which custom editor Unity selects for a type.
    /// </summary>
    [PublicAPI]
    public static class CustomEditorAttributesWrap
    {
        private static readonly Type? Type = ReflectionUtils.FindType("UnityEditor.CustomEditorAttributes");

        /// <summary>
        ///     Rebuilds Unity's custom editor lookup table. Useful after a package registers or removes a custom editor
        ///     entry at runtime.
        /// </summary>
        /// <returns><c>true</c> when the table was rebuilt, otherwise <c>false</c>.</returns>
        public static bool TryRebuild()
        {
            if (Type == null) return false;
            try
            {
                return Reflect.For(Type).Method("Rebuild").TryInvoke(out _);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        ///     Resolves the custom editor type Unity would use for an inspected object type.
        /// </summary>
        /// <param name="objectType">The object type to look up.</param>
        /// <param name="multiEdit">Whether to resolve the multi-object edit editor.</param>
        /// <returns>The custom editor type, or <c>null</c> when none is found or the internal API is unavailable.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="objectType" /> is null.</exception>
        public static Type? FindCustomEditorTypeByType(Type objectType, bool multiEdit)
        {
            if (objectType == null) throw new ArgumentNullException(nameof(objectType));
            if (Type == null) return null;
            try
            {
                return Reflect.For(Type)
                    .Method("FindCustomEditorTypeByType", objectType, multiEdit)
                    .TryInvoke<Type>(out var editorType)
                    ? editorType
                    : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
