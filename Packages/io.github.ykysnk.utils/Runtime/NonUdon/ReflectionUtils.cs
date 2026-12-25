using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using io.github.ykysnk.utils.NonUdon.Reflection;
using JetBrains.Annotations;

namespace io.github.ykysnk.utils.NonUdon;

/// <summary>
///     Reflection helpers for types that cannot be referenced directly, such as compiler-generated closures and
///     state machines. Failures are logged as warnings and produce a default value instead of an exception.
///     <para>
///         Lookups are cached, so calling <see cref="FindMethod" /> or <see cref="FindProperty" /> in a loop costs a
///         dictionary lookup instead of a reflection walk.
///     </para>
/// </summary>
[PublicAPI]
public static class ReflectionUtils
{
    private const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic |
                                            BindingFlags.Static | BindingFlags.Instance;

    // The members of a loaded type never change, so a found member and a confirmed miss are both safe to keep.
    private static readonly ConcurrentDictionary<(Type Type, string Name), FieldInfo?> FieldCache = new();
    private static readonly ConcurrentDictionary<(Type Type, string Name), MethodInfo?> MethodCache = new();
    private static readonly ConcurrentDictionary<(Type Type, string Name), PropertyInfo?> PropertyCache = new();
    private static readonly ConcurrentDictionary<(Type Type, string Name, string Signature), MethodInfo?>
        ExactMethodCache = new();
    private static readonly ConcurrentDictionary<(Type Type, string Signature), ConstructorInfo?>
        ConstructorLookupCache = new();
    private static readonly ConcurrentDictionary<Type, ConstructorInfo[]> ConstructorCache = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo[]> DeclaredMethodCache = new();
    private static readonly ConcurrentDictionary<Type, FieldInfo[]> DeclaredFieldCache = new();
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> DeclaredPropertyCache = new();
    private static readonly ConcurrentDictionary<Type, Type[]> InterfaceCache = new();
    private static readonly ConcurrentDictionary<MethodBase, Type[]> ParameterTypeCache = new();
    private static readonly ConcurrentDictionary<string, Type> TypeCache = new();

    /// <summary>
    ///     Creates an instance of <paramref name="type" /> through its parameterless constructor and casts it to
    ///     <typeparamref name="T" />. A missing constructor, a throwing constructor or a failing cast is logged and
    ///     yields <c>default</c>.
    /// </summary>
    /// <param name="type">The concrete type to instantiate.</param>
    /// <returns>The new instance, or <c>default</c> when the type could not be created or cast.</returns>
    public static T? Instantiate<T>(Type type)
    {
        try
        {
            var loader = (T?)Activator.CreateInstance(type);
            if (loader == null)
                Utils.LogWarning(nameof(ReflectionUtils), $"Failed to instantiate class of type {type}");
            return loader;
        }
        catch (Exception e)
        {
            Utils.LogWarning(nameof(ReflectionUtils),
                $"Failed to instantiate class of type {type}: {e.Message}\n{e.StackTrace}");
            return default;
        }
    }

    /// <summary>
    ///     Creates an instance of <paramref name="type" /> through the public or non-public constructor that accepts
    ///     <paramref name="args" /> and casts it to <typeparamref name="T" />. A missing constructor, a throwing
    ///     constructor or a failing cast returns <c>false</c> instead of throwing.
    /// </summary>
    /// <param name="type">The concrete type to instantiate; <see langword="null" /> returns <c>false</c>.</param>
    /// <param name="args">Constructor arguments; <see langword="null" /> is treated as no arguments.</param>
    /// <param name="instance">
    ///     The new instance when the method returns <c>true</c>; otherwise <c>default</c>.
    /// </param>
    /// <typeparam name="T">Type to cast the created instance to.</typeparam>
    /// <returns><c>true</c> when a matching constructor was invoked and produced a <typeparamref name="T" />.</returns>
    public static bool TryInstantiate<T>(Type? type, object?[]? args, out T? instance)
    {
        instance = default;
        if (type == null) return false;

        try
        {
            var arguments = args ?? Array.Empty<object?>();
            var signature = ArgumentSignature(arguments);
            var constructor = ConstructorLookupCache.GetOrAdd((type, signature),
                _ => FindConstructor(type, arguments));
            if (constructor == null) return false;
            var invoker = MemberAccessors.GetConstructorInvoker(constructor);
            if (invoker == null) return false;
            var value = invoker(arguments);
            if (value is not T typed) return false;
            instance = typed;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string ArgumentSignature(object?[] args)
    {
        if (args.Length == 0) return string.Empty;
        var parts = new string[args.Length];
        for (var i = 0; i < args.Length; i++)
            parts[i] = args[i]?.GetType().AssemblyQualifiedName ?? "null";
        return string.Join("|", parts);
    }

    private static string TypeSignature(Type[] types) =>
        types.Length == 0
            ? string.Empty
            : string.Join("|", types.Select(t => t?.AssemblyQualifiedName ?? "null"));

    private static ConstructorInfo? FindConstructor(Type type, object?[] args)
    {
        ConstructorInfo? best = null;
        var bestScore = -1;
        var constructors = ConstructorCache.GetOrAdd(type, static t =>
        {
            try
            {
                return t.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
            catch (Exception)
            {
                return Array.Empty<ConstructorInfo>();
            }
        });
        foreach (var candidate in constructors)
        {
            var parameters = candidate.GetParameters();
            if (parameters.Length != args.Length) continue;

            var matches = true;
            var score = 0;
            for (var i = 0; i < parameters.Length; i++)
            {
                var argument = args[i];
                var parameterType = parameters[i].ParameterType;
                if (argument == null)
                {
                    if (parameterType.IsValueType && Nullable.GetUnderlyingType(parameterType) == null)
                    {
                        matches = false;
                        break;
                    }

                    score += 1;
                    continue;
                }

                var argumentType = argument.GetType();
                if (parameterType == argumentType)
                    score += 4;
                else if (parameterType.IsAssignableFrom(argumentType))
                    score += parameterType.IsValueType ? 1 : 2;
                else
                {
                    matches = false;
                    break;
                }
            }

            if (!matches || score <= bestScore) continue;
            best = candidate;
            bestScore = score;
        }

        return best;
    }

    /// <summary>
    ///     Returns the interfaces implemented by <paramref name="type" />. The result is cached per type; a missing type
    ///     or one whose interfaces cannot be read yields an empty array instead of throwing.
    /// </summary>
    /// <param name="type">Type to inspect; <see langword="null" /> yields an empty array.</param>
    /// <returns>The implemented interfaces, or an empty array when none can be read.</returns>
    public static Type[] GetInterfaces(Type? type)
    {
        if (type == null) return Array.Empty<Type>();
        return InterfaceCache.GetOrAdd(type, static t =>
        {
            try
            {
                return t.GetInterfaces();
            }
            catch (Exception)
            {
                return Array.Empty<Type>();
            }
        });
    }

    /// <summary>
    ///     Returns the parameter types of <paramref name="method" /> in declaration order. The result is cached per
    ///     method; a missing method or one whose parameters cannot be read yields an empty array instead of throwing.
    /// </summary>
    /// <param name="method">Method to inspect; <see langword="null" /> yields an empty array.</param>
    /// <returns>The parameter types, or an empty array when none can be read.</returns>
    public static Type[] GetParameterTypes(MethodBase? method)
    {
        if (method == null) return Array.Empty<Type>();
        return ParameterTypeCache.GetOrAdd(method, static m =>
        {
            try
            {
                var parameters = m.GetParameters();
                var types = new Type[parameters.Length];
                for (var i = 0; i < parameters.Length; i++)
                    types[i] = parameters[i].ParameterType;
                return types;
            }
            catch (Exception)
            {
                return Array.Empty<Type>();
            }
        });
    }

    /// <summary>
    ///     Yields every method, public or not, static or not, declared on the nested types of
    ///     <paramref name="type" />. A nested type that the runtime refuses to enumerate is skipped. The result is
    ///     lazy, so reflection happens as the sequence is walked.
    /// </summary>
    /// <param name="type">The enclosing type; <see langword="null" /> yields nothing.</param>
    /// <returns>The methods of the nested types, in no defined order.</returns>
    public static IEnumerable<MethodInfo> GetNestedMethods(Type? type)
    {
        if (type == null)
            yield break;

        Type[] nestedTypes;

        try
        {
            nestedTypes = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
        }
        catch
        {
            yield break;
        }

        foreach (var nestedType in nestedTypes)
        {
            MethodInfo[] methods;

            try
            {
                methods = nestedType.GetMethods(AllMembers);
            }
            catch
            {
                continue;
            }

            foreach (var method in methods)
                yield return method;
        }
    }

    /// <summary>
    ///     Returns the first method found by <see cref="GetNestedMethods" /> whose name contains
    ///     <paramref name="searchName" />.
    /// </summary>
    /// <param name="type">The enclosing type to search.</param>
    /// <param name="name">Name of the member whose generated body is wanted.</param>
    /// <param name="searchName">
    ///     Fragment to match. Defaults to <c>&lt;name&gt;</c>, which is how the compiler names the generated methods
    ///     of a member called <paramref name="name" /> — lambdas, async bodies and local functions.
    /// </param>
    /// <returns>The first matching method, or <see langword="null" /> when nothing matches.</returns>
    public static MethodInfo? GetNestedMethod(Type? type, string name, string? searchName = null)
    {
        if (string.IsNullOrEmpty(searchName))
            searchName = $"<{name}>";

        return GetNestedMethods(type).FirstOrDefault(m => m.Name.Contains(searchName));
    }

    /// <summary>
    ///     Resolves a type by full name in the already loaded assemblies, so an optional dependency can be probed
    ///     without referencing it. Returns <c>null</c> instead of throwing when the name does not resolve.
    /// </summary>
    /// <param name="typeName">Full or assembly-qualified type name.</param>
    /// <remarks>
    ///     A resolved type is cached under its name. A miss is not cached, because an assembly can be loaded later.
    /// </remarks>
    public static Type? FindType(string? typeName)
    {
        if (typeName is not { Length: > 0 }) return null;
        if (TypeCache.TryGetValue(typeName, out var cached)) return cached;

        Type? type = null;
        try
        {
            type = Type.GetType(typeName);
        }
        catch (Exception)
        {
            // A malformed or partially loaded name is treated as unresolved.
        }

        if (type == null)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    type = assembly.GetType(typeName, false);
                    if (type != null) break;
                }
                catch (Exception)
                {
                    // Skip dynamic or unreadable assemblies.
                }
            }
        }

        if (type != null) TypeCache[typeName] = type;
        return type;
    }

    /// <summary>
    ///     Finds a method by name only, public or not, static or instance, walking the type and then its base
    ///     types. Returns <c>null</c> when the type has no such name instead of throwing on a missing member.
    /// </summary>
    /// <param name="type">Type to search; <see langword="null" /> yields <c>null</c>.</param>
    /// <param name="name">Method name; matching is by name only.</param>
    /// <remarks>The resolved method, or the confirmed miss, is cached per type and name.</remarks>
    public static MethodInfo? FindMethod(Type? type, string name)
    {
        if (type == null || string.IsNullOrEmpty(name)) return null;

        return MethodCache.GetOrAdd((type, name), static key =>
        {
            for (var current = key.Type; current != null; current = current.BaseType)
            {
                var method = GetDeclaredMethods(current).FirstOrDefault(m => m.Name == key.Name);
                if (method != null) return method;
            }

            foreach (var interfaceType in GetInterfaces(key.Type))
            {
                var method = GetDeclaredMethods(interfaceType).FirstOrDefault(m => m.Name == key.Name);
                if (method != null) return method;
            }

            return null;
        });
    }

    /// <summary>
    ///     Finds a method by name and exact parameter types, public or not, static or instance, walking the type
    ///     and then its base types/interfaces. Returns <c>null</c> when the signature does not resolve.
    /// </summary>
    /// <param name="type">Type to search; <see langword="null" /> yields <c>null</c>.</param>
    /// <param name="name">Method name.</param>
    /// <param name="parameterTypes">Exact parameter types in declaration order; empty for a parameterless method.</param>
    /// <remarks>The resolved method, or the confirmed miss, is cached per type, name and parameter types.</remarks>
    public static MethodInfo? FindMethod(Type? type, string name, params Type[] parameterTypes)
    {
        if (type == null || string.IsNullOrEmpty(name)) return null;
        parameterTypes ??= Array.Empty<Type>();
        var types = parameterTypes.Length == 0 ? Array.Empty<Type>() : (Type[])parameterTypes.Clone();
        var key = (type, name, TypeSignature(types));
        if (ExactMethodCache.TryGetValue(key, out var cached)) return cached;
        var method = FindMethodByTypes(type, name, types);
        ExactMethodCache[key] = method;
        return method;
    }

    private static MethodInfo? FindMethodByTypes(Type type, string name, Type[] parameterTypes)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            foreach (var method in GetDeclaredMethods(current))
            {
                if (method.Name != name || method.IsGenericMethodDefinition) continue;
                if (HasParameterTypes(method, parameterTypes)) return method;
            }
        }

        foreach (var interfaceType in GetInterfaces(type))
        {
            foreach (var method in GetDeclaredMethods(interfaceType))
            {
                if (method.Name != name || method.IsGenericMethodDefinition) continue;
                if (HasParameterTypes(method, parameterTypes)) return method;
            }
        }

        return null;
    }

    private static bool HasParameterTypes(MethodBase method, Type[] parameterTypes)
    {
        var parameters = method.GetParameters();
        if (parameters.Length != parameterTypes.Length) return false;
        for (var i = 0; i < parameters.Length; i++)
            if (parameters[i].ParameterType != parameterTypes[i]) return false;
        return true;
    }

    /// <summary>Finds a field by name only, public or not, walking the type and then its base types.</summary>
    /// <param name="type">Type to search; <see langword="null" /> yields <c>null</c>.</param>
    /// <param name="name">Field name.</param>
    /// <remarks>The resolved field, or the confirmed miss, is cached per type and name.</remarks>
    public static FieldInfo? FindField(Type? type, string name)
    {
        if (type == null || string.IsNullOrEmpty(name)) return null;
        return FieldCache.GetOrAdd((type, name), static key =>
        {
            for (var current = key.Type; current != null; current = current.BaseType)
            {
                var field = current.GetField(key.Name, AllMembers | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }

            foreach (var interfaceType in GetInterfaces(key.Type))
            {
                var field = interfaceType.GetField(key.Name, AllMembers | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }

            return null;
        });
    }

    /// <summary>Finds a property by name only, public or not, walking the type and then its base types.</summary>
    /// <param name="type">Type to search; <see langword="null" /> yields <c>null</c>.</param>
    /// <param name="name">Property name.</param>
    /// <remarks>The resolved property, or the confirmed miss, is cached per type and name.</remarks>
    public static PropertyInfo? FindProperty(Type? type, string name)
    {
        if (type == null || string.IsNullOrEmpty(name)) return null;

        return PropertyCache.GetOrAdd((type, name), static key =>
        {
            for (var current = key.Type; current != null; current = current.BaseType)
            {
                var property = current.GetProperties(AllMembers | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(p => p.Name == key.Name);
                if (property != null) return property;
            }

            foreach (var interfaceType in GetInterfaces(key.Type))
            {
                var property = interfaceType.GetProperties(AllMembers | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(p => p.Name == key.Name);
                if (property != null) return property;
            }

            return null;
        });
    }

    /// <summary>
    ///     Every field declared on the type itself, public or not, including private fields of a base type when
    ///     walking base types separately. The result is resolved once per type and cached.
    /// </summary>
    public static IEnumerable<FieldInfo> GetDeclaredFields(Type? type) =>
        type == null
            ? Array.Empty<FieldInfo>()
            : DeclaredFieldCache.GetOrAdd(type, static t =>
            {
                try
                {
                    return t.GetFields(AllMembers | BindingFlags.DeclaredOnly);
                }
                catch (Exception)
                {
                    return Array.Empty<FieldInfo>();
                }
            });

    /// <summary>
    ///     Every property declared on the type itself, public or not, including private properties of a base type
    ///     when walking base types separately. The result is resolved once per type and cached.
    /// </summary>
    public static IEnumerable<PropertyInfo> GetDeclaredProperties(Type? type) =>
        type == null
            ? Array.Empty<PropertyInfo>()
            : DeclaredPropertyCache.GetOrAdd(type, static t =>
            {
                try
                {
                    return t.GetProperties(AllMembers | BindingFlags.DeclaredOnly);
                }
                catch (Exception)
                {
                    return Array.Empty<PropertyInfo>();
                }
            });

    /// <summary>
    ///     Every method declared on the type itself, public or not. Unlike <see cref="GetNestedMethods" /> this does
    ///     not look at nested types.
    /// </summary>
    /// <remarks>The method list of a type is resolved once and reused; do not modify the returned sequence.</remarks>
    public static IEnumerable<MethodInfo> GetDeclaredMethods(Type? type) =>
        type == null
            ? Array.Empty<MethodInfo>()
            : DeclaredMethodCache.GetOrAdd(type, static t =>
            {
                try
                {
                    return t.GetMethods(AllMembers | BindingFlags.DeclaredOnly);
                }
                catch (Exception)
                {
                    return Array.Empty<MethodInfo>();
                }
            });
}