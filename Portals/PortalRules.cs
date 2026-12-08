namespace PortalGun.Portals
{
    internal static class PortalRules
    {
        public static bool PrivatePortals;

        public static bool CanUse(string owner) => !PrivatePortals || owner == PortalRecord.LocalOwner;
    }
}
