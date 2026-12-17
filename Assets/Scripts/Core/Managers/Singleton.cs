using UnityEngine;
// Copyrights for dear Dilmer Valecillos, His channel is https://www.youtube.com/c/DilmerV

namespace Scripts.Core
{
    public class Singleton<T> : MonoBehaviour
        where T : Component
    {
        private static T _instance;
        private static bool _applicationQuitting;

        public static bool HasInstance => _instance != null;

        public static T Instance
        {
            get
            {
                if (_applicationQuitting) return null;
                if (_instance == null)
                {
                    var objs = FindObjectsByType(typeof(T)) as T[];
                    if (objs != null && objs.Length > 0)
                        _instance = objs[0];
                    if (objs != null && objs.Length > 1)
                    {
                        Debug.LogError("There is more than one " + typeof(T).Name + " in the scene.");
                    }
                    if (_instance == null && Application.isPlaying)
                    {
                        GameObject obj = new GameObject();
                        obj.name = string.Format("_{0}", typeof(T).Name);
                        _instance = obj.AddComponent<T>();
                    }
                }
                return _instance;
            }
        }

        protected virtual void OnApplicationQuit()
        {
            _applicationQuitting = true;
        }

        protected virtual void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}