using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Threading;

namespace NullWave.Tests;

/// <summary>
/// Says what keeps an object in memory: the shortest way to it from a static field. For a leak that shows only on CI, where no profiler is at hand.
/// Not seen: what only a running method, a GC handle or a static field of a generic type holds.
/// </summary>
internal static class HeldBy
{
    private static readonly Dictionary<Type, FieldInfo[]> Fields = new();

    public static string Path(object target, params object?[] moreRoots)
    {
        var from = new Dictionary<object, (object? Parent, string Name)>(ReferenceEqualityComparer.Instance);
        var queue = new Queue<object>();
        void Add(object? value, object? parent, string name)
        {
            if (value is null or string or Pointer or MemberInfo or Assembly or Module || value.GetType().IsPrimitive) return;
            if (from.TryAdd(value, (parent, name))) queue.Enqueue(value);
        }

        foreach (var type in AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).SelectMany(Types).Where(t => !t.ContainsGenericParameters))
            foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (field.IsLiteral || field.FieldType.IsPrimitive || field.FieldType.IsPointer || field.FieldType.IsByRefLike) continue;
                try { Add(field.GetValue(null), null, type.FullName + "." + field.Name); }
                catch (Exception) { } // a type that cannot start here holds nothing
            }
        Add(Dispatcher.UIThread, null, "the dispatcher");
        Add(Application.Current, null, "the application");
        foreach (var root in moreRoots) Add(root, null, "given: " + root?.GetType().Name);

        while (queue.TryDequeue(out var current) && !ReferenceEquals(current, target))
        {
            if (current is Array array)
            {
                if (array.GetType().GetElementType() is { IsPrimitive: false, IsPointer: false })
                    foreach (var item in array) Add(item, current, "[]");
                continue;
            }
            foreach (var field in Of(current.GetType()))
                try { Add(field.GetValue(current), current, field.Name); }
                catch (Exception) { }
        }

        if (!from.ContainsKey(target)) return "nothing found from static fields: a running method or a GC handle";
        var way = new List<string>();
        for (object? at = target; at != null; at = from[at].Parent) way.Add($"{from[at].Name} ({at.GetType().Name})");
        way.Reverse();
        return string.Join("\n  -> ", way);
    }

    private static FieldInfo[] Of(Type type)
    {
        if (Fields.TryGetValue(type, out var known)) return known;
        var all = new List<FieldInfo>();
        for (var t = type; t != null; t = t.BaseType)
            all.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(f => !f.FieldType.IsPrimitive && !f.FieldType.IsPointer && !f.FieldType.IsByRefLike && !f.FieldType.IsEnum && f.FieldType != typeof(string)));
        return Fields[type] = all.ToArray();
    }

    private static IEnumerable<Type> Types(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
    }
}

public sealed class HeldByTests
{
    private static readonly List<Func<object>> Holder = new();

    [Xunit.Fact]
    public void Names_the_static_field_that_holds_an_object()
    {
        var kept = new object();
        Assert(() => HeldBy.Path(kept), "nothing found");
        Holder.Add(() => kept);
        try { Assert(() => HeldBy.Path(kept), nameof(HeldByTests) + "." + nameof(Holder)); }
        finally { Holder.Clear(); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Assert(Func<string> path, string expected) => Xunit.Assert.Contains(expected, path());
}
