using Unity.VisualScripting;
using UnityEngine;

public class EnemyAttackState : EnemyState
{
    private float _attackCooldown = 1.8f;
    private float _attackTimer;
    private bool _isAttacking = false;
    private Transform _playerTransform;
    private readonly int AttackHash = Animator.StringToHash("Attack");
    private readonly int IsMoving = Animator.StringToHash("IsMoving");
    private readonly int XValue = Animator.StringToHash("X");
    private readonly int YValue = Animator.StringToHash("Y");
    private GameObject attackBox { get; set; }
    public EnemyAttackState(Enemy enemy, EnemyStateMachine enemyStateMachine) : base(enemy, enemyStateMachine)
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        _playerTransform = playerObj != null ? playerObj.transform : null;
    }

    public override void EnterState()
    {
        base.EnterState();

        if (_playerTransform == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            _playerTransform = playerObj != null ? playerObj.transform : null;
        }

        Transform attackBoxTransform = enemy.transform.Find("AttackBox");
        attackBox = attackBoxTransform != null ? attackBoxTransform.gameObject : null;

        Debug.Log("Attack");

        if (enemy.rb != null)
        {
            enemy.rb.bodyType = RigidbodyType2D.Kinematic;
        }

        if (enemy.animator != null)
        {
            enemy.animator.SetBool(IsMoving, false);
        }

        enemy.MoveEnemy(Vector2.zero);

        // Start attack
        _attackTimer = 0;
        _isAttacking = true;

        // Trigger attack animation
        if (enemy.animator != null)
        {
            enemy.animator.SetTrigger(AttackHash);
        }
        enemy.PlayAttackSFX();
    }

    public override void ExitState()
    {
        base.ExitState();

        if (enemy.rb != null)
        {
            enemy.rb.bodyType = RigidbodyType2D.Dynamic;
        }
        if (attackBox != null)
        {
            CapsuleCollider2D collider = attackBox.GetComponent<CapsuleCollider2D>();
            if (collider != null) collider.enabled = false;
        }
    }

    public override void FrameUpdate()
    {
        base.FrameUpdate();

        _attackTimer += Time.deltaTime;

        if (_playerTransform == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            _playerTransform = playerObj != null ? playerObj.transform : null;
            if (_playerTransform == null) return;
        }

        Vector2 direction = (_playerTransform.position - enemy.transform.position).normalized;

        if (enemy.animator != null)
        {
            enemy.animator.SetFloat(XValue, direction.x);
            enemy.animator.SetFloat(YValue, direction.y);
        }

        if (_isAttacking && _attackTimer >= _attackCooldown)
        {
            _isAttacking = false;

            if (!enemy.isInAttackRange)
            {
                enemyStateMachine.ChangeState(enemy.IdleState);
            }
            else
            {
                // Still in range - attack again
                _attackTimer = 0;
                _isAttacking = true;
                // Trigger attack animation again
                if (enemy.animator != null)
                {
                    enemy.animator.SetTrigger(AttackHash);
                }
                enemy.PlayAttackSFX();
            }
        }

    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
    }

    public override void AnimationTriggerEvent(Enemy.AnimationTriggerType triggerType)
    {
        base.AnimationTriggerEvent(triggerType);
        if (attackBox == null) return;

        CapsuleCollider2D collider = attackBox.GetComponent<CapsuleCollider2D>();
        if (collider == null) return;

        if (triggerType.Equals(Enemy.AnimationTriggerType.AttackStart))
        {
            collider.enabled = true;
        }
        else if (triggerType.Equals(Enemy.AnimationTriggerType.AttackEnd))
        {
            collider.enabled = false;
        }
    }
}