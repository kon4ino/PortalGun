using System;

namespace PortalGun.Portals
{
    internal static class PortalSync
    {
        public static event Action<PortalRecord> LocalPlaced;
        public static event Action<bool> LocalRemoved;
        public static event Action LocalCleared;
        public static event Action HostSettingsChanged;

        internal static void RaisePlaced(PortalRecord record) => LocalPlaced?.Invoke(record);
        internal static void RaiseRemoved(bool blue) => LocalRemoved?.Invoke(blue);
        internal static void RaiseCleared() => LocalCleared?.Invoke();
        internal static void RaiseHostSettingsChanged() => HostSettingsChanged?.Invoke();
    }
}
