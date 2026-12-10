using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Level Editor — phím tắt (đổi được trong Edit > Shortcuts, nhóm "Nut Away/Level Editor").
    /// Chỉ có hiệu lực khi cửa sổ Level Editor đang mở và không Play: lúc đó Ctrl+S lưu level thay vì lưu scene
    /// (scene Game.unity không được lưu kèm mảnh, vì GameManager dựng level lúc chạy).
    /// </summary>
    public partial class LevelEditorWindow
    {
        private static LevelEditorWindow _instance;

        private class Context : IShortcutContext
        {
            public bool active => _instance != null && !EditorApplication.isPlaying && _instance._level != null;
        }
        private static readonly Context ShortcutContext = new Context();

        private void RegisterShortcuts()
        {
            _instance = this;
            ShortcutManager.RegisterContext(ShortcutContext);
        }

        private void UnregisterShortcuts()
        {
            ShortcutManager.UnregisterContext(ShortcutContext);
            if (_instance == this) _instance = null;
        }

        [Shortcut("Nut Away/Level Editor/Bật tắt vẽ voxel", typeof(Context), KeyCode.B)]
        private static void ShortcutVoxel()
        {
            var w = _instance;
            w._voxelMode = !w._voxelMode;
            if (w._voxelMode) w._placeMode = false;
            w.Repaint();
            SceneView.RepaintAll();
        }

        [Shortcut("Nut Away/Level Editor/Bật tắt đặt ốc", typeof(Context), KeyCode.N)]
        private static void ShortcutPlace()
        {
            var w = _instance;
            w._placeMode = !w._placeMode;
            if (w._placeMode) w._voxelMode = false;
            w.Repaint();
            SceneView.RepaintAll();
        }

        [Shortcut("Nut Away/Level Editor/Lưu level", typeof(Context), KeyCode.S, ShortcutModifiers.Action)]
        private static void ShortcutSave()
        {
            _instance.SaveFromScene();
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.ShowNotification(new GUIContent($"Đã lưu {_instance._level.name}"), 1f);
        }
    }
}
