using UnityEngine;
using System.Collections.Generic;

public class CharacterAnimator : MonoBehaviour
{
    private Animator animator;
    private Transform characterModel;

    private readonly int MovementSpeedHash = Animator.StringToHash("MovementSpeed");
    private readonly int AttackHash = Animator.StringToHash("Attack");
    private readonly int HitHash = Animator.StringToHash("Hit");
    private readonly int DeathHash = Animator.StringToHash("Death");

    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float movementThreshold = 0.01f;
    [SerializeField] private float speedMultiplier = 1f;

    private bool isDead;
    private Vector3 targetDirection;
    private float targetMovementSpeed;
    private float smoothedMovementSpeed;

    private readonly HashSet<int> availableParameters = new HashSet<int>();

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        characterModel = transform.childCount > 0 ? transform.GetChild(0) : transform;
        targetDirection = characterModel.forward;

        CacheParameters();
    }

    private void CacheParameters()
    {
        availableParameters.Clear();
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (var parameter in animator.parameters)
            availableParameters.Add(parameter.nameHash);
    }

    private void Update()
    {
        if (!isDead)
        {
            UpdateRotation();
            UpdateSmoothedSpeed();
        }
    }

    private void UpdateRotation()
    {
        if (characterModel == null) return;
        if (targetDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(targetDirection, Vector3.up);
            characterModel.rotation = Quaternion.Slerp(characterModel.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }
    }

    private void UpdateSmoothedSpeed()
    {
        if (animator == null || !availableParameters.Contains(MovementSpeedHash)) return;
        float dampRate = targetMovementSpeed > smoothedMovementSpeed ? 14f : 10f;
        smoothedMovementSpeed = Mathf.MoveTowards(smoothedMovementSpeed, targetMovementSpeed, dampRate * Time.deltaTime);
        animator.SetFloat(MovementSpeedHash, smoothedMovementSpeed);
    }

    public void FacePosition(Vector3 worldPos)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            targetDirection = dir.normalized;
            if (characterModel != null)
                characterModel.rotation = Quaternion.LookRotation(targetDirection, Vector3.up);
        }
    }

    /// <summary>Drives the walk->run blend with a normalized 0..1 speed value.</summary>
    public void UpdateMovementSpeed(float normalizedSpeed)
    {
        targetMovementSpeed = Mathf.Clamp01(normalizedSpeed * speedMultiplier);
        if (animator == null) return;
        if (availableParameters.Count == 0) CacheParameters();
        if (!availableParameters.Contains(MovementSpeedHash)) return;
        if (normalizedSpeed <= 0.001f)
        {
            smoothedMovementSpeed = Mathf.Min(smoothedMovementSpeed, 0.15f);
            animator.SetFloat(MovementSpeedHash, smoothedMovementSpeed);
        }
    }

    public void UpdateMoveDirection(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.magnitude > movementThreshold)
            targetDirection = direction.normalized;
    }

    public void PlayAttack()
    {
        if (isDead || animator == null) return;
        if (availableParameters.Count == 0) CacheParameters();
        if (availableParameters.Contains(AttackHash))
        {
            animator.ResetTrigger(HitHash);
            animator.SetTrigger(AttackHash);
            animator.CrossFadeInFixedTime("Attack", 0.07f, 0);
        }
    }

    /// <summary>Played when the character takes damage (controllers with a Hit state).</summary>
    public void PlayHit()
    {
        if (isDead || animator == null) return;
        if (availableParameters.Count == 0) CacheParameters();
        if (availableParameters.Contains(HitHash))
        {
            animator.SetTrigger(HitHash);
            animator.CrossFadeInFixedTime("Hit", 0.05f, 0);
        }
    }

    public void Die()
    {
        if (!isDead)
        {
            isDead = true;
            targetMovementSpeed = 0f;
            if (animator != null)
            {
                if (availableParameters.Count == 0) CacheParameters();
                if (availableParameters.Contains(DeathHash))
                {
                    animator.ResetTrigger(HitHash);
                    animator.ResetTrigger(AttackHash);
                    animator.SetTrigger(DeathHash);
                    animator.CrossFadeInFixedTime("Death", 0.08f, 0);
                }
            }
        }
    }
}
