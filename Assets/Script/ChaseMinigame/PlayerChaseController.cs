using System;
using UnityEngine;
using MenakSopal.Audio;

namespace MenakSopal.ChaseMinigame
{
    /// <summary>
    /// Controls player lane switching (Up/Down) and forward positioning relative to Chaser.
    /// </summary>
    public class PlayerChaseController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private LaneManager laneManager;
        [SerializeField] private ChaserController chaserController;

        [Header("Lane Setup")]
        [SerializeField] private int currentLane = 1; // 0..3
        [SerializeField] private float laneChangeSpeed = 12f;

        [Header("Safety Steps (X Offset from Chaser)")]
        [SerializeField] private float stepWidthX = 2.5f;
        [SerializeField] private int maxSafetySteps = 3;
        [SerializeField] private int currentSafetyStep = 3;
        [SerializeField] private float stepMoveSpeed = 8f;

        [Header("Input Settings")]
        [SerializeField] private bool enableInput = true;

        [Header("Audio Settings")]
        [SerializeField] private string laneSwitchSFX = "chase_lane_switch";
        [SerializeField] private string obstacleHitSFX = "chase_obstacle_hit";
        [SerializeField] private string boostSFX = "chase_boost";
        [SerializeField] private string runFootstepSFX = "footstep_run";
        [SerializeField] private float obstacleHitSfxCooldown = 0.2f;
        [SerializeField] private float runStepInterval = 0.24f;

        private ChaseLevelManager levelManager;
        private float lastObstacleHitSfxTime = -99f;
        private float footstepTimer = 0f;

        public event Action<int> OnSafetyStepChanged;
        public event Action OnPlayerCaught; // Game Over trigger

        public int CurrentLane => currentLane;
        public int CurrentSafetyStep => currentSafetyStep;
        public int MaxSafetySteps => maxSafetySteps;

        private void Start()
        {
            if (laneManager == null) laneManager = FindFirstObjectByType<LaneManager>();
            if (chaserController == null) chaserController = FindFirstObjectByType<ChaserController>();
            levelManager = FindFirstObjectByType<ChaseLevelManager>();

            currentSafetyStep = maxSafetySteps;
            UpdatePositionImmediate();
        }

        private void Update()
        {
            if (enableInput)
            {
                HandleInput();
            }

            UpdateRunningFootsteps();
            SmoothMoveToTarget();
        }

        private void HandleInput()
        {
            if (ControlFreak2.CF2Input.GetKeyDown(KeyCode.W) || ControlFreak2.CF2Input.GetKeyDown(KeyCode.UpArrow))
            {
                MoveLane(-1); // Move Up (towards lane 0)
            }
            else if (ControlFreak2.CF2Input.GetKeyDown(KeyCode.S) || ControlFreak2.CF2Input.GetKeyDown(KeyCode.DownArrow))
            {
                MoveLane(1); // Move Down (towards lane 3)
            }
        }

        public void MoveLane(int laneDirection)
        {
            if (laneManager == null) return;

            int nextLane = Mathf.Clamp(currentLane + laneDirection, 0, laneManager.LaneCount - 1);
            if (nextLane != currentLane)
            {
                currentLane = nextLane;
                PlayChaseSFX(laneSwitchSFX);
            }
        }

        /// <summary>
        /// Called when obstacle hits player. Decrements safety step buffer.
        /// </summary>
        public void TakeHit()
        {
            if (currentSafetyStep <= 0) return;

            currentSafetyStep--;
            OnSafetyStepChanged?.Invoke(currentSafetyStep);

            if (currentSafetyStep <= 0)
            {
                enableInput = false;
                OnPlayerCaught?.Invoke();
            }
            else if (Time.time - lastObstacleHitSfxTime >= obstacleHitSfxCooldown || Time.time < lastObstacleHitSfxTime)
            {
                PlayChaseSFX(obstacleHitSFX);
                lastObstacleHitSfxTime = Time.time;
            }
        }

        /// <summary>
        /// Recovers 1 safety step if pickups are collected.
        /// </summary>
        public void RecoverStep()
        {
            if (currentSafetyStep < maxSafetySteps)
            {
                currentSafetyStep++;
                PlayChaseSFX(boostSFX);
                OnSafetyStepChanged?.Invoke(currentSafetyStep);
            }
        }

        private void UpdateRunningFootsteps()
        {
            if (Time.timeScale <= 0f || currentSafetyStep <= 0) return;
            if (levelManager == null || levelManager.CurrentState != ChaseGameState.Playing)
            {
                footstepTimer = Mathf.Min(footstepTimer, 0.08f);
                return;
            }

            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                PlayChaseSFX(runFootstepSFX);
                footstepTimer = runStepInterval;
            }
        }

        private void PlayChaseSFX(string soundName)
        {
            if (Time.timeScale <= 0f || AudioSystem.Instance == null || string.IsNullOrEmpty(soundName))
            {
                return;
            }

            AudioSystem.Instance.PlaySFX(soundName);
        }

        private void SmoothMoveToTarget()
        {
            if (laneManager == null) return;

            float targetY = laneManager.GetLaneY(currentLane);
            float chaserX = (chaserController != null) ? chaserController.TrackX : transform.position.x;
            float targetX = chaserX + (currentSafetyStep * stepWidthX);

            Vector3 targetPosition = new Vector3(targetX, targetY, transform.position.z);

            transform.position = Vector3.Lerp(
                transform.position,
                targetPosition,
                Time.deltaTime * Mathf.Max(laneChangeSpeed, stepMoveSpeed)
            );
        }

        private void UpdatePositionImmediate()
        {
            if (laneManager == null) return;

            float targetY = laneManager.GetLaneY(currentLane);
            float chaserX = (chaserController != null) ? chaserController.TrackX : transform.position.x;
            float targetX = chaserX + (currentSafetyStep * stepWidthX);
            transform.position = new Vector3(targetX, targetY, transform.position.z);
        }

        public void SetInputEnabled(bool enabled)
        {
            enableInput = enabled;
        }

        public void ResetState(int initialLane = 1)
        {
            currentLane = initialLane;
            currentSafetyStep = maxSafetySteps;
            enableInput = true;
            footstepTimer = 0f;
            lastObstacleHitSfxTime = -99f;
            UpdatePositionImmediate();
        }
    }
}
