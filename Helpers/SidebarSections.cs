using System;
using System.Collections.Generic;
using System.Linq;

namespace NullWave.Helpers;

/// <summary>The four reorderable sidebar sections (FUTURE-DESIGN 6) and the rules for their saved order.</summary>
public static class SidebarSections
{
    public const string Filters = "filters";
    public const string Sources = "sources";
    public const string Folders = "folders";
    public const string Unpinned = "unpinned";

    /// <summary>Today's layout: what a user who never customised sees.</summary>
    public static readonly IReadOnlyList<string> DefaultOrder = new[] { Filters, Sources, Folders, Unpinned };

    /// <summary>A complete order from a saved one: unknown and repeated ids dropped, missing ones added at the end in default order.</summary>
    public static List<string> Normalize(IEnumerable<string>? saved)
    {
        var order = (saved ?? Array.Empty<string>())
            .Where(id => DefaultOrder.Contains(id)).Distinct().ToList();
        order.AddRange(DefaultOrder.Where(id => !order.Contains(id)));
        return order;
    }

    /// <summary>The order with <paramref name="id"/> moved by <paramref name="delta"/> places (stays put at either end).</summary>
    public static List<string> Move(IEnumerable<string>? saved, string id, int delta)
    {
        var order = Normalize(saved);
        var from = order.IndexOf(id);
        if (from < 0) return order;
        var to = Math.Clamp(from + delta, 0, order.Count - 1);
        order.RemoveAt(from);
        order.Insert(to, id);
        return order;
    }
}
