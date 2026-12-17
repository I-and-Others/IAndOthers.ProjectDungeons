using System.Collections;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Spawns VFX prefabs from VfxCatalog at world positions with tactical scaling
    /// and automatic cleanup.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        private static VfxManager instance;

        public static VfxManager Instance
        {
            get
            {
                if (instance == null && Application.isPlaying)
                {
                    var go = new GameObject("VfxManager");
                    instance = go.AddComponent<VfxManager>();
                }
                return instance;
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        public void Play(string key, Vector3 position, float duration = 1.6f, float scale = 0.65f)
        {
            var prefab = Resolve(key);
            if (prefab == null) return;

            var effect = Instantiate(prefab, position, Quaternion.identity);
            effect.transform.localScale *= scale;
            Destroy(effect, Mathf.Max(0.5f, duration));
        }

        public void PlayBest(string[] keys, Vector3 position, float duration = 1.6f, float scale = 0.65f)
        {
            var prefab = ResolveBest(keys);
            if (prefab == null) return;

            var effect = Instantiate(prefab, position, Quaternion.identity);
            effect.transform.localScale *= scale;
            Destroy(effect, Mathf.Max(0.5f, duration));
        }

        public void PlayProjectile(string[] keys, Vector3 from, Vector3 to, float duration)
        {
            var prefab = ResolveBest(keys);
            if (prefab == null) return;

            StartCoroutine(MoveProjectile(prefab, from, to, Mathf.Max(0.15f, duration)));
        }

        private IEnumerator MoveProjectile(GameObject prefab, Vector3 from, Vector3 to, float duration)
        {
            var go = Instantiate(prefab, from + Vector3.up * 0.7f, Quaternion.identity);
            go.transform.localScale *= 0.75f;
            Vector3 start = go.transform.position;
            Vector3 end = to + Vector3.up * 0.7f;
            float t = 0f;

            while (t < 1f && go != null)
            {
                t += Time.deltaTime / duration;
                go.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
                yield return null;
            }

            if (go != null) Destroy(go);
        }

        private GameObject Resolve(string key)
        {
            var catalog = VfxCatalog.Instance;
            return catalog != null ? catalog.Get(key) : null;
        }

        private GameObject ResolveBest(string[] keys)
        {
            var catalog = VfxCatalog.Instance;
            if (catalog == null) return null;
            foreach (var key in keys)
            {
                var prefab = catalog.Get(key);
                if (prefab != null) return prefab;
            }
            return null;
        }
    }
}
