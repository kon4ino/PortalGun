using Newtonsoft.Json;
using UnityEngine;

namespace PortalGun.Portals
{
    public class PortalRecord
    {
        public const string LocalOwner = "local";

        public string Owner = LocalOwner;
        public bool Blue;
        public string Scene;
        public float X, Y;
        public float NX, NY;
        public string EntryGate;

        [JsonIgnore] public Vector2 Center => new(X, Y);
        [JsonIgnore] public Vector2 Normal => new(NX, NY);
        [JsonIgnore] public bool IsLocal => Owner == LocalOwner;

        public static PortalRecord Create(bool blue, string scene, Vector2 center, Vector2 normal, string entryGate) => new()
        {
            Blue = blue,
            Scene = scene,
            X = center.x,
            Y = center.y,
            NX = normal.x,
            NY = normal.y,
            EntryGate = entryGate
        };
    }
}