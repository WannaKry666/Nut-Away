namespace NutAway
{
    /// <summary>
    /// Rung điện thoại (chỉ có tác dụng trên Android/iOS, trong Editor thì bỏ qua).
    /// Khi code có gọi Handheld.Vibrate, Unity tự thêm quyền VIBRATE vào AndroidManifest.
    /// </summary>
    public static class Haptics
    {
        public static void Vibrate()
        {
            if (!Settings.Vibration) return;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            UnityEngine.Handheld.Vibrate();
#endif
        }
    }
}
