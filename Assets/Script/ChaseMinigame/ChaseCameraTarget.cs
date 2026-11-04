using UnityEngine;

namespace MenakSopal.ChaseMinigame
{
    /// <summary>
    /// Serves as a target anchor for CinemachineCamera.
    /// Positions itself at the midpoint between Chaser and Player with an optional forward offset,
    /// ensuring both runners stay nicely framed inside the camera view.
    /// </summary>
    public class ChaseCameraTarget : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ChaserController chaserController;
        [SerializeField] private PlayerChaseController playerController;

        [Header("Offset Settings")]
        [Tooltip("Horizontal offset to shift framing forward so player sees upcoming obstacles")]
        [SerializeField] private float offsetX = 2.0f;

        [Tooltip("Lock Y position to prevent vertical camera shake when player switches lanes")]
        [SerializeField] private bool lockY = true;
        [SerializeField] private float fixedY = 0f;

        private void Start()
        {
            if (chaserController == null) chaserController = FindFirstObjectByType<ChaserController>();
            if (playerController == null) playerController = FindFirstObjectByType<PlayerChaseController>();

            if (lockY)
            {
                fixedY = transform.position.y;
            }

            UpdatePosition();
        }

        private void LateUpdate()
        {
            UpdatePosition();
        }

        private void UpdatePosition()
        {
            if (chaserController == null) return;

            float targetX;
            if (playerController != null)
            {
                // Midpoint between Chaser and Player + forward offset
                targetX = (chaserController.TrackX + playerController.transform.position.x) * 0.5f + offsetX;
            }
            else
            {
                targetX = chaserController.TrackX + offsetX;
            }

            float targetY = lockY ? fixedY : chaserController.transform.position.y;
            transform.position = new Vector3(targetX, targetY, 0f);
        }
    }
}

