using System.Collections;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Attaches a soft ground contact shadow, a clean tactical hex-base faction/turn aura,
    /// impact hit-flash, micro knockback recoil, and melee lunge anticipation to every character.
    /// Replaces harsh default QuickOutline blobs with refined tabletop miniature readability.
    /// </summary>
    public class CharacterVisualRig : MonoBehaviour
    {
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int FadeAlphaId = Shader.PropertyToID("_FadeAlpha");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static Material sharedShadowMat;
        private static Material sharedRingMat;
        private static Mesh sharedQuadMesh;

        private Character character;
        private Transform modelRoot;
        private Renderer[] modelRenderers;
        private MaterialPropertyBlock propBlock;
        private GameObject shadowObj;
        private LineRenderer auraRing;
        private Vector3 modelRestLocalPos;
        private bool restPosCaptured;

        private float hitFlashTimer;
        private float currentFade = 1f;
        private bool isActiveTurn;
        private bool isHovered;
        private bool isEnemy;

        private static readonly Color ActiveHeroAura = new Color(1.0f, 0.82f, 0.24f, 0.92f);
        private static readonly Color IdleHeroAura = new Color(0.24f, 0.78f, 0.92f, 0.45f);
        private static readonly Color EnemyAura = new Color(0.95f, 0.26f, 0.22f, 0.68f);
        private static readonly Color HoveredEnemyAura = new Color(1.0f, 0.42f, 0.22f, 0.95f);

        private void Awake()
        {
            character = GetComponent<Character>();
            isEnemy = character is Enemy;
            propBlock = new MaterialPropertyBlock();
            modelRoot = transform.childCount > 0 ? transform.GetChild(0) : transform;
            modelRenderers = modelRoot.GetComponentsInChildren<Renderer>(true);

            // Tame QuickOutline immediately so no bright electric-blue/white halo ever appears
            var outline = GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = false;
                outline.OutlineMode = Outline.Mode.OutlineVisible;
                outline.OutlineWidth = 2.0f;
            }

            CreateContactShadow();
            CreateBaseAuraRing();
        }

        private void Start()
        {
            StartCoroutine(CaptureRestPosAfterGroundAlign());
        }

        private IEnumerator CaptureRestPosAfterGroundAlign()
        {
            yield return null;
            yield return null;
            if (modelRoot != null && modelRoot != transform)
            {
                modelRestLocalPos = modelRoot.localPosition;
                restPosCaptured = true;
            }
        }

        private void Update()
        {
            if (character != null && character.IsDead)
            {
                if (auraRing != null && auraRing.gameObject.activeSelf) auraRing.gameObject.SetActive(false);
                if (shadowObj != null && shadowObj.activeSelf) shadowObj.SetActive(false);
                return;
            }

            UpdateHitFlash();
            UpdateAuraPulse();
        }

        public void SetSelected(bool active)
        {
            isActiveTurn = active;
            var outline = GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = false; // Ground hex aura replaces jagged 3D mesh outline
            }
            UpdateAuraAppearance();
        }

        public void SetHovered(bool hovered)
        {
            isHovered = hovered;
            UpdateAuraAppearance();
        }

        public void TriggerHitFlash(Vector3 hitFromWorldPos = default)
        {
            hitFlashTimer = 0.18f;
            ApplyShaderFloat(HitFlashId, 1f);
            if (gameObject.activeInHierarchy)
                StartCoroutine(KnockbackJiggleRoutine(hitFromWorldPos));
        }

        public void TriggerAttackLunge(Vector3 targetWorldPos)
        {
            if (!gameObject.activeInHierarchy) return;
            StartCoroutine(AttackLungeRoutine(targetWorldPos));
        }

        public void SetFadeAlpha(float alpha)
        {
            currentFade = Mathf.Clamp01(alpha);
            ApplyShaderFloat(FadeAlphaId, currentFade);
        }

        private void UpdateHitFlash()
        {
            if (hitFlashTimer <= 0f) return;
            hitFlashTimer -= Time.unscaledDeltaTime;
            float v = Mathf.Clamp01(hitFlashTimer / 0.18f);
            ApplyShaderFloat(HitFlashId, v * v);
        }

        private void UpdateAuraPulse()
        {
            if (auraRing == null || !auraRing.gameObject.activeSelf) return;

            float pulse = isActiveTurn
                ? 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 4.5f)
                : (isHovered ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 7f) : 1f);

            Color c = GetBaseAuraColor();
            c.a *= pulse;
            auraRing.startColor = c;
            auraRing.endColor = c;
        }

        private Color GetBaseAuraColor()
        {
            if (isEnemy) return isHovered ? HoveredEnemyAura : EnemyAura;
            return isActiveTurn ? ActiveHeroAura : IdleHeroAura;
        }

        private void UpdateAuraAppearance()
        {
            if (auraRing == null) return;
            Color c = GetBaseAuraColor();
            float width = isActiveTurn ? 0.085f : (isHovered ? 0.075f : 0.048f);
            float radius = isEnemy ? 0.78f : 0.68f;
            if (name.Contains("Bear")) radius = 0.94f;
            if (isActiveTurn) radius += 0.06f;

            auraRing.startWidth = width;
            auraRing.endWidth = width;
            auraRing.startColor = c;
            auraRing.endColor = c;

            // 6-sided pointy-top mini hex aura around character's feet
            for (int i = 0; i < 6; i++)
            {
                float angle = (60f * i - 30f) * Mathf.Deg2Rad;
                auraRing.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0.025f, Mathf.Sin(angle) * radius));
            }
        }

        private void CreateContactShadow()
        {
            shadowObj = new GameObject("ContactShadow");
            shadowObj.transform.SetParent(transform, false);
            shadowObj.transform.localPosition = new Vector3(0f, 0.016f, 0f);
            // Counteract root scale so shadow size is consistent in world units
            float invScale = transform.localScale.x > 0.01f ? 1f / transform.localScale.x : 1f;
            float shadowSize = name.Contains("Bear") ? 1.85f : 1.28f;
            shadowObj.transform.localScale = Vector3.one * (shadowSize * invScale);

            var mf = shadowObj.AddComponent<MeshFilter>();
            mf.sharedMesh = GetSharedQuadMesh();
            var mr = shadowObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetSharedShadowMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void CreateBaseAuraRing()
        {
            var go = new GameObject("UnitHexAura");
            go.transform.SetParent(transform, false);
            float invScale = transform.localScale.x > 0.01f ? 1f / transform.localScale.x : 1f;
            go.transform.localScale = Vector3.one * invScale;

            auraRing = go.AddComponent<LineRenderer>();
            auraRing.useWorldSpace = false;
            auraRing.loop = true;
            auraRing.positionCount = 6;
            auraRing.numCornerVertices = 2;
            auraRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            auraRing.receiveShadows = false;
            auraRing.sharedMaterial = GetSharedRingMaterial();
            UpdateAuraAppearance();
        }

        private IEnumerator KnockbackJiggleRoutine(Vector3 hitFromWorldPos)
        {
            if (modelRoot == null || modelRoot == transform) yield break;
            Vector3 rest = restPosCaptured ? modelRestLocalPos : modelRoot.localPosition;

            Vector3 pushWorld = hitFromWorldPos != default
                ? (transform.position - hitFromWorldPos)
                : -modelRoot.forward;
            pushWorld.y = 0f;
            if (pushWorld.sqrMagnitude < 0.001f) pushWorld = -transform.forward;
            Vector3 pushLocal = transform.InverseTransformDirection(pushWorld.normalized) * 0.22f;

            float duration = 0.20f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float bump = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                modelRoot.localPosition = rest + pushLocal * bump;
                yield return null;
            }
            modelRoot.localPosition = rest;
        }

        private IEnumerator AttackLungeRoutine(Vector3 targetWorldPos)
        {
            if (modelRoot == null || modelRoot == transform) yield break;
            Vector3 rest = restPosCaptured ? modelRestLocalPos : modelRoot.localPosition;

            Vector3 dirWorld = targetWorldPos - transform.position;
            dirWorld.y = 0f;
            if (dirWorld.sqrMagnitude < 0.001f) yield break;
            Vector3 lungeLocal = transform.InverseTransformDirection(dirWorld.normalized) * 0.32f;

            // Brief wind-up pull back -> snappy forward strike lunge -> settle
            float duration = 0.34f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float curve;
                if (t < 0.28f)
                    curve = -Mathf.Sin((t / 0.28f) * Mathf.PI * 0.5f) * 0.35f; // anticipation pullback
                else if (t < 0.62f)
                    curve = Mathf.Lerp(-0.35f, 1.0f, (t - 0.28f) / 0.34f);     // snap forward
                else
                    curve = Mathf.Lerp(1.0f, 0.0f, (t - 0.62f) / 0.38f);       // recover
                modelRoot.localPosition = rest + lungeLocal * curve;
                yield return null;
            }
            modelRoot.localPosition = rest;
        }

        private void ApplyShaderFloat(int propId, float val)
        {
            if (modelRenderers == null) return;
            for (int i = 0; i < modelRenderers.Length; i++)
            {
                var r = modelRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(propBlock);
                propBlock.SetFloat(propId, val);
                r.SetPropertyBlock(propBlock);
            }
        }

        private static Mesh GetSharedQuadMesh()
        {
            if (sharedQuadMesh != null) return sharedQuadMesh;
            sharedQuadMesh = new Mesh { name = "ContactShadowQuad" };
            sharedQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            sharedQuadMesh.uv = new[]
            {
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1)
            };
            sharedQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            sharedQuadMesh.RecalculateNormals();
            return sharedQuadMesh;
        }

        private static Material GetSharedShadowMaterial()
        {
            if (sharedShadowMat != null) return sharedShadowMat;
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            sharedShadowMat = new Material(s);

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * 0.52f;
                    tex.SetPixel(x, y, new Color(0.03f, 0.05f, 0.08f, a));
                }
            }
            tex.Apply();

            if (sharedShadowMat.HasProperty("_BaseMap")) sharedShadowMat.SetTexture("_BaseMap", tex);
            if (sharedShadowMat.HasProperty("_MainTex")) sharedShadowMat.SetTexture("_MainTex", tex);
            if (sharedShadowMat.HasProperty(BaseColorId)) sharedShadowMat.SetColor(BaseColorId, Color.white);
            if (sharedShadowMat.HasProperty("_Surface"))
            {
                sharedShadowMat.SetFloat("_Surface", 1f);
                sharedShadowMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                sharedShadowMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                sharedShadowMat.SetInt("_ZWrite", 0);
                sharedShadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            sharedShadowMat.renderQueue = 3001;
            return sharedShadowMat;
        }

        private static Material GetSharedRingMaterial()
        {
            if (sharedRingMat != null) return sharedRingMat;
            Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            sharedRingMat = new Material(s);
            sharedRingMat.renderQueue = 3016;
            return sharedRingMat;
        }
    }
}
