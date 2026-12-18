using System.Collections.Generic;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Renders surface-conforming, water-masked 3D elemental surfaces and airborne clouds.
    /// Extracts upward-facing land triangles (plus bridge decks on river crossings) directly
    /// from each HexCell's tile mesh so fire, wet puddles, oil, poison, and ice hug slopes,
    /// coastlines, riverbanks, and bridges WITHOUT ever floating over ocean or river water!
    /// Particles are sampled strictly inside those valid land triangles using stripped-safe
    /// procedural HLSL shaders.
    /// </summary>
    public class HexSurfaceVisualizer : MonoBehaviour
    {
        public const float WaterPlaneY = -0.18f;
        private const float LandClipMargin = 0.04f;
        private const int MaxActiveFireLights = 6;

        private static readonly Dictionary<string, CachedSurfaceMesh> meshCache = new Dictionary<string, CachedSurfaceMesh>();
        private static Material baseOverlayTemplate;
        private static Material matSoftParticle;
        private static Material matFlameParticle;
        private static Material matSparkParticle;
        private static Material matRippleParticle;
        private static int activeFireLights;

        private sealed class CachedSurfaceMesh
        {
            public Mesh mesh;
            public Vector3[] sampleVerts;
            public int[] sampleTris;
            public float[] cumAreas;
            public float totalArea;
            public Mesh emitterMesh;
        }

        private MeshRenderer overlayRenderer;
        private MeshFilter overlayFilter;
        private Material overlayMat;
        private ParticleSystem mainParticles;
        private ParticleSystem secondaryParticles; // embers / ripples / mist
        private ParticleSystem cloudParticles;
        private Light flickerLight;
        private float lightPhase;
        private bool ownsFireLight;
        private CachedSurfaceMesh currentCache;

        private void Awake()
        {
            lightPhase = Random.value * 100f;
        }

        private void OnDestroy()
        {
            ReleaseFireLight();
            if (overlayMat != null) Destroy(overlayMat);
        }

        private void Update()
        {
            if (flickerLight != null && flickerLight.enabled)
            {
                float n = Mathf.Sin(Time.time * 9.5f + lightPhase) * 0.5f + Mathf.Sin(Time.time * 16.3f + lightPhase * 1.7f) * 0.3f;
                flickerLight.intensity = 1.65f + n * 0.55f;
            }
        }

        public void Refresh(HexCell cell)
        {
            if (cell == null) return;

            currentCache = GetOrBuildConformingMesh(cell);
            UpdateOverlay(cell.surface, currentCache);
            UpdateSurfaceParticles(cell.surface, currentCache, cell);
            UpdateCloudParticles(cell.cloud, cell);
            UpdateFireLight(cell.surface, cell);
        }

        private static CachedSurfaceMesh GetOrBuildConformingMesh(HexCell cell)
        {
            // Cache key includes base tile mesh + whether bridge exists + world Y bucket (so elevation 0 vs 1/2 clip cleanly)
            var baseFilters = cell.GetComponentsInChildren<MeshFilter>(true);
            int keyHash = 17;
            keyHash = keyHash * 31 + Mathf.RoundToInt(cell.transform.position.y * 100f);
            keyHash = keyHash * 31 + (cell.isSlope ? 1 : 0);
            int includedCount = 0;

            var validFilters = new List<MeshFilter>(2);
            foreach (var mf in baseFilters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string goName = mf.gameObject.name;
                // Ignore props, cliff bases, markers, and our own overlay
                if (goName.StartsWith("SurfaceOverlay") || goName.StartsWith("Prop_") || goName.StartsWith("CliffBase_"))
                    continue;
                if (goName.StartsWith("Hex_") || mf.transform == cell.transform || goName.Contains("Bridge"))
                {
                    validFilters.Add(mf);
                    keyHash = keyHash * 31 + mf.sharedMesh.GetEntityId().GetHashCode();
                    keyHash = keyHash * 31 + Mathf.RoundToInt(mf.transform.localPosition.y * 100f);
                    keyHash = keyHash * 31 + Mathf.RoundToInt(mf.transform.localEulerAngles.y);
                    includedCount++;
                }
            }
            if (includedCount == 0 && baseFilters.Length > 0 && baseFilters[0] != null && baseFilters[0].sharedMesh != null)
            {
                validFilters.Add(baseFilters[0]);
                keyHash = keyHash * 31 + baseFilters[0].sharedMesh.GetEntityId().GetHashCode();
            }

            string cacheKey = $"{keyHash}_{cell.elevation}";
            if (meshCache.TryGetValue(cacheKey, out var cached) && cached.mesh != null)
                return cached;

            var outVerts = new List<Vector3>(128);
            var outNorms = new List<Vector3>(128);
            var outUvs = new List<Vector2>(128);
            var outTris = new List<int>(192);
            var sampleVerts = new List<Vector3>(128);
            var sampleTris = new List<int>(192);
            var areas = new List<float>(64);

            Matrix4x4 invRoot = cell.transform.worldToLocalMatrix;
            float minLocalLandY = (WaterPlaneY + LandClipMargin) - cell.transform.position.y;
            bool isBridgeTile = cell.isRiver && cell.isRoad;

            foreach (var mf in validFilters)
            {
                var src = mf.sharedMesh;
                if (!src.isReadable) continue;

                var verts = src.vertices;
                var tris = src.triangles;
                Matrix4x4 toRoot = invRoot * mf.transform.localToWorldMatrix;
                bool isBridgeMesh = mf.gameObject.name.Contains("Bridge");

                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 v0 = toRoot.MultiplyPoint3x4(verts[tris[i]]);
                    Vector3 v1 = toRoot.MultiplyPoint3x4(verts[tris[i + 1]]);
                    Vector3 v2 = toRoot.MultiplyPoint3x4(verts[tris[i + 2]]);

                    Vector3 faceNormal = Vector3.Cross(v1 - v0, v2 - v0);
                    float area = faceNormal.magnitude * 0.5f;
                    if (area < 0.0005f) continue;
                    faceNormal /= (area * 2f);

                    // Upward-facing walkable/surface faces only (skips cliff walls, bridge undersides, riverbanks!)
                    if (faceNormal.y < 0.52f) continue;

                    // Reject underwater riverbed / submerged shore triangles strictly
                    float minY = Mathf.Min(v0.y, Mathf.Min(v1.y, v2.y));
                    float avgY = (v0.y + v1.y + v2.y) / 3f;
                    if (avgY < minLocalLandY || minY < minLocalLandY - 0.06f) continue;

                    // On river crossing tiles, skip low side-banks inside the recessed river bed unless they are the bridge deck or upper banks
                    if (isBridgeTile && !isBridgeMesh && avgY < -0.02f) continue;

                    // Keep triangles tightly within the hex footprint (never bleeding off cliffs)
                    Vector3 centroid = (v0 + v1 + v2) / 3f;
                    float horizDist = Mathf.Sqrt(centroid.x * centroid.x + centroid.z * centroid.z);
                    if (horizDist > 1.06f) continue;

                    float lift = isBridgeMesh ? 0.028f : 0.024f;
                    int baseIdx = outVerts.Count;
                    Vector3 p0 = v0 + faceNormal * lift;
                    Vector3 p1 = v1 + faceNormal * lift;
                    Vector3 p2 = v2 + faceNormal * lift;

                    outVerts.Add(p0); outVerts.Add(p1); outVerts.Add(p2);
                    outNorms.Add(faceNormal); outNorms.Add(faceNormal); outNorms.Add(faceNormal);
                    outUvs.Add(new Vector2(Mathf.Clamp01(new Vector2(v0.x, v0.z).magnitude / 1.02f), 0f));
                    outUvs.Add(new Vector2(Mathf.Clamp01(new Vector2(v1.x, v1.z).magnitude / 1.02f), 0f));
                    outUvs.Add(new Vector2(Mathf.Clamp01(new Vector2(v2.x, v2.z).magnitude / 1.02f), 0f));
                    outTris.Add(baseIdx); outTris.Add(baseIdx + 1); outTris.Add(baseIdx + 2);

                    // Emitter mesh only samples interior safe positions so flames/ripples stay cleanly on land
                    sampleVerts.Add(p0); sampleVerts.Add(p1); sampleVerts.Add(p2);
                    sampleTris.Add(baseIdx); sampleTris.Add(baseIdx + 1); sampleTris.Add(baseIdx + 2);
                    areas.Add(area);
                }
            }

            // Fallback flat hex only if mesh wasn't readable (e.g. headless unit test dummy)
            if (outVerts.Count == 0)
            {
                BuildFallbackHex(outVerts, outNorms, outUvs, outTris, sampleVerts, sampleTris, areas, cell);
            }

            var mesh = new Mesh { name = $"ConformingSurface_{cacheKey}" };
            mesh.SetVertices(outVerts);
            mesh.SetNormals(outNorms);
            mesh.SetUVs(0, outUvs);
            mesh.SetTriangles(outTris, 0);
            mesh.RecalculateBounds();

            var emitterMesh = new Mesh { name = $"ConformingEmitter_{cacheKey}" };
            emitterMesh.SetVertices(sampleVerts);
            emitterMesh.SetNormals(outNorms);
            emitterMesh.SetTriangles(sampleTris, 0);
            emitterMesh.RecalculateBounds();

            float total = 0f;
            var cum = new float[areas.Count];
            for (int i = 0; i < areas.Count; i++)
            {
                total += areas[i];
                cum[i] = total;
            }

            var result = new CachedSurfaceMesh
            {
                mesh = mesh,
                emitterMesh = emitterMesh,
                sampleVerts = sampleVerts.ToArray(),
                sampleTris = sampleTris.ToArray(),
                cumAreas = cum,
                totalArea = total
            };
            meshCache[cacheKey] = result;
            return result;
        }

        private static void BuildFallbackHex(
            List<Vector3> outVerts, List<Vector3> outNorms, List<Vector2> outUvs, List<int> outTris,
            List<Vector3> sVerts, List<int> sTris, List<float> areas, HexCell cell)
        {
            float y = (cell.SurfaceWorldY - cell.transform.position.y) + 0.025f;
            const float radius = 0.94f;
            outVerts.Add(new Vector3(0f, y, 0f));
            outNorms.Add(Vector3.up);
            outUvs.Add(Vector2.zero);
            sVerts.Add(new Vector3(0f, y, 0f));

            for (int i = 0; i < 6; i++)
            {
                float a = (60f * i - 30f) * Mathf.Deg2Rad;
                var pt = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                outVerts.Add(pt);
                outNorms.Add(Vector3.up);
                outUvs.Add(new Vector2(0.95f, i / 6f));
                sVerts.Add(pt);
            }
            for (int i = 0; i < 6; i++)
            {
                int i1 = 1 + ((i + 1) % 6);
                int i2 = 1 + i;
                outTris.Add(0); outTris.Add(i1); outTris.Add(i2);
                sTris.Add(0); sTris.Add(i1); sTris.Add(i2);
                areas.Add(0.35f);
            }
        }

        private void UpdateOverlay(SurfaceType surface, CachedSurfaceMesh cache)
        {
            if (surface == SurfaceType.None || cache == null || cache.mesh == null)
            {
                if (overlayRenderer != null) overlayRenderer.gameObject.SetActive(false);
                return;
            }

            if (overlayRenderer == null)
            {
                var go = new GameObject("SurfaceOverlay");
                go.transform.SetParent(transform, false);
                overlayFilter = go.AddComponent<MeshFilter>();
                overlayRenderer = go.AddComponent<MeshRenderer>();

                var template = GetOverlayTemplate();
                overlayMat = template != null ? new Material(template) : new Material(Shader.Find("ProjectDungeons/StylizedHexSurface_URP") ?? Shader.Find("Sprites/Default"));
                overlayRenderer.sharedMaterial = overlayMat;
                overlayRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                overlayRenderer.receiveShadows = false;
            }

            overlayFilter.sharedMesh = cache.mesh;
            overlayRenderer.transform.localPosition = Vector3.zero;
            overlayRenderer.transform.localRotation = Quaternion.identity;
            overlayRenderer.transform.localScale = Vector3.one;

            ApplySurfaceMaterialStyle(surface);
            overlayRenderer.gameObject.SetActive(true);
        }

        private void ApplySurfaceMaterialStyle(SurfaceType surface)
        {
            if (overlayMat == null) return;

            Color primary, secondary, emission;
            float mode = 0f, flow = 1.0f, scale = 3.2f, pulse = 2.0f;

            switch (surface)
            {
                case SurfaceType.Fire:
                    primary = new Color(1.0f, 0.44f, 0.06f, 0.92f);
                    secondary = new Color(0.24f, 0.08f, 0.04f, 0.65f);
                    emission = new Color(1.25f, 0.46f, 0.08f, 1f);
                    mode = 1f; flow = 1.45f; scale = 3.4f; pulse = 4.6f;
                    break;
                case SurfaceType.Poison:
                    primary = new Color(0.28f, 0.84f, 0.16f, 0.82f);
                    secondary = new Color(0.08f, 0.28f, 0.08f, 0.78f);
                    emission = new Color(0.32f, 0.95f, 0.16f, 1f);
                    mode = 2f; flow = 0.85f; scale = 3.4f; pulse = 2.5f;
                    break;
                case SurfaceType.Ice:
                    primary = new Color(0.80f, 0.95f, 1.0f, 0.80f);
                    secondary = new Color(0.38f, 0.68f, 0.88f, 0.72f);
                    emission = new Color(0.20f, 0.44f, 0.65f, 1f);
                    mode = 3f; flow = 0.12f; scale = 4.2f; pulse = 1.2f;
                    break;
                case SurfaceType.ElectrifiedWater:
                    primary = new Color(0.14f, 0.54f, 0.88f, 0.82f);
                    secondary = new Color(0.05f, 0.18f, 0.40f, 0.78f);
                    emission = new Color(0.45f, 1.15f, 1.60f, 1f);
                    mode = 4f; flow = 2.2f; scale = 3.6f; pulse = 7.5f;
                    break;
                case SurfaceType.Oil:
                    primary = new Color(0.07f, 0.07f, 0.10f, 0.90f);
                    secondary = new Color(0.03f, 0.03f, 0.05f, 0.92f);
                    emission = Color.black;
                    mode = 5f; flow = 0.35f; scale = 2.8f; pulse = 1.0f;
                    break;
                case SurfaceType.Blood:
                    primary = new Color(0.58f, 0.05f, 0.07f, 0.84f);
                    secondary = new Color(0.24f, 0.02f, 0.03f, 0.86f);
                    emission = new Color(0.10f, 0.01f, 0.01f, 1f);
                    mode = 6f; flow = 0.25f; scale = 3.0f; pulse = 1.0f;
                    break;
                default: // Water / Wet on land
                    primary = new Color(0.18f, 0.62f, 0.92f, 0.68f);
                    secondary = new Color(0.06f, 0.28f, 0.52f, 0.62f);
                    emission = new Color(0.08f, 0.24f, 0.40f, 1f);
                    mode = 0f; flow = 0.85f; scale = 3.2f; pulse = 1.4f;
                    break;
            }

            if (overlayMat.HasProperty("_BaseColor")) overlayMat.SetColor("_BaseColor", primary);
            if (overlayMat.HasProperty("_SecondaryColor")) overlayMat.SetColor("_SecondaryColor", secondary);
            if (overlayMat.HasProperty("_EmissionColor")) overlayMat.SetColor("_EmissionColor", emission);
            if (overlayMat.HasProperty("_SurfaceMode")) overlayMat.SetFloat("_SurfaceMode", mode);
            if (overlayMat.HasProperty("_FlowSpeed")) overlayMat.SetFloat("_FlowSpeed", flow);
            if (overlayMat.HasProperty("_NoiseScale")) overlayMat.SetFloat("_NoiseScale", scale);
            if (overlayMat.HasProperty("_PulseSpeed")) overlayMat.SetFloat("_PulseSpeed", pulse);
            if (overlayMat.HasProperty("_WaterClipY")) overlayMat.SetFloat("_WaterClipY", WaterPlaneY + LandClipMargin * 0.5f);
            if (overlayMat.HasProperty("_UseWaterClip")) overlayMat.SetFloat("_UseWaterClip", 1f);
        }

        private void UpdateSurfaceParticles(SurfaceType surface, CachedSurfaceMesh cache, HexCell cell)
        {
            if (surface == SurfaceType.None || surface == SurfaceType.Oil || cache == null || cache.emitterMesh == null)
            {
                StopAndClear(mainParticles);
                StopAndClear(secondaryParticles);
                return;
            }

            // Primary emitter follows EXACT land triangle mesh (zero flames/ripples over ocean or riverbed!)
            if (mainParticles == null) mainParticles = CreateMeshParticleSystem("SurfaceMainParticles");
            if (secondaryParticles == null) secondaryParticles = CreateMeshParticleSystem("SurfaceSecondaryParticles");

            ConfigureShapeToLandMesh(mainParticles, cache.emitterMesh, 0.04f);
            ConfigureShapeToLandMesh(secondaryParticles, cache.emitterMesh, 0.03f);

            var mainRend = mainParticles.GetComponent<ParticleSystemRenderer>();
            var secRend = secondaryParticles.GetComponent<ParticleSystemRenderer>();
            var m1 = mainParticles.main;
            var e1 = mainParticles.emission;
            var v1 = mainParticles.velocityOverLifetime;
            v1.enabled = true;

            var m2 = secondaryParticles.main;
            var e2 = secondaryParticles.emission;
            var v2 = secondaryParticles.velocityOverLifetime;
            v2.enabled = true;

            switch (surface)
            {
                case SurfaceType.Fire:
                    // Rising stylized teardrop flame tongues (additive glow!)
                    mainRend.sharedMaterial = GetFlameParticleMat();
                    mainRend.renderMode = ParticleSystemRenderMode.Billboard;
                    m1.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.78f, 0.18f, 0.92f), new Color(1.0f, 0.28f, 0.04f, 0.85f));
                    m1.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.54f);
                    m1.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
                    m1.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
                    m1.maxParticles = 24;
                    v1.y = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
                    e1.rateOverTime = 16f;
                    mainParticles.Play();

                    // Floating golden embers + soft warm smoke wisps
                    secRend.sharedMaterial = GetSparkParticleMat();
                    secRend.renderMode = ParticleSystemRenderMode.Billboard;
                    m2.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.88f, 0.36f, 0.95f), new Color(1.0f, 0.45f, 0.12f, 0.85f));
                    m2.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                    m2.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                    m2.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
                    m2.maxParticles = 18;
                    v2.y = new ParticleSystem.MinMaxCurve(0.75f, 1.45f);
                    e2.rateOverTime = 8f;
                    secondaryParticles.Play();
                    break;

                case SurfaceType.Water:
                    // Crisp horizontal expanding concentric puddle ripple rings!
                    mainRend.sharedMaterial = GetRippleParticleMat();
                    mainRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                    m1.startColor = new ParticleSystem.MinMaxGradient(new Color(0.84f, 0.96f, 1.0f, 0.58f), new Color(0.45f, 0.82f, 1.0f, 0.42f));
                    m1.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
                    m1.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0f);
                    m1.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
                    m1.maxParticles = 10;
                    v1.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                    e1.rateOverTime = 4.2f;
                    mainParticles.Play();

                    // Tiny glistening moisture/mist sparkles
                    secRend.sharedMaterial = GetSparkParticleMat();
                    secRend.renderMode = ParticleSystemRenderMode.Billboard;
                    m2.startColor = new ParticleSystem.MinMaxGradient(new Color(0.78f, 0.95f, 1.0f, 0.55f), new Color(0.55f, 0.85f, 1.0f, 0.35f));
                    m2.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                    m2.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
                    m2.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
                    m2.maxParticles = 8;
                    v2.y = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
                    e2.rateOverTime = 3.5f;
                    secondaryParticles.Play();
                    break;

                case SurfaceType.ElectrifiedWater:
                    mainRend.sharedMaterial = GetSparkParticleMat();
                    mainRend.renderMode = ParticleSystemRenderMode.Billboard;
                    m1.startColor = new ParticleSystem.MinMaxGradient(new Color(0.76f, 0.98f, 1.0f, 0.98f), new Color(0.26f, 0.76f, 1.0f, 0.90f));
                    m1.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
                    m1.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.05f);
                    m1.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
                    m1.maxParticles = 20;
                    v1.y = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
                    e1.rateOverTime = 16f;
                    mainParticles.Play();

                    secRend.sharedMaterial = GetRippleParticleMat();
                    secRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                    m2.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.92f, 1.0f, 0.65f));
                    m2.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
                    m2.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0f);
                    m2.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.72f);
                    m2.maxParticles = 8;
                    v2.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                    e2.rateOverTime = 4f;
                    secondaryParticles.Play();
                    break;

                case SurfaceType.Poison:
                    mainRend.sharedMaterial = GetSoftParticleMat();
                    mainRend.renderMode = ParticleSystemRenderMode.Billboard;
                    m1.startColor = new ParticleSystem.MinMaxGradient(new Color(0.48f, 0.96f, 0.22f, 0.68f), new Color(0.16f, 0.62f, 0.12f, 0.44f));
                    m1.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
                    m1.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
                    m1.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.25f);
                    m1.maxParticles = 14;
                    v1.y = new ParticleSystem.MinMaxCurve(0.20f, 0.45f);
                    e1.rateOverTime = 7.5f;
                    mainParticles.Play();

                    StopAndClear(secondaryParticles);
                    break;

                case SurfaceType.Ice:
                    mainRend.sharedMaterial = GetSparkParticleMat();
                    mainRend.renderMode = ParticleSystemRenderMode.Billboard;
                    m1.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.98f, 1.0f, 0.85f), new Color(0.55f, 0.86f, 1.0f, 0.50f));
                    m1.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
                    m1.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
                    m1.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                    m1.maxParticles = 10;
                    v1.y = new ParticleSystem.MinMaxCurve(0.04f, 0.16f);
                    e1.rateOverTime = 5f;
                    mainParticles.Play();

                    StopAndClear(secondaryParticles);
                    break;

                default: // Blood
                    StopAndClear(mainParticles);
                    StopAndClear(secondaryParticles);
                    break;
            }
        }

        private void UpdateCloudParticles(CloudType cloud, HexCell cell)
        {
            if (cloud == CloudType.None)
            {
                StopAndClear(cloudParticles);
                return;
            }

            if (cloudParticles == null)
                cloudParticles = CreateMeshParticleSystem("CloudParticles");

            var shape = cloudParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.65f;
            float localTopY = cell.SurfaceWorldY - cell.transform.position.y;
            cloudParticles.transform.localPosition = new Vector3(0f, localTopY + 0.65f, 0f);

            var rend = cloudParticles.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = GetSoftParticleMat();
            rend.renderMode = ParticleSystemRenderMode.Billboard;

            var main = cloudParticles.main;
            var emission = cloudParticles.emission;
            Color c = SurfaceInfo.GetCloudColor(cloud);
            main.startColor = new ParticleSystem.MinMaxGradient(c, new Color(c.r * 0.78f, c.g * 0.78f, c.b * 0.78f, c.a * 0.52f));
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.82f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.maxParticles = 18;
            emission.rateOverTime = cloud == CloudType.ElectrifiedSteam ? 12f : 7f;
            cloudParticles.Play();
        }

        private void UpdateFireLight(SurfaceType surface, HexCell cell)
        {
            if (surface == SurfaceType.Fire)
            {
                if (flickerLight == null && activeFireLights < MaxActiveFireLights)
                {
                    var go = new GameObject("FireGlowLight");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(0f, (cell.SurfaceWorldY - cell.transform.position.y) + 0.65f, 0f);
                    flickerLight = go.AddComponent<Light>();
                    flickerLight.type = LightType.Point;
                    flickerLight.color = new Color(1.0f, 0.52f, 0.14f);
                    flickerLight.range = 4.2f;
                    flickerLight.intensity = 1.65f;
                    flickerLight.shadows = LightShadows.None;
                    ownsFireLight = true;
                    activeFireLights++;
                }
                if (flickerLight != null) flickerLight.enabled = true;
            }
            else
            {
                ReleaseFireLight();
            }
        }

        private void ReleaseFireLight()
        {
            if (flickerLight != null) flickerLight.enabled = false;
            if (ownsFireLight)
            {
                ownsFireLight = false;
                activeFireLights = Mathf.Max(0, activeFireLights - 1);
            }
        }

        private static void StopAndClear(ParticleSystem ps)
        {
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private static void ConfigureShapeToLandMesh(ParticleSystem ps, Mesh emitterMesh, float yLift)
        {
            ps.transform.localPosition = new Vector3(0f, yLift, 0f);
            ps.transform.localRotation = Quaternion.identity;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Mesh;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.mesh = emitterMesh;
        }

        private ParticleSystem CreateMeshParticleSystem(string goName)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            main.playOnAwake = false;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.20f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = grad;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.35f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = GetSoftParticleMat();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static Material GetOverlayTemplate()
        {
            if (baseOverlayTemplate != null) return baseOverlayTemplate;
            baseOverlayTemplate = Resources.Load<Material>("Materials/StylizedHexSurface_URP");
            return baseOverlayTemplate;
        }

        private static Material GetSoftParticleMat()
        {
            if (matSoftParticle != null) return matSoftParticle;
            matSoftParticle = Resources.Load<Material>("Materials/SurfaceParticleSoft_URP");
            if (matSoftParticle == null)
            {
                matSoftParticle = new Material(Shader.Find("ProjectDungeons/SurfaceParticle_URP") ?? Shader.Find("Sprites/Default"));
                if (matSoftParticle.HasProperty("_ShapeMode")) matSoftParticle.SetFloat("_ShapeMode", 0f);
            }
            return matSoftParticle;
        }

        private static Material GetFlameParticleMat()
        {
            if (matFlameParticle != null) return matFlameParticle;
            matFlameParticle = Resources.Load<Material>("Materials/SurfaceParticleFlame_URP");
            if (matFlameParticle == null)
            {
                matFlameParticle = new Material(Shader.Find("ProjectDungeons/SurfaceParticleAdditive_URP") ?? Shader.Find("ProjectDungeons/SurfaceParticle_URP") ?? Shader.Find("Sprites/Default"));
                if (matFlameParticle.HasProperty("_ShapeMode")) matFlameParticle.SetFloat("_ShapeMode", 1f);
            }
            return matFlameParticle;
        }

        private static Material GetSparkParticleMat()
        {
            if (matSparkParticle != null) return matSparkParticle;
            matSparkParticle = Resources.Load<Material>("Materials/SurfaceParticleSpark_URP");
            if (matSparkParticle == null)
            {
                matSparkParticle = new Material(Shader.Find("ProjectDungeons/SurfaceParticleAdditive_URP") ?? Shader.Find("ProjectDungeons/SurfaceParticle_URP") ?? Shader.Find("Sprites/Default"));
                if (matSparkParticle.HasProperty("_ShapeMode")) matSparkParticle.SetFloat("_ShapeMode", 2f);
            }
            return matSparkParticle;
        }

        private static Material GetRippleParticleMat()
        {
            if (matRippleParticle != null) return matRippleParticle;
            matRippleParticle = Resources.Load<Material>("Materials/SurfaceParticleRipple_URP");
            if (matRippleParticle == null)
            {
                matRippleParticle = new Material(Shader.Find("ProjectDungeons/SurfaceParticle_URP") ?? Shader.Find("Sprites/Default"));
                if (matRippleParticle.HasProperty("_ShapeMode")) matRippleParticle.SetFloat("_ShapeMode", 3f);
            }
            return matRippleParticle;
        }
    }
}
