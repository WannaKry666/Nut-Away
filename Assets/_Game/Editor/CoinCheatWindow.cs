using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Cửa sổ chỉnh dữ liệu người chơi khi test: Tools/Nut Away/Bảng test (xu, booster, mở khoá).
    /// Chỉnh xu, booster, màn đã mở, hướng dẫn đã xem, skin đã sở hữu.
    ///
    /// Dùng được cả lúc Play lẫn lúc không Play:
    /// - Không Play: đọc/ghi thẳng file save.json, lần Play sau sẽ thấy.
    /// - Đang Play: đổi ngay trong bộ nhớ của game (và lưu file). Xu, booster cập nhật UI ngay;
    ///   màn chơi, hướng dẫn, skin có hiệu lực khi game kiểm tra lại (thường là lúc vào màn kế tiếp).
    /// </summary>
    public class CoinCheatWindow : EditorWindow
    {
        private const string CatalogPath = "Assets/_Game/ShopItems/ShopCatalog.asset";
        private const string DatabasePath = "Assets/_Game/Levels/LevelDatabase.asset";

        private int _coinTarget = 1000;
        private int _levelTarget = 1;
        private Vector2 _scroll;
        private bool _foldCoins = true, _foldBoosters = true, _foldLevels = true, _foldTutorials = true, _foldSkins = true;

        private ShopCatalog _catalog;
        private LevelDatabase _database;

        private static readonly BoosterType[] AllBoosters = (BoosterType[])Enum.GetValues(typeof(BoosterType));

        [MenuItem("Tools/Nut Away/Bảng test (xu, booster, mở khoá)")]
        private static void Open()
        {
            var w = GetWindow<CoinCheatWindow>("Bảng test");
            w.minSize = new Vector2(320, 300);
        }

        private void OnEnable()
        {
            Economy.CoinsChanged += OnCoinsChanged;
            Economy.BoostersChanged += Repaint;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void OnDisable()
        {
            Economy.CoinsChanged -= OnCoinsChanged;
            Economy.BoostersChanged -= Repaint;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        }

        private void OnCoinsChanged(int _) => Repaint();
        private void OnPlayModeChanged(PlayModeStateChange _) => Repaint();
        private void OnFocus() => Repaint();

        private static PlayerData D => SaveSystem.Data;

        /// <summary>Ngoài Play mode: đọc lại file trước khi xem/sửa để không ghi đè bằng dữ liệu cũ.</summary>
        private static void Refresh()
        {
            if (!Application.isPlaying) SaveSystem.Load();
        }

        private void OnGUI()
        {
            Refresh();
            if (_catalog == null) _catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (_database == null) _database = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabasePath);

            EditorGUILayout.HelpBox(Application.isPlaying
                    ? "Đang Play: đổi ngay trong game."
                    : "Chưa Play: ghi vào file lưu, lần Play sau sẽ thấy.",
                MessageType.None);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawCoins();
            DrawBoosters();
            DrawLevels();
            DrawTutorials();
            DrawSkins();
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Mở thư mục file lưu")) EditorUtility.RevealInFinder(SaveSystem.FilePath);
                if (GUILayout.Button("Xoá toàn bộ dữ liệu lưu") &&
                    EditorUtility.DisplayDialog("Xoá dữ liệu lưu", "Xoá xu, booster, skin, tiến độ level và hướng dẫn đã xem?", "Xoá", "Huỷ"))
                {
                    SaveSystem.Reset();
                    Debug.Log("[Test] Đã xoá dữ liệu lưu.");
                }
            }
        }

        // ---------------- Xu ----------------
        private void DrawCoins()
        {
            _foldCoins = EditorGUILayout.BeginFoldoutHeaderGroup(_foldCoins, $"Xu: {Economy.Coins}");
            if (_foldCoins)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    _coinTarget = Mathf.Max(0, EditorGUILayout.IntField("Đặt thành", _coinTarget));
                    if (GUILayout.Button("Đặt", GUILayout.Width(50))) SetCoins(_coinTarget);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("+100")) SetCoins(Economy.Coins + 100);
                    if (GUILayout.Button("+1000")) SetCoins(Economy.Coins + 1000);
                    if (GUILayout.Button("+10000")) SetCoins(Economy.Coins + 10000);
                    if (GUILayout.Button("-100")) SetCoins(Economy.Coins - 100);
                    if (GUILayout.Button("Về 0")) SetCoins(0);
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private static void SetCoins(int value)
        {
            Refresh();
            value = Mathf.Max(0, value);
            Economy.AddCoins(value - Economy.Coins);   // AddCoins tự lưu file và báo UI
            Debug.Log($"[Test] Xu = {Economy.Coins}");
        }

        // ---------------- Booster ----------------
        private void DrawBoosters()
        {
            _foldBoosters = EditorGUILayout.BeginFoldoutHeaderGroup(_foldBoosters, "Booster (số lượng)");
            if (_foldBoosters)
            {
                foreach (var t in AllBoosters)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        string unlock = _catalog != null ? $" (mở ở level {_catalog.UnlockLevel(t)})" : "";
                        int have = Economy.GetBoosters(t);
                        int v = EditorGUILayout.DelayedIntField(ShopCatalog.BoosterName(t) + unlock, have);
                        if (v != have) SetBooster(t, v);
                        if (GUILayout.Button("+1", GUILayout.Width(36))) SetBooster(t, have + 1);
                        if (GUILayout.Button("+10", GUILayout.Width(40))) SetBooster(t, have + 10);
                        if (GUILayout.Button("0", GUILayout.Width(28))) SetBooster(t, 0);
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Tất cả = 99")) foreach (var t in AllBoosters) SetBooster(t, 99);
                    if (GUILayout.Button("Tất cả = 0")) foreach (var t in AllBoosters) SetBooster(t, 0);
                }
                EditorGUILayout.HelpBox("Nút booster chỉ dùng được khi đã tới level mở khoá của nó (xem phần Màn chơi).", MessageType.None);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private static void SetBooster(BoosterType t, int value)
        {
            Refresh();
            value = Mathf.Max(0, value);
            Economy.AddBoosters(t, value - Economy.GetBoosters(t));   // tự lưu file và báo UI
        }

        // ---------------- Màn chơi ----------------
        private void DrawLevels()
        {
            int count = _database != null ? _database.levels.Count : 0;
            int unlocked = D.levelIndex + 1;   // levelIndex = level cao nhất đã mở (tính từ 0)
            string label = count > 0 && D.levelIndex >= count ? "Đã xong hết" : $"đang mở tới level {unlocked}";
            _foldLevels = EditorGUILayout.BeginFoldoutHeaderGroup(_foldLevels, $"Màn chơi: {label}" + (count > 0 ? $" / {count}" : ""));
            if (_foldLevels)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    _levelTarget = EditorGUILayout.IntField("Mở khoá tới level", _levelTarget);
                    if (count > 0) _levelTarget = Mathf.Clamp(_levelTarget, 1, count);
                    else _levelTarget = Mathf.Max(1, _levelTarget);
                    if (GUILayout.Button("Đặt", GUILayout.Width(50))) SetLevel(_levelTarget - 1);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Khoá lại hết (về level 1)")) SetLevel(0);
                    using (new EditorGUI.DisabledScope(count == 0))
                        if (GUILayout.Button("Mở khoá tất cả")) SetLevel(count - 1);
                }
                if (Application.isPlaying)
                    EditorGUILayout.HelpBox("Đang Play: bản đồ Home cập nhật khi quay về Home.", MessageType.None);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private static void SetLevel(int index)
        {
            Refresh();
            LevelProgress.CurrentIndex = Mathf.Max(0, index);   // setter tự lưu file
            Debug.Log($"[Test] Mở khoá tới level {LevelProgress.CurrentIndex + 1}");
        }

        // ---------------- Hướng dẫn ----------------
        private static IEnumerable<(string id, string name)> TutorialList()
        {
            yield return (TutorialManager.TapId, "Chạm tháo ốc (màn đầu)");
            yield return (TutorialManager.TrayId, "Khay chờ");
            yield return (TutorialManager.BlockedId, "Ốc bị che");
            yield return (TutorialManager.SeeId, "Nhìn xuyên");
            foreach (var t in AllBoosters)
                yield return (BoosterIntro.Id(t), "Giới thiệu booster: " + ShopCatalog.BoosterName(t));
        }

        private void DrawTutorials()
        {
            D.tutorialsDone ??= new List<string>();
            var list = TutorialList().ToList();
            int done = list.Count(x => D.tutorialsDone.Contains(x.id));
            _foldTutorials = EditorGUILayout.BeginFoldoutHeaderGroup(_foldTutorials, $"Hướng dẫn đã xem: {done}/{list.Count}");
            if (_foldTutorials)
            {
                EditorGUILayout.LabelField("Tích = đã xem (sẽ không hiện nữa). Bỏ tích = sẽ hiện lại.", EditorStyles.miniLabel);
                foreach (var (id, name) in list)
                {
                    bool was = D.tutorialsDone.Contains(id);
                    bool now = EditorGUILayout.ToggleLeft($"{name}  ({id})", was);
                    if (now != was) SetTutorial(id, now);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Đã xem hết")) foreach (var x in list) SetTutorial(x.id, true);
                    if (GUILayout.Button("Hiện lại hết")) foreach (var x in list) SetTutorial(x.id, false);
                }
                EditorGUILayout.HelpBox("Giới thiệu booster chỉ hiện đúng ở level mở khoá booster đó.", MessageType.None);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private static void SetTutorial(string id, bool done)
        {
            Refresh();
            D.tutorialsDone ??= new List<string>();
            D.tutorialsDone.RemoveAll(x => x == id);
            if (done) D.tutorialsDone.Add(id);
            SaveSystem.Save();
        }

        // ---------------- Skin ----------------
        private void DrawSkins()
        {
            var skins = _catalog != null ? _catalog.Skins.Where(s => s != null).ToList() : new List<ShopItem>();
            _foldSkins = EditorGUILayout.BeginFoldoutHeaderGroup(_foldSkins, $"Skin đã sở hữu: {skins.Count(Economy.Owns)}/{skins.Count}");
            if (_foldSkins)
            {
                if (_catalog == null) EditorGUILayout.HelpBox("Không tìm thấy " + CatalogPath, MessageType.Warning);
                foreach (var s in skins)
                {
                    bool free = s.price == 0;
                    bool was = Economy.Owns(s);
                    using (new EditorGUI.DisabledScope(free))
                    {
                        string target = s.skinTarget == SkinTarget.Screw ? "Ốc" : "Mảnh";
                        string extra = free ? " - miễn phí" : $" - {s.price} xu";
                        if (Economy.IsEquipped(s)) extra += " - đang dùng";
                        bool now = EditorGUILayout.ToggleLeft($"[{target}] {s.displayName}{extra}", was);
                        if (now != was) SetOwned(s, now);
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Sở hữu hết")) foreach (var s in skins) SetOwned(s, true);
                    if (GUILayout.Button("Bỏ hết (về skin mặc định)")) foreach (var s in skins) SetOwned(s, false);
                }
                if (Application.isPlaying)
                    EditorGUILayout.HelpBox("Đang Play: mở lại Shop để thấy thay đổi.", MessageType.None);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private static void SetOwned(ShopItem s, bool owned)
        {
            if (s.price == 0 || string.IsNullOrEmpty(s.id)) return;
            Refresh();
            D.ownedItems ??= new List<string>();
            D.ownedItems.RemoveAll(x => x == s.id);
            if (owned) D.ownedItems.Add(s.id);
            else
            {
                // Bỏ sở hữu skin đang dùng thì quay về skin mặc định.
                if (D.screwSkinId == s.id) D.screwSkinId = "";
                if (D.plateSkinId == s.id) D.plateSkinId = "";
            }
            SaveSystem.Save();
        }
    }
}
