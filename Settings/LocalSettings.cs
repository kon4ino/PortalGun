using System.Collections.Generic;
using Newtonsoft.Json;
using PortalGun.Portals;

namespace PortalGun.Settings
{
    public class LocalSettings
    {
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public List<PortalRecord> Portals = new();
    }
}