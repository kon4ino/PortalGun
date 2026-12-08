using PortalGun.Aim;
using PortalGun.Audio;
using PortalGun.Utils;
using UnityEngine;
using UnityEngine.Rendering;

namespace PortalGun.Gun
{
    internal sealed class GunHandler : MonoBehaviour
    {
        #region НАСТРОЙКИ ВИДА
        private const float PixelsPerUnit = 170f;
        private static readonly Vector2 Pivot = new(0.5f, 0.45f);
        private static readonly Vector2 MuzzleLocal = new(0.8f, 0.07f);
        private const float ColorChangeSpeed = 10f;

        private static readonly Vector2 HoldOffset = new(0.12f, -0.18f);
        private static readonly Vector2 DashHoldOffset = new(0.32f, -0.12f);
        private static readonly Vector2 DiveHoldOffset = new(0.12f, -0.08f);
        #endregion НАСТРОЙКИ ВИДА

        #region НАСТРОЙКИ АНИМАЦИИ
        private const float TurnTime = 0.05f;

        private const float BobFrequency = 11f;
        private const float BobHeight = 0.035f;
        private const float BobTilt = 2.5f;
        private const float BobBlendSpeed = 8f;

        private static readonly Vector2 SwayPerSpeed = new(0.004f, 0.006f);
        private const float SwayMax = 0.13f;
        private const float SwayStiffness = 140f;
        private const float SwayDamping = 10f;

        private const float RecoilDistance = 0.12f;
        private const float RecoilAngle = 6f;
        private const float RecoilRecovery = 18f;

        private const float IdleFrequency = 2.2f;
        private const float IdleHeight = 0.012f;
        private const float IdleTilt = 0.6f;
        private const float IdleBlendSpeed = 2f;

        private const float DashTurnTime = 0.1f;
        private const float DashReleaseAngle = 10f;
        private const float FlutterAngle = 2.2f;
        private const float FlutterSpeed = 26f;

        private const float DiveFlipTime = 0.06f;

        private const float DashDroopAngle = 7f;
        private const float DashDroopDrop = 0.03f;
        private const float DroopStiffness = 240f;
        private const float DroopDamping = 12f;

        private const float AirTiltPerSpeed = 0.45f;
        private const float AirTiltMax = 8f;
        private const float AirTiltStiffness = 120f;
        private const float AirTiltDamping = 13f;
        #endregion НАСТРОЙКИ АНИМАЦИИ

        public static Vector2 Muzzle { get; private set; }
        public static Color CoreColor = new(0.27f, 0.6f, 1f);
        private static float recoil;

        public static void Kick() => recoil = 1f;

        private GameObject gun;
        private SpriteRenderer bodyRenderer;
        private SpriteRenderer glowRenderer;
        private SpriteRenderer coreRenderer;
        private SortingGroup sortingGroup;
        private AudioSource gunHum;
        private Color currentColor;

        private Sprite normalBodySprite, dashBodySprite;
        private Sprite normalGlowSprite, dashGlowSprite;
        private Sprite normalCoreSprite, dashCoreSprite;

        private HeroController cachedHero;
        private MeshRenderer heroRenderer;
        private tk2dSpriteAnimator heroAnimator;
        private Rigidbody2D heroBody;

        private bool wasVisible;
        private bool isDashing;
        private bool isDiving;
        private bool dragPose;
        private bool dragFlip;

        private float displayAngle, angleVelocity;
        private float displaySide = 1f, sideVelocity;
        private Vector2 holdOffset = HoldOffset, holdVelocity;
        private float flipScale = 1f, flipVelocity;

        private float bobPhase, bobWeight;
        private float idleWeight;
        private Vector2 sway, swayVelocity;
        private float droop, droopVelocity;
        private float airTilt, airTiltVelocity;

        private Vector2 HeroVelocity => heroBody != null ? heroBody.velocity : Vector2.zero;

        #region СОЗДАНИЕ
        private void Awake()
        {
            gun = new GameObject("PortalGun Gun");
            gun.transform.SetParent(transform, false);

            normalBodySprite = LoadSprite("gunbody.png");
            normalGlowSprite = LoadSprite("gunglow.png");
            normalCoreSprite = LoadSprite("guncore.png");
            dashBodySprite = LoadSprite("gunbody_crystaldash.png") ?? normalBodySprite;
            dashGlowSprite = LoadSprite("gunglow_crystaldash.png") ?? normalGlowSprite;
            dashCoreSprite = LoadSprite("guncore_crystaldash.png") ?? normalCoreSprite;

            bodyRenderer = gun.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = normalBodySprite;
            glowRenderer = CreateChildLayer("Glow", normalGlowSprite);
            coreRenderer = CreateChildLayer("Core", normalCoreSprite);

            sortingGroup = gun.AddComponent<SortingGroup>();
            bodyRenderer.sortingOrder = 0;
            glowRenderer.sortingOrder = 1;
            coreRenderer.sortingOrder = 2;

            currentColor = CoreColor;
            gun.SetActive(false);
        }

        private static Sprite LoadSprite(string fileName) => ResourceLoader.LoadSprite(fileName, Pivot, PixelsPerUnit);

        private SpriteRenderer CreateChildLayer(string name, Sprite sprite)
        {
            var layer = new GameObject(name);
            layer.transform.SetParent(gun.transform, false);

            var renderer = layer.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            return renderer;
        }
        #endregion СОЗДАНИЕ

        #region ОБНОВЛЕНИЕ
        private void LateUpdate()
        {
            HeroController hero = HeroController.instance;
            bool visible = PortalGunMod.GS.ShowGun && AimHandler.HasHero && hero != null;

            if (visible)
            {
                SetupForHero(hero);
                visible = IsHeroVisible();
            }

            gun.SetActive(visible);
            if (!visible)
            {
                wasVisible = false;
                return;
            }

            bool dashing = hero.cState.superDashing;
            bool diving = hero.cState.spellQuake && !dashing;
            bool dashStarted = dashing && !isDashing;
            isDashing = dashing;
            isDiving = diving;

            float targetAngle, targetSide;
            if (dashing)
            {
                float dashDirection = DashDirection(hero);
                targetAngle = dashDirection > 0f ? 180f : 0f;
                targetSide = -dashDirection;
            }
            else
            {
                targetAngle = AimHandler.Degrees;
                targetSide = IsPointingLeft(hero, targetAngle) ? -1f : 1f;
            }

            if (!wasVisible)
            {
                ResetPose(targetAngle, targetSide);
                dashStarted = dashing;
                wasVisible = true;
            }

            UpdateDragPose(hero, targetAngle, dashing, dashStarted);
            UpdateTurn(targetAngle, targetSide, dragPose ? DashTurnTime : TurnTime);

            bool pointsLeft = dragPose ? dragFlip : IsDisplayPointingLeft(hero, targetAngle);
            float side = pointsLeft ? -1f : 1f;

            holdOffset = Vector2.SmoothDamp(holdOffset, CurrentHoldOffset(), ref holdVelocity, DashTurnTime);
            Vector2 position = AimHandler.Origin + new Vector2(holdOffset.x * displaySide, holdOffset.y);
            float angle = displayAngle;

            AnimateIdle(hero, side, ref position, ref angle);
            AnimateWalk(hero, side, ref position, ref angle);
            AnimateSway(ref position);
            AnimateRecoil(side, ref position, ref angle);
            AnimateFlutter(ref angle);
            AnimateDashDroop(hero, side, ref position, ref angle);
            AnimateAirTilt(hero, side, ref angle);

            gun.transform.position = new Vector3(position.x, position.y, hero.transform.position.z - 0.001f);
            gun.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            flipScale = Mathf.SmoothDamp(flipScale, diving ? -1f : 1f, ref flipVelocity, DiveFlipTime);
            gun.transform.localScale = new Vector3(1f, flipScale, 1f);

            bodyRenderer.flipY = glowRenderer.flipY = coreRenderer.flipY = pointsLeft;
            Vector2 muzzle = new(MuzzleLocal.x, pointsLeft ? -MuzzleLocal.y : MuzzleLocal.y);
            Muzzle = gun.transform.TransformPoint(muzzle);

            UpdateColor();
        }

        private void ResetPose(float angle, float side)
        {
            recoil = 0f;
            displayAngle = angle;
            angleVelocity = 0f;
            displaySide = side;
            sideVelocity = 0f;
            holdOffset = CurrentHoldOffset();
            holdVelocity = Vector2.zero;
            flipScale = isDiving ? -1f : 1f;
            flipVelocity = 0f;

            bobWeight = 0f;
            idleWeight = 0f;
            sway = swayVelocity = Vector2.zero;
            droop = droopVelocity = 0f;
            airTilt = airTiltVelocity = 0f;

            dragPose = false;
            SetCrystalDashSprites(false);
        }

        private Vector2 CurrentHoldOffset()
        {
            if (isDiving)
                return DiveHoldOffset;
            return isDashing ? DashHoldOffset : HoldOffset;
        }

        #region АНИМАЦИЯ
        private void AnimateIdle(HeroController hero, float side, ref Vector2 position, ref float angle)
        {
            bool idle = !isDashing && hero.cState.onGround && HeroVelocity.sqrMagnitude < 0.25f;

            idleWeight = Mathf.MoveTowards(idleWeight, idle ? 1f : 0f, Time.deltaTime * IdleBlendSpeed);
            if (idleWeight <= 0f)
                return;

            position.y += Mathf.Sin(Time.time * IdleFrequency) * IdleHeight * idleWeight;
            angle += Mathf.Sin(Time.time * IdleFrequency - 0.8f) * IdleTilt * idleWeight * side;
        }

        private void AnimateWalk(HeroController hero, float side, ref Vector2 position, ref float angle)
        {
            bool walking = !isDashing && hero.cState.onGround && Mathf.Abs(HeroVelocity.x) > 0.5f;

            bobWeight = Mathf.MoveTowards(bobWeight, walking ? 1f : 0f, Time.deltaTime * BobBlendSpeed);
            if (walking)
                bobPhase += Time.deltaTime * BobFrequency;

            position.y += Mathf.Abs(Mathf.Sin(bobPhase)) * BobHeight * bobWeight;
            angle += Mathf.Sin(bobPhase) * BobTilt * bobWeight * side;
        }

        private void AnimateSway(ref Vector2 position)
        {
            Vector2 velocity = HeroVelocity;
            Vector2 target = new(
                Mathf.Clamp(-velocity.x * SwayPerSpeed.x, -SwayMax, SwayMax),
                Mathf.Clamp(-velocity.y * SwayPerSpeed.y, -SwayMax, SwayMax));

            Spring(ref sway, ref swayVelocity, target, SwayStiffness, SwayDamping);
            position += sway;
        }

        private void AnimateRecoil(float side, ref Vector2 position, ref float angle)
        {
            if (recoil <= 0.001f)
            {
                recoil = 0f;
                return;
            }

            position -= AimHandler.Direction * (RecoilDistance * recoil);
            angle += RecoilAngle * recoil * side;

            recoil *= Mathf.Exp(-RecoilRecovery * Time.deltaTime);
        }

        private void AnimateFlutter(ref float angle)
        {
            if (!isDashing)
                return;

            float wave = Mathf.Sin(Time.time * FlutterSpeed) * 0.7f + Mathf.Sin(Time.time * FlutterSpeed * 1.7f) * 0.3f;
            angle += wave * FlutterAngle;
        }

        private void AnimateDashDroop(HeroController hero, float side, ref Vector2 position, ref float angle)
        {
            bool normalDash = !isDashing && hero.cState.dashing;
            Spring(ref droop, ref droopVelocity, normalDash ? 1f : 0f, DroopStiffness, DroopDamping);

            angle -= DashDroopAngle * droop * side * HowHorizontal();
            position.y -= DashDroopDrop * droop;
        }

        private void AnimateAirTilt(HeroController hero, float side, ref float angle)
        {
            bool airborne = !hero.cState.onGround && !isDashing && !isDiving && !hero.cState.dashing;
            float target = airborne ? Mathf.Clamp(-HeroVelocity.y * AirTiltPerSpeed, -AirTiltMax, AirTiltMax) : 0f;

            Spring(ref airTilt, ref airTiltVelocity, target, AirTiltStiffness, AirTiltDamping);
            angle += airTilt * side * HowHorizontal();
        }

        private float HowHorizontal() => Mathf.Abs(Mathf.Cos(displayAngle * Mathf.Deg2Rad));

        private static void Spring(ref float value, ref float velocity, float target, float stiffness, float damping)
        {
            float dt = Time.deltaTime;
            velocity += (target - value) * (stiffness * dt);
            velocity *= Mathf.Exp(-damping * dt);
            value += velocity * dt;
        }

        private static void Spring(ref Vector2 value, ref Vector2 velocity, Vector2 target, float stiffness, float damping)
        {
            float dt = Time.deltaTime;
            velocity += (target - value) * (stiffness * dt);
            velocity *= Mathf.Exp(-damping * dt);
            value += velocity * dt;
        }
        #endregion АНИМАЦИЯ

        #region КРИСТАЛЬНЫЙ РЫВОК
        private float DashDirection(HeroController hero)
        {
            float vx = HeroVelocity.x;
            if (Mathf.Abs(vx) > 1f)
                return Mathf.Sign(vx);
            return hero.cState.facingRight ? 1f : -1f;
        }

        private void UpdateDragPose(HeroController hero, float targetAngle, bool dashing, bool dashStarted)
        {
            if (dashStarted)
            {
                dragPose = true;
                dragFlip = !IsPointingLeft(hero, targetAngle);
                SetCrystalDashSprites(true);
            }

            bool caughtUp = Mathf.Abs(Mathf.DeltaAngle(displayAngle, targetAngle)) < DashReleaseAngle;
            if (dragPose && !dashing && caughtUp)
            {
                dragPose = false;
                SetCrystalDashSprites(false);
            }
        }

        private void SetCrystalDashSprites(bool dash)
        {
            bodyRenderer.sprite = dash ? dashBodySprite : normalBodySprite;
            glowRenderer.sprite = dash ? dashGlowSprite : normalGlowSprite;
            coreRenderer.sprite = dash ? dashCoreSprite : normalCoreSprite;
        }
        #endregion КРИСТАЛЬНЫЙ РЫВОК

        private static bool IsPointingLeft(HeroController hero, float degrees)
        {
            if (degrees == 90f || degrees == 270f)
                return !AimHandler.LooksRight(hero);
            return degrees > 90f && degrees < 270f;
        }

        private bool IsDisplayPointingLeft(HeroController hero, float targetAngle)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(displayAngle, targetAngle)) < 1f)
                return IsPointingLeft(hero, targetAngle);

            return Mathf.Cos(displayAngle * Mathf.Deg2Rad) < 0f;
        }

        private void UpdateTurn(float targetAngle, float targetSide, float turnTime)
        {
            float delta = Mathf.DeltaAngle(displayAngle, targetAngle);

            bool turningAround = Mathf.Abs(delta) > 179f;
            if (turningAround)
                delta = Mathf.Cos(displayAngle * Mathf.Deg2Rad) >= 0f ? -180f : 180f;

            displayAngle = Mathf.SmoothDamp(displayAngle, displayAngle + delta, ref angleVelocity, turnTime);
            displayAngle = Mathf.Repeat(displayAngle, 360f);
            displaySide = Mathf.SmoothDamp(displaySide, targetSide, ref sideVelocity, turnTime);
        }

        private void UpdateColor()
        {
            currentColor = Color.Lerp(currentColor, CoreColor, Time.deltaTime * ColorChangeSpeed);
            coreRenderer.color = currentColor;

            Color glow = currentColor;
            glow.a = 0.8f + 0.2f * Mathf.Sin(Time.time * 4f);
            glowRenderer.color = glow;
        }
        #endregion ОБНОВЛЕНИЕ

        #region РЫЦАРЬ
        private void SetupForHero(HeroController hero)
        {
            if (cachedHero == hero)
                return;

            cachedHero = hero;
            heroRenderer = hero.GetComponent<MeshRenderer>();
            heroAnimator = hero.GetComponent<tk2dSpriteAnimator>();
            heroBody = hero.GetComponent<Rigidbody2D>();

            if (gunHum == null)
                gunHum = SoundManager.CreateLoop(gun, "gun_ambient", 0.07f);

            if (heroRenderer != null)
            {
                sortingGroup.sortingLayerID = heroRenderer.sortingLayerID;
                sortingGroup.sortingOrder = heroRenderer.sortingOrder;
            }
            else
            {
                sortingGroup.sortingLayerID = 0;
                sortingGroup.sortingOrder = 0;
            }
        }

        private bool IsHeroVisible()
        {
            if (heroRenderer != null && !heroRenderer.enabled)
                return false;

            bool sitting = heroAnimator != null
                && heroAnimator.CurrentClip != null
                && heroAnimator.CurrentClip.name.Contains("Sit");
            return !sitting;
        }
        #endregion РЫЦАРЬ
    }
}
