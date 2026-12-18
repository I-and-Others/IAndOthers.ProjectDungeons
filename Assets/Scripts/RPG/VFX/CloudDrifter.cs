using UnityEngine;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Gently drifts and bobs low-poly clouds orbiting the outer Terra Incognita frontier rim
    /// so maps feel alive like Civ 6 / stylized medieval dioramas without obscuring play.
    /// </summary>
    public class CloudDrifter : MonoBehaviour
    {
        public float orbitSpeedDeg = 1.6f;
        public float bobAmplitude = 0.22f;
        public float bobSpeed = 0.55f;

        private float baseY;
        private float phase;

        private void Start()
        {
            baseY = transform.position.y;
            phase = Random.value * Mathf.PI * 2f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (Mathf.Abs(orbitSpeedDeg) > 0.001f)
                transform.Rotate(0f, orbitSpeedDeg * dt, 0f, Space.World);

            var children = transform.childCount;
            for (int i = 0; i < children; i++)
            {
                var c = transform.GetChild(i);
                var lp = c.localPosition;
                lp.y = Mathf.Sin(Time.time * bobSpeed + phase + i * 1.13f) * bobAmplitude;
                c.localPosition = lp;
            }
        }
    }
}
