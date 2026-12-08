using UnityEngine;

namespace PortalGun.Gun
{
    internal sealed class ShotBeam : MonoBehaviour
    {
        #region НАСТРОЙКИ ВИДА
        private const float FadeIn = 0.04f;
        private const float Hold = 0.05f;
        private const float FadeOut = 0.22f;
        private const float GlowWidth = 0.22f;
        private const float CoreWidth = 0.07f;
        private const float GlowAlpha = 0.45f;
        private const float LineZ = -0.1f;
        #endregion НАСТРОЙКИ ВИДА

        private static Material material;

        private LineRenderer glow;
        private LineRenderer core;
        private Color color;
        private float age;
        private bool followMuzzle;

        public static void Spawn(Transform parent, Vector2 from, Vector2 to, Color color, bool followMuzzle = true)
        {
            var go = new GameObject("PortalGun ShotBeam");
            go.transform.SetParent(parent, false);

            var beam = go.AddComponent<ShotBeam>();
            beam.color = color;
            beam.followMuzzle = followMuzzle;
            beam.glow = beam.CreateLine("Glow", from, to, 100);
            beam.core = beam.CreateLine("Core", from, to, 101);
            beam.ApplyIntensity(0f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= FadeIn + Hold + FadeOut)
            {
                Destroy(gameObject);
                return;
            }
            ApplyIntensity(Intensity(age));
        }

        private void LateUpdate()
        {
            if (!followMuzzle)
                return;

            Vector3 start = new(GunHandler.Muzzle.x, GunHandler.Muzzle.y, LineZ);
            glow.SetPosition(0, start);
            core.SetPosition(0, start);
        }

        private static float Intensity(float age)
        {
            if (age < FadeIn)
                return Mathf.SmoothStep(0f, 1f, age / FadeIn);
            if (age < FadeIn + Hold)
                return 1f;
            return Mathf.SmoothStep(1f, 0f, (age - FadeIn - Hold) / FadeOut);
        }

        private void ApplyIntensity(float intensity)
        {
            float widthScale = Mathf.Lerp(0.5f, 1f, intensity);

            Color glowColor = color;
            glowColor.a = GlowAlpha * intensity;
            glow.startColor = glow.endColor = glowColor;
            glow.startWidth = glow.endWidth = GlowWidth * widthScale;

            Color coreColor = Color.Lerp(color, Color.white, 0.6f);
            coreColor.a = intensity;
            core.startColor = core.endColor = coreColor;
            core.startWidth = core.endWidth = CoreWidth * widthScale;
        }

        private LineRenderer CreateLine(string name, Vector2 from, Vector2 to, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);

            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(from.x, from.y, LineZ));
            line.SetPosition(1, new Vector3(to.x, to.y, LineZ));
            line.numCapVertices = 4;
            line.material = material ??= new Material(Shader.Find("Sprites/Default"));
            line.sortingOrder = order;
            return line;
        }
    }
}