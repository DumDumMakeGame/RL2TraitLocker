using System;
using System.Collections.Generic;
using System.Reflection;

namespace TraitLocker
{
    /// <summary>
    /// TL-426: reflection lookups that do <b>not</b> call HarmonyX AccessTools on miss
    /// (AccessTools.Method/Field/Property/Declared* log "Could not find…" warnings).
    /// Use for optional probe installs and CHROME title-field crawls.
    /// </summary>
    internal static class QuietAccess
    {
        private const BindingFlags DeclaredFlags =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly Dictionary<string, MethodInfo> MethodCache =
            new Dictionary<string, MethodInfo>();
        private static readonly Dictionary<string, PropertyInfo> PropertyCache =
            new Dictionary<string, PropertyInfo>();
        private static readonly Dictionary<string, FieldInfo> FieldCache =
            new Dictionary<string, FieldInfo>();
        private static readonly HashSet<string> MethodMiss = new HashSet<string>();
        private static readonly HashSet<string> PropertyMiss = new HashSet<string>();
        private static readonly HashSet<string> FieldMiss = new HashSet<string>();

        private static string Key(Type type, string name)
        {
            string tn = type != null ? (type.FullName ?? type.Name) : "?";
            return tn + "::" + (name ?? "?");
        }

        /// <summary>Declared-only method on <paramref name="type"/> (no base walk).</summary>
        public static MethodInfo DeclaredMethod(Type type, string name)
        {
            return DeclaredMethod(type, name, null);
        }

        /// <summary>
        /// TL-600: declared-only method with exact parameter types. Silent on miss or overload ambiguity.
        /// </summary>
        public static MethodInfo DeclaredMethod(Type type, string name, Type[] paramTypes)
        {
            if (type == null || string.IsNullOrEmpty(name))
                return null;
            string key = "D:" + Key(type, name);
            if (paramTypes != null)
            {
                key += "(";
                for (int i = 0; i < paramTypes.Length; i++)
                {
                    if (i > 0)
                        key += ",";
                    Type pt = paramTypes[i];
                    key += pt != null ? (pt.FullName ?? pt.Name) : "?";
                }
                key += ")";
            }
            if (MethodMiss.Contains(key))
                return null;
            if (MethodCache.TryGetValue(key, out MethodInfo cached))
                return cached;
            MethodInfo m = null;
            try
            {
                m = paramTypes == null
                    ? type.GetMethod(name, DeclaredFlags)
                    : type.GetMethod(name, DeclaredFlags, null, paramTypes, null);
            }
            catch { m = null; }
            if (m == null)
            {
                MethodMiss.Add(key);
                return null;
            }
            MethodCache[key] = m;
            return m;
        }

        /// <summary>Walk base types with DeclaredOnly GetMethod — silent on miss.</summary>
        public static MethodInfo Method(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name))
                return null;
            string key = "M:" + Key(type, name);
            if (MethodMiss.Contains(key))
                return null;
            if (MethodCache.TryGetValue(key, out MethodInfo cached))
                return cached;
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                MethodInfo m = DeclaredMethod(t, name);
                if (m != null)
                {
                    MethodCache[key] = m;
                    return m;
                }
            }
            MethodMiss.Add(key);
            return null;
        }

        public static PropertyInfo DeclaredProperty(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name))
                return null;
            string key = "D:" + Key(type, name);
            if (PropertyMiss.Contains(key))
                return null;
            if (PropertyCache.TryGetValue(key, out PropertyInfo cached))
                return cached;
            PropertyInfo p = null;
            try { p = type.GetProperty(name, DeclaredFlags); }
            catch { p = null; }
            if (p == null)
            {
                PropertyMiss.Add(key);
                return null;
            }
            PropertyCache[key] = p;
            return p;
        }

        public static PropertyInfo Property(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name))
                return null;
            string key = "P:" + Key(type, name);
            if (PropertyMiss.Contains(key))
                return null;
            if (PropertyCache.TryGetValue(key, out PropertyInfo cached))
                return cached;
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                PropertyInfo p = DeclaredProperty(t, name);
                if (p != null)
                {
                    PropertyCache[key] = p;
                    return p;
                }
            }
            PropertyMiss.Add(key);
            return null;
        }

        public static FieldInfo DeclaredField(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name))
                return null;
            string key = "D:" + Key(type, name);
            if (FieldMiss.Contains(key))
                return null;
            if (FieldCache.TryGetValue(key, out FieldInfo cached))
                return cached;
            FieldInfo f = null;
            try { f = type.GetField(name, DeclaredFlags); }
            catch { f = null; }
            if (f == null)
            {
                FieldMiss.Add(key);
                return null;
            }
            FieldCache[key] = f;
            return f;
        }

        public static FieldInfo Field(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name))
                return null;
            string key = "F:" + Key(type, name);
            if (FieldMiss.Contains(key))
                return null;
            if (FieldCache.TryGetValue(key, out FieldInfo cached))
                return cached;
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                FieldInfo f = DeclaredField(t, name);
                if (f != null)
                {
                    FieldCache[key] = f;
                    return f;
                }
            }
            FieldMiss.Add(key);
            return null;
        }
    }
}
