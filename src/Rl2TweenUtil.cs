using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>
    /// Shared RL2 <c>TweenManager.TweenTo_UnscaledTime</c> reflection helper
    /// (TL-404/409/410/419/434/465). Prefer <c>Ease.Quad.EaseInOut</c> bound as real
    /// <c>EaseDelegate</c> via <c>Delegate.CreateDelegate(easeDelegateType, mi)</c>
    /// — not <c>Func&lt;,,,,,&gt;</c> (121.2 miss). Instant fallback is caller's job
    /// when this returns false; see <see cref="LastMissReason"/>.
    /// TL-465: cache TweenManager/ease/stop reflection; stop via returned Tween handle
    /// (<c>StopTweenWithConditionChecks</c>) like native <c>m_scrollTween</c>; skip
    /// second Stop on create when caller just stopped. Stop never writes bar.
    /// </summary>
    internal static class Rl2TweenUtil
    {
        /// <summary>Last miss tag: <c>TweenManager|Quad</c>, <c>EaseDelegate</c>, <c>Instance</c>, …</summary>
        public static string LastMissReason { get; private set; } = "";

        private static bool _resolveTried;
        private static bool _resolveOk;
        private static Type _tmType;
        private static Type _easeType;
        private static Type _tweenType;
        private static PropertyInfo _instProp;
        private static MethodInfo _tweenToMi;
        private static MethodInfo _easeInOutMi;
        private static MethodInfo _stopContainingStrBool;
        private static MethodInfo _stopContainingStr;
        private static MethodInfo _stopTweenWithChecks;
        private static Delegate _easeDelCached;
        private static PropertyInfo _tweenIdProp;
        private static PropertyInfo _tweenNameProp;

        /// <summary>
        /// TL-594: resolve TweenManager, Tween, Ease, and the tween stop methods.
        /// Does not read TweenManager.Instance and does not start or stop a tween.
        /// </summary>
        public static bool ResolveTypesOnly()
        {
            return EnsureResolved();
        }

        private static bool EnsureResolved()
        {
            if (_resolveTried)
                return _resolveOk;
            _resolveTried = true;
            _resolveOk = false;
            try
            {
                _tmType = AccessTools.TypeByName("TweenManager");
                _easeType = ResolveQuadEaseType();
                _tweenType = AccessTools.TypeByName("Tween");
                if (_tmType == null || _easeType == null)
                    return false;

                _instProp = AccessTools.Property(_tmType, "Instance");
                _tweenToMi = AccessTools.Method(_tmType, "TweenTo_UnscaledTime");
                _easeInOutMi = AccessTools.Method(_easeType, "EaseInOut");
                // TL-600: this game has StopAllTweensContaining(string, bool) and no (string)
                // overload. QuietAccess typed lookup avoids the HarmonyX miss on Town preload.
                // Name-only QuietAccess does not fit: TweenManager has three overloads.
                _stopContainingStrBool = QuietAccess.DeclaredMethod(
                    _tmType,
                    "StopAllTweensContaining",
                    new[] { typeof(string), typeof(bool) });
                _stopContainingStr = QuietAccess.DeclaredMethod(
                    _tmType, "StopAllTweensContaining", new[] { typeof(string) });

                if (_tweenType != null)
                {
                    _stopTweenWithChecks = AccessTools.Method(
                        _tweenType,
                        "StopTweenWithConditionChecks",
                        new[] { typeof(bool), typeof(object), typeof(string) })
                        ?? AccessTools.Method(_tweenType, "StopTweenWithConditionChecks");
                    _tweenIdProp = AccessTools.Property(_tweenType, "ID");
                    _tweenNameProp = AccessTools.Property(_tweenType, "TweenedObjectName");
                }

                if (_easeInOutMi != null)
                {
                    string easeMiss;
                    _easeDelCached = CreateEaseDelegate(_easeInOutMi, out easeMiss);
                }

                _resolveOk = _instProp != null && _tweenToMi != null && _easeInOutMi != null
                    && _easeDelCached != null;
                return _resolveOk;
            }
            catch
            {
                _resolveOk = false;
                return false;
            }
        }

        private static object GetTweenManagerInstance()
        {
            if (!EnsureResolved() || _instProp == null)
                return null;
            try { return _instProp.GetValue(null, null); }
            catch { return null; }
        }

        /// <summary>
        /// Start unscaled property tween. <paramref name="propertyPairs"/> is flat
        /// name/value pairs (e.g. <c>"alpha", 1f, "anchoredPosition.x", 0f</c>).
        /// End values must be float-compatible (Tween casts to float; use dotted
        /// struct fields for Vector2/Color components).
        /// </summary>
        /// <param name="skipContainingStop">
        /// TL-465: when true, do not call <see cref="TryStopContaining"/> — caller just
        /// stopped the prior handle (or there is none). Avoids a second pool scan.
        /// </param>
        /// <param name="tweenHandle">Returned Tween object when Invoke succeeds.</param>
        /// <returns>true if TweenManager accepted the tween; false → instant fallback.</returns>
        public static bool TryTweenToUnscaled(
            object target,
            float duration,
            string tweenId,
            out object tweenHandle,
            bool skipContainingStop,
            params object[] propertyPairs)
        {
            tweenHandle = null;
            LastMissReason = "";
            if (target == null || propertyPairs == null || propertyPairs.Length < 2)
            {
                LastMissReason = "args";
                return false;
            }
            if (propertyPairs.Length % 2 != 0)
            {
                LastMissReason = "args";
                return false;
            }
            try
            {
                if (!EnsureResolved())
                {
                    LastMissReason = "TweenManager|Quad";
                    return false;
                }

                object inst = GetTweenManagerInstance();
                if (inst == null)
                {
                    LastMissReason = "Instance";
                    return false;
                }

                if (!skipContainingStop && !string.IsNullOrEmpty(tweenId))
                    TryStopContaining(tweenId, runEndHandlers: false);

                Delegate easeDel = _easeDelCached;
                if (easeDel == null)
                {
                    string easeMiss;
                    easeDel = CreateEaseDelegate(_easeInOutMi, out easeMiss);
                    if (easeDel == null)
                    {
                        LastMissReason = string.IsNullOrEmpty(easeMiss) ? "EaseDelegate" : easeMiss;
                        return false;
                    }
                    _easeDelCached = easeDel;
                }

                object[] args = BuildTweenArgs(_tweenToMi, target, duration, easeDel, propertyPairs);
                object tweenObj = _tweenToMi.Invoke(inst, args);
                tweenHandle = tweenObj;
                if (tweenObj != null && !string.IsNullOrEmpty(tweenId))
                {
                    try
                    {
                        if (_tweenIdProp != null && _tweenIdProp.CanWrite)
                            _tweenIdProp.SetValue(tweenObj, tweenId, null);
                        else if (_tweenNameProp != null && _tweenNameProp.CanWrite)
                            _tweenNameProp.SetValue(tweenObj, tweenId, null);
                    }
                    catch
                    {
                        // optional id tag
                    }
                }

                if (tweenObj == null)
                {
                    LastMissReason = "TweenNull";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                string msg = ex.Message ?? "";
                if (msg.IndexOf("EaseDelegate", StringComparison.OrdinalIgnoreCase) >= 0
                    || (ex.InnerException != null
                        && (ex.InnerException.Message ?? "").IndexOf(
                            "EaseDelegate", StringComparison.OrdinalIgnoreCase) >= 0))
                    LastMissReason = "EaseDelegate";
                else if (string.IsNullOrEmpty(LastMissReason))
                    LastMissReason = "ex:" + ex.GetType().Name;
                Plugin.Log?.LogWarning(
                    $"[RL2TWEEN] TweenTo FAIL id={tweenId ?? "?"} miss={LastMissReason} " +
                    $"ex={ex.GetType().Name}:{ex.Message}");
                return false;
            }
        }

        /// <summary>Compatibility overload — stops containing id before create (pre-TL-465).</summary>
        public static bool TryTweenToUnscaled(
            object target,
            float duration,
            string tweenId,
            params object[] propertyPairs)
        {
            object _;
            return TryTweenToUnscaled(
                target, duration, tweenId, out _, skipContainingStop: false, propertyPairs);
        }

        /// <summary>
        /// TL-465: stop one Tween handle via native
        /// <c>StopTweenWithConditionChecks(runEnd, tweenedObj, id)</c>. Does not write bar.
        /// Returns true if a stop method was invoked.
        /// </summary>
        public static bool TryStopTweenHandle(
            object tweenHandle,
            object tweenedObj,
            string tweenId,
            bool runEndHandlers)
        {
            if (tweenHandle == null)
                return false;
            try
            {
                EnsureResolved();
                if (_stopTweenWithChecks != null)
                {
                    ParameterInfo[] ps = _stopTweenWithChecks.GetParameters();
                    object[] args;
                    if (ps.Length >= 3)
                    {
                        args = new object[ps.Length];
                        args[0] = runEndHandlers;
                        args[1] = tweenedObj;
                        args[2] = tweenId ?? "";
                        for (int i = 3; i < ps.Length; i++)
                            args[i] = ps[i].ParameterType.IsValueType
                                ? Activator.CreateInstance(ps[i].ParameterType)
                                : null;
                    }
                    else if (ps.Length == 1 && ps[0].ParameterType == typeof(bool))
                        args = new object[] { runEndHandlers };
                    else
                        args = new object[] { runEndHandlers, tweenedObj, tweenId ?? "" };

                    _stopTweenWithChecks.Invoke(tweenHandle, args);
                    return true;
                }

                // Fallback: Stop / EndTween-style instance methods.
                MethodInfo stop = AccessTools.Method(tweenHandle.GetType(), "Stop");
                if (stop != null)
                {
                    ParameterInfo[] ps = stop.GetParameters();
                    if (ps.Length == 0)
                        stop.Invoke(tweenHandle, null);
                    else if (ps.Length == 1 && ps[0].ParameterType == typeof(bool))
                        stop.Invoke(tweenHandle, new object[] { runEndHandlers });
                    else
                        return false;
                    return true;
                }
            }
            catch
            {
                // optional
            }
            return false;
        }

        public static void TryStopContaining(string tweenId, bool runEndHandlers)
        {
            if (string.IsNullOrEmpty(tweenId))
                return;
            try
            {
                EnsureResolved();
                object inst = GetTweenManagerInstance();
                if (inst == null)
                    return;

                if (_stopContainingStrBool != null)
                {
                    _stopContainingStrBool.Invoke(inst, new object[] { tweenId, runEndHandlers });
                    return;
                }

                if (_stopContainingStr != null)
                    _stopContainingStr.Invoke(inst, new object[] { tweenId });
            }
            catch
            {
                // optional
            }
        }

        /// <summary>TL-419: resolve Ease.Quad / TweenRL.Quad for EaseInOut.</summary>
        public static Type ResolveQuadEaseType()
        {
            if (_easeType != null)
                return _easeType;
            Type ease = AccessTools.TypeByName("Ease");
            if (ease != null)
            {
                Type nested = ease.GetNestedType("Quad", BindingFlags.Public | BindingFlags.NonPublic);
                if (nested != null)
                    return nested;
            }

            return AccessTools.TypeByName("Ease+Quad")
                ?? AccessTools.TypeByName("TweenRL.Quad")
                ?? AccessTools.TypeByName("Quad");
        }

        /// <summary>
        /// TL-419: bind Quad.EaseInOut as the game's <c>EaseDelegate</c> type —
        /// never <c>Func&lt;float,float,float,float,float&gt;</c> (ArgumentException at Invoke).
        /// </summary>
        public static Delegate CreateEaseDelegate(MethodInfo easeMi, out string missReason)
        {
            missReason = "EaseDelegate";
            if (easeMi == null)
                return null;
            try
            {
                Type easeDelType = AccessTools.TypeByName("EaseDelegate");
                if (easeDelType == null || !typeof(Delegate).IsAssignableFrom(easeDelType))
                    return null;
                Delegate d = Delegate.CreateDelegate(easeDelType, easeMi);
                if (d != null)
                {
                    missReason = "";
                    return d;
                }
            }
            catch
            {
                // fall through
            }
            return null;
        }

        private static object[] BuildTweenArgs(
            MethodInfo tweenTo,
            object target,
            float dur,
            Delegate easeDel,
            object[] propertyPairs)
        {
            ParameterInfo[] ps = tweenTo.GetParameters();
            var args = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                Type pt = ps[i].ParameterType;
                if (i == 0 && (pt == typeof(object) || typeof(UnityEngine.Object).IsAssignableFrom(pt)))
                    args[i] = target;
                else if (pt == typeof(float) || pt == typeof(double))
                    args[i] = dur;
                else if (typeof(Delegate).IsAssignableFrom(pt))
                    args[i] = easeDel;
                else if (pt == typeof(object[]) || pt.IsArray)
                    args[i] = propertyPairs;
                else if (pt == typeof(string))
                    args[i] = propertyPairs.Length > 0 ? propertyPairs[0] : "value";
                else if (typeof(UnityEngine.Object).IsAssignableFrom(pt) || pt == typeof(object))
                    args[i] = target;
                else
                    args[i] = pt.IsValueType ? Activator.CreateInstance(pt) : null;
            }
            return args;
        }
    }
}
