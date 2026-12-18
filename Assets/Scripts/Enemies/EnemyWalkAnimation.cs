using System.Collections;
using UnityEngine;

namespace UngrownCastle.Enemies
{
    public enum AnimationStyle
    {
        BipedWalk,       // Zombie, Kobold, Ork, Troll, Cannibal, Tauren
        SlimeBounce,     // Slime
        FlyingFlap,      // Harpy, OrcZeppelin
        BossBiped,       // Generic Heavy Boss Biped
        BossSlime,       // SlimeKing
        BossZombieKing,  // ZombieKing
        BossGiantKing,   // GiantKing
        BossSexySlime    // SexySlime
    }

    public class EnemyWalkAnimation : MonoBehaviour
    {
        [Header("Animation Style")]
        [SerializeField] private AnimationStyle style = AnimationStyle.BipedWalk;

        [Header("Transforms To Animate")]
        [SerializeField] private Transform bodyTransform;
        [SerializeField] private Transform headTransform;
        [SerializeField] private Transform leftLegTransform;
        [SerializeField] private Transform rightLegTransform;
        [SerializeField] private Transform leftArmTransform;
        [SerializeField] private Transform rightArmTransform;
        [SerializeField] private Transform weaponTransform;
        [SerializeField] private Transform leftWingTransform;
        [SerializeField] private Transform rightWingTransform;
        [SerializeField] private Transform tailTransform;
        [SerializeField] private Transform crownTransform;
        [SerializeField] private Transform accentLeftTransform;
        [SerializeField] private Transform accentRightTransform;

        [Header("Walk Settings")]
        [SerializeField] private float walkFrequency = 9f;
        [SerializeField] private float bobHeight = 0.05f;
        [SerializeField] private float swayAngle = 5f;
        [SerializeField] private float legSwingAngle = 32f;
        [SerializeField] private float armSwingAngle = 28f;
        [SerializeField] private float weaponSwingAngle = 18f;

        [Header("Slime Bounce Settings")]
        [SerializeField] private float bounceFrequency = 6f;
        [SerializeField] private float squashX = 1.25f;
        [SerializeField] private float stretchY = 1.3f;

        [Header("Flying Settings")]
        [SerializeField] private float flapFrequency = 14f;
        [SerializeField] private float wingFlapAngle = 35f;
        [SerializeField] private float flyBobHeight = 0.12f;

        private Vector3 initialBodyPos;
        private Vector3 initialHeadPos;
        private Quaternion initialLeftLegRot;
        private Quaternion initialRightLegRot;
        private Quaternion initialLeftArmRot;
        private Quaternion initialRightArmRot;
        private Quaternion initialWeaponRot;
        private Quaternion initialLeftWingRot;
        private Quaternion initialRightWingRot;
        private Quaternion initialTailRot;
        private Vector3 initialCrownPos;
        private Quaternion initialCrownRot;
        private Vector3 initialAccentLeftPos;
        private Vector3 initialAccentLeftScale;
        private Vector3 initialAccentRightPos;
        private Vector3 initialAccentRightScale;
        private Vector3 initialScale;

        private bool isAttacking = false;
        private bool isIdle = false;
        private bool isDead = false;
        private float walkTimer = 0f;
        private float hurtTimer = 0f;
        private bool hurtOverlayActive = false;
        private const float hurtDuration = 0.20f;
        private Coroutine attackSwingCoroutine;

        private void Awake()
        {
            // bodyTransform defaults to this transform if not assigned
            if (bodyTransform == null) bodyTransform = transform;

            // Cache initial states safely
            initialBodyPos = bodyTransform.localPosition;
            initialScale = bodyTransform.localScale;

            if (headTransform != null) initialHeadPos = headTransform.localPosition;
            if (leftLegTransform != null) initialLeftLegRot = leftLegTransform.localRotation;
            if (rightLegTransform != null) initialRightLegRot = rightLegTransform.localRotation;
            if (leftArmTransform != null) initialLeftArmRot = leftArmTransform.localRotation;
            if (rightArmTransform != null) initialRightArmRot = rightArmTransform.localRotation;
            if (weaponTransform != null) initialWeaponRot = weaponTransform.localRotation;
            if (leftWingTransform != null) initialLeftWingRot = leftWingTransform.localRotation;
            if (rightWingTransform != null) initialRightWingRot = rightWingTransform.localRotation;
            if (tailTransform != null) initialTailRot = tailTransform.localRotation;
            if (crownTransform != null)
            {
                initialCrownPos = crownTransform.localPosition;
                initialCrownRot = crownTransform.localRotation;
            }
            if (accentLeftTransform != null)
            {
                initialAccentLeftPos = accentLeftTransform.localPosition;
                initialAccentLeftScale = accentLeftTransform.localScale;
            }
            if (accentRightTransform != null)
            {
                initialAccentRightPos = accentRightTransform.localPosition;
                initialAccentRightScale = accentRightTransform.localScale;
            }
        }

        private void Update()
        {
            if (isDead) return;

            walkTimer += Time.deltaTime;

            if (!isIdle)
            {
                if (!isAttacking)
                {
                    switch (style)
                    {
                        case AnimationStyle.BipedWalk:
                            AnimateBipedWalk();
                            break;
                        case AnimationStyle.SlimeBounce:
                            AnimateSlimeBounce();
                            break;
                        case AnimationStyle.FlyingFlap:
                            AnimateFlyingFlap();
                            break;
                        case AnimationStyle.BossBiped:
                            AnimateBossBiped();
                            break;
                        case AnimationStyle.BossSlime:
                            AnimateBossSlime();
                            break;
                        case AnimationStyle.BossZombieKing:
                            AnimateBossZombieKing();
                            break;
                        case AnimationStyle.BossGiantKing:
                            AnimateBossGiantKing();
                            break;
                        case AnimationStyle.BossSexySlime:
                            AnimateBossSexySlime();
                            break;
                    }
                }
                else if (style == AnimationStyle.FlyingFlap && attackSwingCoroutine == null)
                {
                    // Keep zeppelin/harpy hovering gently between ranged cannon shots
                    AnimateFlyingFlap();
                }
            }

            ApplyHurtOverlay();
        }

        public void OnHurt()
        {
            if (isDead || bodyTransform == null) return;
            hurtTimer = hurtDuration;
        }

        private void ApplyHurtOverlay()
        {
            if (isDead || bodyTransform == null) return;

            bool isSquashStyle =
                style == AnimationStyle.SlimeBounce ||
                style == AnimationStyle.BossSlime ||
                style == AnimationStyle.BossSexySlime;
            bool baseSetsPos = !isIdle && (!isAttacking || style == AnimationStyle.FlyingFlap);
            bool baseSetsRot = baseSetsPos && style != AnimationStyle.SlimeBounce && style != AnimationStyle.FlyingFlap;
            bool baseSetsScale = isSquashStyle && !isIdle && !isAttacking;

            if (hurtTimer > 0f)
            {
                hurtTimer = Mathf.Max(0f, hurtTimer - Time.deltaTime);
                float k = hurtTimer / hurtDuration;
                float punch = Mathf.Sin(k * Mathf.PI);

                if (!baseSetsPos && attackSwingCoroutine == null)
                {
                    bodyTransform.localPosition = initialBodyPos;
                }
                if (!baseSetsRot && attackSwingCoroutine == null)
                {
                    bodyTransform.localRotation = Quaternion.identity;
                }

                bodyTransform.localPosition += new Vector3(
                    0.12f * punch + Mathf.Sin(k * 28f) * 0.03f * k,
                    0.035f * punch,
                    0f
                );
                if (attackSwingCoroutine == null)
                {
                    bodyTransform.localRotation *= Quaternion.Euler(0f, 0f, -12f * punch);
                }

                Vector3 baseScale = baseSetsScale ? bodyTransform.localScale : initialScale;
                bodyTransform.localScale = new Vector3(
                    baseScale.x * (1f + 0.12f * punch),
                    baseScale.y * (1f - 0.12f * punch),
                    baseScale.z
                );

                hurtOverlayActive = true;
            }
            else if (hurtOverlayActive)
            {
                if (!baseSetsPos && attackSwingCoroutine == null)
                {
                    bodyTransform.localPosition = initialBodyPos;
                }
                if (!baseSetsRot && attackSwingCoroutine == null)
                {
                    bodyTransform.localRotation = Quaternion.identity;
                }
                if (!baseSetsScale)
                {
                    bodyTransform.localScale = initialScale;
                }
                hurtOverlayActive = false;
            }
        }

        private void AnimateBipedWalk()
        {
            float walkCycle = walkTimer * walkFrequency;

            // 1. Legs scissor swing
            float legSwing = Mathf.Sin(walkCycle) * legSwingAngle;
            if (leftLegTransform != null)
            {
                leftLegTransform.localRotation = initialLeftLegRot * Quaternion.Euler(0, 0, -legSwing);
            }
            if (rightLegTransform != null)
            {
                rightLegTransform.localRotation = initialRightLegRot * Quaternion.Euler(0, 0, legSwing);
            }

            // 2. Arms swing in opposition to legs
            float armSwing = Mathf.Sin(walkCycle) * armSwingAngle;
            if (leftArmTransform != null)
            {
                leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, armSwing);
            }
            if (rightArmTransform != null)
            {
                rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, -armSwing);
            }

            // 3. Body bobs up & down twice per full stride
            float bob = Mathf.Abs(Mathf.Sin(walkCycle)) * bobHeight;
            bodyTransform.localPosition = initialBodyPos + new Vector3(0, bob, 0);

            // 4. Torso subtle sway
            float sway = Mathf.Sin(walkCycle * 0.5f) * swayAngle;
            bodyTransform.localRotation = Quaternion.Euler(0, 0, sway);

            // 5. Head nodding gently
            if (headTransform != null)
            {
                float headBob = Mathf.Sin(walkCycle + 0.5f) * (bobHeight * 0.5f);
                headTransform.localPosition = initialHeadPos + new Vector3(0, headBob, 0);
            }

            // 6. Weapon swing if separate from rightArm
            if (weaponTransform != null && attackSwingCoroutine == null && rightArmTransform == null)
            {
                float weaponSwing = Mathf.Sin(walkCycle) * weaponSwingAngle;
                weaponTransform.localRotation = initialWeaponRot * Quaternion.Euler(0, 0, weaponSwing);
            }

            // 7. Tail swaying (Tauren)
            if (tailTransform != null)
            {
                float tailSwing = Mathf.Sin(walkCycle * 0.7f) * 15f;
                tailTransform.localRotation = initialTailRot * Quaternion.Euler(0, 0, tailSwing);
            }
        }

        private void AnimateSlimeBounce()
        {
            // Bouncy squash & stretch hop
            float cycle = Mathf.Repeat(walkTimer * bounceFrequency, Mathf.PI);
            float hop = Mathf.Sin(cycle);

            bodyTransform.localPosition = initialBodyPos + new Vector3(0, hop * bobHeight * 2.5f, 0);

            if (hop > 0.4f)
            {
                float factor = (hop - 0.4f) / 0.6f;
                float sx = Mathf.Lerp(1f, 1f / stretchY, factor);
                float sy = Mathf.Lerp(1f, stretchY, factor);
                bodyTransform.localScale = new Vector3(initialScale.x * sx, initialScale.y * sy, initialScale.z);
            }
            else
            {
                float factor = 1f - (hop / 0.4f);
                float sx = Mathf.Lerp(1f, squashX, factor);
                float sy = Mathf.Lerp(1f, 1f / squashX, factor);
                bodyTransform.localScale = new Vector3(initialScale.x * sx, initialScale.y * sy, initialScale.z);
            }
        }

        private void AnimateFlyingFlap()
        {
            float hover = Mathf.Sin(walkTimer * 3f) * flyBobHeight;
            bodyTransform.localPosition = initialBodyPos + new Vector3(0, hover, 0);

            float flap = Mathf.Sin(walkTimer * flapFrequency);

            if (leftWingTransform != null)
            {
                leftWingTransform.localRotation = initialLeftWingRot * Quaternion.Euler(0, 0, flap * wingFlapAngle);
            }

            if (rightWingTransform != null)
            {
                rightWingTransform.localRotation = initialRightWingRot * Quaternion.Euler(0, 0, -flap * wingFlapAngle);
            }
        }

        private void AnimateBossBiped()
        {
            float cycle = walkTimer * (walkFrequency * 0.65f);

            float legSwing = Mathf.Sin(cycle) * (legSwingAngle * 0.85f);
            if (leftLegTransform != null)
            {
                leftLegTransform.localRotation = initialLeftLegRot * Quaternion.Euler(0, 0, -legSwing);
            }
            if (rightLegTransform != null)
            {
                rightLegTransform.localRotation = initialRightLegRot * Quaternion.Euler(0, 0, legSwing);
            }

            float armSwing = Mathf.Sin(cycle) * (armSwingAngle * 0.85f);
            if (leftArmTransform != null)
            {
                leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, armSwing);
            }
            if (rightArmTransform != null)
            {
                rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, -armSwing);
            }

            // Heavy stomp impact on each footstep
            float stompBob = Mathf.Pow(Mathf.Abs(Mathf.Sin(cycle)), 0.75f) * (bobHeight * 1.6f);
            bodyTransform.localPosition = initialBodyPos + new Vector3(0, stompBob, 0);

            float sway = Mathf.Sin(cycle * 0.5f) * (swayAngle * 1.25f);
            bodyTransform.localRotation = Quaternion.Euler(0, 0, sway);

            if (headTransform != null)
            {
                float headBob = Mathf.Sin(cycle + 0.5f) * (bobHeight * 0.6f);
                headTransform.localPosition = initialHeadPos + new Vector3(0, headBob, 0);
            }

            if (crownTransform != null)
            {
                float crownLag = Mathf.Sin(cycle - 0.6f) * 0.02f;
                float crownTilt = Mathf.Sin(cycle * 0.5f - 0.4f) * 4f;
                crownTransform.localPosition = initialCrownPos + new Vector3(0, crownLag, 0);
                crownTransform.localRotation = initialCrownRot * Quaternion.Euler(0, 0, crownTilt);
            }

            if (weaponTransform != null && attackSwingCoroutine == null && rightArmTransform == null)
            {
                float weaponSwing = Mathf.Sin(cycle) * weaponSwingAngle;
                weaponTransform.localRotation = initialWeaponRot * Quaternion.Euler(0, 0, weaponSwing);
            }
        }

        private void AnimateBossSlime()
        {
            float cycle = Mathf.Repeat(walkTimer * (bounceFrequency * 0.72f), Mathf.PI);
            float hop = Mathf.Sin(cycle);

            bodyTransform.localPosition = initialBodyPos + new Vector3(0, hop * bobHeight * 3.0f, 0);
            float wobble = Mathf.Cos(walkTimer * bounceFrequency * 0.72f) * 4.5f;
            bodyTransform.localRotation = Quaternion.Euler(0, 0, wobble);

            float bossSquashX = squashX * 1.06f;
            float bossStretchY = stretchY * 1.05f;
            if (hop > 0.4f)
            {
                float factor = (hop - 0.4f) / 0.6f;
                float sx = Mathf.Lerp(1f, 1f / bossStretchY, factor);
                float sy = Mathf.Lerp(1f, bossStretchY, factor);
                bodyTransform.localScale = new Vector3(initialScale.x * sx, initialScale.y * sy, initialScale.z);
            }
            else
            {
                float factor = 1f - (hop / 0.4f);
                float sx = Mathf.Lerp(1f, bossSquashX, factor);
                float sy = Mathf.Lerp(1f, 1f / bossSquashX, factor);
                bodyTransform.localScale = new Vector3(initialScale.x * sx, initialScale.y * sy, initialScale.z);
            }

            if (crownTransform != null)
            {
                float crownLagY = Mathf.Sin(Mathf.Max(0f, cycle - 0.35f)) * 0.045f;
                float crownTilt = Mathf.Cos(walkTimer * bounceFrequency * 0.72f) * 6f;
                crownTransform.localPosition = initialCrownPos + new Vector3(0, crownLagY, 0);
                crownTransform.localRotation = initialCrownRot * Quaternion.Euler(0, 0, crownTilt);
            }

            if (accentLeftTransform != null)
            {
                float pulseL = 1f + Mathf.Sin(walkTimer * 5f) * 0.15f;
                float floatL = Mathf.Sin(walkTimer * 3.5f) * 0.05f;
                accentLeftTransform.localPosition = initialAccentLeftPos + new Vector3(0, floatL, 0);
                accentLeftTransform.localScale = initialAccentLeftScale * pulseL;
            }

            if (accentRightTransform != null)
            {
                float pulseR = 1f + Mathf.Sin(walkTimer * 5f + Mathf.PI) * 0.15f;
                float floatR = Mathf.Sin(walkTimer * 3.5f + Mathf.PI) * 0.05f;
                accentRightTransform.localPosition = initialAccentRightPos + new Vector3(0, floatR, 0);
                accentRightTransform.localScale = initialAccentRightScale * pulseR;
            }
        }

        private void AnimateBossZombieKing()
        {
            float cycle = walkTimer * (walkFrequency * 0.58f);

            // Shambling asymmetric zombie lurch
            float legSwing = Mathf.Sin(cycle) * (legSwingAngle * 0.75f);
            if (leftLegTransform != null)
                leftLegTransform.localRotation = initialLeftLegRot * Quaternion.Euler(0, 0, -legSwing);
            if (rightLegTransform != null)
                rightLegTransform.localRotation = initialRightLegRot * Quaternion.Euler(0, 0, legSwing);

            // Both outstretched arms claw forward in slight stagger
            float armReachL = Mathf.Sin(cycle * 1.15f) * 14f;
            float armReachR = Mathf.Sin(cycle * 1.15f + 0.6f) * 14f;
            if (leftArmTransform != null)
                leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, armReachL);
            if (rightArmTransform != null)
                rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, -armReachR);

            float lurchBob = Mathf.Abs(Mathf.Sin(cycle)) * (bobHeight * 1.1f);
            bodyTransform.localPosition = initialBodyPos + new Vector3(0, lurchBob, 0);

            float forwardBias = 6f;
            float lurchSway = Mathf.Sin(cycle * 0.5f) * (swayAngle * 1.6f);
            bodyTransform.localRotation = Quaternion.Euler(0, 0, forwardBias + lurchSway);

            if (headTransform != null)
            {
                float headNod = Mathf.Sin(cycle + 0.4f) * (bobHeight * 0.75f);
                headTransform.localPosition = initialHeadPos + new Vector3(0, headNod, 0);
            }
        }

        private void AnimateBossGiantKing()
        {
            float cycle = walkTimer * (walkFrequency * 0.52f);

            float legSwing = Mathf.Sin(cycle) * (legSwingAngle * 0.70f);
            if (leftLegTransform != null)
                leftLegTransform.localRotation = initialLeftLegRot * Quaternion.Euler(0, 0, -legSwing);
            if (rightLegTransform != null)
                rightLegTransform.localRotation = initialRightLegRot * Quaternion.Euler(0, 0, legSwing);

            float armSwing = Mathf.Sin(cycle) * (armSwingAngle * 0.60f);
            if (leftArmTransform != null)
                leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, armSwing);
            if (rightArmTransform != null)
                rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, -armSwing);

            // Earth-shaking stomp: steep rise and heavy impact squash at sin == 0
            float absSin = Mathf.Abs(Mathf.Sin(cycle));
            float stompBob = Mathf.Pow(absSin, 0.65f) * (bobHeight * 1.85f);
            bodyTransform.localPosition = initialBodyPos + new Vector3(0, stompBob, 0);

            float impactFactor = 1f - Mathf.Clamp01(absSin / 0.28f);
            float sx = Mathf.Lerp(1f, 1.08f, impactFactor);
            float sy = Mathf.Lerp(1f, 0.92f, impactFactor);
            bodyTransform.localScale = new Vector3(initialScale.x * sx, initialScale.y * sy, initialScale.z);

            float heavySway = Mathf.Sin(cycle * 0.5f) * (swayAngle * 1.15f);
            bodyTransform.localRotation = Quaternion.Euler(0, 0, heavySway);

            if (headTransform != null)
            {
                float boomingNod = Mathf.Sin(cycle - 0.35f) * (bobHeight * 0.8f);
                headTransform.localPosition = initialHeadPos + new Vector3(0, boomingNod, 0);
            }
        }

        private void AnimateBossSexySlime()
        {
            float cycle = walkTimer * (walkFrequency * 0.72f);

            // Confident bodybuilder swagger strut
            float legSwing = Mathf.Sin(cycle) * (legSwingAngle * 0.85f);
            if (leftLegTransform != null)
                leftLegTransform.localRotation = initialLeftLegRot * Quaternion.Euler(0, 0, -legSwing);
            if (rightLegTransform != null)
                rightLegTransform.localRotation = initialRightLegRot * Quaternion.Euler(0, 0, legSwing);

            // Flex/pump muscular arms cleanly in opposite phase
            float armPump = Mathf.Sin(cycle) * 20f;
            if (leftArmTransform != null)
                leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, armPump);
            if (rightArmTransform != null)
                rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, -armPump);

            float strutBob = Mathf.Abs(Mathf.Sin(cycle)) * (bobHeight * 1.35f);
            bodyTransform.localPosition = initialBodyPos + new Vector3(0, strutBob, 0);

            // Rhythmic chest puff
            float puff = (Mathf.Sin(cycle * 2f) * 0.5f + 0.5f);
            float sx = Mathf.Lerp(0.98f, 1.06f, puff);
            float sy = Mathf.Lerp(1.02f, 0.96f, puff);
            bodyTransform.localScale = new Vector3(initialScale.x * sx, initialScale.y * sy, initialScale.z);

            float swagger = Mathf.Sin(cycle * 0.5f) * (swayAngle * 1.4f);
            bodyTransform.localRotation = Quaternion.Euler(0, 0, swagger);

            if (headTransform != null)
            {
                float headBob = Mathf.Sin(cycle + 0.3f) * (bobHeight * 0.5f);
                headTransform.localPosition = initialHeadPos + new Vector3(0, headBob, 0);
            }

            if (accentLeftTransform != null)
            {
                float orbBob = Mathf.Sin(walkTimer * 5.2f) * 0.04f;
                accentLeftTransform.localPosition = initialAccentLeftPos + new Vector3(0, orbBob, 0);
            }
        }

        private void ResetToRestPose()
        {
            bodyTransform.localPosition = initialBodyPos;
            bodyTransform.localRotation = Quaternion.identity;
            bodyTransform.localScale = initialScale;
            if (headTransform != null) headTransform.localPosition = initialHeadPos;
            if (leftLegTransform != null) leftLegTransform.localRotation = initialLeftLegRot;
            if (rightLegTransform != null) rightLegTransform.localRotation = initialRightLegRot;
            if (leftArmTransform != null) leftArmTransform.localRotation = initialLeftArmRot;
            if (rightArmTransform != null) rightArmTransform.localRotation = initialRightArmRot;
            if (weaponTransform != null) weaponTransform.localRotation = initialWeaponRot;
            if (crownTransform != null)
            {
                crownTransform.localPosition = initialCrownPos;
                crownTransform.localRotation = initialCrownRot;
            }
            if (accentLeftTransform != null)
            {
                accentLeftTransform.localPosition = initialAccentLeftPos;
                accentLeftTransform.localScale = initialAccentLeftScale;
            }
            if (accentRightTransform != null)
            {
                accentRightTransform.localPosition = initialAccentRightPos;
                accentRightTransform.localScale = initialAccentRightScale;
            }
        }

        public void SetAttacking(bool attacking)
        {
            isAttacking = attacking;
            if (!attacking)
            {
                ResetToRestPose();
            }
        }

        public void SetIdle(bool idle)
        {
            isIdle = idle;
            if (idle && !isDead)
            {
                ResetToRestPose();
            }
        }

        public void TriggerAttackSwing()
        {
            if (attackSwingCoroutine != null)
            {
                StopCoroutine(attackSwingCoroutine);
            }
            attackSwingCoroutine = StartCoroutine(AttackSwingRoutine());
        }

        private IEnumerator AttackSwingRoutine()
        {
            if (style == AnimationStyle.FlyingFlap)
            {
                // Cannon recoil kick back to the right + pitch up, then settle smoothly
                Vector3 hoverBase = bodyTransform.localPosition;
                Vector3 recoilPos = hoverBase + new Vector3(0.14f, 0.03f, 0f);
                float kickTime = 0.08f;
                float e = 0f;
                while (e < kickTime)
                {
                    e += Time.deltaTime;
                    float t = e / kickTime;
                    bodyTransform.localPosition = Vector3.Lerp(hoverBase, recoilPos, t);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, -4f, t));
                    yield return null;
                }
                e = 0f;
                float settleTime = 0.22f;
                while (e < settleTime)
                {
                    e += Time.deltaTime;
                    float t = e / settleTime;
                    bodyTransform.localPosition = Vector3.Lerp(recoilPos, initialBodyPos, t);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-4f, 0f, t));
                    yield return null;
                }
                bodyTransform.localRotation = Quaternion.identity;
                attackSwingCoroutine = null;
                yield break;
            }

            if (style == AnimationStyle.BossSlime || (style == AnimationStyle.SlimeBounce && rightArmTransform == null && weaponTransform == null))
            {
                float slimeDuration = 0.36f;
                float slimeElapsed = 0f;
                Vector3 squashScale = new Vector3(initialScale.x * 1.24f, initialScale.y * 0.78f, initialScale.z);
                Vector3 lungeScale = new Vector3(initialScale.x * 0.88f, initialScale.y * 1.18f, initialScale.z);
                Vector3 pullBackPos = initialBodyPos + new Vector3(0.10f, -0.02f, 0f);
                Vector3 slamPos = initialBodyPos + new Vector3(-0.20f, 0.14f, 0f);

                while (slimeElapsed < slimeDuration * 0.38f)
                {
                    slimeElapsed += Time.deltaTime;
                    float t = slimeElapsed / (slimeDuration * 0.38f);
                    bodyTransform.localPosition = Vector3.Lerp(initialBodyPos, pullBackPos, t);
                    bodyTransform.localScale = Vector3.Lerp(initialScale, squashScale, t);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, -10f, t));
                    yield return null;
                }

                slimeElapsed = 0f;
                while (slimeElapsed < slimeDuration * 0.62f)
                {
                    slimeElapsed += Time.deltaTime;
                    float t = slimeElapsed / (slimeDuration * 0.62f);
                    bodyTransform.localPosition = Vector3.Lerp(pullBackPos, slamPos, t);
                    bodyTransform.localScale = Vector3.Lerp(squashScale, lungeScale, t);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-10f, 18f, t));
                    yield return null;
                }

                slimeElapsed = 0f;
                while (slimeElapsed < 0.18f)
                {
                    slimeElapsed += Time.deltaTime;
                    float t = slimeElapsed / 0.18f;
                    bodyTransform.localPosition = Vector3.Lerp(slamPos, initialBodyPos, t);
                    bodyTransform.localScale = Vector3.Lerp(lungeScale, initialScale, t);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(18f, 0f, t));
                    yield return null;
                }

                bodyTransform.localPosition = initialBodyPos;
                bodyTransform.localScale = initialScale;
                bodyTransform.localRotation = Quaternion.identity;
                attackSwingCoroutine = null;
                yield break;
            }

            if (style == AnimationStyle.BossZombieKing)
            {
                // Double-arm zombie claw & chomp lunge
                float durationZ = 0.34f;
                float elapsedZ = 0f;
                while (elapsedZ < durationZ * 0.38f)
                {
                    elapsedZ += Time.deltaTime;
                    float t = elapsedZ / (durationZ * 0.38f);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, -10f, t));
                    if (leftArmTransform != null) leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(0f, -35f, t));
                    if (rightArmTransform != null) rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(0f, -35f, t));
                    yield return null;
                }
                elapsedZ = 0f;
                while (elapsedZ < durationZ * 0.62f)
                {
                    elapsedZ += Time.deltaTime;
                    float t = elapsedZ / (durationZ * 0.62f);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-10f, 24f, t));
                    bodyTransform.localPosition = Vector3.Lerp(initialBodyPos, initialBodyPos + new Vector3(-0.12f, 0.04f, 0f), t);
                    if (leftArmTransform != null) leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(-35f, 45f, t));
                    if (rightArmTransform != null) rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(-35f, 45f, t));
                    yield return null;
                }
                elapsedZ = 0f;
                while (elapsedZ < 0.16f)
                {
                    elapsedZ += Time.deltaTime;
                    float t = elapsedZ / 0.16f;
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(24f, 0f, t));
                    bodyTransform.localPosition = Vector3.Lerp(bodyTransform.localPosition, initialBodyPos, t);
                    if (leftArmTransform != null) leftArmTransform.localRotation = Quaternion.Lerp(leftArmTransform.localRotation, initialLeftArmRot, t);
                    if (rightArmTransform != null) rightArmTransform.localRotation = Quaternion.Lerp(rightArmTransform.localRotation, initialRightArmRot, t);
                    yield return null;
                }
                ResetToRestPose();
                attackSwingCoroutine = null;
                yield break;
            }

            if (style == AnimationStyle.BossGiantKing)
            {
                // Heavy stomp-slam crush
                float durationG = 0.42f;
                float elapsedG = 0f;
                Vector3 risePos = initialBodyPos + new Vector3(0.04f, 0.14f, 0f);
                Vector3 crushScale = new Vector3(initialScale.x * 1.14f, initialScale.y * 0.88f, initialScale.z);
                while (elapsedG < durationG * 0.45f)
                {
                    elapsedG += Time.deltaTime;
                    float t = elapsedG / (durationG * 0.45f);
                    bodyTransform.localPosition = Vector3.Lerp(initialBodyPos, risePos, t);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, -14f, t));
                    if (leftArmTransform != null) leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(0f, -45f, t));
                    if (rightArmTransform != null) rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(0f, -45f, t));
                    yield return null;
                }
                elapsedG = 0f;
                while (elapsedG < durationG * 0.55f)
                {
                    elapsedG += Time.deltaTime;
                    float t = elapsedG / (durationG * 0.55f);
                    bodyTransform.localPosition = Vector3.Lerp(risePos, initialBodyPos + new Vector3(-0.10f, -0.04f, 0f), t);
                    bodyTransform.localScale = Vector3.Lerp(initialScale, crushScale, t);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-14f, 26f, t));
                    if (leftArmTransform != null) leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(-45f, 52f, t));
                    if (rightArmTransform != null) rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(-45f, 52f, t));
                    yield return null;
                }
                elapsedG = 0f;
                while (elapsedG < 0.18f)
                {
                    elapsedG += Time.deltaTime;
                    float t = elapsedG / 0.18f;
                    bodyTransform.localPosition = Vector3.Lerp(bodyTransform.localPosition, initialBodyPos, t);
                    bodyTransform.localScale = Vector3.Lerp(crushScale, initialScale, t);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(26f, 0f, t));
                    if (leftArmTransform != null) leftArmTransform.localRotation = Quaternion.Lerp(leftArmTransform.localRotation, initialLeftArmRot, t);
                    if (rightArmTransform != null) rightArmTransform.localRotation = Quaternion.Lerp(rightArmTransform.localRotation, initialRightArmRot, t);
                    yield return null;
                }
                ResetToRestPose();
                attackSwingCoroutine = null;
                yield break;
            }

            if (style == AnimationStyle.BossSexySlime)
            {
                // Buff double-bicep power punch lunge
                float durationS = 0.32f;
                float elapsedS = 0f;
                while (elapsedS < durationS * 0.38f)
                {
                    elapsedS += Time.deltaTime;
                    float t = elapsedS / (durationS * 0.38f);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, -14f, t));
                    bodyTransform.localScale = Vector3.Lerp(initialScale, new Vector3(initialScale.x * 1.08f, initialScale.y * 0.94f, initialScale.z), t);
                    if (leftArmTransform != null) leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(0f, 35f, t));
                    if (rightArmTransform != null) rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(0f, 45f, t));
                    yield return null;
                }
                elapsedS = 0f;
                while (elapsedS < durationS * 0.62f)
                {
                    elapsedS += Time.deltaTime;
                    float t = elapsedS / (durationS * 0.62f);
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-14f, 22f, t));
                    bodyTransform.localPosition = Vector3.Lerp(initialBodyPos, initialBodyPos + new Vector3(-0.14f, 0.03f, 0f), t);
                    bodyTransform.localScale = Vector3.Lerp(bodyTransform.localScale, new Vector3(initialScale.x * 1.12f, initialScale.y * 1.04f, initialScale.z), t);
                    if (leftArmTransform != null) leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(35f, -55f, t));
                    if (rightArmTransform != null) rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, Mathf.Lerp(45f, -60f, t));
                    yield return null;
                }
                elapsedS = 0f;
                while (elapsedS < 0.16f)
                {
                    elapsedS += Time.deltaTime;
                    float t = elapsedS / 0.16f;
                    bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(22f, 0f, t));
                    bodyTransform.localPosition = Vector3.Lerp(bodyTransform.localPosition, initialBodyPos, t);
                    bodyTransform.localScale = Vector3.Lerp(bodyTransform.localScale, initialScale, t);
                    if (leftArmTransform != null) leftArmTransform.localRotation = Quaternion.Lerp(leftArmTransform.localRotation, initialLeftArmRot, t);
                    if (rightArmTransform != null) rightArmTransform.localRotation = Quaternion.Lerp(rightArmTransform.localRotation, initialRightArmRot, t);
                    yield return null;
                }
                ResetToRestPose();
                attackSwingCoroutine = null;
                yield break;
            }

            bool isBossBiped = style == AnimationStyle.BossBiped;
            float duration = isBossBiped ? 0.36f : 0.28f;
            float windupBodyAngle = isBossBiped ? -15f : -12f;
            float lungeBodyAngle = isBossBiped ? 28f : 25f;
            float windupArmAngle = isBossBiped ? -55f : -45f;
            float lungeArmAngle = isBossBiped ? 68f : 55f;
            float elapsed = 0f;

            Transform attackArm = rightArmTransform != null ? rightArmTransform : weaponTransform;

            // Wind up
            while (elapsed < duration * 0.4f)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / (duration * 0.4f);
                bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0, windupBodyAngle, t));
                if (attackArm != null)
                {
                    Quaternion baseRot = rightArmTransform != null ? initialRightArmRot : initialWeaponRot;
                    attackArm.localRotation = baseRot * Quaternion.Euler(0, 0, Mathf.Lerp(0, windupArmAngle, t));
                }
                yield return null;
            }

            // Lunge & Swing forward
            elapsed = 0f;
            while (elapsed < duration * 0.6f)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / (duration * 0.6f);
                bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(windupBodyAngle, lungeBodyAngle, t));
                if (attackArm != null)
                {
                    Quaternion baseRot = rightArmTransform != null ? initialRightArmRot : initialWeaponRot;
                    attackArm.localRotation = baseRot * Quaternion.Euler(0, 0, Mathf.Lerp(windupArmAngle, lungeArmAngle, t));
                }
                yield return null;
            }

            // Return to rest
            elapsed = 0f;
            while (elapsed < 0.15f)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / 0.15f;
                bodyTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(lungeBodyAngle, 0, t));
                if (attackArm != null)
                {
                    Quaternion baseRot = rightArmTransform != null ? initialRightArmRot : initialWeaponRot;
                    attackArm.localRotation = Quaternion.Lerp(attackArm.localRotation, baseRot, t);
                }
                yield return null;
            }

            attackSwingCoroutine = null;
        }

        public void OnDeath()
        {
            isDead = true;
            hurtTimer = 0f;
            hurtOverlayActive = false;
            if (attackSwingCoroutine != null)
            {
                StopCoroutine(attackSwingCoroutine);
            }

            bodyTransform.localScale = initialScale;
            bodyTransform.localRotation = Quaternion.Euler(0, 0, -80f);
            bodyTransform.localPosition = initialBodyPos + new Vector3(0, -0.1f, 0);
            if (leftLegTransform != null) leftLegTransform.localRotation = initialLeftLegRot * Quaternion.Euler(0, 0, -35f);
            if (rightLegTransform != null) rightLegTransform.localRotation = initialRightLegRot * Quaternion.Euler(0, 0, 20f);
            if (leftArmTransform != null) leftArmTransform.localRotation = initialLeftArmRot * Quaternion.Euler(0, 0, -45f);
            if (rightArmTransform != null) rightArmTransform.localRotation = initialRightArmRot * Quaternion.Euler(0, 0, -30f);
        }

        public void SetupBiped(
            Transform body,
            Transform head,
            Transform leftLeg = null,
            Transform rightLeg = null,
            Transform leftArm = null,
            Transform rightArm = null,
            Transform weapon = null,
            Transform tail = null)
        {
            style = AnimationStyle.BipedWalk;
            bodyTransform = body;
            headTransform = head;
            leftLegTransform = leftLeg;
            rightLegTransform = rightLeg;
            leftArmTransform = leftArm;
            rightArmTransform = rightArm;
            weaponTransform = weapon;
            tailTransform = tail;
        }

        public void SetupSlime(Transform body)
        {
            style = AnimationStyle.SlimeBounce;
            bodyTransform = body;
        }

        public void SetupFlying(Transform body, Transform head, Transform leftWing, Transform rightWing)
        {
            style = AnimationStyle.FlyingFlap;
            bodyTransform = body;
            headTransform = head;
            leftWingTransform = leftWing;
            rightWingTransform = rightWing;
        }

        public void SetupBossBiped(
            Transform body,
            Transform head,
            Transform leftLeg = null,
            Transform rightLeg = null,
            Transform leftArm = null,
            Transform rightArm = null,
            Transform weapon = null,
            Transform crown = null)
        {
            style = AnimationStyle.BossBiped;
            bodyTransform = body;
            headTransform = head;
            leftLegTransform = leftLeg;
            rightLegTransform = rightLeg;
            leftArmTransform = leftArm;
            rightArmTransform = rightArm;
            weaponTransform = weapon;
            crownTransform = crown;

            walkFrequency = 6.5f;
            bobHeight = 0.07f;
            swayAngle = 6f;
            legSwingAngle = 28f;
            armSwingAngle = 24f;
        }

        public void SetupBossSlime(
            Transform body,
            Transform crown = null,
            Transform accentLeft = null,
            Transform accentRight = null)
        {
            style = AnimationStyle.BossSlime;
            bodyTransform = body;
            crownTransform = crown;
            accentLeftTransform = accentLeft;
            accentRightTransform = accentRight;

            bounceFrequency = 4.8f;
            bobHeight = 0.065f;
            squashX = 1.22f;
            stretchY = 1.24f;
        }
    }
}
