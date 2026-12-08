using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>Gắn vào một Button để phát tiếng "click" khi bấm.</summary>
    [RequireComponent(typeof(Button))]
    public class ButtonSfx : MonoBehaviour
    {
        private void Awake() => GetComponent<Button>().onClick.AddListener(() => Sfx.Play(SfxType.Click));
    }
}
