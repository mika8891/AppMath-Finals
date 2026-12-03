using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

public class PlayerController
{
    private readonly BoxWorld world;
    private readonly PlayerCameraFollow cameraFollow;
    private readonly float speed;
    private readonly float jumpForce;
    private readonly float upwardGravity;
    private readonly float fallGravity;
    private readonly float airSpeedMultiplier;

    private Vector3 position;
    private Vector3 velocity;
    private bool isGrounded;
    private int facingDirection = 1;

    // Gameplay State
    public int MaxHP { get; } = 3;
    public int CurrentHP { get; private set; } = 3;
    public bool HasFireball { get; private set; }
    public float InvincibilityTimer { get; private set; }
    public bool IsInvincible => InvincibilityTimer > 0f;
    public bool IsDead => CurrentHP <= 0;
    public bool HasWon { get; private set; }

    private float damageCooldown;
    private float fireCooldown;

    public Vector3 Position => position;
    public void ForceKill() => CurrentHP = 0;

    public PlayerController(
        BoxWorld world,
        PlayerCameraFollow cameraFollow,
        Vector3 startPosition,
        float speed,
        float jumpForce = 13f,
        float upwardGravity = 30f,
        float fallGravity = 14f,
        float airSpeedMultiplier = 0.5f)
    {
        this.world = world;
        this.cameraFollow = cameraFollow;
        this.speed = speed;
        this.jumpForce = jumpForce;
        this.upwardGravity = upwardGravity;
        this.fallGravity = fallGravity;
        this.airSpeedMultiplier = airSpeedMultiplier;
        position = startPosition;
    }

    public void Tick(float deltaTime)
    {
        if (IsDead || HasWon) return;

        UpdateTimers(deltaTime);
        HandleJumpInput();
        HandleFireballInput();
        ApplyGravity(deltaTime);
        MoveHorizontal(deltaTime);
        MoveVertical(deltaTime);

        world.MovePlayer(position);
        cameraFollow?.SetPlayerPosition(position);

        // Check non-solid overlaps (enemies, powerups, instakill, goal) at current position
        EvaluateTriggersAt(position);
    }

    private void UpdateTimers(float deltaTime)
    {
        if (InvincibilityTimer > 0f) InvincibilityTimer = Mathf.Max(0f, InvincibilityTimer - deltaTime);
        if (damageCooldown > 0f) damageCooldown = Mathf.Max(0f, damageCooldown - deltaTime);
        if (fireCooldown > 0f) fireCooldown = Mathf.Max(0f, fireCooldown - deltaTime);
    }

    private void HandleJumpInput()
    {
        bool jumpPressed = Input.GetKeyDown(KeyCode.Space)
                        || Input.GetKeyDown(KeyCode.W)
                        || Input.GetKeyDown(KeyCode.UpArrow);

        if (jumpPressed && isGrounded)
        {
            velocity.y = jumpForce;
            isGrounded = false;
        }
    }

    private void HandleFireballInput()
    {
        if (!HasFireball || fireCooldown > 0f) return;

        if (Input.GetKeyDown(KeyCode.F) || Input.GetMouseButtonDown(0))
        {
            Vector3 spawnPos = new Vector3(position.x + facingDirection * 0.8f, position.y, position.z);
            world.SpawnFireball(spawnPos, facingDirection);
            fireCooldown = 0.35f;
        }
    }

    private void ApplyGravity(float deltaTime)
    {
        if (isGrounded && velocity.y <= 0f)
        {
            velocity.y = 0f;
            return;
        }

        float activeGravity = velocity.y > 0f ? upwardGravity : fallGravity;
        velocity.y -= activeGravity * deltaTime;

        if (velocity.y < -14f)
        {
            velocity.y = -14f;
        }
    }

    private void MoveHorizontal(float deltaTime)
    {
        float input = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) input -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) input += 1f;

        if (input > 0f) facingDirection = 1;
        else if (input < 0f) facingDirection = -1;

        float currentSpeed = isGrounded ? speed : speed * airSpeedMultiplier;

        Vector3 target = position;
        target.x += input * currentSpeed * deltaTime;

        if (!IsBlockedBySolid(target))
        {
            position.x = target.x;
        }
    }

    private void MoveVertical(float deltaTime)
    {
        float remainingMove = velocity.y * deltaTime;
        float maxStep = 0.01f;
        bool movingDown = velocity.y <= 0f;

        isGrounded = false;

        while (Mathf.Abs(remainingMove) > 0.0001f)
        {
            float step = Mathf.Clamp(remainingMove, -maxStep, maxStep);
            Vector3 target = position;
            target.y += step;

            if (IsBlockedBySolid(target))
            {
                if (velocity.y < 0f)
                {
                    isGrounded = true;
                }
                velocity.y = 0f;
                return;
            }

            position.y = target.y;
            remainingMove -= step;

        }

        if (movingDown && IsBlockedBySolid(position + Vector3.down * 0.05f))
        {
            isGrounded = true;
        }

    } 
    
    // Only Solid boxes block movement; powerups, enemies, hazards, and goal act as triggers.
    private bool IsBlockedBySolid(Vector3 proposedPosition)
    {
        if (!CollisionManager.Instance.CheckCollision(world.PlayerId, proposedPosition, out List<int> hitIds))
            return false;

        foreach (int id in hitIds)
        {
            if (world.Entities.TryGetValue(id, out BoxEntity entity) && entity.Active)
            {
                if (entity.Category == BoxCategory.Solid)
                    return true;
            }
        }
        return false;
    }

    private void EvaluateTriggersAt(Vector3 checkPos)
    {
        if (!CollisionManager.Instance.CheckCollision(world.PlayerId, checkPos, out List<int> hitIds))
            return;

        foreach (int id in hitIds)
        {
            if (!world.Entities.TryGetValue(id, out BoxEntity entity) || !entity.Active)
                continue;

            switch (entity.Category)
            {
                case BoxCategory.Powerup:
                    CollectPowerup(entity);
                    break;

                case BoxCategory.Enemy:
                    HandleEnemyContact(entity);
                    break;

                case BoxCategory.Instakill:
                    CurrentHP = 0;
                    break;

                case BoxCategory.Goal:
                    HasWon = true;
                    break;
            }
        }
    }

    private void CollectPowerup(BoxEntity powerup)
    {
        switch (powerup.Powerup)
        {
            case PowerupType.Fireball:
                HasFireball = true;
                FloatingTextPopup.Spawn(position, "Fireball!", Color.red);
                break;
            case PowerupType.ExtraLife:
                CurrentHP++;
                FloatingTextPopup.Spawn(position, "+1 Life!", Color.green);
                break;
            case PowerupType.Invincibility:
                InvincibilityTimer = 6f;
                FloatingTextPopup.Spawn(position, "Invincibility(6s)", Color.blue);
                break;
        }

        world.DeactivateEntity(powerup);
    }

    private void HandleEnemyContact(BoxEntity enemy)
    {
        if (IsInvincible)
        {
            world.DeactivateEntity(enemy);
            return;
        }

        if (damageCooldown <= 0f)
        {
            CurrentHP = Mathf.Max(0, CurrentHP - 1);
            damageCooldown = 1.0f;
            velocity.y = jumpForce * 0.55f; // Small knockback hop
            isGrounded = false;
        }
    }

    
}
