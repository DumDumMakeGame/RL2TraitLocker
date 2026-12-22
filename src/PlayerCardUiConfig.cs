using System;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>
    /// 1.0.78+: All PlayerCard layout knobs hardcoded — no TraitLocker.playercard.json.
    /// 1.0.83: EnsureLifecycleRunner (was misnamed EnsureLivePoller); JSON diag stubs removed.
    /// Values: preLinePad=10, postLinePad=5, textRightMargin=150, textLeftInset=10,
    /// pickRightInset=28, scrollbarWidth=23, centerIcon=on, centerTitleDesc=mid-on.
    /// Divider color hardcoded in UiModExperiments (0.57, 0.48, 0.37, 0.85).
    /// Slim lifecycle runner on ScrollRectContainer + DDOL for PICK tpl warm + layout reopen gate.
    /// </summary>
    internal static class PlayerCardUiConfig
    {
        public const string LogTag = "[PLAYERCARD][CFG]";

        /// <summary>Product hardcode: PlayerCard RightPage Scrollbar width in px (1.0.74).</summary>
        public const float HardcodedScrollbarWidth = 23f;

        /// <summary>Product hardcode: PICK inset from row right edge in px (1.0.76; approved 28).</summary>
        public const float HardcodedPickRightInset = 28f;

        /// <summary>Product hardcode: vertically center Icon root (1.0.77; locked on).</summary>
        public const bool HardcodedCenterIcon = true;

        /// <summary>Product hardcode: vertically mid-center title+desc block (1.0.77; locked mid-on).</summary>
        public const bool HardcodedCenterTitleDesc = true;

        /// <summary>Product hardcode: EmptyLE preferredHeight above the Division Line (1.0.78; locked 10).</summary>
        public const float HardcodedPreLinePad = 10f;

        /// <summary>Product hardcode: EmptyLE preferredHeight below the Division Line (1.0.78; locked 5).</summary>
        public const float HardcodedPostLinePad = 5f;

        /// <summary>Product hardcode: wrap = leftW - margin - leftInset (1.0.78; locked 150).</summary>
        public const float HardcodedTextRightMargin = 150f;

        /// <summary>Product hardcode: nudge title/desc right of icons (1.0.78; locked 10).</summary>
        public const float HardcodedTextLeftInset = 10f;

        public static float PreLinePad => HardcodedPreLinePad;
        public static float PostLinePad => HardcodedPostLinePad;
        public static float TextRightMargin => HardcodedTextRightMargin;
        public static float TextLeftInset => HardcodedTextLeftInset;
        public static bool CenterIcon => HardcodedCenterIcon;
        public static bool CenterTitleDesc => HardcodedCenterTitleDesc;

        /// <summary>
        /// Static generation (always 1). Kept so ApplyPlayerCardLayout skip predicate
        /// that syncs against gen still works; values never change at runtime.
        /// </summary>
        public static int ConfigGeneration => 1;

        private static PlayerCardLifecycleRunner _ddolRunner;

        public static float ResolveMaxTextWidth(float leftW)
        {
            return Mathf.Max(40f, leftW - TextRightMargin - TextLeftInset);
        }

        public static void Init()
        {
            try
            {
                // TL-628: leftover hardcoded PlayerCard config dump removed.
                // Start DDOL runner early so PICK tpl warm can retry before first PlayerCard
                // (only warms when WindowManager + Buy are findable — not Town alone).
                EnsureLifecycleRunner(null);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} Init FAIL {ex.Message}");
            }
        }

        /// <summary>
        /// Attach lifecycle runner to PlayerCard ScrollRectContainer + DDOL backup
        /// (Plugin.Update can stop after boot scene). Used for PICK tpl warm + OnEnable
        /// layout gate — not JSON hot-reload.
        /// </summary>
        public static void EnsureLifecycleRunner(Transform container)
        {
            try
            {
                if (container != null && container.gameObject != null)
                {
                    var existing = container.gameObject.GetComponent<PlayerCardLifecycleRunner>();
                    if (existing == null)
                    {
                        existing = container.gameObject.AddComponent<PlayerCardLifecycleRunner>();
                        existing.IsContainerRunner = true;
                    }
                }

                if (_ddolRunner == null || _ddolRunner.Equals(null))
                {
                    var go = new GameObject("TraitLocker_PlayerCardLifecycleRunner");
                    go.hideFlags = HideFlags.HideAndDontSave;
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _ddolRunner = go.AddComponent<PlayerCardLifecycleRunner>();
                    _ddolRunner.IsContainerRunner = false;
                    Plugin.Log?.LogInfo(
                        $"{LogTag} created DDOL TraitLocker_PlayerCardLifecycleRunner (PICK warm)");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{LogTag} EnsureLifecycleRunner FAIL {ex.Message}");
            }
        }

        public static void Shutdown()
        {
            // No watcher / file handles to dispose.
        }
    }

    /// <summary>
    /// Lifecycle runner on PlayerCard ScrollRectContainer + DDOL backup.
    /// PICK tpl warm retry + ApplyPlayerCardLayout OnEnable gate — not a config poller.
    /// </summary>
    internal sealed class PlayerCardLifecycleRunner : MonoBehaviour
    {
        public bool IsContainerRunner;
        private int _postEnableFrames;
        private float _nextPickWarmAt;
        private int _pickWarmTriesLeft = 90;

        private void OnEnable()
        {
            if (!IsContainerRunner)
                return;
            try
            {
                Patches.UiModExperiments.TryWarmPickTemplateIfReady("LifecycleRunner.OnEnable");
                Patches.UiModExperiments.ApplyPlayerCardLayout("PlayerCard.OnEnable");
                _postEnableFrames = 2;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"{PlayerCardUiConfig.LogTag} OnEnable FAIL {ex.Message}");
            }
        }

        private void Update()
        {
            try
            {
                if (IsContainerRunner && _postEnableFrames > 0)
                {
                    _postEnableFrames--;
                    if (_postEnableFrames == 0)
                        Patches.UiModExperiments.ApplyPlayerCardLayout("PlayerCard.OnEnablePost");
                }

                if (!IsContainerRunner)
                {
                    // Retry PICK tpl warm until WindowManager + Buy button exist.
                    if (_pickWarmTriesLeft > 0 && Time.unscaledTime >= _nextPickWarmAt)
                    {
                        _nextPickWarmAt = Time.unscaledTime + 0.5f;
                        _pickWarmTriesLeft--;
                        Patches.UiModExperiments.TryWarmPickTemplateIfReady("LifecycleRunner.DDOL");
                    }
                }
            }
            catch
            {
                // ignore per-frame exceptions
            }
        }
    }
}
