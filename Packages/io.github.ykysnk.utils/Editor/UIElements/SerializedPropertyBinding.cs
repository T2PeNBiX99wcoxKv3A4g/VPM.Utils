using System.Reflection;
using UnityEditor;
using UnityEngine.UIElements;

namespace io.github.ykysnk.utils.Editor.UIElements
{
    /// <summary>
    ///     Gives a custom element the property that its binding-path resolved to.
    ///     <para>
    ///         Unity binds an element by its own type: for an element it has no field for (a Quaternion field, a field
    ///         of a custom struct, ...) the binding pass raises an internal SerializedPropertyBindEvent instead, and
    ///         that event carries the SerializedProperty of the element's binding-path. This reads it back, which is
    ///         how such an element binds without a field type of its own.
    ///     </para>
    /// </summary>
    public static class SerializedPropertyBinding
    {
        private const string BindEventTypeName = "UnityEditor.UIElements.SerializedPropertyBindEvent";
        private const string BindPropertyName = "bindProperty";

        private static readonly PropertyInfo? BindProperty = FindBindProperty();

        /// <summary>The property the event binds, or null when it is a different event.</summary>
        public static SerializedProperty? Resolve(EventBase? evt)
        {
            if (BindProperty == null || evt == null) return null;
            if (!BindProperty.DeclaringType!.IsInstanceOfType(evt)) return null;
            return BindProperty.GetValue(evt) as SerializedProperty;
        }

        private static PropertyInfo? FindBindProperty()
        {
            var type = typeof(EditorWindow).Assembly.GetType(BindEventTypeName);
            return type?.GetProperty(BindPropertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }
    }
}
