using System.Collections;
using UnityEngine;
using UngrownCastle.Enemies;

public class LightningMage : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Lightning;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Bão sấm sét</b>\nGọi sét đánh trong bán kính {SkillRadius:0.#}, gây {SkillDamage:0.#} sát thương (có chí mạng).")
        : GameLanguage.Format($"<b>Thunderstorm</b>\nCalls down lightning dealing {SkillDamage:0.#} crit-capable damage in a {SkillRadius:0.#} radius.");
    public override float RechargeSeconds => CooldownTime > 0f ? CooldownTime : base.RechargeSeconds;

    private float SkillDamage => skillData != null ? skillData.skillDamage : 40f;
    private float SkillRadius => skillData != null ? skillData.skillRadius : 3f;
    private float CooldownTime => skillData != null ? skillData.cooldownTime : 6f;

    public LightningMage()
    {
        elements = HeroElement.Lightning;
        damage = 15f;
        attackSpeed = 0.67f;
        critChance = 0.25f;
        critMultiplier = 2.0f;
        attackRange = 8f;
    }

    private bool isAttacking = false;

    public Transform Stick;
    public GameObject LightningBall;

    private Vector3 idleLocalPos = new Vector3(-0.21f, 0.09f, 0.06f);
    private Vector3 idleEulerAngles = new Vector3(0f, 0f, 0f);
    private Vector3 isAttackingPos = new Vector3(-0.435f, -0.0025f, 0.06f);
    private Vector3 isAttackingEulerAngles = new Vector3(0f, 0f, -100f);

    public float StickEndZ = -100f;
    public float StickDuration = 0.15f;
    public float recoverDelay = 0.1f;

    [Header("Ultimate - Thunderstorm")]
    public LightningMageUltimate ultimateSkill;
    public GameObject lightningBoltPrefab;

    [Header("Skill Targeting")]
    [SerializeField] private GameObject targetingCirclePrefab;
    [SerializeField] private GameObject targetingCircleObject;
    [SerializeField] private float targetingCircleScaleMultiplier = 0.7f;

    [Header("Ultimate Dim Effect")]
    [SerializeField] private float dimAlpha = 0.65f;
    [SerializeField] private float dimFadeOutDuration = 0.25f;
    [SerializeField] private int dimSortingOrder = 9;

    private Transform spawnPoint;
    private bool isSelectingArea = false;
    private bool waitingForMouseRelease = false;
    private GameObject dimOverlayObject;
    private SpriteRenderer dimOverlayRenderer;
    private Coroutine dimFadeCoroutine;

    protected override void Awake()
    {
        elements = HeroElement.Lightning;
        base.Awake();
        if (CooldownTime > 0f) manaRegen = maxMana / CooldownTime;

        if (ultimateSkill == null)
        {
            ultimateSkill = GetComponent<LightningMageUltimate>();
        }
        if (ultimateSkill == null)
        {
            ultimateSkill = gameObject.AddComponent<LightningMageUltimate>();
        }
        if (ultimateSkill != null && ultimateSkill.lightningBoltPrefab == null && lightningBoltPrefab != null)
        {
            ultimateSkill.lightningBoltPrefab = lightningBoltPrefab;
        }

        if (targetingCircleObject == null && targetingCirclePrefab != null)
        {
            targetingCircleObject = Instantiate(targetingCirclePrefab);
        }
        if (targetingCircleObject == null)
        {
            targetingCircleObject = CreateFallbackTargetingCircle();
        }
        if (targetingCircleObject != null)
        {
            targetingCircleObject.SetActive(false);
        }

        EnsureDimOverlay();
    }

    private void EnsureDimOverlay()
    {
        if (dimOverlayObject != null) return;

        dimOverlayObject = new GameObject("LightningUltimateDimOverlay");
        dimOverlayRenderer = dimOverlayObject.AddComponent<SpriteRenderer>();
        Texture2D tex = Texture2D.whiteTexture;
        dimOverlayRenderer.sprite = Sprite.Create(
            tex,
            new Rect(0, 0, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            tex.width
        );
        dimOverlayRenderer.color = new Color(0f, 0f, 0f, dimAlpha);
        dimOverlayRenderer.sortingOrder = dimSortingOrder;
        dimOverlayObject.SetActive(false);
    }

    private void SetDimActive(bool active)
    {
        if (dimFadeCoroutine != null)
        {
            StopCoroutine(dimFadeCoroutine);
            dimFadeCoroutine = null;
        }

        if (!active)
        {
            if (dimOverlayObject != null)
            {
                dimOverlayObject.SetActive(false);
            }
            return;
        }

        EnsureDimOverlay();
        if (dimOverlayObject == null) return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            dimOverlayObject.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
            float height = cam.orthographic ? cam.orthographicSize * 2f + 4f : 24f;
            float width = cam.orthographic ? height * cam.aspect + 4f : 40f;
            dimOverlayObject.transform.localScale = new Vector3(width, height, 1f);
        }
        else
        {
            dimOverlayObject.transform.position = new Vector3(transform.position.x, transform.position.y, 0f);
            dimOverlayObject.transform.localScale = new Vector3(40f, 24f, 1f);
        }

        if (dimOverlayRenderer != null)
        {
            dimOverlayRenderer.sortingOrder = dimSortingOrder;
            dimOverlayRenderer.color = new Color(0f, 0f, 0f, dimAlpha);
        }
        dimOverlayObject.SetActive(true);
    }

    private void OnThunderstormFinished()
    {
        if (dimFadeCoroutine != null)
        {
            StopCoroutine(dimFadeCoroutine);
        }
        dimFadeCoroutine = StartCoroutine(FadeOutDimRoutine());
    }

    private IEnumerator FadeOutDimRoutine()
    {
        if (dimOverlayObject == null || dimOverlayRenderer == null || !dimOverlayObject.activeSelf)
        {
            dimFadeCoroutine = null;
            yield break;
        }

        float startAlpha = dimOverlayRenderer.color.a;
        float elapsed = 0f;
        while (elapsed < dimFadeOutDuration)
        {
            if (dimOverlayObject == null || dimOverlayRenderer == null) break;
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / Mathf.Max(dimFadeOutDuration, 0.001f)));
            dimOverlayRenderer.color = new Color(0f, 0f, 0f, alpha);
            yield return null;
        }

        if (dimOverlayObject != null)
        {
            dimOverlayObject.SetActive(false);
        }
        dimFadeCoroutine = null;
    }

    private GameObject CreateFallbackTargetingCircle()
    {
        GameObject circle = new GameObject("LightningTargetingCircle");
        SpriteRenderer sr = circle.AddComponent<SpriteRenderer>();
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color ringColor = new Color(1f, 0.92f, 0.2f, 0.85f);
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float outerR = size * 0.48f;
        float innerR = size * 0.42f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                tex.SetPixel(x, y, (d <= outerR && d >= innerR) ? ringColor : clear);
            }
        }
        tex.Apply();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        sr.sortingOrder = 4;
        return circle;
    }

    void Start()
    {
        Application.targetFrameRate = 60;
        if (Stick == null) Stick = transform.Find("Stick");
        if (Stick != null)
        {
            Stick.localPosition = idleLocalPos;
            Stick.localRotation = Quaternion.Euler(idleEulerAngles);
        }

        spawnPoint = transform.Find("SpawnPoint");
        if (LightningBall != null && LightningBall.transform.IsChildOf(transform))
        {
            LightningBall.SetActive(false);
        }
    }

    protected override void Update()
    {
        if (isSelectingArea)
        {
            if (waitingForMouseRelease)
            {
                if (!Input.GetMouseButton(0))
                {
                    waitingForMouseRelease = false;
                }
                return;
            }

            UpdateTargetingPosition();

            if (Input.GetMouseButtonDown(0))
            {
                Vector2 skillPosition = GetMouseWorldPosition();
                FinishSkillTargeting(keepDim: true);
                StartCoroutine(CastUltimateRoutine(skillPosition));
            }
            else if (Input.GetMouseButtonDown(1))
            {
                FinishSkillTargeting(keepDim: false);
                RefundSkillMana();
            }

            return;
        }

        base.Update();
    }

    public override void CancelActiveTargeting()
    {
        if (isSelectingArea)
        {
            FinishSkillTargeting(keepDim: false);
            RefundSkillMana();
        }
    }

    protected override bool CanUseSkill()
    {
        return !isSelectingArea && !isAttacking;
    }

    public override void UseSkill()
    {
        if (AutoSkill && target != null)
        {
            SetDimActive(true);
            StartCoroutine(CastUltimateRoutine(target.position));
            return;
        }

        BeginSkillTargeting();
    }

    private void BeginSkillTargeting()
    {
        isSelectingArea = true;
        waitingForMouseRelease = true;

        SkillFreezeController.BeginTargetingFreeze(this, $"{name} - Select Area");
        SetDimActive(true);

        if (targetingCircleObject != null)
        {
            SpriteRenderer[] circleRenderers = targetingCircleObject.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (SpriteRenderer sr in circleRenderers)
            {
                if (sr != null)
                {
                    sr.sortingOrder = dimSortingOrder + 1;
                }
            }

            targetingCircleObject.SetActive(true);
            targetingCircleObject.transform.localScale = Vector3.one * (SkillRadius * targetingCircleScaleMultiplier);
            UpdateTargetingPosition();
        }
    }

    private Vector2 GetMouseWorldPosition()
    {
        Camera cam = Camera.main;
        if (cam == null) return transform.position;

        Vector3 mousePosition = Input.mousePosition;
        mousePosition.z = -cam.transform.position.z;

        Vector3 worldPosition = cam.ScreenToWorldPoint(mousePosition);
        return new Vector2(worldPosition.x, worldPosition.y);
    }

    private void UpdateTargetingPosition()
    {
        if (targetingCircleObject == null) return;

        Vector2 pos = GetMouseWorldPosition();
        targetingCircleObject.transform.position = new Vector3(pos.x, pos.y, 0f);
    }

    private void FinishSkillTargeting(bool keepDim = false)
    {
        isSelectingArea = false;
        waitingForMouseRelease = false;
        SkillFreezeController.EndTargetingFreeze(this);

        if (targetingCircleObject != null)
        {
            targetingCircleObject.SetActive(false);
        }

        if (!keepDim)
        {
            SetDimActive(false);
        }
    }

    protected override void FindTarget()
    {
        target = FindNearestOnScreenEnemy(transform.position);
    }

    protected override void PerformAttack()
    {
        if (target == null || isAttacking) return;
        StartCoroutine(AttackRoutine());
    }

    IEnumerator AttackRoutine()
    {
        isAttacking = true;

        if (Stick != null)
        {
            Stick.localPosition = isAttackingPos;
            Quaternion startSlashRot = Quaternion.Euler(isAttackingEulerAngles);
            Quaternion endSlashRot = Quaternion.Euler(isAttackingEulerAngles.x, isAttackingEulerAngles.y, StickEndZ);
            Stick.localRotation = startSlashRot;

            float elapsed = 0f;
            while (elapsed < StickDuration)
            {
                elapsed += Time.deltaTime;
                Stick.localRotation = Quaternion.Slerp(startSlashRot, endSlashRot, elapsed / StickDuration);
                yield return null;
            }
            Stick.localRotation = endSlashRot;
        }

        Vector3 firePos = spawnPoint != null ? spawnPoint.position : transform.position;
        if (LightningBall != null && target != null)
        {
            GameObject clone = Instantiate(LightningBall, firePos, Quaternion.identity);
            clone.SetActive(true);

            LightningBallScript ballScript = clone.GetComponent<LightningBallScript>();
            if (ballScript != null)
            {
                ballScript.Initialize(target, firePos, CalculateDamageFromBase(damage));
            }
        }

        yield return new WaitForSeconds(recoverDelay);

        if (Stick != null)
        {
            Stick.localPosition = idleLocalPos;
            Stick.localRotation = Quaternion.Euler(idleEulerAngles);
        }
        isAttacking = false;
    }

    IEnumerator CastUltimateRoutine(Vector2 stormCenter)
    {
        isAttacking = true;

        if (Stick != null)
        {
            Stick.localPosition = isAttackingPos;
            Quaternion startSlashRot = Quaternion.Euler(isAttackingEulerAngles);
            Quaternion endSlashRot = Quaternion.Euler(isAttackingEulerAngles.x, isAttackingEulerAngles.y, StickEndZ);
            Stick.localRotation = startSlashRot;

            float elapsed = 0f;
            while (elapsed < StickDuration)
            {
                elapsed += Time.deltaTime;
                Stick.localRotation = Quaternion.Slerp(startSlashRot, endSlashRot, elapsed / StickDuration);
                yield return null;
            }
            Stick.localRotation = endSlashRot;
        }

        if (ultimateSkill != null)
        {
            ultimateSkill.strikeDamage = SkillDamage;
            ultimateSkill.stormRadius = SkillRadius;
            ultimateSkill.CastThunderstorm(stormCenter, enemyLayer, OnThunderstormFinished, this);
        }
        else
        {
            SetDimActive(false);
        }

        yield return new WaitForSeconds(recoverDelay);

        if (Stick != null)
        {
            Stick.localPosition = idleLocalPos;
            Stick.localRotation = Quaternion.Euler(idleEulerAngles);
        }
        isAttacking = false;
    }

    private void OnDisable()
    {
        if (isSelectingArea) FinishSkillTargeting(false);
        else SetDimActive(false);
    }

    private void OnDestroy()
    {
        if (isSelectingArea) FinishSkillTargeting(false);
        else SetDimActive(false);

        if (dimOverlayObject != null)
        {
            Destroy(dimOverlayObject);
            dimOverlayObject = null;
        }
    }
}
