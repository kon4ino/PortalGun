using System;
using UnityEngine;

namespace PortalGun.Portals
{
    internal static class PortalColors
    {
        public static readonly Color DefaultBlue = new(0.27f, 0.6f, 1f);
        public static readonly Color DefaultOrange = new(1f, 0.55f, 0.1f);

        private static Func<string, bool, Color> provider;

        public static event Action Changed;

        public static Color For(string owner, bool blue) =>
            provider != null ? provider(owner, blue) : (blue ? DefaultBlue : DefaultOrange);

        public static Color Local(bool blue) => For(PortalRecord.LocalOwner, blue);

        public static void SetProvider(Func<string, bool, Color> newProvider)
        {
            provider = newProvider;
            Changed?.Invoke();
        }
    }
}
