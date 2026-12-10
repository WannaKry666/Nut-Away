using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NutAway
{
    /// <summary>
    /// Màn ăn mừng 3D khi thắng, chạy trước popup thắng:
    ///   1. Chờ ốc cuối vào hộp, dọn các mảnh còn đang rơi.
    ///   2. Dựng lại mô hình (LevelLoader.Build) rồi từng mảnh bay về đúng chỗ, từ trong ra ngoài.
    ///   3. Xoay khoe một vòng, lấp lánh.
    ///   4. Vỡ tung: mỗi ô voxel thành một khối nhỏ cùng màu bay ra, co lại rồi biến mất.
    ///   5. Gọi onDone (GameManager hiện popup thắng, cộng xu).
    /// Chạm màn hình bất cứ lúc nào thì bỏ qua, hiện popup ngay. Tắt "Hiệu ứng (VFX)" thì chỉ chờ một chút rồi hiện popup.
    ///
    /// Các khối vỡ không dùng Rigidbody: tự tính vận tốc + trọng lực mỗi frame cho nhẹ máy (có thể vài trăm khối).
    /// </summary>
    public class WinSequence : MonoBehaviour
    {
        private const float SettleDelay = 0.4f;
        private const float FlyTime = 0.4f, FlyGap = 0.04f, FlyDistance = 4f;
        private const float SpinTime = 1.2f;
        private const float ShatterTime = 0.9f;
        private const int MaxCubes = 400;

        /// <summary>Hệ số tốc độ của màn ăn mừng. Chỉ để quay chậm khi kiểm tra trong Editor (ví dụ 0.25), mặc định 1.</summary>
        public static float Speed = 1f;

        private float _clock;   // đồng hồ riêng (thời gian thực × Speed)
        private float Now => _clock;

        private struct Cube
        {
            public Transform t;
            public Vector3 velocity, spin;
            public float size;
        }

        private readonly List<Cube> _cubes = new List<Cube>();
        private Action _onDone;
        private bool _done;
        private Coroutine _routine;
        private PuzzleObject _puzzle;   // mô hình dựng lại để trình diễn (null nếu tắt VFX)

        /// <summary>Bắt đầu màn ăn mừng. <paramref name="applySkins"/>: gắn lại skin cho mô hình vừa dựng.</summary>
        public static void Play(GameManager gm, LevelLoader loader, PuzzleObject puzzle, ObjectRotator rotator,
                                Action applySkins, Action onDone)
        {
            var seq = gm.gameObject.AddComponent<WinSequence>();
            seq._onDone = onDone;
            seq._routine = seq.StartCoroutine(Settings.Vfx
                ? seq.Run(gm.CurrentLevel, loader, puzzle, rotator, applySkins)
                : seq.Quick());
        }

        private IEnumerator Quick()
        {
            yield return Wait(SettleDelay);
            Finish();
        }

        private IEnumerator Run(LevelData level, LevelLoader loader, PuzzleObject puzzle, ObjectRotator rotator, Action applySkins)
        {
            _puzzle = puzzle;
            yield return Wait(SettleDelay);

            // 1) Dọn mảnh còn đang rơi (đã tách khỏi vật thể).
            foreach (var p in FindObjectsByType<Piece>(FindObjectsSortMode.None))
                if (p.transform.parent != puzzle.transform) Destroy(p.gameObject);

            // 2) Dựng lại mô hình, quay mặt trước về camera, hơi nghiêng cho thấy khối.
            loader.Build(level, puzzle);
            applySkins?.Invoke();
            // Mô hình chỉ để trình diễn: tắt collider (không chạm được, không cảnh báo vật lý khi scale về 0).
            foreach (var c in puzzle.GetComponentsInChildren<Collider>()) c.enabled = false;
            rotator.SetView(Quaternion.Euler(-12f, 20f, 0f) * rotator.StartRotation);
            var pieces = puzzle.GetComponentsInChildren<Piece>().ToList();
            if (pieces.Count == 0) { Finish(); yield break; }

            var home = pieces.ToDictionary(p => p, p => p.transform.localPosition);
            Vector3 centre = Vector3.zero;
            foreach (var p in pieces) centre += home[p];
            centre /= pieces.Count;
            // Mảnh ở trong lắp trước, mảnh ngoài cùng lắp sau.
            pieces.Sort((a, b) => (home[a] - centre).sqrMagnitude.CompareTo((home[b] - centre).sqrMagnitude));
            foreach (var p in pieces) p.transform.localScale = Vector3.zero;

            float start = Now;
            float total = FlyTime + FlyGap * (pieces.Count - 1);
            int landed = 0;
            while (Now - start < total)
            {
                float now = Now - start;
                for (int i = 0; i < pieces.Count; i++)
                {
                    float t = Mathf.Clamp01((now - i * FlyGap) / FlyTime);
                    var p = pieces[i];
                    Vector3 dir = home[p] - centre;
                    dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
                    float e = UITween.Evaluate(Ease.OutBack, t);
                    p.transform.localPosition = Vector3.LerpUnclamped(home[p] + dir * FlyDistance, home[p], e);
                    p.transform.localScale = Vector3.one * Mathf.Clamp01(t * 2f);
                    if (t >= 1f && i >= landed)
                    {
                        landed = i + 1;
                        if (i % 2 == 0) Sfx.Play(SfxType.Drop, 0.9f + 0.4f * i / pieces.Count, 0.6f);
                    }
                }
                yield return null;
            }
            foreach (var p in pieces) { p.transform.localPosition = home[p]; p.transform.localScale = Vector3.one; }

            // 3) Xoay khoe một vòng + lấp lánh.
            rotator.Spin(360f, SpinTime / Speed);
            Effects.Burst(puzzle.transform.position, Color.white, 40, 1.2f, multicolor: true);
            yield return Wait(SpinTime + 0.1f);

            // 4) Vỡ tung.
            SpawnCubes(pieces, puzzle.transform.position);
            foreach (var p in pieces) p.gameObject.SetActive(false);
            Sfx.Play(SfxType.PieceFall, 0.8f);
            Sfx.Play(SfxType.BoxDone, 1.2f);
            Effects.Shake(0.15f, 0.3f);
            Haptics.Vibrate();
            float s0 = Now;
            while (Now - s0 < ShatterTime)
            {
                UpdateCubes(Time.unscaledDeltaTime * Speed, (Now - s0) / ShatterTime);
                yield return null;
            }
            Finish();
        }

        private void Update()
        {
            _clock += Time.unscaledDeltaTime * Speed;
            // Chạm màn hình để bỏ qua.
            if (_done) return;
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame) Finish();
        }

        private IEnumerator Wait(float seconds)
        {
            float end = Now + seconds;
            while (Now < end) yield return null;
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            if (_routine != null) StopCoroutine(_routine);
            // Bỏ qua giữa chừng: ẩn mô hình đang lắp dở, kẻo nó nằm lửng lơ sau popup.
            if (_puzzle != null) foreach (var p in _puzzle.GetComponentsInChildren<Piece>()) p.gameObject.SetActive(false);
            foreach (var c in _cubes) if (c.t != null) Destroy(c.t.gameObject);
            _cubes.Clear();
            _onDone?.Invoke();
            Destroy(this);
        }

        // ------------------------------------------------------------------
        // Khối vỡ
        // ------------------------------------------------------------------
        private void SpawnCubes(List<Piece> pieces, Vector3 centre)
        {
            var mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var points = new List<(Vector3 pos, Color color, Material mat, float size)>();
            foreach (var p in pieces)
            {
                var r = p.GetComponentInChildren<Renderer>();
                if (r == null) continue;
                float scale = p.transform.lossyScale.x;
                if (p.Shape == PieceShape.Voxel && p.Cells.Count > 0)
                {
                    foreach (var cell in p.Cells)
                        points.Add((p.transform.TransformPoint((Vector3)cell * Piece.CellSize), p.Color, r.sharedMaterial, Piece.CellSize * scale));
                }
                else
                {
                    // Hình khác: rải vài khối trong khung bao, cách nhau khoảng nửa đơn vị.
                    var b = r.bounds;
                    int nx = Mathf.Clamp(Mathf.RoundToInt(b.size.x / 0.5f), 1, 4);
                    int ny = Mathf.Clamp(Mathf.RoundToInt(b.size.y / 0.5f), 1, 4);
                    int nz = Mathf.Clamp(Mathf.RoundToInt(b.size.z / 0.5f), 1, 4);
                    for (int x = 0; x < nx; x++)
                        for (int y = 0; y < ny; y++)
                            for (int z = 0; z < nz; z++)
                            {
                                var pos = b.min + Vector3.Scale(b.size, new Vector3((x + 0.5f) / nx, (y + 0.5f) / ny, (z + 0.5f) / nz));
                                points.Add((pos, p.Color, r.sharedMaterial, 0.4f));
                            }
                }
            }

            // Quá nhiều thì bỏ bớt ngẫu nhiên (máy yếu vẫn mượt).
            float keep = points.Count > MaxCubes ? (float)MaxCubes / points.Count : 1f;
            var block = new MaterialPropertyBlock();
            foreach (var pt in points)
            {
                if (keep < 1f && UnityEngine.Random.value > keep) continue;
                var go = new GameObject("WinCube", typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = pt.mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                block.SetColor("_BaseColor", pt.color);
                mr.SetPropertyBlock(block);
                go.transform.position = pt.pos;
                float size = pt.size * 0.9f;
                go.transform.localScale = Vector3.one * size;

                Vector3 away = pt.pos - centre;
                away = away.sqrMagnitude > 1e-4f ? away.normalized : UnityEngine.Random.onUnitSphere;
                _cubes.Add(new Cube
                {
                    t = go.transform,
                    velocity = away * UnityEngine.Random.Range(3f, 7f) + Vector3.up * UnityEngine.Random.Range(1f, 4f),
                    spin = UnityEngine.Random.insideUnitSphere * 720f,
                    size = size,
                });
            }
        }

        private void UpdateCubes(float dt, float progress)
        {
            // Co lại ở nửa sau để biến mất êm.
            float shrink = 1f - Mathf.Clamp01((progress - 0.4f) / 0.6f);
            for (int i = 0; i < _cubes.Count; i++)
            {
                var c = _cubes[i];
                if (c.t == null) continue;
                c.velocity += Vector3.down * 12f * dt;
                c.t.position += c.velocity * dt;
                c.t.Rotate(c.spin * dt, Space.Self);
                c.t.localScale = Vector3.one * (c.size * shrink);
                _cubes[i] = c;
            }
        }

        private void OnDestroy()
        {
            foreach (var c in _cubes) if (c.t != null) Destroy(c.t.gameObject);
        }
    }
}
