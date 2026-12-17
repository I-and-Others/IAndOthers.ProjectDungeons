using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Renders 3D URP-compatible elemental surfaces and airborne clouds on a HexCell:
    /// a glowing puddle/overlay cap at the hex surface height plus procedural
    /// particle effects (flames, toxic miasma, electric arcs, steam, smoke).
    /// </summary>
    public class HexSurfaceVisualizer : MonoBehaviour
    {
        private Renderer overlayRenderer;
        private Material overlayMat;
        private ParticleSystem surfaceParticles;
        private ParticleSystem cloudParticles;
        private static Material sharedParticleMat;

        public void Refresh(HexCell cell)
        {
            if (cell == null) return;

            float localTopY = cell.SurfaceWorldY - cell.transform.position.y;
            UpdateOverlay(cell.surface, localTopY);
            UpdateSurfaceParticles(cell.surface, localTopY);
            UpdateCloudParticles(cell.cloud, localTopY);
        }

        private void UpdateOverlay(SurfaceType surface, float localTopY)
        {
            if (surface == SurfaceType.None)
            {
                if (overlayRenderer != null) overlayRenderer.gameObject.SetActive(false);
                return;
            }

            if (overlayRenderer == null)
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = "SurfaceOverlay";
                disc.transform.SetParent(transform, false);
                var col = disc.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }

                overlayRenderer = disc.GetComponent<Renderer>();
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                overlayMat = new Material(urpLit);
                if (overlayMat.HasProperty("_Surface"))
                {
                    overlayMat.SetFloat("_Surface", 1f); // Transparent
                    overlayMat.SetFloat("_Blend", 0f);
                    overlayMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    overlayMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    overlayMat.SetInt("_ZWrite", 0);
                    overlayMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    overlayMat.renderQueue = 3000;
                }
                if (overlayMat.HasProperty("_Smoothness"))
                    overlayMat.SetFloat("_Smoothness", 0.85f);
                overlayRenderer.sharedMaterial = overlayMat;
                overlayRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            overlayRenderer.transform.localPosition = new Vector3(0f, localTopY + 0.025f, 0f);
            overlayRenderer.transform.localScale = new Vector3(1.75f, 0.018f, 1.75f);

            Color baseCol = SurfaceInfo.GetTint(surface);
            Color emission = SurfaceInfo.GetEmission(surface);
            if (overlayMat.HasProperty("_BaseColor"))
                overlayMat.SetColor("_BaseColor", baseCol);
            else
                overlayMat.color = baseCol;

            if (overlayMat.HasProperty("_EmissionColor"))
            {
                if (emission != Color.black)
                {
                    overlayMat.EnableKeyword("_EMISSION");
                    overlayMat.SetColor("_EmissionColor", emission);
                }
                else
                {
                    overlayMat.DisableKeyword("_EMISSION");
                    overlayMat.SetColor("_EmissionColor", Color.black);
                }
            }

            if (overlayMat.HasProperty("_Smoothness"))
            {
                overlayMat.SetFloat("_Smoothness",
                    surface == SurfaceType.Oil ? 0.95f :
                    surface == SurfaceType.Water || surface == SurfaceType.ElectrifiedWater ? 0.9f :
                    surface == SurfaceType.Ice ? 0.82f : 0.4f);
            }

            overlayRenderer.gameObject.SetActive(true);
        }

        private void UpdateSurfaceParticles(SurfaceType surface, float localTopY)
        {
            if (surface == SurfaceType.None || surface == SurfaceType.Oil)
            {
                if (surfaceParticles != null) surfaceParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            if (surfaceParticles == null)
                surfaceParticles = CreateParticleSystem("SurfaceParticles", localTopY + 0.06f);

            surfaceParticles.transform.localPosition = new Vector3(0f, localTopY + 0.06f, 0f);

            var main = surfaceParticles.main;
            var emission = surfaceParticles.emission;
            var shape = surfaceParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.72f;

            switch (surface)
            {
                case SurfaceType.Fire:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.15f, 0.95f), new Color(1f, 0.22f, 0.02f, 0.85f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
                    emission.rateOverTime = 16f;
                    break;
                case SurfaceType.Poison:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.4f, 0.95f, 0.2f, 0.7f), new Color(0.15f, 0.65f, 0.12f, 0.5f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
                    emission.rateOverTime = 9f;
                    break;
                case SurfaceType.ElectrifiedWater:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.6f, 0.95f, 1f, 0.95f), new Color(0.2f, 0.65f, 1f, 0.8f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
                    emission.rateOverTime = 14f;
                    break;
                case SurfaceType.Ice:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.97f, 1f, 0.8f), new Color(0.55f, 0.85f, 1f, 0.45f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                    emission.rateOverTime = 5f;
                    break;
                default: // Water / Blood subtle shimmer
                    main.startColor = SurfaceInfo.GetTint(surface);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
                    emission.rateOverTime = 3f;
                    break;
            }

            if (!surfaceParticles.isPlaying) surfaceParticles.Play();
        }

        private void UpdateCloudParticles(CloudType cloud, float localTopY)
        {
            if (cloud == CloudType.None)
            {
                if (cloudParticles != null) cloudParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            if (cloudParticles == null)
                cloudParticles = CreateParticleSystem("CloudParticles", localTopY + 0.7f);

            cloudParticles.transform.localPosition = new Vector3(0f, localTopY + 0.7f, 0f);

            var main = cloudParticles.main;
            var emission = cloudParticles.emission;
            var shape = cloudParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.78f;

            Color c = SurfaceInfo.GetCloudColor(cloud);
            main.startColor = new ParticleSystem.MinMaxGradient(c, new Color(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f, c.a * 0.6f));
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.0f);
            emission.rateOverTime = cloud == CloudType.ElectrifiedSteam ? 14f : 9f;

            if (!cloudParticles.isPlaying) cloudParticles.Play();
        }

        private ParticleSystem CreateParticleSystem(string goName, float localY)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, localY, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = grad;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = GetSharedParticleMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private static Material GetSharedParticleMaterial()
        {
            if (sharedParticleMat != null) return sharedParticleMat;
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            sharedParticleMat = new Material(s);

            // Generate a smooth radial circle texture so particles never draw as grey squares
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
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();

            if (sharedParticleMat.HasProperty("_BaseMap"))
                sharedParticleMat.SetTexture("_BaseMap", tex);
            if (sharedParticleMat.HasProperty("_MainTex"))
                sharedParticleMat.SetTexture("_MainTex", tex);
            if (sharedParticleMat.HasProperty("_Surface"))
                sharedParticleMat.SetFloat("_Surface", 1f);
            if (sharedParticleMat.HasProperty("_Blend"))
                sharedParticleMat.SetFloat("_Blend", 0f);
            sharedParticleMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            sharedParticleMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            sharedParticleMat.SetInt("_ZWrite", 0);
            sharedParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            sharedParticleMat.renderQueue = 3005;
            if (sharedParticleMat.HasProperty("_BaseColor"))
                sharedParticleMat.SetColor("_BaseColor", Color.white);
            return sharedParticleMat;
        }
    }
}
