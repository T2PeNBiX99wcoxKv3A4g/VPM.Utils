using System;
using System.Collections.Generic;
using System.Threading;
using HarmonyLib;
using io.github.ykysnk.utils.NonUdon.Logger;
using JetBrains.Annotations;
using Object = UnityEngine.Object;

namespace io.github.ykysnk.utils.Editor.Patches
{
    /// <summary>
    ///     Entry point of one assembly: receives the Harmony instance created for that assembly and applies its
    ///     <see cref="IPatch" /> groups. <see cref="ExportsPatchLoader" /> names the implementations to load.
    /// </summary>
    [PublicAPI]
    public interface IPatchLoader
    {
        /// <summary>
        ///     Unique name of the loader; it becomes the Harmony id of its instance, so it is also the key used to
        ///     remove its patches again.
        /// </summary>
        string QualifiedName { get; }

        /// <summary>Short name of the loader, used in log entries and error reports.</summary>
        string DisplayName { get; }

        /// <summary>Whether the loader runs at all; a disabled loader is never loaded and never unloaded.</summary>
        bool Enabled { get; }

        /// <summary>The Harmony instance created for this loader, assigned before <see cref="Load" /> is called.</summary>
        Harmony? ThisHarmony { get; internal set; }

        /// <summary>Applies every patch of the assembly; this is where its patch groups are run.</summary>
        /// <param name="harmony">The Harmony instance created for this loader; it owns every patch applied here.</param>
        void Load(Harmony harmony);

        /// <summary>
        ///     Called right before the assemblies are reloaded, while patches still exist; use it to release state
        ///     owned by the loader.
        /// </summary>
        /// <param name="harmony">
        ///     The same Harmony instance that was passed to <see cref="Load" />; its patches are removed by the
        ///     framework after this call.
        /// </param>
        void Unload(Harmony harmony);
    }

    /// <summary>
    ///     Base class for the patch loader of an assembly. It is instantiated once, given a Harmony instance and
    ///     asked to <see cref="Load" />, which normally runs the assembly's <see cref="IPatch" /> groups through
    ///     <see cref="Run" />.
    /// </summary>
    /// <typeparam name="T">The concrete loader; it supplies the shared instance and its type name.</typeparam>
    [PublicAPI]
    public abstract class PatchLoader<T> : IPatchLoader, ILogger where T : PatchLoader<T>, new()
    {
        private static readonly Lazy<T> InstanceInternal = new(() => new(), LazyThreadSafetyMode.ExecutionAndPublication);
        private static readonly object PatchRegistryLock = new();
        private static readonly List<IPatch> RegisteredPatches = new();
        private static readonly HashSet<IPatch> RegisteredPatchSet = new();

        /// <summary>
        ///     Lazily created instance, for callers outside the patching pass; the framework creates its own
        ///     instance when it loads the assembly.
        /// </summary>
        public static T Instance => InstanceInternal.Value;

        /// <summary>The loader type, used for the log prefix and as the default name of the loader.</summary>
        public static Type ThisType { get; } = typeof(T);

        /// <summary>The Harmony instance of this loader, or <see langword="null" /> before the framework assigns it.</summary>
        protected Harmony? ThisHarmony { get; set; }

        /// <inheritdoc />
        /// <param name="message">The value to write; it is prefixed with <see cref="DisplayName" />.</param>
        public void Log(object? message) => Utils.Log(DisplayName, message);

        /// <inheritdoc />
        /// <param name="message">The value to write; it is prefixed with <see cref="DisplayName" />.</param>
        /// <param name="context">
        ///     The Unity object the console entry is associated with, so selecting the entry highlights that object
        ///     instead of the calling script.
        /// </param>
        public void Log(object? message, Object context) => Utils.Log(DisplayName, message, context);

        /// <inheritdoc />
        /// <param name="message">The value to write; it is prefixed with <see cref="DisplayName" />.</param>
        public void LogWarning(object? message) => Utils.LogWarning(DisplayName, message);

        /// <inheritdoc />
        /// <param name="message">The value to write; it is prefixed with <see cref="DisplayName" />.</param>
        /// <param name="context">
        ///     The Unity object the console entry is associated with, so selecting the entry highlights that object
        ///     instead of the calling script.
        /// </param>
        public void LogWarning(object? message, Object context) => Utils.LogWarning(DisplayName, message, context);

        /// <inheritdoc />
        /// <param name="message">The value to write; it is prefixed with <see cref="DisplayName" />.</param>
        public void LogError(object? message) => Utils.LogError(DisplayName, message);

        /// <inheritdoc />
        /// <param name="message">The value to write; it is prefixed with <see cref="DisplayName" />.</param>
        /// <param name="context">
        ///     The Unity object the console entry is associated with, so selecting the entry highlights that object
        ///     instead of the calling script.
        /// </param>
        public void LogError(object? message, Object context) => Utils.LogError(DisplayName, message, context);

        /// <inheritdoc />
        /// <param name="condition">The condition that is expected to hold.</param>
        /// <param name="message">
        ///     The text reported when <paramref name="condition" /> is <see langword="false" />; it is prefixed with
        ///     <see cref="DisplayName" />.
        /// </param>
        public void Assert(bool condition, object? message) => Utils.Assert(condition, DisplayName, message);

        /// <inheritdoc />
        /// <param name="condition">The condition that is expected to hold.</param>
        /// <param name="message">
        ///     The text reported when <paramref name="condition" /> is <see langword="false" />; it is prefixed with
        ///     <see cref="DisplayName" />.
        /// </param>
        /// <param name="context">
        ///     The Unity object the console entry is associated with, so selecting the entry highlights that object
        ///     instead of the calling script.
        /// </param>
        public void Assert(bool condition, object? message, Object context) =>
            Utils.Assert(condition, DisplayName, message, context);

        /// <summary>
        ///     Unique name of the loader; it defaults to the full type name, or the short name if there is none, and
        ///     is used as the Harmony id.
        /// </summary>
        public virtual string QualifiedName { get; } = ThisType.FullName ?? ThisType.Name;

        /// <summary>Short name of the loader, used in log entries; it defaults to the type name.</summary>
        public virtual string DisplayName { get; } = ThisType.Name;

        /// <summary>Whether the loader runs; it is enabled by default.</summary>
        public virtual bool Enabled { get; } = true;

        /// <inheritdoc />
        Harmony? IPatchLoader.ThisHarmony
        {
            get => ThisHarmony;
            set => ThisHarmony = value;
        }

        /// <inheritdoc />
        void IPatchLoader.Load(Harmony harmony) => Load(harmony);

        /// <inheritdoc />
        void IPatchLoader.Unload(Harmony harmony) => Unload(harmony);

        /// <summary>Logs a message prefixed with the loader class name, for use from static members.</summary>
        /// <param name="message">The value to write; it is prefixed with the loader class name.</param>
        public static void Log2(object? message) => Utils.Log(ThisType.Name, message);

        /// <summary>Logs a message prefixed with the loader class name, for use from static members.</summary>
        /// <param name="message">The value to write; it is prefixed with the loader class name.</param>
        /// <param name="context">
        ///     The Unity object the console entry is associated with, so selecting the entry highlights that object
        ///     instead of the calling script.
        /// </param>
        public static void Log2(object? message, Object context) => Utils.Log(ThisType.Name, message, context);

        /// <summary>Logs a warning prefixed with the loader class name, for use from static members.</summary>
        /// <param name="message">The value to write; it is prefixed with the loader class name.</param>
        public static void LogWarning2(object? message) => Utils.LogWarning(ThisType.Name, message);

        /// <summary>Logs a warning prefixed with the loader class name, for use from static members.</summary>
        /// <param name="message">The value to write; it is prefixed with the loader class name.</param>
        /// <param name="context">
        ///     The Unity object the console entry is associated with, so selecting the entry highlights that object
        ///     instead of the calling script.
        /// </param>
        public static void LogWarning2(object? message, Object context) =>
            Utils.LogWarning(ThisType.Name, message, context);

        /// <summary>Logs an error prefixed with the loader class name, for use from static members.</summary>
        /// <param name="message">The value to write; it is prefixed with the loader class name.</param>
        public static void LogError2(object? message) => Utils.LogError(ThisType.Name, message);

        /// <summary>Logs an error prefixed with the loader class name, for use from static members.</summary>
        /// <param name="message">The value to write; it is prefixed with the loader class name.</param>
        /// <param name="context">
        ///     The Unity object the console entry is associated with, so selecting the entry highlights that object
        ///     instead of the calling script.
        /// </param>
        public static void LogError2(object? message, Object context) => Utils.LogError(ThisType.Name, message, context);

        /// <summary>
        ///     Asserts <paramref name="condition" /> and reports the message with the loader class name as prefix, for
        ///     use from static members.
        /// </summary>
        /// <param name="condition">The condition that is expected to hold.</param>
        /// <param name="message">The text reported when <paramref name="condition" /> is <see langword="false" />.</param>
        public static void Assert2(bool condition, object? message) => Utils.Assert(condition, ThisType.Name, message);

        /// <summary>
        ///     Asserts <paramref name="condition" /> and reports the message with the loader class name as prefix, for
        ///     use from static members.
        /// </summary>
        /// <param name="condition">The condition that is expected to hold.</param>
        /// <param name="message">The text reported when <paramref name="condition" /> is <see langword="false" />.</param>
        /// <param name="context">
        ///     The Unity object the console entry is associated with, so selecting the entry highlights that object
        ///     instead of the calling script.
        /// </param>
        public static void Assert2(bool condition, object? message, Object context) =>
            Utils.Assert(condition, ThisType.Name, message, context);

        /// <summary>Applies every patch of the assembly through <see cref="Run" />.</summary>
        /// <param name="harmony">The Harmony instance created for this loader; it owns every patch applied here.</param>
        public abstract void Load(Harmony harmony);

        /// <summary>
        ///     Hook called before the assemblies are reloaded. The base implementation does nothing because the
        ///     framework removes the Harmony patches itself.
        /// </summary>
        /// <param name="harmony">
        ///     The same Harmony instance that was passed to <see cref="Load" />; its patches are removed after this call.
        /// </param>
        public virtual void Unload(Harmony harmony)
        {
        }

        /// <summary>
        ///     Runs a patch group with this loader's Harmony instance, so the group does not have to hold the
        ///     instance itself.
        /// </summary>
        /// <param name="patch">The group to run; its <see cref="IPatch.ThisHarmony" /> is overwritten here.</param>
        /// <exception cref="InvalidOperationException">
        ///     The loader has no Harmony instance yet, i.e. it was used before <c>PatchCore</c> loaded it.
        /// </exception>
        protected void Run(IPatch patch)
        {
            if (patch == null) throw new ArgumentNullException(nameof(patch));
            var harmony = RequireHarmony();
            Register(patch);
            patch.ThisHarmony = harmony;
            patch.Run(harmony);
        }

        /// <summary>
        ///     Removes every patch applied by this loader's Harmony instance, so the loader can re-run its patch
        ///     groups with fresh settings. Registered groups stay registered for later <see cref="Sync" /> calls.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        ///     The loader has no Harmony instance yet, i.e. it was used before <c>PatchCore</c> loaded it.
        /// </exception>
        protected void UnpatchAll()
        {
            var harmony = RequireHarmony();
            UnpatchRegistered(harmony);
            harmony.UnpatchAll(harmony.Id);
        }

        /// <summary>
        ///     Re-evaluates every group registered through <see cref="Run(IPatch)" />: removes their applied patches
        ///     and applies only the groups whose <see cref="IPatch.Enabled" /> is currently true.
        /// </summary>
        protected void Sync()
        {
            var harmony = RequireHarmony();
            UnpatchRegistered(harmony);
            harmony.UnpatchAll(harmony.Id);
            ReapplyRegistered(harmony);
        }

        /// <summary>
        ///     Re-evaluates one patch group: removes only its applied patches, then applies it again when
        ///     <see cref="IPatch.Enabled" /> is true.
        /// </summary>
        /// <param name="patch">The group to refresh; custom non-<see cref="Patch{T}" /> groups fall back to a full sync.</param>
        protected void Sync(IPatch patch)
        {
            if (patch == null) throw new ArgumentNullException(nameof(patch));
            var harmony = RequireHarmony();
            Register(patch);

            if (patch is IPatchRuntime runtime)
            {
                TryUnapply(patch, runtime, harmony);
                ApplyGroup(harmony, patch);
                return;
            }

            UnpatchRegistered(harmony);
            harmony.UnpatchAll(harmony.Id);
            ReapplyRegistered(harmony);
        }

        /// <summary>
        ///     Removes the patches of one patch group without applying it again.
        /// </summary>
        /// <param name="patch">
        ///     The group to remove; custom non-<see cref="Patch{T}" /> groups fall back to removing all loader patches
        ///     and reapplying the other registered groups.
        /// </param>
        protected void Unapply(IPatch patch)
        {
            if (patch == null) throw new ArgumentNullException(nameof(patch));
            var harmony = RequireHarmony();

            if (patch is IPatchRuntime runtime)
            {
                TryUnapply(patch, runtime, harmony);
                return;
            }

            UnpatchRegistered(harmony);
            harmony.UnpatchAll(harmony.Id);
            ReapplyRegistered(harmony, patch);
        }

        /// <summary>Alias of <see cref="Sync()" /> for callers that describe the operation as a reload.</summary>
        protected void Reload() => Sync();

        /// <summary>Alias of <see cref="Sync(IPatch)" /> for callers that describe the operation as a reload.</summary>
        protected void Reload(IPatch patch) => Sync(patch);

        private Harmony RequireHarmony() =>
            ThisHarmony ?? throw new InvalidOperationException(
                $"Patch loader '{DisplayName}' was used before PatchCore assigned its Harmony instance.");

        private static void Register(IPatch patch)
        {
            lock (PatchRegistryLock)
            {
                if (RegisteredPatchSet.Add(patch)) RegisteredPatches.Add(patch);
            }
        }

        private void ApplyGroup(Harmony harmony, IPatch patch)
        {
            try
            {
                patch.ThisHarmony = harmony;
                patch.Run(harmony);
            }
            catch (Exception exception)
            {
                Utils.LogError(DisplayName,
                    $"Failed to apply patch group ({patch.GetType().Name}): {exception.Message}\n{exception.StackTrace}");
            }
        }

        private void ReapplyRegistered(Harmony harmony, IPatch? skip = null)
        {
            IPatch[] patches;
            lock (PatchRegistryLock)
            {
                patches = RegisteredPatches.ToArray();
            }

            foreach (var patch in patches)
            {
                if (!ReferenceEquals(patch, skip)) ApplyGroup(harmony, patch);
            }
        }

        private void UnpatchRegistered(Harmony harmony)
        {
            IPatch[] patches;
            lock (PatchRegistryLock)
            {
                patches = RegisteredPatches.ToArray();
            }

            foreach (var patch in patches)
            {
                if (patch is IPatchRuntime runtime) TryUnapply(patch, runtime, harmony);
            }
        }

        private void TryUnapply(IPatch patch, IPatchRuntime runtime, Harmony harmony)
        {
            try
            {
                runtime.Unapply(harmony);
            }
            catch (Exception exception)
            {
                Utils.LogWarning(DisplayName,
                    $"Failed to remove patch group ({patch.GetType().Name}): {exception.Message}");
            }
        }
    }
}