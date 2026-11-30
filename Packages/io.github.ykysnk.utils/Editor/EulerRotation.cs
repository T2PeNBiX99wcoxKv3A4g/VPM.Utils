using System;
using UnityEditor;
using UnityEngine;

namespace io.github.ykysnk.utils.Editor
{
    /// <summary>
    ///     Reads and writes a rotation that is stored as a Quaternion, together with the Euler hint Unity keeps beside
    ///     it (m_LocalEulerAnglesHint on a Transform). The hint is what makes the angles that were entered come back
    ///     unchanged: reading Euler angles out of a quaternion can return a different but equivalent set, so a
    ///     rotation entered as (180, 90, 0) would show up as (0, 270, 180) without it. Unity's own rotation field
    ///     follows the same rule.
    /// </summary>
    public static class EulerRotation
    {
        public const string LocalRotationProperty = "m_LocalRotation";
        public const string LocalEulerHintProperty = "m_LocalEulerAnglesHint";

        private const float SameRotationTolerance = 0.999999f;

        /// <summary>Whether two sets of Euler angles describe the same rotation.</summary>
        public static bool IsSame(Vector3 a, Vector3 b) =>
            Mathf.Abs(Quaternion.Dot(Quaternion.Euler(a), Quaternion.Euler(b))) > SameRotationTolerance;

        /// <summary>Whether a set of Euler angles still describes the rotation it was entered for.</summary>
        public static bool IsSame(Vector3 euler, Quaternion rotation) =>
            Mathf.Abs(Quaternion.Dot(Quaternion.Euler(euler), rotation)) > SameRotationTolerance;

        /// <summary>
        ///     The angles to show: the hint while it still describes the rotation, otherwise the quaternion's, mapped
        ///     into -180..180 so a derived angle reads like the local one instead of as 341.5 for -18.5.
        /// </summary>
        public static Vector3 Shown(Quaternion rotation, Vector3 hint) =>
            IsSame(hint, rotation) ? hint : Signed(rotation.eulerAngles);

        /// <summary>Maps the angles into -180..180. A half turn keeps its positive sign, so it reads as 180.</summary>
        public static Vector3 Signed(Vector3 euler) =>
            new(Signed(euler.x), Signed(euler.y), Signed(euler.z));

        /// <summary>Maps one angle into -180..180. A half turn keeps its positive sign, so it reads as 180.</summary>
        public static float Signed(float value)
        {
            var signed = Mathf.Repeat(value + 180f, 360f) - 180f;
            return Mathf.Approximately(signed, -180f) ? 180f : signed;
        }

        /// <summary>
        ///     Writes local Euler angles and the hint that remembers them, so the numbers stay on screen. The caller
        ///     records the undo state of the transform; this does not add an undo step of its own.
        /// </summary>
        public static void SetLocal(Transform transform, Vector3 euler)
        {
            ApplyChanged(transform.localEulerAngles, euler, v => transform.localEulerAngles = v);
            WriteHint(transform, euler);
        }

        /// <summary>Writes world Euler angles, then lets the hint follow the local rotation that comes out of them.</summary>
        public static void SetWorld(Transform transform, Vector3 euler)
        {
            ApplyChanged(transform.eulerAngles, euler, v =>
            {
                transform.eulerAngles = v;
                WriteHint(transform, Signed(transform.localEulerAngles));
            });
        }

        /// <summary>Lets the hint follow the current local rotation, after a rotation was applied as a quaternion.</summary>
        public static void RefreshHint(Transform transform) => WriteHint(transform, Signed(transform.localEulerAngles));

        /// <summary>
        ///     The hint only has a SerializedProperty API. The transform's undo state is recorded by the caller before
        ///     the rotation is written, so no undo step is added here.
        /// </summary>
        public static void WriteHint(Transform transform, Vector3 euler)
        {
            using var serialized = new SerializedObject(transform);
            var hint = serialized.FindProperty(LocalEulerHintProperty);
            if (hint == null || hint.vector3Value == euler) return;
            hint.vector3Value = euler;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Calls <paramref name="apply" /> with only the axes that differ, so untouched axes keep their value.</summary>
        private static void ApplyChanged(Vector3 current, Vector3 next, Action<Vector3> apply)
        {
            var xChanged = !Mathf.Approximately(current.x, next.x);
            var yChanged = !Mathf.Approximately(current.y, next.y);
            var zChanged = !Mathf.Approximately(current.z, next.z);
            if (!xChanged && !yChanged && !zChanged) return;

            var value = current;
            if (xChanged) value.x = next.x;
            if (yChanged) value.y = next.y;
            if (zChanged) value.z = next.z;
            apply(value);
        }
    }
}
