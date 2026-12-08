using PortalGun.Audio;
using PortalGun.Travel;
using PortalGun.Utils;
using UnityEngine;
using UnityEngine.Rendering;

namespace PortalGun.Portals
{
    internal sealed class Portal : MonoBehaviour
    {
        public const float Length = 1.7f;
        private const float SurfaceOffset = 0.042f;
        private const float OpenTime = 0.15f;
        private const int SortingOrder = 50;

        private const float PixelsPerUnit = 100f;
        private const float RingWidthPx = 203f;
        private const float RingWorldWidth = 1.37f;

        private const int RimFrameCount = 16;
        private const float RimFps = 12f;

        private const float SwirlSquash = 0.147f;
        private const float BackSpeed = 60f;
        private const float FrontSpeed = 108f;
        private const float OpenSpinBoost = 3f;

        private const float AmbientVolume = 0.22f;
        private const float AmbientDistance = 12f;

        private const int BurstCount = 18;
        private const float BurstSpeed = 1.2f;
        private const float BurstLifetime = 0.66f;
        private const float BurstSize = 0.1f;
        private const float RimHalfWidth = 0.8f;
        private const float RimHalfDepth = 0.28f;
        private const int ParticleOrder = 4;

        private static Sprite[] rimFrames, glowFrames;
        private static Sprite swirlBackSprite, swirlFrontSprite;
        private static Material particleMaterial;

        public Vector2 Center { get; private set; }
        public Vector2 Normal { get; private set; }
        public string Owner { get; private set; }
        public bool Blue { get; private set; }

        private SpriteRenderer rim, glow, swirlBack, swirlFront;
        private ParticleSystem particles;
        private Color color;
        private float baseScale;
        private float age;
        private float phase;
        private float spinDirection;
        private float spinBack, spinFront;

        public static Portal Create(Vector2 point, Vector2 normal, string owner, bool blue)
        {
            LoadSprites();

            var go = new GameObject("PortalGun Portal");
            var portal = go.AddComponent<Portal>();
            portal.Center = point;
            portal.Normal = normal;
            portal.Owner = owner;
            portal.Blue = blue;
            portal.color = PortalColors.For(owner, blue);

            HeroController hero = HeroController.instance;
            Vector2 position = point + normal * SurfaceOffset;
            go.transform.position = new Vector3(position.x, position.y, hero.transform.position.z + 0.01f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, PortalMath.AngleOf(normal) - 90f);

            var group = go.AddComponent<SortingGroup>();
            MeshRenderer heroRenderer = hero.GetComponent<MeshRenderer>();
            if (heroRenderer != null)
                group.sortingLayerID = heroRenderer.sortingLayerID;
            group.sortingOrder = SortingOrder;

            var swirlRoot = new GameObject("SwirlRoot");
            swirlRoot.transform.SetParent(go.transform, false);
            swirlRoot.transform.localScale = new Vector3(1f, SwirlSquash, 1f);

            portal.glow = AddLayer("Glow", go.transform, glowFrames[0], 0);
            portal.swirlBack = AddLayer("SwirlBack", swirlRoot.transform, swirlBackSprite, 1);
            portal.swirlFront = AddLayer("SwirlFront", swirlRoot.transform, swirlFrontSprite, 2);
            portal.rim = AddLayer("Rim", go.transform, rimFrames[0], 3);

            bool mirrored = !blue;
            portal.rim.flipX = portal.glow.flipX = portal.swirlBack.flipX = portal.swirlFront.flipX = mirrored;
            portal.spinDirection = mirrored ? 1f : -1f;
            portal.phase = Random.value * 10f;

            SoundManager.CreateLoop(go, "portal_ambient", AmbientVolume, true, AmbientDistance);
            portal.CreateParticles();

            portal.baseScale = RingWorldWidth / (RingWidthPx / PixelsPerUnit);
            portal.Animate();
            return portal;
        }

        public void Burst()
        {
            if (particles == null)
                return;

            Vector2 tangent = PortalMath.Tangent(Normal);
            Vector2 origin = Center + Normal * SurfaceOffset;
            Color particleColor = Color.Lerp(color, Color.white, 0.3f);

            for (int i = 0; i < BurstCount; i++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float x = Mathf.Cos(angle);
                float y = Mathf.Sin(angle);
                Vector2 position = origin + tangent * (x * RimHalfWidth) + Normal * (y * RimHalfDepth);
                Vector2 direction = Normal * (0.5f + Random.value) + tangent * (x * 0.8f) + Random.insideUnitCircle * 0.3f;

                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(position.x, position.y, transform.position.z),
                    velocity = direction.normalized * BurstSpeed * Random.Range(0.6f, 1.3f),
                    startLifetime = BurstLifetime * Random.Range(0.7f, 1.3f),
                    startSize = BurstSize * Random.Range(0.6f, 1.4f),
                    startColor = particleColor,
                    applyShapeToPosition = false
                }, 1);
            }
        }

        private void CreateParticles()
        {
            var go = new GameObject("Particles");
            go.transform.SetParent(transform, false);
            particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.gravityModifier = 0f;
            main.maxParticles = 128;

            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            fade.color = gradient;

            var shrink = particles.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var drag = particles.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0f;
            drag.dampen = 0.06f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = ParticleMaterial();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.12f;
            renderer.lengthScale = 1.5f;
            renderer.sortingOrder = ParticleOrder;

            particles.Play();
        }

        private static Material ParticleMaterial()
        {
            if (particleMaterial != null)
                return particleMaterial;

            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 middle = new(size / 2f, size / 2f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), middle) / (size / 2f);
                    float alpha = Mathf.Clamp01(1f - distance);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
                }
            }
            texture.Apply();

            particleMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
            return particleMaterial;
        }

        public void RefreshColor() => color = PortalColors.For(Owner, Blue);

        private static void LoadSprites()
        {
            if (rimFrames != null && swirlBackSprite != null && swirlFrontSprite != null)
                return;

            Vector2 pivot = new(0.5f, 0.5f);
            rimFrames = new Sprite[RimFrameCount];
            glowFrames = new Sprite[RimFrameCount];
            for (int i = 0; i < RimFrameCount; i++)
            {
                rimFrames[i] = ResourceLoader.LoadSprite($"portalrim_{i:00}.png", pivot, PixelsPerUnit);
                glowFrames[i] = ResourceLoader.LoadSprite($"portalglow_{i:00}.png", pivot, PixelsPerUnit);
            }
            swirlBackSprite = ResourceLoader.LoadSprite("portalswirl_back.png", pivot, PixelsPerUnit);
            swirlFrontSprite = ResourceLoader.LoadSprite("portalswirl_front.png", pivot, PixelsPerUnit);
        }

        private static SpriteRenderer AddLayer(string name, Transform parent, Sprite sprite, int order)
        {
            var layer = new GameObject(name);
            layer.transform.SetParent(parent, false);

            var renderer = layer.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void Update()
        {
            age += Time.deltaTime;
            Animate();
        }

        private void Animate()
        {
            float open = Mathf.SmoothStep(0f, 1f, age / OpenTime);
            transform.localScale = new Vector3(baseScale * open, baseScale, 1f);

            int frame = (int)((Time.time + phase) * RimFps) % RimFrameCount;
            rim.sprite = rimFrames[frame];
            glow.sprite = glowFrames[frame];

            float boost = 1f + OpenSpinBoost * (1f - open);
            spinBack += Time.deltaTime * BackSpeed * boost * spinDirection;
            spinFront += Time.deltaTime * FrontSpeed * boost * spinDirection;
            swirlBack.transform.localRotation = Quaternion.Euler(0f, 0f, spinBack);
            swirlFront.transform.localRotation = Quaternion.Euler(0f, 0f, spinFront);

            float fade = HeroTeleporter.Immune ? 0.33f : 1f;
            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 4f);

            rim.color = Tint(0.05f, fade);
            swirlBack.color = Tint(0.1f, fade);
            swirlFront.color = Tint(0.35f, open * fade);
            glow.color = Tint(0f, pulse * fade);
        }

        private Color Tint(float whiteness, float alpha)
        {
            Color tinted = Color.Lerp(color, Color.white, whiteness);
            tinted.a = alpha;
            return tinted;
        }
    }
}