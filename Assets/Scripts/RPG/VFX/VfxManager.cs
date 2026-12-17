using System.Collections;
using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Spawns VFX prefabs from VfxCatalog at world positions with automatic cleanup.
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

        /// <summary>Plays a one-shot VFX at a position (auto-destroyed after duration seconds).</summary>
        public void Play(string key, Vector3 position, float duration = 2f)
        {
            var prefab = Resolve(key);
            if (prefab == null) return;

            var effect = Instantiate(prefab, position, Quaternion.identity);
            Destroy(effect, Mathf.Max(0.5f, duration));
        }

        /// <summary>Plays the first available key in a fallback chain.</summary>
        public void PlayBest(string[] keys, Vector3 position, float duration = 2f)
        {
            var prefab = ResolveBest(keys);
            if (prefab == null) return;

            var effect = Instantiate(prefab, position, Quaternion.identity);
            Destroy(effect, Mathf.Max(0.5f, duration));
        }

        /// <summary>Launches a projectile from one hex to another over the given duration.</summary>
        public void PlayProjectile(string[] keys, Vector3 from, Vector3 to, float duration)
        {
            var prefab = ResolveBest(keys);
            if (prefab == null) return;

            StartCoroutine(MoveProjectile(prefab, from, to, Mathf.Max(0.15f, duration)));
        }

        private IEnumerator MoveProjectile(GameObject prefab, Vector3 from, Vector3 to, float duration)
        {
            var go = Instantiate(prefab, from + Vector3.up * 0.6f, Quaternion.identity);
            Vector3 start = go.transform.position;
            Vector3 end = to + Vector3.up * 0.6f;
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
