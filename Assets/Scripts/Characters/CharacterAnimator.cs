using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Animator))]
public class CharacterAnimator : MonoBehaviour
{
    private Animator animator;
    private Transform characterModel;
    
    // Animation parameter hashes
    private readonly int MovementSpeedHash = Animator.StringToHash("MovementSpeed");
    private readonly int AttackHash = Animator.StringToHash("Attack");
    private readonly int HitHash = Animator.StringToHash("Hit");
    private readonly int DeathHash = Animator.StringToHash("Death");

    [SerializeField] private float rotationSpeed = 10f;
    [SerializeField] private float movementThreshold = 0.01f;
    [SerializeField] private float speedMultiplier = 1f; // normalized 0..1 mapping

    private Vector3 lastPosition;
    private bool isDead;
    private Vector3 targetDirection;
    private float currentMovementSpeed;

    private readonly HashSet<int> availableParameters = new HashSet<int>();

    private void Awake()
    {
        animator = GetComponent<Animator>();
        characterModel = transform.childCount > 0 ? transform.GetChild(0) : transform;
        lastPosition = transform.position;
        targetDirection = characterModel.forward;

        // Cache which parameters actually exist on this controller
        // (the bear controller has no "Hit" parameter, for example)
        availableParameters.Clear();
        foreach (var parameter in animator.parameters)
            availableParameters.Add(parameter.nameHash);
    }

    private void Update()
    {
        if (!isDead)
        {
            UpdateRotation();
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
        currentMovementSpeed = normalizedSpeed;
        if (animator == null || !availableParameters.Contains(MovementSpeedHash)) return;

        float animationSpeed = Mathf.Clamp01(normalizedSpeed * speedMultiplier);
        animator.SetFloat(MovementSpeedHash, animationSpeed);
    }

    public void UpdateMoveDirection(Vector3 direction)
    {
        if (direction.magnitude > movementThreshold)
        {
            targetDirection = direction;
        }
    }

    public void PlayAttack()
    {
        if (isDead || animator == null) return;
        if (availableParameters.Contains(AttackHash))
        {
            animator.SetTrigger(AttackHash);
            animator.CrossFadeInFixedTime("Attack", 0.08f, 0);
        }
    }

    /// <summary>Played when the character takes damage (controllers with a Hit state).</summary>
    public void PlayHit()
    {
        if (isDead || animator == null) return;
        if (availableParameters.Contains(HitHash))
        {
            animator.SetTrigger(HitHash);
            animator.CrossFadeInFixedTime("Hit", 0.06f, 0);
        }
    }

    public void Die()
    {
        if (!isDead)
        {
            isDead = true;
            if (animator != null && availableParameters.Contains(DeathHash))
            {
                animator.SetTrigger(DeathHash);
                animator.CrossFadeInFixedTime("Death", 0.08f, 0);
            }
        }
    }
}
