using UnityEngine;

namespace NutAway
{
    /// <summary>Lá cờ phấp phới: xoay qua lại quanh cột cờ (trục Y) theo hình sin. Gắn vào điểm xoay ở cột cờ.</summary>
    public class FlagWave : MonoBehaviour
    {
        public float angle = 18f;    // biên độ (độ)
        public float speed = 3f;
        public float phase;          // lệch pha để các lá cờ không phất đều tăm tắp

        private Quaternion _base;

        private void Awake() => _base = transform.localRotation;

        private void Update() =>
            transform.localRotation = _base * Quaternion.Euler(0f, Mathf.Sin(Time.unscaledTime * speed + phase) * angle, 0f);
    }
}
