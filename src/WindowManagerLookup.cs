using System;
using System.Reflection;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>
    /// Resolve WindowManager type + live instance for WMDUMMY / steal helpers.
    /// Dump helpers are gone. Type and instance helpers stay for dummy and steal.
    /// 1.0.158 TL-590: compile-time WindowManager type; cache instance and Instance.
    /// </summary>
    internal static class WindowManagerLookup
    {
        private static Component _wm;
        private static PropertyInfo _instProp;
        private static bool _instPropResolved;

        public static Type ResolveWmType()
        {
            return typeof(RL_Windows.WindowManager);
        }

        public static Component FindWmInstance(Type wmType = null)
        {
            if (IsLiveWm(_wm))
                return _wm;
            _wm = null;

            wmType = wmType ?? ResolveWmType();
            if (wmType == null)
                return null;
            try
            {
                // Prefer Instance property when present. Resolve the private getter once.
                if (!_instPropResolved)
                {
                    _instPropResolved = true;
                    _instProp = QuietAccess.DeclaredProperty(typeof(RL_Windows.WindowManager), "Instance");
                }
                PropertyInfo instProp = _instProp;
                if (instProp != null && instProp.CanRead && instProp.GetGetMethod(true) != null
                    && instProp.GetGetMethod(true).IsStatic)
                {
                    object v = instProp.GetValue(null, null);
                    var c = v as Component;
                    if (c != null && !c.Equals(null))
                    {
                        _wm = c;
                        return c;
                    }
                }
            }
            catch
            {
                // fall through
            }

            try
            {
                UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(wmType);
                Component best = null;
                for (int i = 0; i < all.Length; i++)
                {
                    var c = all[i] as Component;
                    if (c == null || c.Equals(null) || c.gameObject == null)
                        continue;
                    if (!c.gameObject.scene.IsValid())
                        continue;
                    best = c;
                    if (c.gameObject.activeInHierarchy)
                    {
                        _wm = c;
                        return c;
                    }
                }
                _wm = best;
                return best;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsLiveWm(Component c)
        {
            if (c == null || c.Equals(null))
                return false;
            try
            {
                return c.gameObject != null && c.gameObject.scene.IsValid();
            }
            catch
            {
                return false;
            }
        }
    }
}
