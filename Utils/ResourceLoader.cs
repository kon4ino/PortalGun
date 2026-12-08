using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace PortalGun.Utils
{
    internal static class ResourceLoader
    {
        private static readonly Assembly ModAssembly = Assembly.GetExecutingAssembly();

        #region ОБЩЕЕ
        public static byte[] LoadBytes(string fileName)
        {
            string resourceName = ModAssembly.GetManifestResourceNames().FirstOrDefault(name => name.EndsWith("." + fileName));
            if (resourceName == null)
            {
                PortalGunMod.LogInfo($"Resource not found: {fileName}");
                return null;
            }

            using Stream stream = ModAssembly.GetManifestResourceStream(resourceName);
            byte[] data = new byte[stream.Length];
            stream.Read(data, 0, data.Length);
            return data;
        }

        public static IEnumerable<string> FindAll(string extension)
        {
            foreach (string resourceName in ModAssembly.GetManifestResourceNames())
            {
                if (!resourceName.EndsWith(extension))
                    continue;

                string withoutExtension = resourceName.Substring(0, resourceName.Length - extension.Length);
                string fileName = withoutExtension.Substring(withoutExtension.LastIndexOf('.') + 1);
                yield return fileName + extension;
            }
        }
        #endregion ОБЩЕЕ

        #region СПРАЙТЫ
        public static Sprite LoadSprite(string fileName, Vector2 pivot, float pixelsPerUnit)
        {
            byte[] data = LoadBytes(fileName);
            if (data == null)
                return null;

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(data);
            texture.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot, pixelsPerUnit);
        }
        #endregion СПРАЙТЫ

        #region ЗВУКИ
        public static AudioClip LoadAudio(string fileName)
        {
            byte[] data = LoadBytes(fileName);
            return data == null ? null : WavLoader.FromBytes(data, Path.GetFileNameWithoutExtension(fileName));
        }
        #endregion ЗВУКИ
    }
}