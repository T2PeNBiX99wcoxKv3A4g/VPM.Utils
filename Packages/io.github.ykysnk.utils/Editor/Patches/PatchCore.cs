using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using io.github.ykysnk.utils.NonUdon;
using io.github.ykysnk.utils.NonUdon.Extensions;
using UnityEditor;

namespace io.github.ykysnk.utils.Editor.Patches
{
    internal readonly struct AppliedHarmonyPatch
    {
        internal readonly MethodBase Original;
        internal readonly MethodInfo? Prefix;
        internal readonly MethodInfo? Postfix;
        internal readonly MethodInfo? Transpiler;
        internal readonly MethodInfo? Finalizer;

        internal AppliedHarmonyPatch(MethodBase original, MethodInfo? prefix, MethodInfo? postfix,
            MethodInfo? transpiler, MethodInfo? finalizer)
        {
            Original = original;
            Prefix = prefix;
            Postfix = postfix;
            Transpiler = transpiler;
            Finalizer = finalizer;
        }
    }

    internal readonly struct AppliedReversePatch
    {
        internal readonly MethodInfo Reverse;

        internal AppliedReversePatch(MethodInfo reverse) => Reverse = reverse;
    }

    internal interface IPatchMethodTracking
    {
        AppliedHarmonyPatch? LastAppliedPatch { get; }
    }

    internal interface IReversePatchMethodTracking
    {
        AppliedReversePatch? LastAppliedReversePatch { get; }
    }

    internal interface IPatchRuntime
    {
        void Unapply(Harmony harmony);
    }

    [InitializeOnLoad]
    internal static class PatchCore
    {
        private static readonly HashSet<Assembly> PatchedAssemblies = new();

        static PatchCore()
        {
            var patchLoaders = PatchLoaders.ToArray();
            Utils.Log(nameof(PatchCore), $"Initializing patch core ({patchLoaders.Length} loaders)");

            foreach (var loader in patchLoaders)
            {
                Try.Run(() =>
                    {
                        if (loader.Enabled) Load(loader);
                    })
                    .OnFailure(e => Utils.LogError(nameof(PatchCore),
                        $"Failed to load patch loader ({loader.DisplayName}): {e.Message}\n{e.StackTrace}"));
            }
        }

        /// <summary>
        ///     Resolves a patch method to the form Harmony keeps in its shared state. Harmony stores only the
        ///     module and metadata token and calls <see cref="Module.ResolveMethod(int)" /> when reading it back;
        ///     for a method declared on a constructed generic type or a closed generic method this resolves to the
        ///     open generic definition. Targeted unpatch compares against that stored method, so it has to receive
        ///     the resolved form as well.
        /// </summary>
        internal static MethodInfo? ToStoredPatchMethod(MethodInfo? patch)
        {
            if (patch == null) return null;
            if (patch.DeclaringType?.IsGenericType != true && !patch.IsGenericMethod) return patch;

            try
            {
                return patch.Module.ResolveMethod(patch.MetadataToken) as MethodInfo ?? patch;
            }
            catch (Exception)
            {
                return patch;
            }
        }

        private static IEnumerable<Type> PatchLoaderTypes
        {
            get
            {
                var types = new HashSet<Type>();
                var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                    .OrderBy(a => a.GetName().Name, StringComparer.Ordinal);
                foreach (var assembly in assemblies)
                {
                    if (assembly.IsDynamic) continue;

                    object[] attributes;
                    try
                    {
                        attributes = assembly.GetCustomAttributes(typeof(ExportsPatchLoader), false);
                    }
                    catch (Exception e)
                    {
                        Utils.LogWarning(nameof(PatchCore),
                            $"Could not inspect patch loader attributes in assembly '{assembly.GetName().Name}': {e.Message}");
                        continue;
                    }

                    foreach (var attribute in attributes)
                    {
                        if (attribute is not ExportsPatchLoader export) continue;
                        var type = export.Type;
                        if (type == null || !typeof(IPatchLoader).IsAssignableFrom(type) || type.IsAbstract ||
                            type.ContainsGenericParameters)
                        {
                            Utils.LogWarning(nameof(PatchCore),
                                $"Ignoring ExportsPatchLoader for invalid type '{type}' in assembly '{assembly.GetName().Name}'.");
                            continue;
                        }

                        types.Add(type);
                    }
                }

                return types
                    .OrderBy(t => t.FullName, StringComparer.Ordinal)
                    .ThenBy(t => t.Assembly.GetName().Name, StringComparer.Ordinal);
            }
        }

        private static IEnumerable<IPatchLoader> PatchLoaders =>
            PatchLoaderTypes.Select(ReflectionUtils.Instantiate<IPatchLoader>)
                .Where(x => x != null)!;

        private static void Load(IPatchLoader loader)
        {
            var harmony = new Harmony(loader.QualifiedName);
            loader.ThisHarmony = harmony;
            var assembly = loader.GetType().Assembly;
            var patchAssembly = !PatchedAssemblies.Contains(assembly);

            try
            {
                loader.Load(harmony);

                // PatchAll applies every [HarmonyPatch] class of the assembly, so running it once per loader would
                // apply the same patch several times when more than one loader lives in the same assembly.
                if (patchAssembly)
                {
                    harmony.PatchAll(assembly);
                    PatchedAssemblies.Add(assembly);
                }
            }
            catch
            {
                // A loader can fail after applying some patches; clean up before letting the caller log the failure.
                Try.Run(() => loader.Unload(harmony));
                Try.Run(() => harmony.UnpatchAll(loader.QualifiedName));
                if (patchAssembly) PatchedAssemblies.Remove(assembly);
                throw;
            }

            AssemblyReloadEvents.beforeAssemblyReload += () => Unload(loader, harmony);
            Utils.Log(nameof(PatchCore), $"Loaded patch loader ({loader.DisplayName})");
        }

        private static void Unload(IPatchLoader loader, Harmony harmony)
        {
            Try.Run(() => loader.Unload(harmony))
                .OnFailure(e => Utils.LogError(nameof(PatchCore),
                    $"Failed to unload patch loader ({loader.DisplayName}): {e.Message}\n{e.StackTrace}"));

            Try.Run(() => harmony.UnpatchAll(loader.QualifiedName))
                .OnFailure(e => Utils.LogError(nameof(PatchCore),
                    $"Failed to unpatch loader ({loader.DisplayName}): {e.Message}\n{e.StackTrace}"));
        }
    }
}
