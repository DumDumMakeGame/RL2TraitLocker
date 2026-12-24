using System;
using UnityEngine;

namespace TraitLocker
{
    /// <summary>Ordinal name search shared by shop canvas and picker shell lookups.</summary>
    internal static class UnityUiUtil
    {
        internal static Transform FindNamed(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name))
                return null;
            if (string.Equals(root.name, name, StringComparison.Ordinal))
                return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && string.Equals(all[i].name, name, StringComparison.Ordinal))
                    return all[i];
            }
            return null;
        }
    }
}
