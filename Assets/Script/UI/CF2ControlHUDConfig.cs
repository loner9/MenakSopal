using UnityEngine;

namespace MenakSopal.UI
{
    /// <summary>
    /// Configuration asset for runtime CF2 touch HUD fallback sprites (used on single-button rigs).
    /// Place an instance at Assets/Resources/CF2ControlHUDConfig.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "CF2ControlHUDConfig", menuName = "MenakSopal/UI/CF2 Control HUD Config")]
    public class CF2ControlHUDConfig : ScriptableObject
    {
        [Header("Fallback Button Sprites")]
        [Tooltip("Sprite shown on single-button rigs during normal/interaction mode.")]
        public Sprite actionSprite;

        [Tooltip("Sprite shown on single-button rigs during fight mode (can_attack).")]
        public Sprite attackSprite;
    }
}
