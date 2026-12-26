using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace OpenShortcut.Controls;

internal static class IconPool
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, Geometry> Cache = new(StringComparer.Ordinal);

    public static Geometry Get(string? key)
    {
        string iconKey = string.IsNullOrWhiteSpace(key) ? "Circle" : key;
        lock (Gate)
        {
            if (Cache.TryGetValue(iconKey, out Geometry? cached))
            {
                return cached;
            }

            if (!IconData.Paths.TryGetValue(iconKey, out string? data) &&
                !IconData.Paths.TryGetValue("Circle", out data))
            {
                data = "F1 M 2,2 L 22,2 L 22,22 L 2,22 Z";
            }

            Geometry geometry = Geometry.Parse(data);
            geometry.Freeze();
            Cache[iconKey] = geometry;
            return geometry;
        }
    }
}
