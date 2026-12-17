using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Renders 3D URP-compatible DOS2-style elemental surfaces and airborne clouds
    /// using a custom pointy-top hex mesh and animated StylizedHexSurface_URP shader
    /// plus layered procedural particle effects.
    /// </summary>
    public class HexSurfaceVisualizer : MonoBehaviour
    {
        private Renderer overlayRenderer;
        private Material overlayMat;
        private ParticleSystem surfaceParticles;
        private ParticleSystem cloudParticles;
        private static Mesh sharedHexMesh;
        private static Material sharedParticleMat;

        public void Refresh(HexCell cell)
        {
            if (cell == null) return;

            float localTopY = cell.SurfaceWorldY - cell.transform.position.y;
            UpdateOverlay(cell.surface, localTopY);
            UpdateSurfaceParticles(cell.surface, localTopY);
            UpdateCloudParticles(cell.cloud, localTopY);
        }

        private static Mesh GetHexOverlayMesh()
        {
            if (sharedHexMesh != null) return sharedHexMesh;

            // Pointy-top hex with 12 rim vertices (corners + edge midpoints) and center vertex
            // uv.x = radial distance (0 at center, 1 at perimeter) for organic shader feathering
            const int rings = 12;
            const float radius = 1.07f;
            var verts = new Vector3[rings + 1];
            var uvs = new Vector2[rings + 1];
            var norms = new Vector3[rings + 1];
            var tris = new int[rings * 3];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0f, 0f);
            norms[0] = Vector3.up;

            // Build 6 pointy-top corners and 6 edge midpoints
            var corners = new Vector3[6];
            for (int c = 0; c < 6; c++)
            {
                float angle = (60f * c - 30f) * Mathf.Deg2Rad;
                corners[c] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }

            for (int i = 0; i < 6; i++)
            {
                int vCorner = 1 + i * 2;
                int vMid = 2 + i * 2;
                verts[vCorner] = corners[i];
                uvs[vCorner] = new Vector2(1f, i / 6f);
                norms[vCorner] = Vector3.up;

                verts[vMid] = (corners[i] + corners[(i + 1) % 6]) * 0.5f;
                uvs[vMid] = new Vector2(0.95f, (i + 0.5f) / 6f);
                norms[vMid] = Vector3.up;
            }

            for (int i = 0; i < rings; i++)
            {
                int next = (i + 1) % rings;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = 1 + next;
                tris[i * 3 + 2] = 1 + i;
            }

            sharedHexMesh = new Mesh { name = "ProceduralHexSurfaceMesh" };
            sharedHexMesh.vertices = verts;
            sharedHexMesh.uv = uvs;
            sharedHexMesh.normals = norms;
            sharedHexMesh.triangles = tris;
            sharedHexMesh.RecalculateBounds();
            return sharedHexMesh;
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
                var hexObj = new GameObject("SurfaceOverlay");
                hexObj.transform.SetParent(transform, false);
                var mf = hexObj.AddComponent<MeshFilter>();
                mf.sharedMesh = GetHexOverlayMesh();
                overlayRenderer = hexObj.AddComponent<MeshRenderer>();

                Shader surfShader = Shader.Find("ProjectDungeons/StylizedHexSurface_URP")
                    ?? Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
                overlayMat = new Material(surfShader);
                overlayRenderer.sharedMaterial = overlayMat;
                overlayRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                overlayRenderer.receiveShadows = false;
            }

            // Counteract parent hex rotation so pointy-top overlay always aligns with world hex grid
            overlayRenderer.transform.localPosition = new Vector3(0f, localTopY + 0.032f, 0f);
            overlayRenderer.transform.rotation = Quaternion.identity;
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
                    primary = new Color(0.95f, 0.34f, 0.05f, 0.88f);
                    secondary = new Color(0.18f, 0.05f, 0.02f, 0.85f);
                    emission = new Color(1.35f, 0.42f, 0.05f, 1f);
                    mode = 1f; flow = 1.6f; scale = 3.6f; pulse = 4.2f;
                    break;
                case SurfaceType.Poison:
                    primary = new Color(0.28f, 0.78f, 0.16f, 0.84f);
                    secondary = new Color(0.08f, 0.24f, 0.07f, 0.84f);
                    emission = new Color(0.32f, 0.92f, 0.14f, 1f);
                    mode = 2f; flow = 0.85f; scale = 3.4f; pulse = 2.5f;
                    break;
                case SurfaceType.Ice:
                    primary = new Color(0.76f, 0.93f, 1.0f, 0.82f);
                    secondary = new Color(0.34f, 0.62f, 0.82f, 0.78f);
                    emission = new Color(0.22f, 0.45f, 0.65f, 1f);
                    mode = 3f; flow = 0.15f; scale = 4.2f; pulse = 1.2f;
                    break;
                case SurfaceType.ElectrifiedWater:
                    primary = new Color(0.14f, 0.48f, 0.82f, 0.86f);
                    secondary = new Color(0.05f, 0.16f, 0.36f, 0.86f);
                    emission = new Color(0.45f, 1.15f, 1.55f, 1f);
                    mode = 4f; flow = 2.2f; scale = 3.8f; pulse = 7.5f;
                    break;
                case SurfaceType.Oil:
                    primary = new Color(0.08f, 0.07f, 0.09f, 0.92f);
                    secondary = new Color(0.03f, 0.03f, 0.04f, 0.94f);
                    emission = Color.black;
                    mode = 5f; flow = 0.35f; scale = 2.8f; pulse = 1.0f;
                    break;
                case SurfaceType.Blood:
                    primary = new Color(0.55f, 0.05f, 0.07f, 0.86f);
                    secondary = new Color(0.24f, 0.02f, 0.03f, 0.88f);
                    emission = new Color(0.15f, 0.01f, 0.01f, 1f);
                    mode = 0f; flow = 0.3f; scale = 3.0f; pulse = 1.0f;
                    break;
                default: // Water
                    primary = new Color(0.16f, 0.58f, 0.88f, 0.74f);
                    secondary = new Color(0.06f, 0.28f, 0.52f, 0.78f);
                    emission = new Color(0.10f, 0.28f, 0.45f, 1f);
                    mode = 0f; flow = 0.9f; scale = 3.5f; pulse = 1.6f;
                    break;
            }

            if (overlayMat.HasProperty("_BaseColor")) overlayMat.SetColor("_BaseColor", primary);
            if (overlayMat.HasProperty("_SecondaryColor")) overlayMat.SetColor("_SecondaryColor", secondary);
            if (overlayMat.HasProperty("_EmissionColor")) overlayMat.SetColor("_EmissionColor", emission);
            if (overlayMat.HasProperty("_SurfaceMode")) overlayMat.SetFloat("_SurfaceMode", mode);
            if (overlayMat.HasProperty("_FlowSpeed")) overlayMat.SetFloat("_FlowSpeed", flow);
            if (overlayMat.HasProperty("_NoiseScale")) overlayMat.SetFloat("_NoiseScale", scale);
            if (overlayMat.HasProperty("_PulseSpeed")) overlayMat.SetFloat("_PulseSpeed", pulse);
        }

        private void UpdateSurfaceParticles(SurfaceType surface, float localTopY)
        {
            if (surface == SurfaceType.None || surface == SurfaceType.Oil)
            {
                if (surfaceParticles != null) surfaceParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            if (surfaceParticles == null)
                surfaceParticles = CreateParticleSystem("SurfaceParticles", localTopY + 0.08f);

            surfaceParticles.transform.localPosition = new Vector3(0f, localTopY + 0.08f, 0f);

            var main = surfaceParticles.main;
            var emission = surfaceParticles.emission;
            var shape = surfaceParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.68f;

            switch (surface)
            {
                case SurfaceType.Fire:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.16f, 0.95f), new Color(0.95f, 0.22f, 0.03f, 0.85f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
                    emission.rateOverTime = 20f;
                    break;
                case SurfaceType.Poison:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.95f, 0.22f, 0.78f), new Color(0.14f, 0.58f, 0.12f, 0.55f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
                    emission.rateOverTime = 11f;
                    break;
                case SurfaceType.ElectrifiedWater:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.96f, 1f, 0.95f), new Color(0.25f, 0.72f, 1f, 0.85f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
                    emission.rateOverTime = 16f;
                    break;
                case SurfaceType.Ice:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.97f, 1f, 0.82f), new Color(0.55f, 0.85f, 1f, 0.45f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.22f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                    emission.rateOverTime = 6f;
                    break;
                default:
                    main.startColor = SurfaceInfo.GetTint(surface);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
                    emission.rateOverTime = 4f;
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
                cloudParticles = CreateParticleSystem("CloudParticles", localTopY + 0.65f);

            cloudParticles.transform.localPosition = new Vector3(0f, localTopY + 0.65f, 0f);

            var main = cloudParticles.main;
            var emission = cloudParticles.emission;
            var shape = cloudParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.72f;

            Color c = SurfaceInfo.GetCloudColor(cloud);
            main.startColor = new ParticleSystem.MinMaxGradient(c, new Color(c.r * 0.78f, c.g * 0.78f, c.b * 0.78f, c.a * 0.55f));
            main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.2f);
            emission.rateOverTime = cloud == CloudType.ElectrifiedSteam ? 14f : 8f;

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
            main.maxParticles = 45;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = grad;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.15f));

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
